#!/usr/bin/env python3
"""Score one locust cue pilot archive using the rendered clip clock and tracked world yaw.

The default identity is RUN:VRn (one focal animal per occupied rig for the hour).
Supply --subjects CSV with rig,animal to select occupied rigs or use laboratory IDs.
The primary outcome is the equal-stratum swap minus hold difference in the delayed
change of signed heading. Fresh, stationary observations count. The first cycle
after an event is reported separately. Use --plot for the animal distribution.
"""

import argparse
import csv
import hashlib
import json
import math
import re
import statistics
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path


SIDE = {"left": -1, "right": 1}
PHASES = {"pre": (-12, 0), "transient": (0, 6), "delayed": (6, 18)}
POSE_COLUMNS = {"VR", "ConfigFile", "sequenceTitle", "presentationId", "unityFrame",
                "GameObjectRotY", "monotonicTime", "trackingMode", "trackerAppliedThisFrame",
                "trackerReceiverSessionId", "trackerInputEpoch", "trackerReceiveSequence",
                "SensPosX", "SensPosY"}


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def write_csv(path, rows):
    with path.open("w", newline="", encoding="utf-8") as stream:
        writer = csv.DictWriter(stream, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)


def journal(path):
    # Hash the original serialized bytes, as ReplayPresentationJournal.ParseVerified does.
    with path.open("rb") as stream:
        for i, line in enumerate(stream, 1):
            line = line.rstrip(b"\r\n")
            if not line:
                continue
            payload, sep, signature = line.rpartition(b',"sha256":"')
            if not sep or signature != hashlib.sha256(payload + b"}").hexdigest().encode() + b'"}':
                raise ValueError(f"{path.name} line {i} has an invalid checksum")
            yield json.loads(line)


def rig_id(value):
    match = re.fullmatch(r"VR(\d+)(?:\s.*)?", value or "")
    if not match:
        raise ValueError(f"Unrecognized rig ID {value!r}")
    return "VR" + str(int(match[1]))


def finite(value):
    result = float(value)
    if not math.isfinite(result):
        raise ValueError(f"Nonfinite recording value {value!r}")
    return result


def validate_order(run, manifest, partial):
    from build_locust_cue_pilot import make_schedule
    sequence = json.loads((run / "sequenceConfig.json").read_text(encoding="utf-8-sig"))
    order_title = re.fullmatch(r"Locust gait coupling · order (\d+)", sequence.get("title", ""))
    seeds = {row.get("order_seed") for row in manifest}
    if not order_title or len(seeds) != 1:
        raise ValueError("Missing or inconsistent order identifier in manifest or archived sequence")
    archived_seed = int(order_title[1])
    legacy = seeds == {None} and partial
    if not legacy and seeds != {str(archived_seed)}:
        raise ValueError("Cohort order seed differs between archived sequence and manifest")
    if not partial and sequence.get("randomSeed") != archived_seed:
        raise ValueError("Archived acquisition RNG seed disagrees with the cohort order")
    expected = make_schedule(archived_seed)
    if len(manifest) != len(expected):
        raise ValueError("Supply the original full 32-trial cohort manifest, including for a partial recording")
    for row, canonical in zip(manifest, expected):
        for key in ("trial", "block", "family", "action", "initial_coupled_side", "event_s",
                    "reference_side", "sequence_title", "config_file", "left_clip", "right_clip"):
            value = str(canonical[key])
            if legacy and key == "sequence_title":
                value = value.split(" · ")[0]
            if row[key] != value:
                raise ValueError(f"Trial {canonical['trial']} field {key} disagrees with order {archived_seed}")
    titles = {r["sequence_title"]: r["config_file"] for r in manifest}
    trial_titles = []
    for step in sequence["sequences"]:
        ref = step.get("parameters", {}).get("configFile")
        if ref in ("Examples/LocustCues/settle.json", "Examples/LocustCues/blank.json"):
            continue
        title = step.get("title", "")
        if title not in titles or titles[title] != ref:
            raise ValueError(f"Unexpected stimulus row in archived sequence: {title!r}, {ref!r}")
        trial_titles.append(title)
    if len(set(trial_titles)) != len(trial_titles):
        raise ValueError("Archived sequence repeats a trial title")
    if not partial and trial_titles != list(titles):
        raise ValueError("Archived sequence differs from the full order; use --partial only for a documented subset")


