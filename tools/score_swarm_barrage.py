#!/usr/bin/env python3
"""Score signed walking velocity and heading in a bilateral MATREX barrage recording.

Uses archived field clip time, verified flank geometry, and the same Unity-frame
focal pose. Each animal contributes one primary estimate averaged across the two
mirror assignments of the equal-count near/far condition.
"""

import argparse
import bisect
import math
import statistics
from collections import defaultdict
from dataclasses import dataclass
from pathlib import Path

from build_swarm_barrage import make_schedule
from score_locust_cue_pilot import SIDE, finite, read_csv, rig_id, write_csv
from validate_swarm_barrage_recording import audit_state, check, config_json, presentations, read_models, streams

WINDOWS = {"whole": (8, 60), "pre": (8, 15), "after_first": (31, 38), "after_second": (53, 60)}
PROGRAMMED_COUNTS = tuple(f"programmed_{side}_greg_{depth}" for side in ("reference", "other")
                          for depth in ("total", "near", "far"))


def match_manifest(run, manifest, entries, models, partial):
    check(len(manifest) == 32, "Supply the original 32-row trial manifest for this cohort")
    seed = int(manifest[0]["order_seed"])
    for row, canonical in zip(manifest, make_schedule(seed)):
        for name, value in canonical.items():
            check(row.get(name) == str(value), f"Order {seed}, trial {canonical['trial']}: unexpected {name}")
    sequence = config_json(run / "sequenceConfig.json")
    check(sequence["title"] == f"Swarm barrage · order {seed}", "Manifest order differs from recorded sequence")
    by_title = {r["sequence_title"]: r for r in manifest}
    result = {}
    for pid, (entry, objects) in entries.items():
        step = sequence["sequences"][entry["authoredRow"]]
        check(step["title"] in by_title, "Unknown trial title in recording")
        row = by_title[step["title"]]
        check(row["config_file"] == step["parameters"]["configFile"] == entry["parameters"]["configFile"],
              "Archived experiment path differs from manifest")
        refs = {o["modelPath"] for o in objects}
        expected = {row[s+"_model"] for s in SIDE if row[s+"_model"]}
        check(refs == expected and len(objects) == len(expected), "Wrong model placement or field count")
        for obj in objects:
            model, _ = models[obj["modelPath"]]
            side = model["side"]
            check(obj["modelPath"] == row[side+"_model"]
                  and obj["position"] == dict(x=SIDE[side]*29.6, y=0, z=0)
                  and obj["rotation"] == dict(x=0, y=0, z=0) and obj["scale"] == dict(x=1, y=1, z=1)
                  and model["phaseSeed"] == int(row["phase_seed"])
                  and "|".join(model["states"]) == row[side+"_states"]
                  and model["directions"] == row[side+"_directions"], "Archived model disagrees with assigned treatment")
        result[pid] = row
    seen = [r["trial"] for r in result.values()]
    check(len(set(seen)) == len(seen), "Repeated presentation for a trial")
    if not partial:
        check(seen == [r["trial"] for r in manifest], "Incomplete or reordered session; use --partial for a diagnostic subset")
    return result


@dataclass
class Window:
    seconds: float = 0.
    signed_x: float = 0.
    carrier_z: float = 0.
    path: float = 0.
    signed_heading_integral: float = 0.


def add_interval(window, lo, hi, a, b, dx, dz, path, heading):
    overlap = max(0., min(b, hi) - max(a, lo))
    if overlap:
        fraction = overlap / (b - a)
        window.seconds += overlap
        window.signed_x += dx * fraction
        window.carrier_z += dz * fraction
        window.path += path * fraction
        window.signed_heading_integral += heading * overlap


def collect(samples, assignments, subjects, gap):
    windows, bins, previous = defaultdict(Window), defaultdict(Window), {}
    for pid, rig, frame, t, row in samples:
        if rig not in subjects:
            continue
        trial = assignments[pid]
        check(row["ConfigFile"] == trial["config_file"] and row["sequenceTitle"] == trial["sequence_title"],
              "Pose/manifest/presentation mismatch")
        mono = finite(row["monotonicTime"])
        source = (row["trackerReceiverSessionId"], row["trackerInputEpoch"])
        packet = row["trackerReceiveSequence"]
        old = previous.get(rig)
        packet_time = mono if old is None or old[:3] != (pid, source, packet) else old[3]
        valid = (row["trackingMode"] == "WalkingDelta" and row["trackerAppliedThisFrame"].lower() == "true"
                 and bool(packet) and 0 <= mono - packet_time <= gap)
        x, z = (finite(row["GameObjectPos"+axis]) for axis in "XZ")
        sign = SIDE[trial["reference_side"]]
        heading = sign * math.sin(math.radians(finite(row["GameObjectRotY"])))
        if valid and old and old[0] == pid and old[1] == source and old[4]:
            _, _, _, _, _, f, a, wall, px, pz, old_heading = old
            if frame == f+1 and 0 < t-a <= gap and 0 < mono-wall <= gap:
                dx = sign * (x-px)
                # On counterflow trials the carrier sign denotes the authored
                # reference axis. It does not identify a local member's flow.
                dz = (1 if trial["carrier_sign"] == "+" else -1) * (z-pz)
                path = math.hypot(dx, dz)
                for name, (lo, hi) in WINDOWS.items():
                    add_interval(windows[rig, trial["trial"], name], lo, hi, a, t, dx, dz, path, old_heading)
                if trial["family"] == "temporal":
                    for s in range(max(0, math.floor(a)), min(60, math.ceil(t))):
                        add_interval(bins[rig, trial["trial"], s], s, s+1, a, t, dx, dz, path, old_heading)
        previous[rig] = (pid, source, packet, packet_time, valid, frame, t, mono, x, z, heading)
    return windows, bins


