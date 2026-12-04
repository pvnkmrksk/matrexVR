"""Build a replay dataset from a local recording folder."""

import argparse
import csv
from datetime import date
import json
import math
import os
from pathlib import Path
import shutil
import subprocess
import sys
from time import perf_counter
from types import SimpleNamespace

import pandas as pd

from extract import SAMPLE_HZ
from lazy_swarm import SwarmSources
from recording_viewer import write_chunks, write_dashboard_catalog
from replay_inputs import RIG_FILE, wall_seconds
from replay_web import publish_catalog
from scan_archive import Source, cache_source


def discover_runs(root):
    runs = {}
    if not root.is_dir():
        raise ValueError(f"Recording folder not found: {root}")

    def fail(error):
        raise error

    for folder, children, names in os.walk(root, onerror=fail):
        children[:] = sorted(name for name in children if not name.startswith(".") and name != "Configs")
        poses = [name for name in names if RIG_FILE.fullmatch(name)]
        if not poses:
            continue
        ids = {name[:15] for name in poses}
        if len(ids) != 1 or runs.keys() & ids:
            raise ValueError("Use a folder with one unique recording ID per run folder.")
        runs[ids.pop()] = Path(folder)
    if not runs:
        raise ValueError("No MATREX per-rig pose CSVs were found in this folder.")
    return runs


def pose_clock_bounds(path):
    """Read the first and last recorded times without scanning the whole pose CSV."""
    with path.open("rb") as stream:
        header = next(csv.reader([stream.readline().decode("utf-8-sig")]), [])
        head_bytes = stream.read(65536)
        head = head_bytes.decode("utf-8", errors="replace").splitlines()
        if len(head_bytes) == 65536 and not head_bytes.endswith(b"\n"):
            head = head[:-1]
        stream.seek(max(0, path.stat().st_size - 65536))
        tail = stream.read().decode("utf-8", errors="replace").splitlines()[1:]
    for clock, convert in (("monotonicTime", float), ("Current Time", wall_seconds)):
        if clock not in header:
            continue
        col = header.index(clock)

        def sample(lines):
            for row in csv.reader(lines):
                if len(row) != len(header):
                    continue
                try:
                    value = convert(row[col])
                except (ValueError, TypeError):
                    continue
                if math.isfinite(value):
                    return value

        first, last = sample(head), sample(reversed(tail))
        if first is not None and last is not None and last >= first:
            return clock, first, last
    return None


def select_recordings(runs, since, minimum):
    selected, inventory = {}, []
    for run, folder in sorted(runs.items()):
        if since and run[:8] < since:
            continue
        files = sorted(path for path in folder.iterdir() if RIG_FILE.fullmatch(path.name))
        bounds = [bounds for path in files if (bounds := pose_clock_bounds(path))]
        clocks = {clock for clock, _, _ in bounds}
        seconds = None
        if len(clocks) == 1:
            seconds = max(end for _, _, end in bounds) - min(start for _, start, _ in bounds)
        elif bounds:
            seconds = max(end - start for _, start, end in bounds)
        keep = not minimum or seconds is not None and seconds >= minimum
        if keep:
            selected[run] = folder
        inventory.append({"run": run, "source_group": folder.parent.name, "pose_files": len(files),
                          "recorded_seconds": round(seconds, 3) if seconds is not None else None, "included": keep})
    return selected, inventory


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("source", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("replay_url")
    parser.add_argument("--with-atlas", action="store_true", help="Render the clickable PDF during import.")
    parser.add_argument("--staged", action="store_true", help=argparse.SUPPRESS)
    parser.add_argument("--pose-cache", type=Path, help=argparse.SUPPRESS)
    parser.add_argument("--since", help="Earliest run date, inclusive (YYYY-MM-DD).")
    parser.add_argument("--minimum-run-seconds", type=float, default=0, help="Exclude shorter whole recordings.")
    args = parser.parse_args()
    script = Path(__file__).parent
    source = args.source.resolve()
    analysis = args.output / "build" / "analysis"
    print("Finding recording folders…", flush=True)
    runs = discover_runs(source)
    inventory = None
    if args.since or args.minimum_run_seconds:
        try:
            since = date.fromisoformat(args.since).strftime("%Y%m%d") if args.since else None
        except ValueError as error:
            parser.error(str(error))
        if not math.isfinite(args.minimum_run_seconds) or args.minimum_run_seconds < 0:
            parser.error("Use a finite, nonnegative run duration.")
        runs, inventory = select_recordings(runs, since, args.minimum_run_seconds)
        print(f"Kept {len(runs)} of {len(inventory)} runs in the selected dates", flush=True)
        if not runs:
            parser.error("No runs meet the date and duration filters.")
    analysis.mkdir(parents=True)
    if inventory is not None:
        (args.output / "selection.json").write_text(json.dumps(inventory, indent=2) + "\n")
    sources = [(folder.relative_to(source).parent / run, Source(folder, None, run, []))
               for run, folder in sorted(runs.items())]
    swarm = SwarmSources(runs, args.output, args.staged)
    viewer = SimpleNamespace(archive=analysis, output=args.output / "kannadi_recordings.html",
                             events=None, source=[], run_root=None, all_scenes=True, lazy_swarm=swarm)
    completed = set()
    metadata = []

    def publish(state, message=None):
        metadata.sort(key=lambda block: (block["run"], block["block"]))
        progress = {"state": state, "completed": len(completed), "total": len(runs)}
        if message:
            progress["message"] = message
        publish_catalog(args.output, write_dashboard_catalog(viewer, metadata, progress))

    def ready(run):
        run_blocks = write_chunks(viewer, run)
        if not run_blocks:
            raise ValueError(f"{run}: no replayable blocks were found.")
        swarm.save(SAMPLE_HZ)
        metadata.extend(run_blocks)
        completed.add(run)
        publish("building")
        print(f"Published {run} · {len(completed)}/{len(runs)} runs ready", flush=True)

    started = perf_counter()
    cache_source(source, analysis, None, workers=4, sources=sources, pose_cache=args.pose_cache, run_ready=ready)
    print(f"Prepared and published runs in {perf_counter() - started:.2f} s", flush=True)
    if args.with_atlas:
        publish("building", "Rendering the PDF atlas…")
        print("Rendering clickable PDF atlas…", flush=True)
        subprocess.run([sys.executable, str(script / "trial_atlas.py"),
                        "--cache", str(analysis / "cache"), "--annotations", str(analysis / "annotations"),
                        "--run-inventory", str(analysis / "run_inventory.csv"), "--output",
                        str(analysis / "atlas"), "--replay-url", args.replay_url], check=True)
        atlas = pd.read_csv(analysis / "atlas" / "block_review_index.csv")
        pages = {(row.run, row.block): int(row.pdf_page) for row in atlas.itertuples()}
        for block in metadata:
            block["atlasPage"] = pages[(block["run"], block["block"])]

    for path in analysis / "cache", analysis / "annotations":
        shutil.rmtree(path)
    publish("ready")
    print(f"Wrote {len(metadata)} recording blocks to {viewer.output}", flush=True)


if __name__ == "__main__":
    main()