def map_presentations(run, manifest):
    titles = {row["sequence_title"]: row for row in manifest}
    if len(titles) != len(manifest) or len({r["trial"] for r in manifest}) != len(manifest):
        raise ValueError("Manifest trial IDs and sequence titles must be unique")
    for row in manifest:
        if row["reference_side"] not in SIDE or int(row["event_s"]) not in (24, 36):
            raise ValueError(f"Unknown side or event in trial {row['trial']}")
        if row["family"] == "main":
            if row["initial_coupled_side"] not in SIDE or row["initial_coupled_side"] == row["reference_side"] or row["action"] not in ("swap", "hold"):
                raise ValueError(f"Inconsistent main treatment in trial {row['trial']}")
        elif row["family"] not in ("positive", "identical") or row["action"] != "control":
            raise ValueError(f"Unknown control in trial {row['trial']}")
    steps = json.loads((run / "sequenceConfig.json").read_text(encoding="utf-8-sig"))["sequences"]
    matched = {}
    seen = set()
    rigs = set()
    for entry in journal(run / "presentations.jsonl"):
        if entry["phase"] != "stimulus":
            continue
        step = steps[entry["authoredRow"]]
        title = step.get("title")
        if title not in titles:
            continue
        row = titles[title]
        if title in seen:
            raise ValueError(f"Repeated presentation of {title!r}; score separate complete sessions")
        objects = sorted(entry["config"]["objects"], key=lambda o: o["position"]["x"])
        expected = [row["left_clip"], row["right_clip"]]
        if (entry["scene"] != "Choice" or step["parameters"]["configFile"] != row["config_file"]
                or entry["parameters"]["configFile"] != row["config_file"]
                or [obj["animationClip"] for obj in objects] != expected
                or not objects[0]["position"]["x"] < 0 < objects[1]["position"]["x"]):
            raise ValueError(f"Archived stimulus disagrees with manifest for {title!r}")
        seen.add(title)
        matched[entry["id"]] = row
        rigs.update(rig_id(rig["id"]) for rig in entry["rigsAfterApply"])
    if not matched:
        raise ValueError("No presented stimulus matched this manifest and archived sequence")
    return matched, rigs


def read_clocks(run, presentations):
    """Keep only scalar clocks in memory. All regular Choice objects share one world target."""
    clocks = defaultdict(dict)
    previous = {}
    for entry in journal(run / "world_state.jsonl"):
        pid = entry["presentationId"]
        if pid not in presentations:
            continue
        row = presentations[pid]
        frame = entry["frame"]
        if frame in clocks[pid]:
            raise ValueError(f"Repeated world frame {frame} in trial {row['trial']}")
        if "choice" not in entry["activeTargets"]:
            previous.pop(pid, None)
        for target in entry["targets"]:
            if target["key"] != "choice":
                continue
            # Legacy Animation records clip.time in seconds. Each root's realized X
            # disambiguates side even when two clips have the same name.
            root_x = {n["path"]: n["p"][0] for n in target["nodes"]
                      if n["path"] and "/" not in n["path"] and n["active"]}
            active = []
            evidence = json.loads(target["animation"]) if target.get("animation") else {}
            for actor in evidence.get("legacy") or []:
                root = actor["path"].split("/")[0]
                if root in root_x:
                    active.extend((root_x[root], clip) for clip in actor["clips"]
                                  if clip["enabled"] and clip["weight"] > 0)
            active.sort(key=lambda pair: pair[0])
            if not active:  # no clock for an initialization frame
                previous.pop(pid, None)
                continue
            clips = [clip for _, clip in active]
            if ((len(clips) != 2 or not (active[0][0] < 0 < active[1][0]))
                    or [c["name"] for c in clips] != [row["left_clip"], row["right_clip"]]
                    or any(abs(finite(c["speed"]) - 1) > 1e-5 for c in clips)):
                raise ValueError(f"Unexpected active clip or side at frame {frame} in trial {row['trial']}")
            left, right = (finite(c["time"]) for c in clips)
            if abs(left - right) > .001:
                raise ValueError(f"Left and right clip clocks diverged at frame {frame}")
            old = previous.get(pid)
            if old is not None and left < old - .001 and left < 57 and old < 57:
                raise ValueError(f"Clip restarted during trial {row['trial']}")
            previous[pid] = left
        clocks[pid][frame] = previous.get(pid)
    return clocks


