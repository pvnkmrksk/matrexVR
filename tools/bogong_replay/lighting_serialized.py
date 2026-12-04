"""Read lighting and frontal clipping from the acquisition player's Unity 6 scene data."""

import argparse
from functools import lru_cache
import hashlib
import json
from pathlib import Path
import struct


def read_objects(file):
    raw = file.read_bytes()
    if struct.unpack_from(">I", raw, 8)[0] != 22 or raw[16] != 0:
        raise ValueError(f"Unsupported serialized-scene header in {file}")
    _, length, data_offset = struct.unpack_from(">IQQ", raw, 20)
    if length != len(raw):
        raise ValueError(f"Unexpected scene file length in {file}")
    version_end = raw.index(b"\0", 48)
    version = raw[48:version_end].decode()
    if not version.startswith("6000.3.") or raw[version_end + 5] != 0:
        raise ValueError(f"Expected a type-tree-free Unity 6000.3 scene in {file}")
    offset = version_end + 6
    type_count, = struct.unpack_from("<i", raw, offset)
    offset += 4
    class_ids = []
    for _ in range(type_count):
        class_id, = struct.unpack_from("<i", raw, offset)
        class_ids.append(class_id)
        offset += 39 if class_id == 114 else 23
    object_count, = struct.unpack_from("<i", raw, offset)
    offset += 4
    objects = {}
    for _ in range(object_count):
        offset = (offset + 3) & ~3
        path_id, start, size, class_index = struct.unpack_from("<qQIi", raw, offset)
        offset += 24
        first = data_offset + start
        if first + size > len(raw):
            raise ValueError(f"Scene object exceeds file length in {file}")
        objects[path_id] = (class_ids[class_index], raw[first:first + size])
    return version, objects, hashlib.sha256(raw).hexdigest()


def game_object(parts):
    count, = struct.unpack_from("<i", parts)
    components = tuple(struct.unpack_from("<q", parts, 8 + n * 12)[0] for n in range(count))
    offset = 8 + count * 12
    size, = struct.unpack_from("<i", parts, offset)
    name = parts[offset + 4:offset + 4 + size].decode()
    return dict(name=name, components=components, active=bool(parts[-1]))


@lru_cache(maxsize=32)
def packed_level(file):
    version, objects, binary_hash = read_objects(file)
    game_objects = {path_id: game_object(part) for path_id, (class_id, part) in objects.items() if class_id == 1}
    return version, objects, game_objects, binary_hash


def front_camera(objects, game_object_data):
    part = next(objects[c][1] for c in game_object_data["components"] if objects[c][0] == 20)
    # Unity 6000.3 built-in Camera layout through its viewport, clipping and mask.
    if len(part) != 184:
        raise ValueError("Unexpected serialized Camera layout.")
    near, far, fov = struct.unpack_from("<3f", part, 116)
    mask, = struct.unpack_from("<I", part, 140)
    return dict(nearClip=near, farClip=far, fieldOfView=fov, cullingMask=mask)


def scene_lighting(file):
    version, objects, game_objects, binary_hash = packed_level(file)
    cameras = [front_camera(objects, obj) for obj in game_objects.values() if obj["name"] == "Main Camera F"]
    lights = []
    for obj in game_objects.values():
        for component in obj["components"]:
            class_id, part = objects[component]
            if class_id != 108:
                continue
            if len(part) != 276:
                raise ValueError("Unexpected serialized Light layout.")
            kind, = struct.unpack_from("<i", part, 16)
            red, green, blue, alpha, intensity = struct.unpack_from("<5f", part, 20)
            transform = next(objects[c][1] for c in obj["components"] if objects[c][0] == 4)
            rotation = struct.unpack_from("<4f", transform, 12)
            lights.append(dict(name=obj["name"], objectActive=obj["active"], enabled=bool(part[12]),
                               typeId=kind, color=[red, green, blue, alpha], intensity=intensity,
                               rotation=rotation))
    render_settings = [part for class_id, part in objects.values() if class_id == 104]
    if len(render_settings) != 1 or len(render_settings[0]) != 333:
        raise ValueError("Unexpected serialized RenderSettings layout.")
    part = render_settings[0]
    ambient = dict(sky=struct.unpack_from("<4f", part, 36), equator=struct.unpack_from("<4f", part, 52),
                   ground=struct.unpack_from("<4f", part, 68), intensity=struct.unpack_from("<f", part, 84)[0],
                   mode=struct.unpack_from("<i", part, 88)[0], fog=bool(part[0]))
    return dict(file=str(file), sha256=binary_hash, unityVersion=version,
                frontCameras=cameras, ambient=ambient, lights=lights)


