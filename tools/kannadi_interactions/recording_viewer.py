"""Build a local recording viewer from the cached Kannadi archive."""

import argparse
from base64 import b64encode
from hashlib import sha256
import json
import math
from os.path import relpath
from pathlib import Path
from types import SimpleNamespace
from urllib.parse import quote
import zlib

import numpy as np
import pandas as pd

from analyze import minimum_image, read_epochs
from bounded_trials import configured_avatar_options, kinematics
from extract import SAMPLE_HZ, RIG_FILE
from interaction_overview import unrestricted
from replay_inputs import is_swarm_file
from replay_web import inline_json, render_viewer
from swarm_frames import recorded_frames


EXAMPLES = (
    ("13 Nov · late run · B34", "20261113_195823", 34, 1, 2, -1, 75),
    ("18 Nov · B25", "20261118_113720", 25, 9, 6, 2, 12.4),
    ("13 Nov · B16", "20261113_135140", 16, 3, 12, 36, 246),
    ("20 Nov · B25 seam", "20261120_145547", 25, 2, 10, 7, 216),
)


def sources(run, audit, roots):
    by_rig = {}
    for row in audit:
        rig = row["rig"]
        filename = row["filename"]
        assert RIG_FILE.fullmatch(filename)
        paths = (root / run / filename for root in roots)
        match = next((p for p in paths if p.is_file() and p.stat().st_size == row["source_bytes"]), None)
        by_rig[rig] = {"filename": filename, "rows": row["rows"], "url": match.as_uri() if match else None}
    return by_rig


def block_data(epoch):
    review = epoch.review_poses
    # Keep logged coordinates and yaw verbatim. The fifth field carries cache freshness.
    raw = np.stack((review[..., 0], review[..., 1], review[..., 2],
                    epoch.review_recorded_time, np.isfinite(review[..., 3])), axis=-1)
    state, _ = kinematics(epoch, .5)
    columns = [np.ascontiguousarray(values, dtype="<f8").tobytes() for values in (raw, state[..., :4])]
    # Shuffle float bytes together so common exponent bits compress separately.
    shuffled = np.frombuffer(b"".join(columns), dtype=np.uint8).reshape(-1, 8).T.tobytes()
    compressed = b64encode(zlib.compress(shuffled, level=4)).decode("ascii")
    available = np.flatnonzero(np.isfinite(raw[..., 3]).any(axis=0)) + 1
    # 1 Hz positions, walking unit vector, recorded heading, and forward 5 s MSD.
    yaw = raw[::SAMPLE_HZ, :, 2].copy()
    yaw[~np.isfinite(state[..., 0])] = np.nan
    step = minimum_image(np.diff(state[..., :2], axis=0), epoch.boundary_cm)
    step[np.linalg.norm(step, axis=-1) > 100] = np.nan
    msd = np.full(yaw.shape, np.nan, dtype=np.float32)
    if len(step) >= 5:
        displacement = np.lib.stride_tricks.sliding_window_view(step, 5, axis=0).sum(axis=-1)
        msd[:-5] = np.sum(displacement * displacement, axis=-1)
    metrics = np.concatenate((state[..., :4], yaw[..., None], msd[..., None]), axis=-1)
    analysis = b64encode(zlib.compress(np.ascontiguousarray(metrics, dtype="<f4").tobytes(), 4)).decode("ascii")
    return compressed, len(raw), len(state), available.tolist(), analysis


def configured_swarm_flow(config, count, units):
    """Return one world heading only for a moving swarm with an authored mean."""
    speed = next((config[key] for key in ("agentSpeed", "locustSpeed", "locoSpeed")
                  if config.get(key) is not None), None)
    mu, kappa = config.get("mu"), config.get("kappa")
    if not all(isinstance(value, (int, float)) and math.isfinite(value) for value in (count, speed, mu, kappa)):
        return None
    if (count <= 0 or speed <= 0 or kappa <= 0 or config.get("trajectoryFile") or config.get("agentGroups")
        or config.get("useHeadingReference") or config.get("headingReferenceId") or config.get("headingReference")
        or str(config.get("spawnType", "")).lower() == "grid"
        or str(config.get("directionDistribution") or "VonMises").lower() != "vonmises"):
        return None
    return {"mu": mu % 360, "speed": speed * 100 / units}