@dataclass
class Window:
    seconds: float = 0.0
    integral: float = 0.0
    ball_seconds: float = 0.0
    ball_path: float = 0.0


def integrate(windows, event, a, b, signed_heading, path_increment, bins=None):
    """The displayed heading is held until the next rendered frame."""
    for name, (start, end) in PHASES.items():
        overlap = max(0.0, min(b, event + end) - max(a, event + start))
        if overlap:
            window = windows[name]
            window.seconds += overlap
            window.integral += overlap * signed_heading
            if path_increment is not None:
                window.ball_path += path_increment * overlap / (b - a)
                window.ball_seconds += overlap
    if bins is not None:
        for second in range(max(-12, math.floor(a - event)), min(18, math.ceil(b - event))):
            overlap = max(0.0, min(b, event + second + 1) - max(a, event + second))
            bins[second].seconds += overlap
            bins[second].integral += overlap * signed_heading



def read_poses(run, presentations, clocks, subjects, max_gap):
    windows = defaultdict(lambda: {name: Window() for name in PHASES})
    bins = defaultdict(lambda: defaultdict(Window))
    seen_files = {}
    pose_files = 0
    for path in sorted(run.glob("*_.csv")):
        with path.open(encoding="utf-8-sig", newline="") as stream:
            reader = csv.DictReader(stream)
            fields = set(reader.fieldnames or [])
            if "GameObjectRotY" not in fields or "VR" not in fields:
                continue
            if not POSE_COLUMNS <= fields:
                raise ValueError(f"{path.name} lacks {sorted(POSE_COLUMNS - fields)}")
            prev = None
            last_packet = None
            packet_time = None
            pose_files += 1
            for record in reader:
                pid = record["presentationId"]
                if pid not in presentations:
                    prev = last_packet = packet_time = None
                    continue
                rig = rig_id(record["VR"])
                if rig not in subjects:
                    continue
                row = presentations[pid]
                if record["sequenceTitle"] != row["sequence_title"] or record["ConfigFile"] != row["config_file"]:
                    raise ValueError(f"Pose context disagrees with presentation {pid}")
                key = (pid, rig)
                source = seen_files.setdefault(key, path)
                if source != path:
                    raise ValueError(f"Duplicate pose file for {rig} in trial {row['trial']}")
                frame = int(record["unityFrame"])
                t = clocks[pid].get(frame)
                mono = finite(record["monotonicTime"])
                source_session = (record["trackerReceiverSessionId"], record["trackerInputEpoch"])
                packet = (source_session, record["trackerReceiveSequence"])
                # New receiver packets continue when a live animal is motionless.
                # A session/epoch change breaks the path across the handoff.
                if packet != last_packet:
                    packet_time = mono
                valid = (t is not None and record["trackingMode"] == "WalkingDelta"
                         and record["trackerAppliedThisFrame"].lower() == "true"
                         and bool(packet[1]) and packet_time is not None
                         and 0 <= mono - packet_time <= max_gap)
                last_packet = packet
                yaw = finite(record["GameObjectRotY"])
                sign = SIDE[row["reference_side"]]
                heading = sign * math.sin(math.radians(yaw))
                ball = None
                if record["SensPosX"] and record["SensPosY"]:
                    ball = (finite(record["SensPosX"]), finite(record["SensPosY"]))
                if prev and prev[0] == key:
                    _, old_frame, a, old_valid, old_source, old_mono, old_heading, old_ball = prev
                    if frame <= old_frame:
                        raise ValueError(f"Duplicate or out-of-order pose for {rig} at frame {frame}")
                    if (valid and old_valid and frame == old_frame + 1 and source_session == old_source
                            and 0 < t - a <= max_gap and 0 < mono - old_mono <= max_gap):
                        distance = math.dist(old_ball, ball) if old_ball is not None and ball is not None else None
                        trial_key = (rig, row["trial"])
                        integrate(windows[trial_key], int(row["event_s"]), a, t, old_heading, distance,
                                  bins[trial_key] if row["family"] == "main" else None)
                prev = (key, frame, t, valid, source_session, mono, heading, ball)
    if not pose_files:
        raise ValueError("No MATREX rig pose CSVs found")
    return windows, bins


