"""Summarize archived build identities and lay out representative run thumbnails."""

import argparse
from pathlib import Path
import json

import pandas as pd
from PIL import Image, ImageDraw, ImageFont, ImageOps

from analyze import config_for


def load(path):
    return json.loads(path.read_bytes()) if path.is_file() else {}


def joined(values, *, none=""):
    return " | ".join(sorted({str(value) for value in values if value is not None and value != ""})) or none


def sequence_configs(folder, sequence):
    for index, step in enumerate(sequence.get("sequences", [])):
        parameters = step.get("parameters") or {}
        ref = parameters.get("configFile", "")
        for phase in ("preStimulus", "stimulus", "postStimulus"):
            mode, config = config_for(folder, (0, index, 0, ref, phase), sequence)
            if mode != "Unknown":
                yield mode, config


def record(run, states):
    annotation = states / run.run
    contract = load(annotation / "replay_contract.json")
    player = contract.get("player") or {}
    manifest = load(annotation / "recording_manifest.json")
    lifecycle = manifest.get("lifecycle") or {}
    sequence = load(annotation / "sequenceConfig.json")
    # Keep options from each sequence entry for the archived comparison.
    planned = list(sequence_configs(annotation, sequence))
    configs = [config for _, config in planned]
    return {
        "run": run.run, "date": run.date, "build": run.build,
        "source_directory": run.source_directory, "pose_csvs": run.pose_csvs,
        "archived_recording_status": lifecycle.get("status", ""),
        "writers_drained": lifecycle.get("writersDrained"),
        "archive_note": "Disk-full, partial run" if run.run == "20261113_195823" and
                        (annotation / "RUN_NOTE.txt").is_file() else "",
        "player_version": player.get("applicationVersion", ""),
        "player_build_guid": player.get("buildGuid", ""),
        "source_revision": player.get("sourceRevision", ""),
        "source_state": player.get("sourceState", ""),
        "runtime_fingerprint": player.get("runtimeSourceFingerprintSha256", ""),
        "sequence_title": sequence.get("title", ""),
        "configured_steps": len(sequence.get("sequences", [])),
        "planned_population_modes": joined(mode for mode, _ in planned),
        "planned_generated_counts": joined(cfg.get("agentCount") for cfg in configs),
        "planned_copies_per_peer": joined(len(cfg.get("avatarCopyOffsets") or [])
                                          for mode, cfg in planned if mode == "Mixed"),
        "planned_seamless_periodic_view": joined(cfg.get("seamlessPeriodicView") for cfg in configs),
        "planned_hide_stationary_animals": joined(cfg.get("hideStationaryAnimals") for cfg in configs),
        "planned_visibility_matrix_enabled": joined(
            (cfg.get("visibilityMatrix") or {}).get("enabled") for cfg in configs
        ),
        "planned_model": joined(cfg.get("kannadiModelPath") or cfg.get("modelPath") or cfg.get("kannadiTilePrefab")
                                for cfg in configs),
        "planned_sky_color": joined(json.dumps(cfg["uniformSkyColor"], sort_keys=True)
                                    for cfg in configs if cfg.get("uniformSkyColor")),
    }


def catalog(root, inventory, evidence):
    names = sorted({"Main RunData"} | {folder.name for folder in (root / "Builds").iterdir()
                    if folder.is_dir() and not folder.name.startswith(".")})
    data = []
    for name in names:
        rows = inventory[inventory.build == name]
        observed = evidence[(evidence.build == name) & (evidence.pose_csvs > 0)]
        data.append({
            "build": name,
            "dated_run_folders": len(rows),
            "runs_with_pose": len(observed),
            "pose_csvs": int(rows.pose_csvs.sum()),
            "pose_bytes": int(rows.pose_bytes.sum()),
            "pose_dates": joined(rows.loc[rows.pose_csvs > 0, "date"]),
            "observed_player_versions": joined(observed.player_version),
            "runtime_fingerprints": joined(observed.runtime_fingerprint),
            "planned_sequences_for_recorded_runs": joined(observed.sequence_title),
            "planned_modes_for_recorded_runs": joined(observed.planned_population_modes),
            "planned_seamless_view_for_recorded_runs": joined(observed.planned_seamless_periodic_view),
            "planned_visibility_gate_for_recorded_runs": joined(observed.planned_hide_stationary_animals),
            "planned_model_for_recorded_runs": joined(observed.planned_model),
        })
    return pd.DataFrame(data)


