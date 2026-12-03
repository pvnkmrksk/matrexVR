#!/usr/bin/env python3
"""Verify a MATREX bilateral swarm recording against its archived model, cameras and focal poses."""

import argparse
import bisect
import csv
import hashlib
import itertools
import json
import math
from collections import defaultdict
from contextlib import ExitStack
from pathlib import Path

from locust_cue_assets import decode_glb, read_curve
from score_locust_cue_pilot import finite, journal, rig_id


def check(ok, message):
    if not ok:
        raise ValueError(message)


def config_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def presentations(run):
    result = {}
    for entry in journal(run / "presentations.jsonl"):
        objects = [o for o in entry["config"].get("objects", []) if o.get("enabled", True)]
        if not any(o.get("modelPath", "").startswith("Models/SwarmBarrage/") for o in objects):
            continue
        check(entry["scene"] == "Choice" and entry["config"].get("closedLoopPosition")
              and entry["config"].get("closedLoopOrientation"), "Acquisition was not walking Choice")
        check(all(o.get("lockAgentWithAnimalPosition") and o["animationClip"] == "March"
                  and not o.get("useHeadingReference") and o.get("animationSpeed", 1) == 1
                  for o in objects), "World includes an unanchored or unsupported field")
        result[entry["id"]] = (entry, objects)
    check(result, "No bilateral swarm barrage presentations in this archive")
    return result


def read_models(run, presentations_by_id):
    refs = {o["modelPath"] for _, objs in presentations_by_id.values() for o in objs}
    models = {}
    manifest = config_json(run / "config_manifest.json")
    check(manifest["complete"], "Incomplete acquisition input manifest")
    for item in manifest["files"]:
        for ref in refs.intersection(item.get("references", [])):
            path = (run / item["snapshotPath"]).resolve()
            check(run.resolve() in path.parents, "Model snapshot outside archive")
            raw = path.read_bytes()
            check(hashlib.sha256(raw).hexdigest() == item["sha256"], f"Model checksum failed: {ref}")
            doc, binary = decode_glb(raw)
            extras = doc["extras"]
            spec = extras["groups"]
            check(sorted(k for g in spec for k in g["slots"]) == list(range(32)), f"Invalid 32-member assignment: {ref}")
            clip, = doc["animations"]
            check(clip["name"] == "March", "Unknown swarm animation")
            root, = doc["scenes"][doc.get("scene", 0)]["nodes"]
            tracks = []
            for slot, i in enumerate(doc["nodes"][root]["children"]):
                index, = [c["sampler"] for c in clip["channels"]
                          if c["target"] == {"node": i, "path": "translation"}]
                sampler = clip["samplers"][index]
                times = [t for t, in read_curve(doc, binary, sampler["input"])]
                zs = [z for _, _, z in read_curve(doc, binary, sampler["output"])]
                check(len(zs) == len(times) and len(zs) >= 3, "Missing periodic track")
                wraps = [t for t, a, b in zip(times[1:], zs, zs[1:]) if abs(a - b) > 25]
                check(wraps and abs(zs[0] - spec[slot]["initialZ"]) < 1e-4, "Invalid wrap/source phase")
                bodies = []
                for child in doc["nodes"][i]["children"]:
                    changes = [clip["samplers"][c["sampler"]] for c in clip["channels"]
                               if c["target"] == {"node": child, "path": "scale"}]
                    if changes:
                        curve, = changes
                        check(curve["interpolation"] == "STEP", "Replacement appearance must switch at a wrap")
                        epochs = [t for t, in read_curve(doc, binary, curve["input"])]
                        scales = [x for x, _, _ in read_curve(doc, binary, curve["output"])]
                        check(len(epochs) == len(scales) and all(any(abs(t-w) < .00004 for w in wraps)
                              for t in epochs[1:]), "Model switches appearance before a member wraps")
                    else:
                        epochs, scales = [0.], [1.]
                    bodies.append((epochs, scales))
                tracks.append((times, zs, wraps, bodies))
            check(len(tracks) == len(spec), "Archive model group count disagrees with geometry")
            models[ref] = (extras, tracks)
    check(models.keys() == refs, "Archived model snapshot missing")
    return models


def rig_layers(rigs):
    # RuntimeRigRegistry preserves original four reserved layers. VR5–16
    # occupy the contiguous high layer slots of the same acquisition build.
    return {rig: i + (10 if i <= 4 else 14) for rig in rigs for i in [int(rig[2:])]}


def checkpoint_nodes(target):
    """Resolve this frame's immutable-index renderer arrays before checking rig ownership."""
    palette = target.get("rendererTable", [])
    check(isinstance(palette, list) and all(isinstance(v, list) for v in palette),
          "Invalid renderer evidence table")
    result = {}
    for node in target["nodes"]:
        if "rendererRef" in node:
            i = node["rendererRef"]
            check(type(i) is int and 0 <= i < len(palette) and "renderers" not in node,
                  "Invalid renderer table reference")
            node["renderers"] = palette[i]
        check(isinstance(node["renderers"], list) and node["path"] not in result,
              "Missing renderer evidence or duplicate node")
        result[node["path"]] = node
    return result