def trial_table(manifest, subjects, windows, min_coverage):
    rows = []
    for rig, animal in sorted(subjects.items(), key=lambda p: int(p[0][2:])):
        for trial in manifest:
            result = {"animal": animal, "rig": rig, **trial}
            for name, (start, end) in PHASES.items():
                w = windows[rig, trial["trial"]][name]
                result[name + "_valid_s"] = w.seconds
                enough = w.seconds + 1e-7 >= min_coverage * (end - start)
                result[name + "_heading"] = w.integral / w.seconds if enough else None
                result[name + "_raw_ball_path"] = w.ball_path if w.ball_seconds else None
                result[name + "_raw_ball_valid_s"] = w.ball_seconds
            pre = result["pre_heading"]
            for name in ("transient", "delayed"):
                post = result[name + "_heading"]
                result[name + "_change"] = post - pre if pre is not None and post is not None else None
            is_main = trial["family"] == "main"
            result["pre_oriented_to_initial"] = pre <= -.5 if is_main and pre is not None else None
            delayed = result["delayed_heading"]
            result["crossed_to_other_lane"] = (delayed >= .5 if result["pre_oriented_to_initial"]
                                                and delayed is not None else None)
            rows.append(result)
    return rows


def animal_table(trials):
    by_animal = defaultdict(list)
    for row in trials:
        by_animal[row["animal"], row["rig"]].append(row)
    result = []
    for (animal, rig), rows in by_animal.items():
        main = [r for r in rows if r["family"] == "main"]
        summary = {"animal": animal, "rig": rig, "main_valid_trials": sum(r["delayed_change"] is not None for r in main),
                   "main_planned_trials": len(main)}
        for name in ("delayed", "transient"):
            by_cell = defaultdict(list)
            for row in main:
                value = row[name + "_change"]
                if value is not None:
                    by_cell[int(row["event_s"]), row["reference_side"], row["action"]].append(value)
            differences = []
            for t in (24, 36):
                for side in SIDE:
                    swap, hold = (by_cell[t, side, action] for action in ("swap", "hold"))
                    if swap and hold:
                        differences.append(statistics.mean(swap) - statistics.mean(hold))
            summary[name + "_paired_strata"] = len(differences)
            summary[name + "_swap_minus_hold"] = statistics.mean(differences) if len(differences) == 4 else None
        for action in ("swap", "hold"):
            crossings = [r["crossed_to_other_lane"] for r in main
                         if r["action"] == action and r["crossed_to_other_lane"] is not None]
            summary[action + "_preoriented_eligible"] = len(crossings)
            summary[action + "_crossed_to_other_lane"] = sum(crossings)
        for family in ("positive", "identical"):
            side_means = []
            for side in SIDE:
                values = [r["delayed_heading"] for r in rows if r["family"] == family
                          and r["reference_side"] == side and r["delayed_heading"] is not None]
                if values:
                    side_means.append(statistics.mean(values))
            summary[family + "_signed_heading"] = statistics.mean(side_means) if len(side_means) == 2 else None
        result.append(summary)
    return result