def montage(root, inventory, evidence, output, font_path):
    cards = []
    pose_runs = inventory[inventory.pose_csvs > 0].sort_values("pose_bytes", ascending=False)
    versions = dict(zip(evidence.run, evidence.player_version))
    for title, rows in pose_runs.groupby("build"):
        for row in rows.itertuples():
            image_path = root / row.source_directory / "thumbnail.png"
            if image_path.is_file():
                cards.append((title, row.run, versions[row.run], image_path))
                break
    if not cards:
        return
    regular = Path(font_path)
    bold_path = regular.with_name("DejaVuSans-Bold.ttf")
    bold = str(bold_path if bold_path.is_file() else regular)
    font = lambda size: ImageFont.truetype(str(regular), size)
    headline = lambda size: ImageFont.truetype(bold, size)
    base_color, secondary = "#172b3e", "#4d6176"
    cols, box_w, box_h = 4, 296, 277
    margin, top = 23, 100
    width = cols * box_w + 2 * margin
    height = top + ((len(cards) + cols - 1) // cols) * box_h + margin
    result = Image.new("RGB", (width, height), "#f4f7fa")
    draw = ImageDraw.Draw(result)
    draw.text((margin, 20), "Archived MATREX build views", fill=base_color, font=headline(29))
    draw.text((margin, 62), "One saved run thumbnail per build with pose data. Capture times and viewpoints vary.",
              fill=secondary, font=font(15))
    labels = []
    for index, (name, run, version, path) in enumerate(cards):
        x, y = margin + (index % cols) * box_w, top + (index // cols) * box_h
        draw.rounded_rectangle((x, y, x + box_w - 14, y + box_h - 13), radius=9, fill="#ffffff", outline="#dbe3ec")
        n = name.removeprefix("MATREX VR ").removesuffix(" Linux")
        draw.text((x + 12, y + 9), n, fill=base_color, font=headline(15))
        with Image.open(path) as archived:
            thumb = ImageOps.contain(archived.convert("RGB"), (260, 183))
        result.paste(thumb, (x + (box_w - 14 - thumb.width) // 2, y + 35))
        clock = f"{run[9:11]}:{run[11:13]}:{run[13:15]}"
        draw.text((x + 12, y + 226), f"{run[6:8]} Nov 2026  /  {clock}", fill=base_color, font=font(12))
        draw.text((x + 12, y + 243), version, fill=secondary, font=font(10.5))
        labels.append({"build": name, "run": run, "player_version": version, "thumbnail": str(path.relative_to(root))})
    result.save(output / "archived_build_views.png")
    pd.DataFrame(labels).to_csv(output / "thumbnail_sources.csv", index=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", required=True, type=Path)
    parser.add_argument("--work", required=True, type=Path)
    parser.add_argument("--font", type=Path)
    args = parser.parse_args()
    inventory = pd.read_csv(args.work / "run_inventory.csv", keep_default_na=False, dtype={"date": str})
    evidence = pd.DataFrame(record(run, args.work / "annotations") for run in inventory.itertuples())
    evidence.to_csv(args.work / "run_build_evidence.csv", index=False)
    summary = catalog(args.root, inventory, evidence)
    summary.to_csv(args.work / "build_catalog.csv", index=False)
    if args.font:
        montage(args.root, inventory, evidence, args.work, args.font)


if __name__ == "__main__":
    main()
