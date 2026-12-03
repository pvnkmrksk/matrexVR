#!/usr/bin/env python3
"""Build gait/translation cue clips from the original bundled textured locust."""

import argparse
import hashlib
import json
import math
import struct
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "Assets/StreamingAssets/Models/Examples/SimulatedLocust.glb"
MODEL_PATH = "Models/LocustCues/locust-cues.glb"
CLIPS = (
    "coupled_hold", "uncoupled_hold",
    "coupled_to_uncoupled_early", "uncoupled_to_coupled_early",
    "coupled_to_uncoupled_late", "uncoupled_to_coupled_late", "frozen",
)
PERIOD = 6
DURATION = 60
# 2 cm/s for 3 s of each 6 s bout, one revolution every five bouts.
RADIUS_CM = 30 / math.tau
# Minimum sole height in the bundled reference pose, rounded to 0.001 cm.
SOLE_HEIGHT_CM = 0.083
WIDTH = {"SCALAR": 1, "VEC3": 3, "VEC4": 4}


def decode_glb(raw):
    magic, version, length, size, kind = struct.unpack_from("<4sIII4s", raw)
    if (magic, version, length, kind) != (b"glTF", 2, len(raw), b"JSON"):
        raise ValueError("Expected a complete embedded glTF 2 model")
    document = json.loads(raw[20:20 + size])
    nbytes, kind = struct.unpack_from("<I4s", raw, 20 + size)
    if kind != b"BIN\0" or 28 + size + nbytes != len(raw):
        raise ValueError("Expected one embedded geometry/animation buffer")
    return document, bytearray(raw[28 + size:])


def encode_glb(document, binary):
    metadata = json.dumps(document, separators=(",", ":"), allow_nan=False).encode()
    metadata += b" " * (-len(metadata) % 4)
    binary += b"\0" * (-len(binary) % 4)
    return (struct.pack("<4sIII4s", b"glTF", 2, 28 + len(metadata) + len(binary), len(metadata), b"JSON")
            + metadata + struct.pack("<I4s", len(binary), b"BIN\0") + binary)


def read_curve(document, binary, index):
    accessor = document["accessors"][index]
    view = document["bufferViews"][accessor["bufferView"]]
    if accessor["componentType"] != 5126 or "byteStride" in view or "sparse" in accessor:
        raise ValueError("Expected a contiguous float animation accessor")
    offset = view.get("byteOffset", 0) + accessor.get("byteOffset", 0)
    row = struct.Struct("<" + "f" * WIDTH[accessor["type"]])
    return list(row.iter_unpack(binary[offset:offset + accessor["count"] * row.size]))


def schedule(clip, half):
    """Whether this three-second half-bout carries a full pair of gait cycles."""
    if clip == "frozen":
        return False
    initially_coupled = clip.startswith("coupled")
    exchange = 24 if clip.endswith("early") else 36 if clip.endswith("late") else DURATION
    coupled = initially_coupled if half * 3 < exchange else not initially_coupled
    return (half % 2 == 0) == coupled


