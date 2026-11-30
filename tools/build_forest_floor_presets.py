#!/usr/bin/env python3
"""Generate the packaged forest-floor sequences and their independent row experiments."""
import argparse
import copy
import json
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
STREAMING = ROOT / "Assets/StreamingAssets"
FOLDER = STREAMING / "Examples/Rugosity"
LAYOUTS = (
    ("RR", "RoughRough", "TerrainChoice_BothRough", "Both rough"),
    ("RS", "RoughSmooth", "TerrainChoice_RoughLeft_SmoothRight", "Rough left, smooth right"),
    ("SR", "SmoothRough", "TerrainChoice_SmoothLeft_RoughRight", "Smooth left, rough right"),
    ("SS", "SmoothSmooth", "TerrainChoice_BothSmooth", "Both smooth"),
)
CONDITIONS = (
    ("terrain-following-walk", "Terrain-following walk", None, True, True),
    ("flat-level-walk", "Flat level walk", "Flat", False, False),
    ("level-gaze-over-terrain", "Level gaze over terrain", None, False, False),
    ("terrain-following-over-flat-ground", "Terrain-following over flat ground", "LowPlane", True, True),
)


def serialize(value):
    return json.dumps(value, indent=2, ensure_ascii=False) + "\n"


def files():
    template = json.loads((FOLDER / "terrain-treatment.json").read_text())
    template.pop("_comment", None)
    template.update(initialPosition={"x": 0, "y": 1.7, "z": 0}, initialRotation={"x": 0, "y": 0, "z": 0},
                    resetPositionOnStart=True, resetRotationOnStart=True, randomInitialRotation=False)
    for slug, title, visual, collision, tilt in CONDITIONS:
        rows = []
        for code, surface, scene, label in LAYOUTS:
            experiment = copy.deepcopy(template)
            experiment["title"] = f"{title} · {code} · {label}"
            experiment["rugosity"].update(
                conditionPrefab=slug, visualSurface=visual or surface,
                collisionSurface=surface if collision else "Flat",
                heightSurface=surface if visual is None and not collision else "",
                normalSurface=surface if tilt and not collision else "",
                heightMode="AboveGround", orientationMode="SurfaceNormal" if tilt else "WorldUp",
                clearanceCm=1.7, centimetersPerUnit=1, textureScale=1,
                heightSmoothingCm=0 if visual == "Flat" else 1.5,
                normalRadiusCm=1 if tilt else 0, normalSamples=8 if tilt else 5, tiltResponse=6 if tilt else 0)
            experiment_path = FOLDER / slug / f"{code}.json"
            yield experiment_path, serialize(experiment)
            rows.append({"sceneName": scene, "duration": 30, "reloadScene": False,
                         "parameters": {"configFile": experiment_path.relative_to(STREAMING).as_posix()}})
        sequence = {"title": title, "autoStart": False, "loop": False, "randomise": False, "sequences": rows}
        yield FOLDER / f"sequence-{slug}.json", serialize(sequence)
        if slug == "terrain-following-walk":
            yield STREAMING / "sequenceConfig.json", serialize(sequence)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="report outdated or missing packaged files")
    args = parser.parse_args()
    outputs = dict(files())
    for path in tuple(outputs):
        for asset in (path.parent, path):
            if asset in (FOLDER, STREAMING) or asset == STREAMING / "sequenceConfig.json":
                continue
            meta = Path(str(asset) + ".meta")
            if meta.exists():
                continue
            guid = uuid.uuid5(uuid.NAMESPACE_URL, "matrexvr/" + asset.relative_to(ROOT).as_posix()).hex
            kind = "folderAsset: yes\n" if asset == path.parent else ("TextScriptImporter:\n  externalObjects: {}\n"
                "  userData:\n  assetBundleName:\n  assetBundleVariant:\n")
            outputs[meta] = f"fileFormatVersion: 2\nguid: {guid}\n{kind}"
    outdated = []
    for path, content in outputs.items():
        if path.is_file() and path.read_text() == content:
            continue
        if args.check:
            outdated.append(str(path.relative_to(ROOT)))
        else:
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(content)
    if outdated:
        raise SystemExit("Regenerate forest-floor presets with tools/build_forest_floor_presets.py:\n" + "\n".join(outdated))
    print("Verified forest-floor presets" if args.check else "Generated four forest-floor presets and sixteen row experiments")


if __name__ == "__main__":
    main()