def summarize_window(value, expected_duration, coverage):
    enough = value.seconds + 1e-7 >= expected_duration * coverage
    return dict(valid_s=value.seconds, signed_dx_cm=value.signed_x if enough else None,
                path_cm=value.path if enough else None,
                signed_velocity_cm_s=value.signed_x / value.seconds if enough else None,
                carrier_velocity_cm_s=value.carrier_z / value.seconds if enough else None,
                heading=value.signed_heading_integral / value.seconds if enough else None,
                direction_fraction=value.signed_x / value.path if enough and value.path > 0 else None)


def mirrored(rows, key, required):
    """Equal weight to each preassigned side and carrier-sign cell, including stationary walkers."""
    values = defaultdict(list)
    for row in rows:
        if row[key] is not None:
            values[row["reference_side"], row["carrier_sign"]].append(row[key])
    if set(values) != required:
        return None
    return statistics.mean(statistics.mean(v) for v in values.values())


def programmed_counts(model, t):
    """Return all/near/far G counts at time t in the archived stimulus program."""
    near = far = 0
    for group in model["groups"]:
        epoch = bisect.bisect_right(group["changeTimes"], t)
        mask = model["states"][epoch]
        for i in group["slots"]:
            if mask[i] == "G":
                if i < 16:
                    near += 1
                else:
                    far += 1
    return near + far, near, far


def temporal_program(assigned, models):
    counts = {}
    for row in assigned.values():
        if row["family"] != "temporal":
            continue
        ref = row["reference_side"]
        other = "left" if ref == "right" else "right"
        sides = [models[row[s+"_model"]][0] for s in (ref, other)]
        for second in range(60):
            key = row["condition"], second
            values = tuple(n for model in sides for n in programmed_counts(model, second + .5))
            check(key not in counts or counts[key] == values, "Temporal mirror doses differ")
            counts[key] = values
    return counts


def tables(manifest, subjects, windows, bins, coverage, program=None):
    trials, conditions, animals, temporal = [], [], [], []
    for rig, animal in sorted(subjects.items(), key=lambda p: int(p[0][2:])):
        scored = []
        for trial in manifest:
            result = {"animal": animal, "rig": rig, **trial}
            for name, (lo, hi) in WINDOWS.items():
                values = summarize_window(windows[rig, trial["trial"], name], hi-lo, coverage)
                result.update({name+"_"+k: v for k,v in values.items()})
            for name in ("after_first", "after_second"):
                a, b = result["pre_signed_velocity_cm_s"], result[name+"_signed_velocity_cm_s"]
                result[name+"_delta_velocity_cm_s"] = b-a if a is not None and b is not None else None
            scored.append(result)
        trials.extend(scored)
        summary = {}
        for condition in dict.fromkeys(r["condition"] for r in scored):
            rows = [r for r in scored if r["condition"] == condition]
            cells = {(r["reference_side"],r["carrier_sign"]) for r in rows}
            record = dict(animal=animal, rig=rig, condition=condition, planned=len(rows),
                          valid_whole=sum(r["whole_signed_velocity_cm_s"] is not None for r in rows))
            for metric in ("whole_signed_velocity_cm_s", "whole_carrier_velocity_cm_s", "whole_heading", "whole_direction_fraction",
                           "after_first_delta_velocity_cm_s", "after_second_delta_velocity_cm_s"):
                record[metric] = mirrored(rows,metric,cells)
            summary[condition] = record
            conditions.append(record)
            if rows[0]["family"] == "temporal":
                for second in range(60):
                    samples = []
                    for r in rows:
                        measures = summarize_window(bins[rig,r["trial"],second], 1, coverage)
                        samples.append({**measures, "carrier_sign":r["carrier_sign"], "reference_side":r["reference_side"]})
                    temporal.append(dict(animal=animal, rig=rig, condition=condition, start_s=second,
                        end_s=second+1,signed_velocity_cm_s=mirrored(samples,"signed_velocity_cm_s",cells),
                        carrier_velocity_cm_s=mirrored(samples,"carrier_velocity_cm_s",cells),
                        heading=mirrored(samples,"heading",cells), programmed_midpoint_s=second+.5,
                        **dict(zip(PROGRAMMED_COUNTS, (program or {}).get((condition, second), [None]*6)))))
        primary = summary["equal_near"]
        animal_row = dict(animal=animal, rig=rig, primary_mirrors_valid=primary["valid_whole"],
                          equal_count_near_greg_velocity_cm_s=primary["whole_signed_velocity_cm_s"],
                          equal_count_near_greg_heading=primary["whole_heading"])
        for c in ("persistent", "pulse"):
            for name in ("after_first", "after_second"):
                key = name+"_delta_velocity_cm_s"
                a, b = summary[c][key], summary["churn"][key]
                animal_row[c+"_minus_churn_"+key] = a-b if a is not None and b is not None else None
        animals.append(animal_row)
    return trials, conditions, animals, temporal