def gait_curve(clip, source_times, source_values):
    times, values = [0.0], [source_values[0]]
    for half in range(DURATION // 3):
        start = 3 * half
        if schedule(clip, half):
            for cycle in range(2):
                for t, value in zip(source_times[1:], source_values[1:]):
                    times.append(start + 1.5 * (cycle + t / source_times[-1]))
                    # The source clip's numerical end pose is very slightly
                    # different from its start. Close each gait cycle exactly.
                    values.append(source_values[0] if t == source_times[-1] else value)
        else:
            times.append(start + 3.0)
            values.append(source_values[0])
    return times, values


def path_curves():
    times, positions, quaternions = [], [], []
    for frame in range(30 * DURATION + 1):
        t = frame / 30
        bout, elapsed = divmod(t, PERIOD)
        moving_time = 3 * bout + min(elapsed, 3.0)
        theta = math.tau * moving_time / 15
        # UnityGLTF reflects X on import. The Unity path starts at +Z,
        # travelling towards +X. The source insect's head points along +Z.
        yaw = -(theta + math.pi / 2)
        angle = theta % math.tau
        positions.append((-RADIUS_CM * math.sin(angle), -SOLE_HEIGHT_CM, RADIUS_CM * math.cos(angle)))
        quaternions.append((0.0, math.sin(yaw / 2), 0.0, math.cos(yaw / 2)))
        times.append(t)
    positions[-1], quaternions[-1] = positions[0], quaternions[0]
    return times, positions, quaternions


def build_asset():
    raw = SOURCE.read_bytes()
    source_info = json.loads(SOURCE.with_suffix(".provenance.json").read_text())
    if hashlib.sha256(raw).hexdigest() != source_info["sha256"]:
        raise ValueError("Bundled locust differs from its recorded provenance")
    document, binary = decode_glb(raw)
    source, = document["animations"]
    scene = document["scenes"][document.get("scene", 0)]
    path_node = len(document["nodes"])
    # Keep an explicit stationary parent so MATREX owns object placement even
    # when an importer chooses the top-level glTF node as the instance root.
    document["nodes"].extend([
        {"name": "CuePath", "children": scene["nodes"]},
        {"name": "CueMount", "children": [path_node]},
    ])
    scene["nodes"] = [path_node + 1]
    cache = {}

    def store_curve(kind, values):
        width = WIDTH[kind]
        flat = tuple(values) if width == 1 else tuple(v for row in values for v in row)
        data = struct.pack("<" + str(len(flat)) + "f", *flat)
        key = (kind, data)
        if key in cache:
            return cache[key]
        offset = len(binary)
        binary.extend(data)
        view = len(document["bufferViews"])
        document["bufferViews"].append({"buffer": 0, "byteOffset": offset, "byteLength": len(data)})
        accessor = {"bufferView": view, "componentType": 5126, "count": len(values), "type": kind}
        if width == 1:
            accessor.update(min=[flat[0]], max=[flat[-1]])
        index = len(document["accessors"])
        document["accessors"].append(accessor)
        cache[key] = index
        return index

    clock, trajectory, heading = path_curves()
    time_id = store_curve("SCALAR", clock)
    path_channels = [(key, store_curve(kind, values)) for key, kind, values in
                     [("translation", "VEC3", trajectory), ("rotation", "VEC4", heading)]]
    clips = []
    for name in CLIPS:
        clip = {"name": name, "samplers": [], "channels": []}

        def append_channel(target, times, values):
            clip["channels"].append({"target": target, "sampler": len(clip["samplers"])})
            clip["samplers"].append({"input": times, "output": values, "interpolation": "LINEAR"})

        for key, accessor in path_channels:
            append_channel({"node": path_node, "path": key}, time_id, accessor)
        for channel in source["channels"]:
            sampler = source["samplers"][channel["sampler"]]
            if sampler.get("interpolation", "LINEAR") != "LINEAR":
                raise ValueError("Bundled gait curve requires an unsupported interpolation")
            source_times = [v for v, in read_curve(document, binary, sampler["input"])]
            source_values = read_curve(document, binary, sampler["output"])
            if source_times[0] != 0 or source_times[-1] <= 0 or len(source_values) != len(source_times):
                raise ValueError("Bundled gait key count or timing changed")
            if name == "frozen" or all(v == source_values[0] for v in source_values[1:]):
                times, values = [0.0, float(DURATION)], [source_values[0]] * 2
            else:
                times, values = gait_curve(name, source_times, source_values)
            kind = document["accessors"][sampler["output"]]["type"]
            append_channel(channel["target"], store_curve("SCALAR", times), store_curve(kind, values))
        clips.append(clip)
    document["animations"] = clips
    document["buffers"][0]["byteLength"] = len(binary)
    document.setdefault("extras", {})["locustCueSourceSHA256"] = source_info["sha256"]
    document["extras"]["rights"] = source_info["rights"]
    return encode_glb(document, binary)


def verify_asset(raw):
    """Check the serialized clip clocks, common physical motion and realized gait gates."""
    document, binary = decode_glb(raw)
    clips = document["animations"]
    if [clip["name"] for clip in clips] != list(CLIPS):
        raise ValueError("Missing pilot clip")
    path_samplers = clips[0]["samplers"][:2]
    for clip in clips:
        if clip["samplers"][:2] != path_samplers:
            raise ValueError("Clip changes centroid path or body heading")
        moving_halves = set()
        for channel in clip["channels"]:
            sampler = clip["samplers"][channel["sampler"]]
            times = [t for t, in read_curve(document, binary, sampler["input"])]
            values = read_curve(document, binary, sampler["output"])
            if times[0] != 0 or times[-1] != DURATION or len(times) != len(values):
                raise ValueError("Clip clock or key count differs")
            if any(a >= b for a, b in zip(times, times[1:])) or values[-1] != values[0]:
                raise ValueError("Unordered keys or discontinuous clip endpoint")
            if channel["sampler"] < 2:
                continue
            for start, end, a, b in zip(times, times[1:], values, values[1:]):
                if a != b:
                    moving_halves.add(int((start + end) / 6))
        if moving_halves != {i for i in range(DURATION // 3) if schedule(clip["name"], i)}:
            raise ValueError("Realized moving limbs differ from requested schedule: " + clip["name"])
    clock = read_curve(document, binary, path_samplers[0]["input"])
    positions = read_curve(document, binary, path_samplers[0]["output"])
    for i, (a, b) in enumerate(zip(positions, positions[1:])):
        mid = (clock[i][0] + clock[i + 1][0]) / 2
        distance = math.dist(a, b)
        expected = 2 / 30 if mid % PERIOD < 3 else 0
        if abs(distance - expected) > 0.00001:
            raise ValueError("Unexpected trajectory speed or position jump")


def write_asset(config_root):
    target = Path(config_root) / MODEL_PATH
    raw = build_asset()
    verify_asset(raw)
    target.parent.mkdir(parents=True, exist_ok=True)
    if not target.is_file() or target.read_bytes() != raw:
        target.write_bytes(raw)
    return target


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--config-dir", required=True, type=Path)
    args = parser.parse_args()
    print(write_asset(args.config_dir))