def timecourse_table(trials, bins, min_coverage):
    """Average trial means within each cell before equally weighting the four side/time strata."""
    by_animal = defaultdict(list)
    for row in trials:
        if row["family"] == "main":
            by_animal[row["animal"], row["rig"]].append(row)
    result = []
    for (animal, rig), main in by_animal.items():
        for second in range(-12, 18):
            cells = defaultdict(list)
            for row in main:
                window = bins[rig, row["trial"]][second]
                if window.seconds + 1e-7 >= min_coverage:
                    cells[row["reference_side"], int(row["event_s"]), row["action"]].append(window.integral / window.seconds)
            summaries = {action: [] for action in ("swap", "hold")}
            for side in SIDE:
                for t in (24, 36):
                    if cells[side, t, "hold"] and cells[side, t, "swap"]:
                        for action, estimates in summaries.items():
                            estimates.append(statistics.mean(cells[side, t, action]))
            record = {"animal": animal, "rig": rig, "bin_start_s": second, "bin_end_s": second + 1,
                      "paired_strata": len(summaries["swap"])}
            for action, means in summaries.items():
                record[action + "_valid_trials"] = sum(len(v) for key, v in cells.items() if key[2] == action)
                record[action + "_heading"] = statistics.mean(means) if len(means) == 4 else None
            result.append(record)
    return result


def plot_trajectory(path, course):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    fig, ax = plt.subplots(figsize=(7, 4), dpi=150)
    counts = []
    for action, color in (("swap", "#226a69"), ("hold", "#97532d")):
        curve = []
        for second in range(-12, 18):
            values = [r[action + "_heading"] for r in course if r["bin_start_s"] == second
                      and r[action + "_heading"] is not None]
            counts.append(len(values))
            curve.append(statistics.mean(values) if values else float("nan"))
        ax.stairs(curve, list(range(-12, 19)), baseline=None, label=action.capitalize(), color=color, lw=2)
    ax.axvspan(0, 6, color="#eaeaea", zorder=-1)
    ax.axvline(0, color="#87939a", lw=1)
    ax.axhline(0, color="#87939a", lw=.8, linestyle="--")
    ax.set(ylim=(-1.05, 1.05), xlim=(-12, 18), xlabel="Seconds relative to the cue event",
           ylabel="Mean heading toward initially uncoupled side", title="Heading before and after the cue event")
    ax.legend(frameon=False)
    count_label = str(min(counts)) if min(counts) == max(counts) else f"{min(counts)}–{max(counts)}"
    fig.text(.10, .02, f"Equal animal weights within each second · n = {count_label} per bin")
    fig.tight_layout(rect=(0, .055, 1, 1))
    fig.savefig(path)
    plt.close(fig)


