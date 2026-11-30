#!/usr/bin/env python3
"""Run the four packaged forest-floor experiments in an isolated macOS player.

Each private sequence starts automatically and uses shorter trials by default.
The default test uses the packaged experiment files. With --blender-export,
additional private runs move the same trials to both sides of the runway and
to deep troughs. Recorded poses are compared to the original surface geometry.
"""
import argparse
import csv
import json
import math
from pathlib import Path
import struct
import subprocess
import time


EXPERIMENTS = (
    ("terrain-following-walk", "Terrain-following walk"),
    ("flat-level-walk", "Flat level walk"),
    ("level-gaze-over-terrain", "Level gaze over terrain"),
    ("terrain-following-over-flat-ground", "Terrain-following over flat ground"),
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
    visual = "LowPlane" if condition == 4 else "Flat" if condition == 2 else layout
    collision = layout if condition in (1, 4) else "Flat"
    height = "Flat" if condition == 2 else layout
    orientation = "SurfaceNormal" if condition in (1, 4) else "WorldUp"
    return (settings.get("conditionPrefab") == slug and settings.get("enabled") is True
            and settings.get("visualSurface") == visual and settings.get("collisionSurface") == collision
            and (settings.get("heightSurface") or collision) == height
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


def source_probes(folder):
    """Interpolate heights and smooth normals directly on the FF01 Blender export."""
    # Deepest 1 cm grid cell centres in RR, RS, SR and SS respectively.
    troughs = [(-23.5, 275.5), (-23.5, 275.5), (24.5, 275.5), (24.5, 280.5)]
    output = {"runway": {}, "left": {}, "right": {}, "trough": {}}
    for (code, layout, _), trough in zip(LAYOUTS, troughs):
        points = {"runway": (0, 0), "left": (-100, 195), "right": (100, 195), "trough": trough}
        data = (folder / (layout + ".mesh")).read_bytes()
        magic, vertices, indices = struct.unpack_from("<4sII", data)
        end = 12 + vertices * 32
        require(magic == b"FF01" and len(data) == end + 4 * indices, "Unexpected Blender mesh: " + layout)
        # FF01 stores eight little-endian floats per vertex (XYZ, normal, UV).
        for indices3 in struct.iter_unpack("<III", memoryview(data)[end:]):
            a, b, c = (struct.unpack_from("<6f", data, 12 + 32 * i) for i in indices3)
            xmin, xmax = min(a[0], b[0], c[0]), max(a[0], b[0], c[0])
            zmin, zmax = min(a[2], b[2], c[2]), max(a[2], b[2], c[2])
            for name, (x, z) in points.items():
                if not xmin <= x <= xmax or not zmin <= z <= zmax:
                    continue
                den = (b[2] - c[2]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[2] - c[2])
                if abs(den) < 1e-10:
                    continue
                u = ((b[2] - c[2]) * (x - c[0]) + (c[0] - b[0]) * (z - c[2])) / den
                v = ((c[2] - a[2]) * (x - c[0]) + (a[0] - c[0]) * (z - c[2])) / den
                w = 1 - u - v
                if min(u, v, w) < -1e-5:
                    continue
                y = u * a[1] + v * b[1] + w * c[1]
                if code in output[name] and y <= output[name][code]["y"]:
                    continue
                normal = [u * a[j] + v * b[j] + w * c[j] for j in (3, 4, 5)]
                signed_length = math.copysign(math.hypot(*normal), normal[1])
                output[name][code] = dict(x=x, z=z, y=y, normal=[n / signed_length for n in normal])
        require(all(code in table for table in output.values()), "Missing Blender probe in " + layout)
    return output


def read_poses(run, ids):
    samples = {pid: [] for pid in ids}
    for file in run.glob("*.csv"):
        with file.open(encoding="utf-8-sig", newline="") as reader:
            for row in csv.DictReader(reader):
                pid = row.get("presentationId")
                if pid not in samples or not row.get("GameObjectPosY"):
                    continue
                pose = [float(row["GameObject" + field]) for field in ("PosX", "PosY", "PosZ", "RotX", "RotY", "RotZ")]
                require(all(math.isfinite(v) for v in pose), f"{file.name}: non-finite pose {pose}")
                samples[pid].append(pose)
    require(all(len(rows) >= 2 for rows in samples.values()), "Every layout must record live pose frames")
    return samples


def check_recording(run, slug, condition, documents, probes):
    manifest = load(run / "recording_manifest.json")["lifecycle"]
    require(manifest["status"] == "finalized" and manifest["writersDrained"], f"Recording failed to finalize: {run}")
    require(load(run / "config_manifest.json")["complete"], "Incomplete archived configuration")
    entries = lines(run / "presentations.jsonl")
    require(len(entries) == 4 and [entry["authoredRow"] for entry in entries] == list(range(4)), "Missing or reordered layout presentations")
    states = lines(run / "rugosity_states.jsonl")
    poses = read_poses(run, [entry["id"] for entry in entries])
    rows = []
    for (code, layout, scene), doc, entry in zip(LAYOUTS, documents, entries):
        require(entry["scene"] == scene and entry["config"] == doc, "Recorded controller inputs differ from packaged " + code)
        require(entry["parameters"]["configFile"] == f"Examples/Rugosity/{slug}/{code}.json", "Wrong experiment file in player")
        # Awake can emit an authored state before Choice applies the experiment.
        applied = [state for state in states if state["scene"] == scene]
        require(applied and verify_cues(applied[-1]["settings"], condition, layout, slug), f"{slug}/{code}: final runtime cues")
        samples = poses[entry["id"]]
        ref = probes[code] if probes else dict(x=0, z=0, y=0, normal=[0, 1, 0])
        ground = 0 if condition == 2 else ref["y"]
        normal = ref["normal"] if condition in (1, 4) else [0, 1, 0]
        max_height_error = max_tilt_error = 0
        for x, y, z, pitch_deg, yaw_deg, roll_deg in samples:
            require(max(abs(x - ref["x"]), abs(z - ref["z"])) < .005, f"{slug}/{code}: horizontal position")
            require(abs((yaw_deg + 180) % 360 - 180) < .1, f"{slug}/{code}: forward heading")
            max_height_error = max(max_height_error, abs(y - (ground + 1.7)))
            pitch, yaw, roll = map(math.radians, (pitch_deg, yaw_deg, roll_deg))
            # Unity applies roll (Z), pitch (X), then yaw (Y).
            sx, sy, sz = map(math.sin, (pitch, yaw, roll))
            cx, cy, cz = map(math.cos, (pitch, yaw, roll))
            up = (-cy * sz + sy * sx * cz, cx * cz, sy * sz + cy * sx * cz)
            cos_angle = sum(a * b for a, b in zip(up, normal))
            max_tilt_error = max(max_tilt_error, math.degrees(math.acos(max(-1, min(1, cos_angle)))))
        # Without the source export only assert the measured near-level runway.
        # Its authored smooth normals are tilted by about 0.28 degrees at the origin.
        tilt_tolerance = .5 if probes is None and condition in (1, 4) else .1
        require(max_height_error < .005 and max_tilt_error < tilt_tolerance,
                f"{slug}/{code}: height error {max_height_error:g} cm, tilt error {max_tilt_error:g} degrees")
        rows.append(dict(layout=code, scene=scene, frames=len(samples), firstPose=samples[0], lastPose=samples[-1],
                         groundCm=ground, expectedUp=normal, maxHeightErrorCm=max_height_error, maxTiltErrorDegrees=max_tilt_error))
    return dict(experiment=slug, runDirectory=str(run), layouts=rows)


def launch_experiment(app, assets, path, identity, sequence, documents, duration, use_private_rows):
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
    if use_private_rows:
        for row, doc in zip(sequence["sequences"], documents):
            override = config / row["parameters"]["configFile"]
            override.parent.mkdir(parents=True, exist_ok=True)
            save(override, doc)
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
    return run, creating, round(time.monotonic() - started, 2)


def run_experiment(app, assets, output, identity, condition, slug, title, duration, probes=None, move_start=False):
    sequence, documents = packaged_rows(assets, slug, title, condition)
    if move_start:
        for (code, _, _), doc in zip(LAYOUTS, documents):
            probe = probes[code]
            doc["initialPosition"].update(x=probe["x"], z=probe["z"])
            # These stationary references measure the original geometry. The
            # moving trajectory tool checks the packaged filtering behavior.
            doc["rugosity"].update(heightSmoothingCm=0, normalRadiusCm=0, tiltResponse=0)
    run, creating, elapsed = launch_experiment(app, assets, output / slug, identity, sequence, documents,
                                               duration, use_private_rows=move_start)
    result = check_recording(run, slug, condition, documents, probes)
    result.update(buildGuid=creating["buildGuid"], elapsedSeconds=elapsed)
    print(f"Passed {title}: four scenes, {sum(row['frames'] for row in result['layouts'])} recorded poses", flush=True)
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--app", type=Path, required=True, help="Built MATREX VR.app")
    parser.add_argument("--output", type=Path, required=True, help="New isolated evidence directory")
    parser.add_argument("--revision", help="Expected full source commit SHA")
    parser.add_argument("--require-clean", action="store_true", help="Require embedded provenance from a clean source revision")
    parser.add_argument("--trial-seconds", type=float, default=2, help="Private trial duration; 0 retains packaged timing")
    parser.add_argument("--blender-export", type=Path, help="FF01 output of export_forest_floor.py for independent relief and trough probes")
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
        locations = source_probes(args.blender_export) if args.blender_export else {}
        locations.pop("runway", None)
        for condition, (slug, title) in enumerate(EXPERIMENTS, start=1):
            summary["experiments"].append(run_experiment(app, assets, output, identity, condition, slug, title,
                                                         args.trial_seconds, None))
        if args.blender_export:
            summary["offRunway"] = {}
            for name, probes in locations.items():
                records = []
                summary["offRunway"][name] = records
                for condition, (slug, title) in enumerate(EXPERIMENTS, start=1):
                    if name != "trough" or condition == 4:
                        records.append(run_experiment(app, assets, output / name, identity, condition, slug, title,
                                                      args.trial_seconds, probes, move_start=True))
        summary["passed"] = True
    except Exception as error:
        summary["failure"] = str(error)
        raise
    finally:
        save(output / "results.json", summary)


if __name__ == "__main__":
    main()