def plot_primaries(path, animals):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    values = [r["equal_count_near_greg_velocity_cm_s"] for r in animals
              if r["equal_count_near_greg_velocity_cm_s"] is not None]
    check(values, "No animals had both valid primary mirrors")
    fig, ax = plt.subplots(figsize=(5,4.7), dpi=150)
    if len(set(values)) > 1:
        for body in ax.violinplot(values,showextrema=False)["bodies"]:
            body.set(facecolor="#4b9b99",alpha=.32)
    ax.axhline(0,color="#7b888d",ls="--",lw=1)
    ax.set_xlim(.4,1.6)
    margin=max(.01,.12*(max([0.]+values)-min([0.]+values)))
    ax.set_ylim(min([0.]+values)-margin,max([0.]+values)+margin)
    ax.set_title("Which mixed band does the animal walk toward?")
    ax.set_ylabel("Lateral velocity toward the near-gregarious field (cm/s)")
    ax.set_xticks([1], [f"One observation per animal   ·   n = {len(values)}"])
    fig.tight_layout()
    fig.canvas.draw()
    offsets=[]
    for y in sorted(values):
        x0,y0=ax.transData.transform((1,y))
        candidates=[0]+[s*i*8 for i in range(1,len(values)+1) for s in (-1,1)]
        dx=next(d for d in candidates if all(math.hypot(x0+d-x,y0-v)>=8 for x,v in offsets))
        offsets.append((x0+dx,y0))
    ax.scatter(*zip(*ax.transData.inverted().transform(offsets)),s=15,color="#1f6968",zorder=3)
    fig.savefig(path)
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run",type=Path)
    parser.add_argument("manifest",type=Path)
    parser.add_argument("--out",required=True,type=Path,help="New output folder outside recording")
    parser.add_argument("--subjects",type=Path,help="CSV with rig,animal for occupied rigs")
    parser.add_argument("--partial",action="store_true",help="Allow an explicitly documented subset")
    parser.add_argument("--max-gap",type=float,default=.25)
    parser.add_argument("--min-coverage",type=float,default=.9)
    parser.add_argument("--plot",action="store_true",help="Plot the primary animal-level distribution")
    args = parser.parse_args()
    check(0 < args.min_coverage <= 1 and 0 < args.max_gap < 1,"Invalid coverage or gap")
    check(not args.out.exists() and args.run.resolve() not in args.out.resolve().parents,
          "Choose a new derived output folder outside acquisition")
    manifest = read_csv(args.manifest)
    entries = presentations(args.run)
    models = read_models(args.run, entries)
    assigned = match_manifest(args.run, manifest, entries, models, args.partial)
    recorded = {rig_id(r["id"]) for entry, _ in entries.values() for r in entry["rigsAfterApply"]}
    subjects = {rig:f"{args.run.name}:{rig}" for rig in recorded}
    if args.subjects:
        user = read_csv(args.subjects)
        subjects = {rig_id(r["rig"]):r["animal"].strip() for r in user}
        check(subjects and set(subjects)<=recorded and len(subjects)==len(user)==len(set(subjects.values()))
              and all(subjects.values()),"Subject map must contain unique recorded rigs and animal IDs")
    audit = audit_state()
    windows,bins = collect(streams(args.run,entries,models,audit),assigned,subjects,args.max_gap)
    check(audit["presentations"] == entries.keys() and audit["observedTrackWraps"] > 0,
          "Missing recorded presentation or wrap")
    outputs = tables(manifest,subjects,windows,bins,args.min_coverage,temporal_program(assigned,models))
    args.out.mkdir(parents=True)
    for name,rows in zip(("trial_scores","condition_scores","animal_scores","temporal_1s"),outputs):
        write_csv(args.out/(name+".csv"),rows)
    if args.plot:
        plot_primaries(args.out/"animal_effects.png",outputs[2])
    print(f"{len(assigned)}/{len(manifest)} presentations, {len(subjects)} subjects, "
          f"{sum(r['equal_count_near_greg_velocity_cm_s'] is not None for r in outputs[2])} complete primary estimates")


if __name__ == "__main__":
    main()