def describe_stimulus(epoch):
    authored = epoch.config
    swarm = authored.get("swarm")
    config = {**authored, **swarm} if epoch.mode == "Swarm" and isinstance(swarm, dict) else authored
    count = config.get("agentCount", config.get("numberOfLocusts"))
    blank = epoch.mode == "Swarm" and (("swarm" in authored and swarm is None) or count == 0)
    if blank or epoch.mode == "Mirror":
        count = 0
    kind = ("Blank" if blank else "Kannadi" if epoch.mode == "Mirror" or (epoch.mode == "Mixed" and count == 0)
            else "Swarm + Kannadi" if epoch.mode == "Mixed" else "Swarm" if epoch.mode == "Swarm"
            else "Unspecified setup")
    flow = configured_swarm_flow(config, count, epoch.world_units_per_m)
    preview = None
    if (flow and config.get("dimension", "2D") == "2D" and not config.get("spawnVolumeSize")
        and str(config.get("spawnType", "Random")).lower() == "random"):
        size = config.get("spawnAreaSize")
        if isinstance(size, (int, float)) and math.isfinite(size) and size > 0:
            cm = 100 / epoch.world_units_per_m
            center = config.get("spawnCenter") or {}
            lengths = [config.get(key) or config.get("boundarySideLength") or size
                       for key in ("boundaryLengthX", "boundaryLengthZ")]
            if all(isinstance(value, (int, float)) and math.isfinite(value) and value > 0 for value in lengths):
                preview = {"count": int(count), "span": size * cm, "center": [center.get("x", 0) * cm, center.get("z", 0) * cm],
                           "boundary": [value * cm for value in lengths] if config.get("periodicBoundary", True) else None,
                           "relative": bool(config.get("spawnRelativeToAnimal")),
                           "follow": bool(config.get("followAnimalPosition")), "kappa": config["kappa"]}
    return kind, count, blank, flow, preview


def positive_length_cm(value):
    if type(value) in (int, float) and math.isfinite(value) and value > 0:
        return value
    return None


def measured_body_lengths(annotations):
    for name in ("AnimalMetadata.json", "FlyMetaData.json"):
        try:
            data = json.loads((annotations / name).read_bytes())
        except (OSError, ValueError):
            continue
        if not isinstance(data, dict):
            continue
        animals = data.get("Animals") or data.get("Flies")
        if not isinstance(animals, list):
            continue
        lengths = {}
        for animal in animals:
            if not isinstance(animal, dict):
                continue
            rig = str(animal.get("VR", "")).upper().removeprefix("VR")
            length = positive_length_cm(animal.get("BodyLengthCm"))
            if rig in {str(i) for i in range(1, 17)} and length is not None:
                lengths[rig] = length
        return lengths
    return {}


