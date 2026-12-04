"""Measure one-second encounters with displayed Kannadi and unshown Blank avatars."""

import argparse
import csv
from datetime import datetime
import json
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import matplotlib.pyplot as plt
import numpy as np

from analyze import minimum_image
from peer_response_review import swarm_positions
from peer_responses import read_catalog, recorded_poses, select_blocks
from radial_baselines import wrap_position
from replay_web import PEER_PLOT, PEER_REVIEW


CONDITIONS = ("Kannadi", "Blank")
COLORS = ("#08786c", "#496e98")
METRICS = (
    ("heading_change", "Heading change toward entry bearing", "Median degrees over 1 s"),
    ("large_turns", "Turns that lined up with the entry bearing", "% of eligible encounters"),
    ("dwell", "Time near the same copy after entry", "Mean seconds, capped at 5"),
    ("occupancy", "Time near any peer copy", "% of supported animal-seconds"),
)


def angle_delta(angle):
    return (angle + 180) % 360 - 180


def prepare_seconds(raw, block, geometry, hz):
    boundary = np.asarray(geometry["boundary"]) if geometry["boundary"] else None
    original = raw[..., :2] * (100 / block["worldUnitsPerMetre"])
    fresh = (raw[..., 4] == 1) & np.isfinite(original).all(axis=-1)
    elapsed = np.diff(raw[..., 3], axis=0)
    # Check every tracking interval, while defining every measurement at 1 Hz.
    motion = minimum_image(np.diff(original, axis=0), arena_boundary(block))
    good = fresh[:-1] & fresh[1:] & (elapsed >= .075) & (elapsed <= .35)
    good &= np.linalg.norm(motion, axis=-1) <= 100 * elapsed
    intervals = good[:(len(raw) - 1) // hz * hz].reshape(-1, hz, raw.shape[1]).all(axis=1)
    centers = wrap_position(original[::hz], boundary)
    in_bounds = np.ones_like(fresh[::hz]) if boundary is None else (np.abs(original[::hz]) <= boundary / 2).all(axis=-1)
    return dict(pos=centers, yaw=raw[::hz, :, 2], fresh=fresh[::hz],
                continuous=intervals, inside=in_bounds)


def arena_boundary(block):
    return np.asarray(block["boundary"]) if block["boundary"] else None


def geometry_at_seconds(samples, geometry, eligible):
    bounds = arena_boundary(geometry)
    offsets = np.asarray(geometry["offsets"])
    centers = samples["pos"]
    avatars = wrap_position(centers[:, :, None] + offsets, bounds)
    relative = avatars[:, None] - centers[:, :, None, None]
    if geometry["seamless"]:
        relative = minimum_image(relative, bounds)
    gaps = np.linalg.norm(relative, axis=-1)
    valid = (eligible[:, :, None] & eligible[:, None, :]) & ~np.eye(centers.shape[1], dtype=bool)
    return relative, np.where(valid[..., None], gaps, np.nan)


def measure(samples, block, geometry, eligible, radius, onset, stop, speed):
    relative, gaps = geometry_at_seconds(samples, geometry, eligible)
    seconds, rigs, _, copies = gaps.shape
    occupancy = np.any(gaps <= radius, axis=(2, 3))
    supported = np.isfinite(gaps).any(axis=(2, 3))
    period = slice(onset, stop)
    pairs = np.any(gaps[period] <= radius, axis=-1)
    pair_support = np.isfinite(gaps[period]).any(axis=-1).sum(axis=0)
    supported_seconds = int(supported[period].sum())
    close_seconds = int(occupancy[period].sum())
    limits = range(max(1, onset), min(stop - 5, seconds - 5))
    events = []
    for second in limits:
        current, previous = gaps[second], gaps[second - 1]
        entry = (previous > radius) & (current <= radius) & (current >= 1)
        # A copy appearing across a periodic seam is not a continuous approach.
        entry &= np.linalg.norm(relative[second] - relative[second - 1], axis=-1) <= 30
        # Keep a complete common observation window so tracking loss cannot shorten residence.
        tracked = (samples["continuous"][second-1:second+5].all(axis=0) &
                   eligible[second-1:second+6].all(axis=0))
        entry &= tracked[:, None, None] & tracked[None, :, None]
        # If several copies enter simultaneously, keep the closest newly entered copy.
        entered = np.where(entry, current, np.inf).reshape(rigs, -1)
        choices = np.argmin(entered, axis=1)
        for focal, index in enumerate(choices):
            if not np.isfinite(entered[focal, index]):
                continue
            source, copy = divmod(int(index), copies)
            gap = gaps[second-1:second+6, focal, source, copy]
            vector = relative[second-1:second+2, focal, source, copy]
            dx, dz = vector[1]
            bearing = float(np.rad2deg(np.arctan2(dx, dz)))
            before, after = samples["yaw"][second:second+2, focal]
            error_before, error_after = np.abs(angle_delta(np.array([before, after]) - bearing))
            movement = np.linalg.norm(samples["pos"][second, focal] - samples["pos"][second - 1, focal])
            valid_turn = bool(
                speed <= movement <= 30 and np.linalg.norm(vector[2] - vector[1]) <= 30
                and 30 <= error_before <= 150 and np.isfinite(error_after)
            )
            # Count consecutive one-second samples after entry within the original threshold.
            dwell = int(np.cumprod(gap[2:] <= radius).sum())
            events.append(dict(
                trial=block["trial"], block=block["block"], step=block["step"], condition=block["condition"],
                second=second, focal=focal+1, source=source+1, copy=copy,
                gap_before=float(gap[0]), gap=float(gap[1]), gap_after=float(gap[2]),
                gap_plus_2=float(gap[3]), gap_plus_3=float(gap[4]), gap_plus_4=float(gap[5]), gap_plus_5=float(gap[6]),
                dwell=dwell, bearing=bearing, heading_start=float(before), heading_end=float(after),
                yaw_turn=float(angle_delta(after - before)), start_error=float(error_before), end_error=float(error_after),
                heading_change=float(error_before - error_after) if valid_turn else None,
                moving_cm=float(movement),
            ))
    turns = [event for event in events if event["heading_change"] is not None]
    large_turns = sum(event["heading_change"] >= 30 and event["end_error"] <= 30 for event in turns)
    return (dict(condition=block["condition"], trial=block["trial"], block=block["block"], step=block["step"],
                 encounters=len(events), turning_encounters=len(turns), supported_seconds=supported_seconds,
                 close_seconds=close_seconds, occupancy=100 * close_seconds / supported_seconds if supported_seconds else None,
                 heading_change=float(np.median([event["heading_change"] for event in turns])) if turns else None,
                 large_turns=100 * large_turns / len(turns) if turns else None,
                 dwell=float(np.mean([event["dwell"] for event in events])) if events else None), events,
            pairs.sum(axis=0), pair_support)


def paired_rows(rows, metric):
    by_condition = [{row["trial"]: row[metric] for row in rows if row["condition"] == condition} for condition in CONDITIONS]
    trials = sorted(set(by_condition[0]) & set(by_condition[1]))
    return [(trial, by_condition[0][trial], by_condition[1][trial]) for trial in trials
            if all(group[trial] is not None for group in by_condition)]


def plot_results(path, rows, run, radius, matched):
    fig, axes = plt.subplots(2, 2, figsize=(11.5, 8.5), dpi=155)
    fig.subplots_adjust(left=.107, right=.97, top=.81, bottom=.17, wspace=.33, hspace=.76)
    when = datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    fig.text(.073, .932, "What happens when an animal comes near a Kannadi avatar?",
             fontsize=18, fontweight="bold", color="#182c3d")
    support = " · same in-bounds rigs in both stages" if matched else ""
    fig.text(.073, .875, f"{when}  ·  1-second samples  ·  {radius:g} cm encounter radius{support}",
             color="#466071", fontsize=11)
    for ax, (metric, title, unit) in zip(axes.flat, METRICS):
        paired = paired_rows(rows, metric)
        values = np.asarray([point[1:] for point in paired]).T
        ax.set_title(title, fontsize=11, loc="left", fontweight="bold", pad=10, color="#182c3d")
        ax.set_ylabel(unit, color="#466071", fontsize=9)
        ax.set_xlim(-.58, 1.58)
        ax.set_xticks([0, 1], ["Kannadi\navatars shown", "Blank\navatars unshown"], color="#284354")
        ax.tick_params(colors="#466071", labelsize=10, length=0, pad=6)
        ax.spines[:].set_visible(False)
        ax.set_axisbelow(True)
        ax.grid(axis="y", color="#dce6e9", linewidth=.7)
        if metric == "heading_change":
            ax.axhline(0, color="#758b96", linewidth=.9, linestyle="--")
        if metric == "dwell":
            ax.set_ylim(0, 5)
        if not paired:
            ax.text(.5, .5, "No paired trials", transform=ax.transAxes, ha="center")
            continue
        for position, (group, color) in enumerate(zip(values, COLORS)):
            if np.ptp(group):
                violin = ax.violinplot(group, positions=[position], widths=.57, showextrema=False)
                violin["bodies"][0].set(facecolor=color, edgecolor="none", alpha=.28)
        ax.autoscale_view(scalex=False)
        if metric == "large_turns":
            ax.set_ylim(bottom=-.15)
        fig.canvas.draw()
        for position, (group, color) in enumerate(zip(values, COLORS)):
            median = np.median(group)
            ax.hlines(median, position-.28, position+.28, color=color, linewidth=1.6, zorder=3)
            ax.scatter(swarm_positions(ax, group, position), sorted(group), s=19, c=color,
                       edgecolor="white", linewidth=.65, zorder=4)
        delta = values[0] - values[1]
        pos, neg = (delta > 1e-8).sum(), (delta < -1e-8).sum()
        ax.text(.5, -.26, f"Kannadi higher in {pos}/{len(paired)} trials" +
                (f" · {len(paired)-pos-neg} tied" if len(paired) > pos+neg else ""),
                transform=ax.transAxes, ha="center", color="#466071", fontsize=9)
    fig.text(.073, .050, "Each dot is one trial. Bars mark across-trial medians. Positive degrees mean turning toward the avatar’s bearing at entry.",
             fontsize=9.5, color="#466071")
    fig.text(.073, .023, "A turn lines up if it reduces the heading error by at least 30° and finishes within 30° of the entry bearing.",
             fontsize=9.5, color="#466071")
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def write_csv(path, rows):
    if rows:
        with path.open("w", newline="") as stream:
            writer = csv.DictWriter(stream, fieldnames=rows[0].keys())
            writer.writeheader()
            writer.writerows(rows)


def run_analysis(pairs, geometry, hz, args, matched, stride_phase):
    trials, events, counts = [], [], {name: np.zeros((2, 16, 16), dtype=int) for name in CONDITIONS}
    for blocks, raw in pairs:
        samples = [prepare_seconds(recording[stride_phase:], block, geometry, hz)
                   for recording, block in zip(raw, blocks)]
        stop = min(len(sample["pos"]) for sample in samples)
        shared = np.logical_and.reduce([item["fresh"][:stop] & item["inside"][:stop] for item in samples])
        for block, data in zip(blocks, samples):
            eligible = data["fresh"].copy()
            if matched:
                eligible[:stop] = shared
            row, found, close, supported = measure(data, block, geometry, eligible, args.radius,
                                                   args.onset, stop, args.speed)
            trials.append(row)
            events.extend(found)
            counts[block["condition"]] += [close, supported]
    pair_rows = [dict(condition=label, focal=i+1, source=j+1, close_seconds=int(close[i,j]),
                      observed_seconds=int(supported[i,j]))
                 for label, (close, supported) in counts.items()
                 for i in range(16) for j in range(16) if i != j]
    return trials, events, pair_rows


def print_summary(label, rows):
    print(label)
    for metric, _, _ in METRICS:
        pairs = paired_rows(rows, metric)
        values = np.asarray([pair[1:] for pair in pairs])
        if len(values):
            delta = values[:, 0] - values[:, 1]
            print(f"{metric}: separate medians {np.median(values, axis=0).round(3)}; "
                  f"paired median difference {np.median(delta):+.3f}; "
                  f"{(delta > 1e-8).sum()}/{len(delta)} higher, {(delta < -1e-8).sum()} lower.")
    for name in CONDITIONS:
        subset = [row for row in rows if row["condition"] == name]
        print(name, sum(row["encounters"] for row in subset), "entries;",
              sum(row["turning_encounters"] for row in subset), "with eligible heading.")


def choose_examples(events):
    candidates = sorted((event for event in events if event["condition"] == "Kannadi"
                         and event["heading_change"] is not None and event["heading_change"] >= 30
                         and event["end_error"] <= 30 and event["dwell"] >= 1),
                        key=lambda event: event["heading_change"], reverse=True)
    examples = []
    for event in candidates:
        if all(event["trial"] != other["trial"] and event["focal"] != other["focal"] for other in examples):
            examples.append(event)
        if len(examples) == 3:
            break
    return examples


def matched_stimulus_pairs(catalog, run, *, allow_unpaired=False):
    shown = select_blocks(catalog, run, 110)
    trials = {row["trial"] for row in shown}
    blank = [row for row in catalog["blocks"] if row["run"] == run and row["trial"] in trials
             and row["blank"] and row["phase"] == "stimulus" and row["duration"] >= 110]
    unshown = {row["trial"]: row for row in blank}
    if ((not allow_unpaired and set(unshown) != trials) or len(blank) != len(unshown)
            or any(row["rigs"] != shown[0]["rigs"] for row in blank)):
        raise ValueError("Each selected trial must have one complete 16-rig Blank stimulus block.")
    return [(row, unshown[row["trial"]]) for row in shown if row["trial"] in unshown]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--publish", action="store_true", help="Display the result beside the saved local replay.")
    parser.add_argument("--radius", type=float, default=10)
    parser.add_argument("--onset", type=int, default=10)
    parser.add_argument("--speed", type=float, default=1, help="Minimum focal movement, in cm, in the second before an eligible turn.")
    args = parser.parse_args()
    if args.radius <= 1 or args.onset < 1 or args.speed < 0:
        parser.error("Use a radius above 1 cm, onset of at least 1 second, and a nonnegative speed cutoff.")
    catalog = read_catalog(args.catalog)
    hz = catalog["hz"]
    if hz != 5:
        parser.error("Use a replay catalog with the archived 5 Hz tracking samples.")
    try:
        block_pairs = matched_stimulus_pairs(catalog, args.run)
    except ValueError as error:
        parser.error(str(error))
    geometry = block_pairs[0][0]
    pairs = [(blocks, [recorded_poses(args.catalog.parent, block) for block in blocks])
             for blocks in block_pairs]
    args.output.mkdir(parents=True, exist_ok=True)
    primary = None
    for label, matched, phase in (("primary", False, 0), ("shared-domain", True, 0), ("shifted-400ms", False, 2)):
        rows, events, pair_rows = run_analysis(pairs, geometry, hz, args, matched, phase)
        directory = args.output / label
        directory.mkdir(exist_ok=True)
        for name, result in [("trials", rows), ("encounters", events), ("pairs", pair_rows)]:
            write_csv(directory / f"{name}.csv", result)
        print_summary(label, rows)
        if label == "primary":
            primary = rows, events
        if phase == 0:
            plot_results(directory / PEER_PLOT, rows, args.run, args.radius, matched)
    if args.publish:
        rows, events = primary
        examples = [dict(event, cue=event["second"]) for event in choose_examples(events)]
        review = dict(kind="encounters", run=args.run, trials=len(pairs), radius=args.radius, onset=args.onset,
                      speed=args.speed, lag=0, window=1, examples=examples)
        previous = args.catalog.with_name(PEER_REVIEW)
        if previous.is_file():
            prior = json.loads(previous.read_text())
            legacy = prior.get("legacy") if prior.get("kind") == "encounters" else prior
            if legacy and legacy.get("run") == args.run:
                review["legacy"] = {key: legacy[key] for key in ("run", "lag", "window", "examples")}
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            for name, data in ((PEER_PLOT, (args.output / "primary" / PEER_PLOT).read_bytes()),
                               (PEER_REVIEW, (json.dumps(review, allow_nan=False, indent=2) + "\n").encode())):
                path = Path(temp) / name
                path.write_bytes(data)
                path.replace(args.catalog.parent / name)
        print(json.dumps(examples, allow_nan=False, indent=2))


if __name__ == "__main__":
    main()