def plot(path, animals):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    values = sorted(r["delayed_swap_minus_hold"] for r in animals if r["delayed_swap_minus_hold"] is not None)
    fig, ax = plt.subplots(figsize=(4.8, 4.8), dpi=150)
    if len(set(values)) > 1:
        bodies = ax.violinplot(values, showextrema=False)["bodies"]
        for body in bodies:
            body.set(facecolor="#4b9b99", alpha=.35)
    ax.axhline(0, color="#84939d", linewidth=.9)
    ax.set_xlim(.4, 1.6)
    margin = max(.1, (max([0] + values) - min([0] + values)) * .1)
    ax.set_ylim(min([0] + values) - margin, max([0] + values) + margin)
    ax.set_ylabel("Delayed change in signed heading, swap − hold")
    ax.set_xticks([1], [f"One observation per animal   ·   n = {len(values)}"])
    ax.set_title("Response to the gait-cue exchange")
    fig.tight_layout()
    fig.canvas.draw()
    offsets = []
    for y in values:
        px, py = ax.transData.transform((1, y))
        candidates = [0] + [s * d * 9 for d in range(1, len(values) + 1) for s in (-1, 1)]
        dx = next(dx for dx in candidates if all(math.hypot(px + dx - x, py - h) >= 9 for x, h in offsets))
        offsets.append((px + dx, py))
    ax.scatter(*zip(*ax.transData.inverted().transform(offsets)), color="#226a69", s=15, zorder=3)
    fig.savefig(path)
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("run", type=Path, help="Individual MATREX RunData timestamp directory")
    parser.add_argument("manifest", type=Path, help="trial_manifest.csv for this cohort order")
    parser.add_argument("--out", required=True, type=Path, help="Derived output directory outside the source run")
    parser.add_argument("--partial", action="store_true", help="Score a documented subset against its full original manifest")
    parser.add_argument("--subjects", type=Path, help="Optional occupied rig map CSV with rig,animal columns")
    parser.add_argument("--min-coverage", type=float, default=.9, help="Minimum valid fraction for each window (default 0.90)")
    parser.add_argument("--max-gap", type=float, default=.25, help="Maximum frame interval and unchanged packet age, seconds (default 0.25)")
    parser.add_argument("--plot", action="store_true", help="Plot available animal effects and binned heading (requires matplotlib)")
    args = parser.parse_args()
    if not 0 < args.min_coverage <= 1 or not 0 < args.max_gap < 6:
        parser.error("Use a coverage fraction in (0,1] and max-gap in (0,6) seconds")
    if args.run.resolve() in (args.out.resolve(), *args.out.resolve().parents):
        parser.error("Choose an output directory outside the recording")
    lifecycle_file = args.run / "recording_manifest.json"
    lifecycle = json.loads(lifecycle_file.read_text(encoding="utf-8-sig")).get("lifecycle", {})
    if lifecycle.get("status") != "finalized" or not lifecycle.get("writersDrained"):
        parser.error("Use a finalized, drained recording")
    manifest = read_csv(args.manifest)
    validate_order(args.run, manifest, args.partial)
    presentations, rigs = map_presentations(args.run, manifest)
    if not args.partial and list(presentations.values()) != manifest:
        parser.error("Recording lacks scheduled presentations; --partial reports coverage for an incomplete run")
    subjects = {rig: f"{args.run.name}:{rig}" for rig in rigs}
    if args.subjects:
        mapping = read_csv(args.subjects)
        subjects = {rig_id(r["rig"]): r["animal"].strip() for r in mapping}
        if (not subjects or not set(subjects) <= rigs or len(subjects) != len(mapping)
                or len(set(subjects.values())) != len(mapping) or not all(subjects.values())):
            parser.error("Each selected rig and animal must be unique and recorded in this run")
    if not subjects:
        parser.error("No recorded rigs in stimulus presentations")
    clocks = read_clocks(args.run, presentations)
    windows, bins = read_poses(args.run, presentations, clocks, subjects, args.max_gap)
    trials = trial_table(manifest, subjects, windows, args.min_coverage)
    course = timecourse_table(trials, bins, args.min_coverage)
    animals = animal_table(trials)
    args.out.mkdir(parents=True, exist_ok=True)
    write_csv(args.out / "trial_scores.csv", trials)
    write_csv(args.out / "animal_scores.csv", animals)
    write_csv(args.out / "heading_timecourse.csv", course)
    print(f"{len(presentations)}/{len(manifest)} presentations; "
          f"{sum(a['delayed_swap_minus_hold'] is not None for a in animals)}/{len(animals)} animals with four paired strata")
    if args.plot:
        if any(a["delayed_swap_minus_hold"] is not None for a in animals):
            plot(args.out / "animal_effects.png", animals)
        if any(row["swap_heading"] is not None for row in course):
            plot_trajectory(args.out / "heading_timecourse.png", course)


if __name__ == "__main__":
    main()
