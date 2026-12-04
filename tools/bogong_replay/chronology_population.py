#!/usr/bin/env python3
"""Reconstruct population paths from logged virtual positions and matched sky phases."""

import argparse
from concurrent.futures import ThreadPoolExecutor
import json
from pathlib import Path

import numpy as np
import pandas as pd
import pyarrow as pa
from pyarrow import csv as arrow_csv

from evidence import wrap_deg


COHORTS = ("Right flap", "Left flap", "Right static", "Left static")
CASE = {"Right flap": "03a10a5913", "Left flap": "ae0e3d5bd0", "Right static": "df5d2b3702", "Left static": "450fd39ccf"}
SECONDS = 225
GRID = np.arange(SECONDS + 1, dtype=float)
MAX_GAP = .25
HERO = 7073
POSE_TYPES = {
    "Current Time": pa.string(), "CurrentStep": pa.int32(),
    "GameObjectPosX": pa.float64(), "GameObjectPosZ": pa.float64(),
}
PAIR_FIELDS = [
    "path", "A_path", "unit", "AnimalID", "known_id", "night", "cycle", "visit", "cohort", "step",
    "A_id", "B_id", "A_wall_start", "wall_start", "A_duration", "duration", "A_screen_flight", "B_screen_flight",
    "A_screen_heading", "B_screen_heading", "reference_deg", "target_deg", "relative_offset_deg",
    "configuration_id", "A_configuration_id", "paired_90",
]


def start_paired_trials(study):
    report = study / "results/experiment-report"
    ledger = study / "results/research-report/cycles/cycle-ledger.csv.gz"
    frame = pd.read_csv(ledger, usecols=PAIR_FIELDS)
    config = json.loads((report / "configurations.json").read_text())
    settings = [config[k]["settings"] for k in CASE.values()]
    units = {s["swarm"]["worldUnitsPerMetre"] for s in settings}
    speeds = {s["autopilotSpeed"] for s in settings}
    swarm_sizes = {tuple(s["swarm"]["spawnVolumeSize"][axis] for axis in "xyz") for s in settings}
    agents = {s["swarm"]["numberOfLocusts"] for s in settings}
    assert all(s["autopilotEnabled"] and s["closedLoopOrientation"] and not s["closedLoopPosition"] for s in settings)
    assert len(units) == len(speeds) == len(swarm_sizes) == 1 and agents == {150} and min(units) > 0
    size_m = [float(x) / next(iter(units)) for x in next(iter(swarm_sizes))]
    eligible = frame.loc[frame.known_id & frame.paired_90 & frame.A_screen_flight.ge(.9) &
                         frame.B_screen_flight.ge(.9) & frame.A_screen_heading.notna()].copy()
    sky_settings = [config[k]["settings"] for k in eligible.A_configuration_id.unique()]
    assert all(s["autopilotEnabled"] and s["closedLoopOrientation"] and not s["closedLoopPosition"]
               and s["autopilotSpeed"] == next(iter(speeds)) for s in sky_settings)
    assert set(eligible.configuration_id) == set(CASE.values())
    assert eligible.path.eq(eligible.A_path).all() and not eligible.B_id.duplicated().any()
    assert eligible.groupby("AnimalID").cohort.nunique().eq(1).all()
    assert np.allclose(wrap_deg(eligible.target_deg - eligible.reference_deg), eligible.relative_offset_deg)
    eligible["raw_path"] = [str(archive_source(path, study / "Raw recordings")) for path in eligible.path]
    eligible = eligible.sort_values(["cohort", "night", "unit", "cycle"]).reset_index(drop=True)
    return frame, eligible, float(next(iter(units))), float(next(iter(speeds))), size_m


def archive_source(value, archive):
    path = Path(value)
    if path.is_file():
        return path
    if "Bogong Drive Archive" in path.parts:
        names = path.parts[path.parts.index("Bogong Drive Archive") + 1:]
        return archive.joinpath(*names)
    return path


def decode_pose(path):
    table = arrow_csv.read_csv(
        path,
        read_options=arrow_csv.ReadOptions(use_threads=True),
        parse_options=arrow_csv.ParseOptions(invalid_row_handler=lambda _: "skip"),
        convert_options=arrow_csv.ConvertOptions(include_columns=list(POSE_TYPES), column_types=POSE_TYPES),
    )
    samples = table.to_pandas()
    samples["stamp_ns"] = pd.to_datetime(samples["Current Time"], format="mixed", errors="coerce").astype("int64")
    return samples