def blocks(args, run=None):
    selected = None
    expected = set()
    atlas_index = args.archive / "atlas" / "block_review_index.csv"
    if atlas_index.is_file():
        atlas = pd.read_csv(atlas_index, dtype={"date": str})
        selected = atlas if args.all_scenes else atlas[atlas["mode"].isin(["Mirror", "Mixed", "Swarm"])]
        if run is not None:
            selected = selected[selected.run.eq(run)]
        expected = set(zip(selected.run, selected.block))
        if len(expected) != len(selected):
            raise ValueError("The atlas contains duplicate recording blocks.")
    elif getattr(args, "lazy_swarm", None) is None:
        raise ValueError("The atlas block index is missing.")
    else:
        from trial_atlas import panel_for, panel_record
        panel_settings = SimpleNamespace(max_speed_cm_s=100, speed_cm_s=.5, short_s=15, turn_deg_s=10)
    inventory = pd.read_csv(args.archive / "run_inventory.csv", dtype={"date": str})
    runs = inventory[inventory.run.isin(selected.run)] if selected is not None else inventory
    if run is not None:
        runs = runs[runs.run.eq(run)]
    for row in runs.sort_values("run").itertuples():
        path = args.archive / "annotations" / row.run
        body_lengths = measured_body_lengths(path)
        run_folder = args.run_root / row.source_directory if args.run_root and (
            not args.swarm_run or row.run in args.swarm_run
        ) else None
        epochs, audit = read_epochs(args.archive / "cache" / row.run, path, .5, 100,
                                    include_review=True, pose_folder=run_folder)
        if len(audit) != row.pose_csvs:
            raise ValueError(f"{row.run} pose cache is incomplete")
        known = selected[selected.run.eq(row.run)].set_index("block") if selected is not None else None
        available_sources = sources(row.run, audit, args.source)
        stimuli = {epoch.number: describe_stimulus(epoch) for epoch in epochs}
        swarm_epochs = [epoch for epoch in epochs if stimuli[epoch.number][1] != 0]
        swarm = recorded_frames(run_folder, swarm_epochs, SAMPLE_HZ) if run_folder and run_folder.is_dir() else {}
        manifest = path / "recording_manifest.json"
        swarm_archived = manifest.is_file() and any(
            is_swarm_file(entry.get("relativePath", ""))
            for entry in json.loads(manifest.read_bytes()).get("files", [])
        )
        for epoch in epochs:
            block = epoch.number + 1
            if known is None:
                archive_row = panel_record(panel_for(epoch, panel_settings), None)
            else:
                if block not in known.index:
                    continue
                archive_row = known.loc[block]
                if epoch.mode != archive_row["mode"]:
                    raise ValueError(f"{row.run}/{block} configuration differs from the atlas")
                expected.remove((row.run, block))
            geometry = (configured_avatar_options(epoch.config, epoch.world_units_per_m, epoch.mode)
                        if epoch.mode != "Swarm" else None)
            if geometry is not None and not unrestricted(epoch.config):
                geometry = None
            data, n, screen_n, rigs, analysis = block_data(epoch)
            treatment = {k: v for k, v in epoch.config.items() if k not in {"configFile", "title"}}
            if epoch.mode == "Unknown":
                treatment = {**treatment, "source_run": row.run, "source_config": epoch.context[3]}
            signature = sha256(json.dumps([epoch.context[4], treatment], sort_keys=True).encode()).hexdigest()
            condition, generated, blank, flow, preview = stimuli[epoch.number]
            entry = {
                "key": f"{row.run}/{block}", "run": row.run, "day": row.date, "block": block,
                "trial": int(epoch.context[0]) + 1, "step": int(epoch.context[1]) + 1,
                "mode": epoch.mode, "phase": epoch.context[4], "config": epoch.context[3],
                "build": row.build, "condition": condition, "generated": generated,
                "swarmArchived": swarm_archived,
                "blank": blank, "swarmFlow": flow, "swarmPreview": preview,
                "start": float(epoch.start), "duration": float(epoch.duration),
                "worldUnitsPerMetre": epoch.world_units_per_m,
                "boundary": epoch.boundary_cm.tolist() if epoch.boundary_cm is not None else None,
                "coverage": archive_row["status"],
                "atlasPage": int(archive_row["pdf_page"]) if known is not None else None,
                "settings": str(archive_row["settings"]),
                "freshRigs": int(archive_row["fresh_rigs"]),
                "offsets": geometry[0].tolist() if geometry is not None else None,
                "walkingOnly": geometry[1] if geometry is not None else False,
                "seamless": geometry[2] if geometry is not None else False,
                "treatment": signature,
                "sources": available_sources, "rigs": rigs,
                "n": n, "screenN": screen_n,
            }
            configured_length = positive_length_cm(epoch.config.get("trackedAnimalLengthCm"))
            if configured_length is not None:
                entry["animalLengthCm"] = configured_length
            if body_lengths:
                entry["animalLengthsCm"] = body_lengths
            lazy = getattr(args, "lazy_swarm", None)
            if lazy is not None and generated != 0 and epoch.review_wall_start is not None:
                lazy.add_block(entry, epoch.review_wall_start)
            yield entry, data, analysis, swarm.get(epoch.number)
    if expected:
        raise ValueError(f"Could not match {len(expected)} Kannadi blocks from the atlas.")


def local_href(path, directory):
    return quote(relpath(path.resolve(), directory.resolve()), safe="/")


def directory_catalog(args, metadata):
    tracked = {block["run"] for block in metadata}
    inventory = pd.read_csv(args.archive / "run_inventory.csv", dtype={"date": str}, keep_default_na=False)
    return [
        {"day": row.date, "run": row.run, "build": row.build, "cached": row.run in tracked,
         "poses": int(row.pose_csvs), "folder": row.source_directory}
        for row in inventory.sort_values(["date", "run"]).itertuples()
    ]


