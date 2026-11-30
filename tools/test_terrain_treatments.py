#!/usr/bin/env python3
"""Validate shipped terrain treatments, shared defaults and original texture wiring."""
import hashlib
import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SA = ROOT / "Assets/StreamingAssets"
FOLDER = SA / "Examples/Rugosity"
PATTERNS = ["RoughRough", "RoughSmooth", "SmoothRough", "SmoothSmooth"]
SCENES = ["TerrainChoice_BothRough", "TerrainChoice_RoughLeft_SmoothRight", "TerrainChoice_SmoothLeft_RoughRight", "TerrainChoice_BothSmooth"]
# Name, fixed visible surface (None uses layout), terrain collision, terrain eye height, terrain tilt
CONDITIONS = [
    ("Terrain-following walk", None, True, True, True),
    ("Flat level walk", "Flat", False, False, False),
    ("Level gaze over terrain", None, False, True, False),
    ("Terrain-following over flat ground", "LowPlane", True, True, True),
]

def main():
    scene = (ROOT / "Assets/ForestFloor/ForestFloorWorld.prefab").read_text()
    registered = re.findall(r"^  surfaceId: (.+)$", scene, re.M)
    assert set(registered) == set(PATTERNS + ["Flat", "LowPlane"])
    assert len(registered) == len(set(registered))
    prefab_guid = re.search(r"^guid: (.+)$", (ROOT / "Assets/ForestFloor/ForestFloorWorld.prefab.meta").read_text(), re.M)[1]
    rig_guid = re.search(r"^guid: (.+)$", (ROOT / "Assets/Prefabs/Camera Prefabs/VR1.prefab.meta").read_text(), re.M)[1]
    assert rig_guid in scene
    assert "rigTargets: []" in scene
    assert "choice target" not in scene and "Visual surround" not in scene
    for name in PATTERNS + ["Flat"]:
        meta = (ROOT / "Assets/ForestFloor" / (name + ".asset.meta")).read_text()
        assert re.search(r"^guid: (.+)$", meta, re.M)[1] in scene
    for name in SCENES:
        thin = (ROOT / "Assets/Scenes" / (name + ".unity")).read_text()
        assert prefab_guid in thin
        assert "MeshFilter:" not in thin and "Camera:" not in thin
    checked = set()
    for title, visual, navigation, eye_height, slope in CONDITIONS:
        slug = title.lower().replace(" ", "-")
        sequence = json.loads((FOLDER / f"sequence-{slug}.json").read_text())
        if title == "Terrain-following walk":
            assert sequence == json.loads((SA / "sequenceConfig.json").read_text())
        assert sequence["title"] == title
        assert all(sequence[flag] is False for flag in ("autoStart", "loop", "randomise"))
        assert len(sequence["sequences"]) == 4
        for code, pattern, scene_name, row in zip(("RR","RS","SR","SS"), PATTERNS, SCENES, sequence["sequences"]):
            assert row["sceneName"] == scene_name and row["duration"] > 0
            path = SA / row["parameters"]["configFile"]
            assert path == FOLDER / slug / (code+".json") and path not in checked
            assert set(row["parameters"]) == {"configFile"}
            experiment = json.loads(path.read_text())
            assert experiment["initialPosition"] == {"x":0,"y":1.7,"z":0}
            assert experiment["initialRotation"] == {"x":0,"y":0,"z":0}
            assert experiment["resetPositionOnStart"] and experiment["resetRotationOnStart"] and not experiment["randomInitialRotation"]
            assert experiment["closedLoopOrientation"] and experiment["closedLoopPosition"] and not experiment["autopilotEnabled"]
            r = experiment["rugosity"]
            assert r["conditionPrefab"] == slug and r["enabled"] and r["centimetersPerUnit"] == 1 and r["textureScale"] == 1
            assert r["clearanceCm"] == 1.7 and r["heightMode"] == "AboveGround"
            assert r["heightSmoothingCm"] == (1.5 if eye_height else 0)
            assert r["tiltResponse"] == (6 if slope else 0) and r["normalRadiusCm"] == (1 if slope else 0)
            assert r["visualSurface"] == (visual or pattern)
            assert r["collisionSurface"] == (pattern if navigation else "Flat")
            height = r["heightSurface"] or r["collisionSurface"]
            assert height == (pattern if eye_height else "Flat")
            assert r["orientationMode"] == ("SurfaceNormal" if slope else "WorldUp")
            if slope:
                assert (r["normalSurface"] or r["collisionSurface"]) == pattern
            checked.add(path)
    assert len(checked) == 16
    provenance = json.loads((ROOT / "docs/terrain-texture-provenance.json").read_text())
    texture = ROOT / provenance["asset"]
    assert hashlib.sha256(texture.read_bytes()).hexdigest() == provenance["assetSha256"]
    guid = re.search(r"^guid: (.+)$", Path(str(texture) + ".meta").read_text(), re.M)[1]
    material = (ROOT / "Assets/TerrainCueLab/Ground.mat").read_text()
    assert "guid: " + guid + ", type: 3}" in material  # External texture importer, not serialized .asset.
    assert "m_Scale: {x: 40, y: 40}" not in material
    assert "_Color: {r: 1, g: 1, b: 1, a: 1}" in material
    print(f"Passed independent configuration, layout, pose, height and texture checks for {len(checked)} forest-floor blocks")

if __name__ == "__main__":
    main()