class PoseFrames:
    def __init__(self, run, rigs, stack):
        self.streams = {}
        self.current = {}
        for path in sorted(run.glob("*_Choice_*_.csv")):
            reader = csv.DictReader(stack.enter_context(path.open(encoding="utf-8-sig", newline="")))
            first = next((r for r in reader if r.get("VR")), None)
            if first is None:
                continue
            rig = rig_id(first["VR"])
            if rig not in rigs:
                continue
            check(rig not in self.streams, f"Multiple Choice pose streams for {rig}")
            self.streams[rig] = (r for r in itertools.chain([first], reader) if r.get("unityFrame"))
            self.current[rig] = next(self.streams[rig], None)
        check(set(self.streams) == set(rigs), "Missing recorded focal rig pose CSV")

    def get(self, rig, frame, pid):
        row = self.current[rig]
        while row is not None and int(row["unityFrame"]) < frame:
            row = next(self.streams[rig], None)
        self.current[rig] = row
        check(row is not None and int(row["unityFrame"]) == frame and row["presentationId"] == pid,
              f"Missing exact pose for {rig} on Unity frame {frame}")
        return row


def streams(run, entries, models, audit):
    """Yield the actual clip time and focal pose on the same recorded Unity frame."""
    rigs = sorted({rig_id(r["id"]) for entry, _ in entries.values() for r in entry["rigsAfterApply"]},
                  key=lambda r: int(r[2:]))
    layer = rig_layers(rigs)
    peer_mask = sum(1 << v for v in layer.values())
    state, prior_z, prior_clock, prior_pose = {}, {}, {}, {}
    signatures = {rig: hashlib.sha256() for rig in rigs}
    archive_system = config_json(run / "system_config.json")
    faces = {rig_id(r["vrId"]): set("F" if r.get("desktopPreview") else r.get("displayOrder", "RBLF"))
             for r in archive_system["configs"]}
    with ExitStack() as stack:
        poses = PoseFrames(run, rigs, stack)
        for value in journal(run / "world_state.jsonl"):
            pid = value["presentationId"]
            if pid not in entries:
                continue
            frame = value["frame"]
            check("choice" in value["activeTargets"], f"Missing Choice geometry at {frame}")
            for target in value["targets"]:
                if target["key"] == "choice":
                    nodes = checkpoint_nodes(target)
                    legacy = json.loads(target["animation"])["legacy"]
                    actors = {v["path"]: [c for c in v["clips"] if c["enabled"] and c["weight"] > 0] for v in legacy}
                    state = {pid: (nodes, actors)}
            check(pid in state, f"No first Choice checkpoint at {frame}")
            nodes, actors = state[pid]
            entry, objects = entries[pid]
            active = sorted([rig_id(r["id"]) for r in entry["rigsAfterApply"]], key=lambda r: int(r[2:]))
            nmounts = len(objects) * len(active)
            mounts = {p for p in nodes if p and "/" not in p}
            check(mounts == {str(j) for j in range(nmounts)} == set(actors),
                  f"Private field/clip count failed at {frame}: {len(mounts)} mounts, {len(actors)} players")
            for path, node in nodes.items():
                if node["renderers"]:
                    owner = active[int(path.partition("/")[0]) // len(objects)]
                    check(node["layer"] == layer[owner] and all(r["enabled"] for r in node["renderers"]),
                          f"Renderer {path} is hidden or on the wrong rig at frame {frame}")
            cameras = defaultdict(set)
            for cam in value["renderEnvironment"]["cameras"]:
                rig = cam["rig"]
                if rig in active:
                    check((cam["cullingMask"] & peer_mask) == 1 << layer[rig],
                          f"Peer field leaked into {rig} camera mask at {frame}")
                    cameras[rig].add(cam["camera"].rsplit(" ", 1)[-1])
            for i, rig in enumerate(active):
                check(cameras[rig] == faces[rig], f"Incomplete camera set for {rig} on frame {frame}")
                pose = poses.get(rig, frame, pid)
                x, z = (finite(pose["GameObjectPos" + axis]) for axis in "XZ")
                clock = None
                for j, obj in enumerate(objects):
                    key = str(i * len(objects) + j)
                    mount = nodes[key]
                    check(mount["active"] and mount["layer"] == layer[rig], f"Wrong private mount {key} at {frame}")
                    check(all(abs(s-obj["scale"][axis]) < 1e-5 for axis, s in zip("xyz", mount["s"])),
                          f"Wrong field scale on mount {key} at {frame}")
                    p = obj["position"]
                    expected = [x + p["x"], p["y"], z + p["z"]]
                    err = math.dist(expected, mount["p"])
                    audit["maxMountErrorCm"] = max(audit["maxMountErrorCm"], err)
                    check(err < .005, f"Mount {key} failed focal translation at {frame}, error {err:.5f} cm")
                    rot = obj["rotation"]
                    check(rot["x"] == rot["z"] == 0, "Unsupported non-planar field mount")
                    yaw = math.radians(rot["y"]) / 2
                    observed = mount["r"]
                    check(abs(abs(math.sin(yaw) * observed[1] + math.cos(yaw) * observed[3]) - 1) < 1e-5,
                          f"Mount followed focal yaw at {frame}")
                    clips = actors[key]
                    check(len(clips) == 1 and clips[0]["name"] == "March" and clips[0]["speed"] == 1,
                          f"Wrong animation at frame {frame}")
                    t = finite(clips[0]["time"])
                    check(clock is None or abs(clock - t) < .001, f"Fields out of phase on {rig} frame {frame}")
                    clock = t
                    _, tracks = models[obj["modelPath"]]
                    for group, (times, zs, wraps, bodies) in enumerate(tracks):
                        lane = nodes[f"{key}/0/{group}"]
                        check(lane["active"] and lane["layer"] == layer[rig], f"Wrong lane visibility at {frame}")
                        g = min(max(bisect.bisect_right(times, t), 1), len(times) - 1)
                        u = min(1, max(0, (t - times[g-1]) / (times[g] - times[g-1])))
                        expected_z = zs[g-1] + u * (zs[g] - zs[g-1])
                        actual_z = lane["p"][2]
                        # Unity's internal animation time has more precision than its
                        # float getter. Compare either endpoint within the 10 us reset.
                        near_wrap = any(abs(t - w) < .00004 for w in wraps)
                        check(near_wrap or abs(actual_z - expected_z) < .01,
                              f"Track {group} differs from archived movie at {frame}, t={t:.5f}")
                        for k, (epochs, scales) in enumerate(bodies):
                            body = nodes[f"{key}/0/{group}/{k}"]
                            epoch = max(0, bisect.bisect_right(epochs, t)-1)
                            check(body["active"] and (near_wrap or all(abs(s-scales[epoch]) < .0001
                                  for s in body["s"])), f"Wrong appearance on track {group} at {frame}, t={t}")
                        idx = (pid, key, group)
                        prior = prior_z.get(idx)
                        if prior and 0 < t - prior[0] < .25 and abs(actual_z - prior[1]) > 25:
                            check(any(prior[0]-.00004 <= w <= t+.00004 for w in wraps),
                                  f"Off-schedule visible wrap at frame {frame}")
                            audit["observedTrackWraps"] += 1
                        prior_z[idx] = (t, actual_z)
                prev = prior_clock.get((pid, rig))
                check(prev is None or frame > prev[0] and clock >= prev[1] - .001,
                      f"Clip or rendered clock restarted at frame {frame}")
                prior_clock[pid, rig] = frame, clock
                old = prior_pose.get((pid, rig))
                yaw_deg = finite(pose["GameObjectRotY"])
                if old:
                    audit["focalTravelCm"][rig] += math.hypot(x-old[0], z-old[1])
                    audit["focalTurnDegrees"][rig] += abs((yaw_deg-old[2]+180) % 360-180)
                    signatures[rig].update(f"{x-old[0]:.4f},{z-old[1]:.4f},{yaw_deg-old[2]:.3f};".encode())
                prior_pose[pid, rig] = (x,z,yaw_deg)
                yield pid, rig, frame, clock, pose
            audit["renderedFrames"] += 1
            audit["presentations"].add(pid)
    audit["distinctPoseTraces"] = len({v.digest() for v in signatures.values()})


def audit_state():
    return dict(renderedFrames=0, presentations=set(), observedTrackWraps=0, maxMountErrorCm=0.,
                focalTravelCm=defaultdict(float), focalTurnDegrees=defaultdict(float))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", type=Path)
    parser.add_argument("--require-moving-rigs", type=int, default=0,
                        help="Synthetic smoke gate requiring this many rigs with >0.1 cm travel and >1° turn")
    args = parser.parse_args()
    entries = presentations(args.run)
    models = read_models(args.run, entries)
    audit = audit_state()
    for _ in streams(args.run, entries, models, audit):
        pass
    check(audit["presentations"] == entries.keys() and audit["observedTrackWraps"] > 0,
          "Recording must contain the presentation and at least one resolved wrap")
    moving = sum(v > .1 and audit["focalTurnDegrees"][k] > 1 for k,v in audit["focalTravelCm"].items())
    check(moving >= args.require_moving_rigs, "Too few tracked rigs moved and turned during smoke test")
    check(audit["distinctPoseTraces"] >= args.require_moving_rigs,
          "Synthetic recording lacks the expected number of distinct movement traces")
    audit.update(presentations=len(entries), verifiedModels=len(models), movingTurningRigs=moving)
    print(json.dumps(audit, indent=2))


if __name__ == "__main__":
    main()