def write_chunks(args, run=None):
    metadata = []
    chunks = args.output.parent / "recording-data"
    chunks.mkdir(parents=True, exist_ok=True)
    for block, data, analysis, swarm in blocks(args, run):
        digest = sha256(data.encode("ascii")).hexdigest()[:16]
        key = block["key"].replace("/", "_")
        name = f"{key}_{digest}"
        chunk = chunks / (name + ".js")
        if not chunk.exists():
            work = chunk.with_suffix(".writing")
            work.write_text(f'window.kannadiRecordings["{name}"]="{data}";\n')
            work.replace(chunk)
        block["dataId"] = name
        metrics_digest = sha256(analysis.encode("ascii")).hexdigest()[:16]
        metrics_name = f"metrics_{key}_{metrics_digest}"
        metrics_chunk = chunks / (metrics_name + ".js")
        if not metrics_chunk.exists():
            work = metrics_chunk.with_suffix(".writing")
            work.write_text(f'window.kannadiRecordings["{metrics_name}"]="{analysis}";\n')
            work.replace(metrics_chunk)
        block["metricsId"] = metrics_name
        for channel, frames in (swarm or {}).items():
            encoded = b64encode(zlib.compress(json.dumps(frames, separators=(",", ":")).encode(), 4)).decode("ascii")
            swarm_name = f"swarm_{key}_{sha256(encoded.encode()).hexdigest()[:16]}"
            chunk = chunks / (swarm_name + ".js")
            if not chunk.exists():
                work = chunk.with_suffix(".writing")
                work.write_text(f'window.kannadiRecordings["{swarm_name}"]="{encoded}";\n')
                work.replace(chunk)
            block.setdefault("swarmStreams", {})[channel] = swarm_name
        if block.get("swarmStreams"):
            block["swarmId"] = next(iter(block["swarmStreams"].values()))
        metadata.append(block)
    return metadata


def write_dashboard_catalog(args, metadata, progress=None):
    source = Path(__file__).parent
    index_template = (source / "recording_atlas_index.html").read_text()
    events = args.events.read_text() if args.events else "{}"
    if args.events:
        json.loads(events)
    examples = [x for x in EXAMPLES if any(b["key"] == f"{x[1]}/{x[2]}" for b in metadata)]
    pdf = args.archive / "atlas" / "kannadi_trial_atlas.pdf"
    atlas = local_href(pdf, args.output.parent) if pdf.is_file() else ""
    runs = directory_catalog(args, metadata)
    if progress is not None and progress["state"] == "building":
        runs = [row for row in runs if row["cached"]]
    index_path = args.output.with_name("kannadi_atlas_index.html")
    catalog = {"hz": SAMPLE_HZ, "blocks": metadata, "examples": examples, "runs": runs, "atlas": atlas,
               "index": local_href(index_path, args.output.parent)}
    index_data = {
        "atlas": atlas, "replay": local_href(args.output, index_path.parent), "runs": runs,
        "blocks": [{field: block[field] for field in ("run", "day", "trial", "step", "block", "phase",
                    "condition", "start", "duration", "coverage", "atlasPage", "freshRigs", "settings")}
                   for block in metadata],
    }
    if progress is not None:
        catalog["importProgress"] = progress
    temp = args.output.with_suffix(".writing.html")
    temp.write_text(render_viewer(catalog, events))
    temp.replace(args.output)
    index_temp = index_path.with_suffix(".writing.html")
    index_temp.write_text(index_template.replace("{{INDEX}}", inline_json(index_data)))
    index_temp.replace(index_path)
    return catalog


def write_dashboard(args):
    metadata = write_chunks(args)
    write_dashboard_catalog(args, metadata)
    print(f"Wrote {len(metadata)} recording blocks to {args.output}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--source", action="append", default=[], type=Path,
                        help="Directory holding original run folders. Repeat for multiple local roots.")
    parser.add_argument("--events", type=Path, help="Collective screen JSON from screen_collective.cjs.")
    parser.add_argument("--run-root", type=Path, help="Inventory root holding loose generated swarm logs.")
    parser.add_argument("--swarm-run", action="append", default=[],
                        help="Read swarm logs only for this run ID. Repeat to target multiple runs.")
    parser.add_argument("--all-scenes", action="store_true", help="Include tracked blocks without population metadata.")
    args = parser.parse_args()
    args.source = [root.resolve() for root in args.source]
    write_dashboard(args)


if __name__ == "__main__":
    main()