def checksum(file):
    with file.open("rb") as source:
        sha256 = hashlib.sha256()
        for chunk in iter(lambda: source.read(1024 * 1024), b""):
            sha256.update(chunk)
    return sha256.hexdigest()


def matching_player_recording(pose):
    """Resolve archive replicas by whole-file identity before borrowing a packed scene."""
    player_data = next((p for p in pose.parents if p.name.endswith("_Data")), None)
    if player_data is not None:
        return player_data, None
    replica_root = next((p.parent / "PartitionData" for p in pose.parents if p.name == "ThumbDrive"), None)
    if replica_root is None or not replica_root.is_dir():
        return None, None
    size = pose.stat().st_size
    candidates = sorted(replica_root.glob(f"*/*_Data/RunData/{pose.parent.name}/{pose.name}"))
    candidates = [candidate for candidate in candidates if candidate.stat().st_size == size]
    if not candidates:
        return None, None
    digest = checksum(pose)
    matches = [candidate for candidate in candidates if checksum(candidate) == digest]
    if len(matches) > 1:
        raise ValueError(f"Multiple player packages contain a byte-identical recording to {pose}.")
    if not matches:
        return None, None
    return matches[0].parents[2], dict(file=str(matches[0]), rigCsvSha256=digest)


def for_capture(meta):
    """Use a same-package player scene when the archived recording identifies one."""
    signatures = {
        "Choice_Selwyn": {"Selwyn", "SceneController", "Main Camera F"},
        "Swarm": {"SceneMaster", "VR1 Swarm", "Main Camera F"},
    }
    signature = signatures.get(meta["scene"])
    if signature is None:
        return None
    player_data, replica = matching_player_recording(Path(meta["pose"]))
    if player_data is None:
        return None
    candidates = []
    for file in sorted(player_data.glob("level[0-9]*")):
        _, _, game_objects, _ = packed_level(file)
        names = {obj["name"] for obj in game_objects.values()}
        if signature <= names:
            candidates.append(file)
    if len(candidates) != 1:
        return None
    lighting = scene_lighting(candidates[0])
    if replica is not None:
        lighting["replica"] = replica
    return lighting


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--level", type=Path, help="Inspect one packed level directly.")
    parser.add_argument("--jobs", type=Path, help="Existing native capture jobs to annotate from recording provenance.")
    parser.add_argument("--out", type=Path, help="Write the annotated job JSON here.")
    parser.add_argument("--captures", type=Path, help="Redirect frame outputs under this capture directory.")
    args = parser.parse_args()
    if args.level is not None:
        print(json.dumps(scene_lighting(args.level.resolve()), indent=2))
    elif args.jobs is not None and args.out is not None:
        jobs = json.loads(args.jobs.read_text())
        for job in jobs:
            if args.captures is not None:
                job["output"] = str(args.captures.resolve() / Path(job["output"]).name)
            meta = json.loads((Path(job["packet"]) / "capture.json").read_text())
            lighting = for_capture(meta)
            if lighting is not None:
                job["sceneLighting"] = lighting
        args.out.write_text(json.dumps(jobs, indent=2) + "\n")
    else:
        parser.error("Supply --level or both --jobs and --out.")


if __name__ == "__main__":
    main()
