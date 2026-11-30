#!/usr/bin/env python3
"""Run the four packaged forest-floor experiments in an isolated macOS player.

Each private sequence starts automatically and uses shorter trials by default.
All sixteen experiment files, tracking flags, poses and cue settings are read
unchanged from the application. A stationary synthetic setup needs no tracker.
"""
import argparse
import csv
import json
import math
from pathlib import Path
import subprocess
import time


EXPERIMENTS = (
    ("terrain-following-walk", "Terrain-following walk"),
    ("flat-level-walk", "Flat level walk"),
    ("level-gaze-over-terrain", "Level gaze over terrain"),
    ("terrain-tilt-over-flat-ground", "Terrain tilt over flat ground"),
)
LAYOUTS = (
    ("RR", "RoughRough", "TerrainChoice_BothRough"),
    ("RS", "RoughSmooth", "TerrainChoice_RoughLeft_SmoothRight"),
    ("SR", "SmoothRough", "TerrainChoice_SmoothLeft_RoughRight"),
    ("SS", "SmoothSmooth", "TerrainChoice_BothSmooth"),
)


def require(test, message):
    if not test:
        raise ValueError(message)


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def save(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")


def lines(path):
    return [json.loads(row) for row in path.read_text(encoding="utf-8-sig").splitlines() if row.strip()]


def verify_cues(settings, condition, layout, slug):
    visual = layout if condition in (1, 3) else "Flat"
    collision = layout if condition == 1 else "Flat"
    orientation = "SurfaceNormal" if condition in (1, 4) else "WorldUp"
    return (settings.get("conditionPrefab") == slug and settings.get("enabled") is True
            and settings.get("visualSurface") == visual and settings.get("collisionSurface") == collision
            and (settings.get("heightSurface") or collision) == visual
            and settings.get("heightMode") == "AboveGround"
            and settings.get("orientationMode") == orientation
            and (orientation == "WorldUp" or (settings.get("normalSurface") or collision) == layout)
            and settings.get("centimetersPerUnit") == 1 and settings.get("clearanceCm") == 1.7)


def packaged_rows(assets, slug, title, condition):
    sequence = load(assets / f"Examples/Rugosity/sequence-{slug}.json")
    require(sequence["title"] == title and len(sequence["sequences"]) == 4 and not sequence.get("randomise"), title)
    documents = []
    for row, (code, layout, scene) in zip(sequence["sequences"], LAYOUTS):
        reference = f"Examples/Rugosity/{slug}/{code}.json"
        require(row["sceneName"] == scene and row["parameters"] == {"configFile": reference}, reference)
        doc = load(assets / reference)
        require(doc["initialPosition"] == {"x": 0, "y": 1.7, "z": 0} and doc["initialRotation"] == {"x": 0, "y": 0, "z": 0}, reference)
        require(doc["resetPositionOnStart"] and doc["resetRotationOnStart"] and not doc["randomInitialRotation"], reference)
        require(verify_cues(doc["rugosity"], condition, layout, slug), f"Packaged cue roles in {reference}")
        documents.append(doc)
    return sequence, documents


def read_poses(run, ids, condition):
    samples = {pid: [] for pid in ids}
    for file in run.glob("*.csv"):
        with file.open(encoding="utf-8-sig", newline="") as reader:
            for row in csv.DictReader(reader):
                pid = row.get("presentationId")
                if pid not in samples or not row.get("GameObjectPosY"):
                    continue
                pose = [float(row["GameObject" + field]) for field in ("PosX", "PosY", "PosZ", "RotX", "RotY", "RotZ")]
                x, y, z, pitch, yaw, roll = pose
                require(all(math.isfinite(v) for v in pose) and max(abs(x), abs(z)) <= .005 and abs(y - 1.7) <= .01, f"{file.name}: runway pose {pose}")
                # Unity's Euler display wraps angles to 0–360 degrees.
                pitch, yaw, roll = (abs((angle + 180) % 360 - 180) for angle in (pitch, yaw, roll))
                require(yaw < .1 and (condition not in (2, 3) or max(pitch, roll) < .05), f"{file.name}: runway heading or horizon {pose}")
                samples[pid].append(pose)
    require(all(len(rows) >= 2 for rows in samples.values()), "Every layout must record live pose frames")
    return samples


def check_recording(run, slug, condition, documents):
    manifest = load(run / "recording_manifest.json")["lifecycle"]
    require(manifest["status"] == "finalized" and manifest["writersDrained"], f"Recording failed to finalize: {run}")
    require(load(run / "config_manifest.json")["complete"], "Incomplete archived configuration")
    entries = lines(run / "presentations.jsonl")
    require(len(entries) == 4 and [entry["authoredRow"] for entry in entries] == list(range(4)), "Missing or reordered layout presentations")
    states = lines(run / "rugosity_states.jsonl")
    poses = read_poses(run, [entry["id"] for entry in entries], condition)
    rows = []
    for (code, layout, scene), doc, entry in zip(LAYOUTS, documents, entries):
        require(entry["scene"] == scene and entry["config"] == doc, "Recorded controller inputs differ from packaged " + code)
        require(entry["parameters"]["configFile"] == f"Examples/Rugosity/{slug}/{code}.json", "Wrong experiment file in player")
        # Awake can emit an authored state before Choice applies the experiment.
        applied = [state for state in states if state["scene"] == scene]
        require(applied and verify_cues(applied[-1]["settings"], condition, layout, slug), f"{slug}/{code}: final runtime cues")
        samples = poses[entry["id"]]
        rows.append(dict(layout=code, scene=scene, frames=len(samples), firstPose=samples[0], lastPose=samples[-1]))
    return dict(experiment=slug, runDirectory=str(run), layouts=rows)


def run_experiment(app, assets, output, identity, condition, slug, title, duration):
    sequence, documents = packaged_rows(assets, slug, title, condition)
    path = output / slug
    config = path / "Config"
    data = path / "RunData"
    config.mkdir(parents=True)
    system = load(assets / "Templates/system_config.template.json")
    rig = dict(system["configs"][0], vrId="VR1", closedLoopMode="Hejjetrac", desktopPreview=True, displayOrder="F",
               targetDisplay=0, zmqAddress="127.0.0.1", zmqPort=29719, manualControls={"enabled": False},
               tracker={"recordingControl": "Manual", "saveVideo": False})
    system.update(configs=[rig], telemetry={"enabled": False}, overheadCamera={"enabled": False},
                  desktopQuickStart={"demo": True}, statusOverlay={"visible": False})
    save(config / "system_config.json", system)
    sequence["autoStart"] = True
    if duration:
        for row in sequence["sequences"]:
            row["duration"] = duration
    save(config / "sequenceConfig.json", sequence)
    # Keep the unattended player on its normal frame cadence when macOS locks the screen.
    command = [str(app / "Contents/MacOS/MATREX VR"), "-NSAppSleepDisabled", "YES",
               "--config-dir", str(config), "--data-dir", str(data),
               "--control-dir", str(path / "Control"), "-screen-fullscreen", "0", "-screen-width", "960",
               "-screen-height", "600", "-logFile", str(path / "player.log")]
    started = time.monotonic()
    subprocess.run(command, check=True, timeout=90 + sum(row["duration"] for row in sequence["sequences"]),
                   stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    runs = list(data.glob("*/presentations.jsonl"))
    require(len(runs) == 1, "Expected one recorded player experiment: " + str(path))
    run = runs[0].parent
    creating = load(run / "replay_contract.json")["player"]
    require(creating["sourceRevision"] == identity["sourceRevision"], "Recording came from a different player")
    result = check_recording(run, slug, condition, documents)
    result.update(buildGuid=creating["buildGuid"], elapsedSeconds=round(time.monotonic() - started, 2))
    print(f"Passed {title}: four scenes, {sum(row['frames'] for row in result['layouts'])} recorded poses", flush=True)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True, help="Built MATREX VR.app")
    parser.add_argument("--output", type=Path, required=True, help="New isolated evidence directory")
    parser.add_argument("--revision", help="Expected full source commit SHA")
    parser.add_argument("--require-clean", action="store_true", help="Require embedded provenance from a clean source revision")
    parser.add_argument("--trial-seconds", type=float, default=2, help="Private trial duration; 0 retains packaged timing")
    args = parser.parse_args()
    require(math.isfinite(args.trial_seconds) and (args.trial_seconds == 0 or args.trial_seconds >= 1), "Use at least one second or 0 for packaged timing")
    app = args.app.resolve()
    assets = app / "Contents/Resources/Data/StreamingAssets"
    identity = load(assets / "player_build_info.json")
    if args.revision:
        require(identity["sourceRevision"] == args.revision, "Packaged build does not match the expected commit")
    if args.require_clean:
        require(identity["sourceTreeDirty"] is False, "The packaged player includes uncommitted source changes")
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=False)
    summary = dict(player=str(app), sourceRevision=identity["sourceRevision"], sourceTreeDirty=identity["sourceTreeDirty"],
                   applicationVersion=identity["applicationVersion"], unity=identity["unityVersion"],
                   trialSeconds=args.trial_seconds, passed=False, experiments=[])
    try:
        for condition, (slug, title) in enumerate(EXPERIMENTS, start=1):
            summary["experiments"].append(run_experiment(app, assets, output, identity, condition, slug, title, args.trial_seconds))
        summary["passed"] = True
    except Exception as error:
        summary["failure"] = str(error)
        raise
    finally:
        save(output / "results.json", summary)


if __name__ == "__main__":
    main()