def phase_path(frames, step, start, duration, units):
    if duration < SECONDS:
        return None, "Short phase"
    base = pd.Timestamp(start).value
    finish = base + round(duration * 1e9)
    frames = frames.loc[frames.CurrentStep.eq(step) & frames.stamp_ns.between(base, finish, inclusive="left")]
    frames = frames.dropna(subset=["GameObjectPosX", "GameObjectPosZ"])
    frames = frames.sort_values("stamp_ns", kind="stable").drop_duplicates("stamp_ns", keep="last")
    t = (frames.stamp_ns.to_numpy() - base) / 1e9
    if len(t) < 2 or t[0] > .1 or t[-1] < SECONDS:
        return None, "Onset or endpoint unobserved"
    stop = np.searchsorted(t, SECONDS, side="right") + 1
    t = t[:stop]
    raw = frames[["GameObjectPosX", "GameObjectPosZ"]].to_numpy()[:stop] / units
    delta = np.diff(t)
    if np.max(delta) > MAX_GAP:
        return None, "Logger gap over 250 ms"
    if np.max(np.linalg.norm(np.diff(raw, axis=0), axis=1)) > 3:
        return None, "Virtual position discontinuity over 3 m per raw interval"
    path = np.column_stack([np.interp(GRID, t, raw[:, axis]) for axis in range(2)])
    return path - path[0], "Included"


def extract_file(item, units):
    path, rows = item
    try:
        raw = decode_pose(path)
    except (OSError, pa.ArrowInvalid) as exc:
        return [(r.Index, None, f"Unreadable pose CSV: {type(exc).__name__}") for r in rows.itertuples()]
    output = []
    for r in rows.itertuples():
        sky, reason_a = phase_path(raw, r.step - 1, r.A_wall_start, r.A_duration, units)
        swarm, reason_b = phase_path(raw, r.step, r.wall_start, r.duration, units)
        if sky is None or swarm is None:
            explanation = " / ".join(f"{phase}: {reason}" for phase, reason in (("A", reason_a), ("B", reason_b))
                                     if reason != "Included")
            output.append((r.Index, None, explanation))
        else:
            output.append((r.Index, np.stack((sky, swarm)), "Included"))
    return output


def extract(eligible, units, workers):
    paths = np.full((len(eligible), 2, len(GRID), 2), np.nan, dtype=np.float32)
    reasons = np.full(len(eligible), "Not read", dtype=object)
    selected = eligible.groupby("raw_path", sort=False)
    pa.set_cpu_count(4)
    with ThreadPoolExecutor(max_workers=workers) as pool:
        results = pool.map(lambda item: extract_file(item, units), selected)
        for count, source in enumerate(results, 1):
            for i, track, status in source:
                reasons[i] = status
                if track is not None:
                    paths[i] = track
            if count % 30 == 0 or count == selected.ngroups:
                print(f"Read {count}/{selected.ngroups} rig pose sources", flush=True)
    return paths, reasons


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study", required=True, type=Path)
    parser.add_argument("--out", required=True, type=Path)
    parser.add_argument("--extract-only", action="store_true", help="Write the resampled path cache and selection ledger")
    parser.add_argument("--summary-only", action="store_true", help="Write the statistical evidence without rebuilding the media")
    parser.add_argument("--reuse-cache", action="store_true", help="Use the paired-path cache from the current archive")
    parser.add_argument("--workers", type=int, default=3)
    args = parser.parse_args()
    if args.workers < 1:
        parser.error("The number of pose readers must be positive")
    args.out.mkdir(parents=True, exist_ok=True)
    report, eligible, units, speed, size_m = start_paired_trials(args.study)
    cache = args.out / "population-trajectories-paths.npz"
    if args.reuse_cache:
        with np.load(cache) as result:
            if not np.array_equal(result["B_ids"], eligible.B_id):
                raise ValueError("The cohort has changed since the pose cache was generated")
            paths, reasons = result["room_paths"], result["status"]
    else:
        paths, reasons = extract(eligible, units, args.workers)
        np.savez_compressed(cache, room_paths=paths, status=reasons.astype(str), B_ids=eligible.B_id.to_numpy(), time_s=GRID)
    eligible["status"] = reasons
    eligible["target_relative_to_A_mean_deg"] = wrap_deg(eligible.target_deg - eligible.A_screen_heading)
    eligible["online_minus_A_mean_deg"] = wrap_deg(eligible.reference_deg - eligible.A_screen_heading)
    cols = [
        "AnimalID", "cohort", "night", "visit", "cycle", "A_id", "B_id", "configuration_id", "A_screen_flight",
        "B_screen_flight", "A_screen_heading", "B_screen_heading", "relative_offset_deg", "target_relative_to_A_mean_deg",
        "online_minus_A_mean_deg", "status",
    ]
    eligible[cols].to_csv(args.out / "population-trajectories-cohort.csv", index=False)
    print(eligible.groupby(["cohort", "status"], sort=False).size().to_string(), flush=True)
    if args.extract_only:
        return
    from chronology_population_render import render
    render(args.out, report, eligible, paths, units, speed, size_m, summary_only=args.summary_only)


if __name__ == "__main__":
    main()
