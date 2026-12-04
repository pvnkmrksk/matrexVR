#!/usr/bin/env python3
"""Synthetic recording regression for clip-aligned gait-cue scoring."""

import csv
import hashlib
import json
import math
from pathlib import Path
import tempfile

import score_locust_cue_pilot as score


def signed_line(entry):
    payload = json.dumps(entry, separators=(",", ":")).encode()
    return payload[:-1] + b',"sha256":"' + hashlib.sha256(payload).hexdigest().encode() + b'"}\n'


def regression(run):
    manifest = []
    steps = []
    # All four strata and both actions. A second rig has packet loss during each late probe.
    with ((run / "presentations.jsonl").open("wb") as presentations,
          (run / "world_state.jsonl").open("wb") as world,
          (run / "Synthetic_Choice_VR1_.csv").open("w") as first,
          (run / "Synthetic_Choice_VR2_.csv").open("w") as second):
        columns = sorted(score.POSE_COLUMNS)
        writers = [csv.DictWriter(f, fieldnames=columns) for f in (first, second)]
        for writer in writers:
            writer.writeheader()
        frame = 0
        for event in (24, 36):
            for side in score.SIDE:
                for action in ("swap", "hold"):
                    index = len(manifest)
                    pid, title = f"id{index}", f"trial {index}"
                    file = f"config{index}.json"
                    row = {"trial": str(index + 1), "family": "main", "action": action,
                           "event_s": str(event), "reference_side": side,
                           "initial_coupled_side": "right" if side == "left" else "left",
                           "sequence_title": title, "config_file": file,
                           "left_clip": "L", "right_clip": "R"}
                    manifest.append(row)
                    steps.append({"title": title, "parameters": {"configFile": file}})
                    objects = [{"position": {"x": x}, "animationClip": clip} for x, clip in ((-11, "L"), (11, "R"))]
                    presentations.write(signed_line({"id": pid, "phase": "stimulus", "authoredRow": index,
                        "scene": "Choice", "config": {"objects": objects}, "parameters": {"configFile": file},
                        "rigsAfterApply": [{"id": "VR1"}, {"id": "VR2"}]}))
                    for i in range(60 * 8 + 1):
                        frame += 1
                        t = i / 8
                        entries = [{"path": str(j), "clips": [{"name": clip, "enabled": True,
                                    "weight": 1.0, "time": t, "speed": 1.0}]} for j, clip in enumerate(("L", "R"))]
                        nodes = [{"path": str(j), "p": [x, 0, 0], "active": True} for j, x in enumerate((-11, 11))]
                        world.write(signed_line({"frame": frame, "presentationId": pid, "activeTargets": ["choice"],
                            "targets": [{"key": "choice", "nodes": nodes, "animation": json.dumps({"legacy": entries})}]}))
                        for num, writer in enumerate(writers, start=1):
                            yaw = -90.0 * score.SIDE[side] if t < event else 0.0
                            if action == "swap":
                                if event <= t < event + 6:
                                    yaw = -90.0 * score.SIDE[side]
                                if t >= event + 6:
                                    yaw = 90.0 * score.SIDE[side]
                            packet = 1 if num == 2 and event == 36 else frame
                            writer.writerow({"VR": f"VR{num}", "ConfigFile": file, "sequenceTitle": title,
                                "presentationId": pid, "unityFrame": frame, "GameObjectRotY": yaw % 360,
                                "monotonicTime": 500 + frame / 8, "trackingMode": "WalkingDelta",
                                "trackerAppliedThisFrame": "True", "trackerReceiverSessionId": "session",
                                "trackerInputEpoch": "0", "trackerReceiveSequence": packet,
                                "SensPosX": 0.0, "SensPosY": 0.0})
    (run / "sequenceConfig.json").write_text(json.dumps({"sequences": steps}))
    presentations, rigs = score.map_presentations(run, manifest)
    clocks = score.read_clocks(run, presentations)
    subjects = {rig: rig for rig in rigs}
    windows, bins = score.read_poses(run, presentations, clocks, subjects, .25)
    trials = score.trial_table(manifest, subjects, windows, .9)
    first, second = score.animal_table(trials)
    course = score.timecourse_table(trials, bins, .9)
    assert all(r["swap_heading"] == (1 if r["bin_start_s"] >= 6 else -1)
               and r["hold_heading"] == (-1 if r["bin_start_s"] < 0 else 0)
               for r in course if r["rig"] == "VR1")
    assert first["swap_preoriented_eligible"] == first["hold_preoriented_eligible"] == 4
    assert first["swap_crossed_to_other_lane"] == 4 and first["hold_crossed_to_other_lane"] == 0
    assert all(r["pre_oriented_to_initial"] is None and r["crossed_to_other_lane"] is None
               for r in trials if r["rig"] == "VR2" and r["event_s"] == "36")
    assert all(r["swap_heading"] is None for r in course if r["rig"] == "VR2")
    assert first["delayed_swap_minus_hold"] == 1 and first["transient_swap_minus_hold"] == -1
    assert second["delayed_paired_strata"] == 2 and second["delayed_swap_minus_hold"] is None
    assert all(r["pre_valid_s"] == 12 and r["delayed_valid_s"] == 12 for r in trials if r["rig"] == "VR1")
    assert all(r["delayed_raw_ball_path"] == 0 for r in trials if r["rig"] == "VR1")
    # Sub-frame windows intersect frame exposure exactly, without weighting by sample count.
    w = {name: score.Window() for name in score.PHASES}
    score.integrate(w, 24, 23.99, 24.09, -.5, .2)
    assert math.isclose(w["pre"].seconds, .01) and math.isclose(w["pre"].integral, -.005)
    assert math.isclose(w["transient"].ball_path, .18)


def order_regression(run):
    from build_locust_cue_pilot import write_design
    write_design(run / "design", 1601)
    cfg = run / "design" / "config"
    manifest = score.read_csv(run / "design" / "trial_manifest.csv")
    sequence = json.loads((cfg / "sequenceConfig.json").read_text())
    score.validate_order(cfg, manifest, partial=False)
    sham = next(r for r in manifest if r["action"] == "hold")
    sham["event_s"] = "24" if sham["event_s"] == "36" else "36"
    try:
        score.validate_order(cfg, manifest, partial=False)
    except ValueError as exc:
        assert "event_s" in str(exc)
    else:
        raise AssertionError("Corrupt sham pseudo-event was accepted")
    original = score.read_csv(run / "design" / "trial_manifest.csv")
    sequence["sequences"] = sequence["sequences"][:3]
    (cfg / "sequenceConfig.json").write_text(json.dumps(sequence))
    score.validate_order(cfg, original, partial=True)
    try:
        score.validate_order(cfg, original, partial=False)
    except ValueError as exc:
        assert "full order" in str(exc)
    else:
        raise AssertionError("Incomplete planned sequence was accepted as full")
    sequence["title"] = "Locust gait coupling · order 1602"
    (cfg / "sequenceConfig.json").write_text(json.dumps(sequence))
    try:
        score.validate_order(cfg, original, partial=True)
    except ValueError as exc:
        assert "order seed" in str(exc)
    else:
        raise AssertionError("Wrong order seed was accepted")


if __name__ == "__main__":
    with tempfile.TemporaryDirectory() as output:
        regression(Path(output))
        order_regression(Path(output))
    print("Passed clip-clock, signed-side, persistence, coverage, immobility and packet-loss regression")
