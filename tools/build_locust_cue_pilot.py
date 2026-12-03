#!/usr/bin/env python3
"""Build a one-hour, yaw-closed-loop MATREX pilot from the bundled juvenile locust."""
import argparse
import csv
import json
import random
import shutil
import tempfile
from collections import Counter
from itertools import product
from pathlib import Path

from locust_cue_assets import CLIPS, MODEL_PATH, write_asset

ROOT = Path(__file__).resolve().parents[1]
EXPERIMENTS = "Examples/LocustCues"
SIDES = ("left", "right")
TIMES = (24, 36)
DURATION = 60
WASHOUT = 45
SETTLE = 240


def write_json(path, value):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(value, indent=2, allow_nan=False) + "\n", encoding="utf-8")


def opposite(side):
    return "right" if side == "left" else "left"


def make_schedule(seed):
    rng = random.Random(seed)
    cells = list(product(("hold", "swap"), SIDES, TIMES))
    # Each quarter drops one complementary pair. Every factor stays balanced
    # within each quarter, and every factorial cell occurs three times overall.
    omissions = list(zip(cells[:4], reversed(cells[4:])))
    rng.shuffle(omissions)
    controls = list(product(SIDES, TIMES))
    rng.shuffle(controls)
    null_labels = list(product(SIDES, TIMES))
    rng.shuffle(null_labels)
    schedule = []
    for block, omitted in enumerate(omissions, 1):
        trials = [("main", action, side, event, opposite(side))
                  for action, side, event in cells if (action, side, event) not in omitted]
        side, event = controls[block - 1]
        trials.append(("positive", "control", side, event, side))
        pseudo, event = null_labels[block - 1]
        trials.append(("identical", "control", "", event, pseudo))
        rng.shuffle(trials)
        for family, action, side, event, reference in trials:
            if family == "main":
                start = ("coupled", "uncoupled") if side == "left" else ("uncoupled", "coupled")
                if action == "swap":
                    timing = "early" if event == 24 else "late"
                    clips = [f"{a}_to_{b}_{timing}" for a, b in zip(start, reversed(start))]
                else:
                    clips = [f"{a}_hold" for a in start]
            elif family == "positive":
                clips = ["coupled_hold" if lane == side else "frozen" for lane in SIDES]
            else:
                clips = ["coupled_hold", "coupled_hold"]
            trial = len(schedule) + 1
            stem = f"{family}-{'--'.join(clips)}"
            schedule.append(dict(trial=trial, block=block, order_seed=seed, family=family, action=action,
                                 event_s=event, initial_coupled_side=side, reference_side=reference,
                                 sequence_title=f"Cue pilot {trial:02d} {family} {action} · {reference} {event}s · {seed}",
                                 config_file=f"{EXPERIMENTS}/{stem}.json",
                                 left_clip=clips[0], right_clip=clips[1],
                                 planned_start_s=SETTLE + (trial - 1) * (DURATION + WASHOUT)))
    counts = Counter((r["action"], r["initial_coupled_side"], r["event_s"])
                     for r in schedule if r["family"] == "main")
    assert counts == {cell: 3 for cell in cells}
    return schedule


def vec(x, y, z):
    return dict(x=x, y=y, z=z)


def scene(title, *, settle=False, trial=None):
    neutral = dict(r=0.4, g=0.4, b=0.4, a=1)
    cfg = dict(title=title, closedLoopPosition=False, closedLoopOrientation=True,
               walkingPositionGain=0, walkingOrientationGain=1,
               resetPositionOnStart=settle, resetRotationOnStart=settle,
               initialPosition=vec(0, 1, 0), initialRotation=vec(0, 0, 0),
               randomInitialRotation=False, autopilotEnabled=False,
               uniformSkyColor=neutral, backgroundColor=neutral,
               sun=dict(enabled=True, intensity=1, color=dict(r=1, g=1, b=1, a=1),
                        rotation=vec(90, 0, 0)), objects=[])
    if trial:
        for x, lane in zip((-11, 11), SIDES):
            clip = trial[f"{lane}_clip"]
            obj = dict(modelPath=MODEL_PATH, animationClip=clip, animationSpeed=1,
                       position=vec(x, 0, 0), rotation=vec(0, 180 if x < 0 else 0, 0),
                       scale=vec(1, 1, 1))
            if clip == "frozen":
                obj["appearance"] = dict(enabled=True, keepTexture=False, metallic=0, smoothness=0,
                                         color=dict(r=0, g=0, b=0, a=1))
            cfg["objects"].append(obj)
    return cfg


def step(title, ref, seconds, *, reload=False):
    return dict(title=title, sceneName="Choice", duration=seconds, reloadScene=reload,
                gain=1, autoTrim=False, parameters=dict(configFile=ref))


def preview_system():
    source = ROOT / "Assets/StreamingAssets/Examples/System/fictrac-four-cameras.example.json"
    system = json.loads(source.read_text())
    template = system["configs"][0]
    system.update(telemetry={"enabled": False}, statusOverlay={"visible": False},
                  overheadCamera={"enabled": False},
                  apparatusConfiguration=dict(version=1, configured=True, presentation="led",
                                             monitorCount=1, launchBundledTrackers=False))
    system["configs"] = [
        dict(template, vrId=f"VR{i + 1}", closedLoopMode="Hejjetrac", zmqAddress="127.0.0.1",
             zmqPort=30001 + i, startRow=i // 2, startCol=4 * (i % 2),
             tracker=dict(autoLaunch=False, saveVideo=False),
             manualControls=dict(template["manualControls"], enabled=False))
        for i in range(16)
    ]
    return system


def write_design(output, seed, system_path=None):
    config = output / "config"
    config.mkdir(parents=True, exist_ok=True)
    if system_path:
        system = json.loads(system_path.read_text(encoding="utf-8-sig"))
        modes = {"0", "3", "fictrac", "hejjetrac", "hejjétrac", "hejjetrak"}
        rigs = system.get("configs", [])
        if not rigs or any(str(r.get("closedLoopMode", "FicTrac")).casefold() not in modes for r in rigs):
            raise ValueError("This pilot requires a walking (HejjéTrac/FicTrac) apparatus.")
        shutil.copyfile(system_path, config / "system_config.json")
    else:
        write_json(config / "system_config.json", preview_system())

    for name in ("settle", "blank"):
        write_json(config / EXPERIMENTS / f"{name}.json", scene(name, settle=name == "settle"))
    steps = [step("Settling", f"{EXPERIMENTS}/settle.json", SETTLE, reload=True)]
    schedule = make_schedule(seed)
    for row in schedule:
        path = row["config_file"]
        write_json(config / path, scene(Path(path).stem, trial=row))
        steps.extend([step(row["sequence_title"], path, DURATION),
                      step(f"Washout {row['trial']:02d}", f"{EXPERIMENTS}/blank.json", WASHOUT)])
    assert sum(s["duration"] for s in steps) == 3600
    write_json(config / "sequenceConfig.json",
               dict(title=f"Locust gait coupling · order {seed}", autoStart=False, loop=False,
                    randomise=False, randomSeedMode="Fixed", randomSeed=seed, sequences=steps))
    with (output / "trial_manifest.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.DictWriter(stream, fieldnames=schedule[0])
        writer.writeheader()
        writer.writerows(schedule)


def build(output, seed, system_path):
    if output.exists():
        raise FileExistsError(f"Choose a new output directory to preserve the existing profile: {output}")
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        stage = Path(tmp) / "pilot"
        write_design(stage, seed, system_path)
        model = write_asset(stage / "config")
        if model != stage / "config" / MODEL_PATH or not model.is_file():
            raise ValueError("Generated asset does not match the scene reference.")
        for row in make_schedule(seed):
            if not {row["left_clip"], row["right_clip"]} <= set(CLIPS):
                raise ValueError("A scene references an unavailable animation.")
        stage.rename(output)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=ROOT / ".local/locust-cue-pilot",
                        help="New directory for config/ and trial_manifest.csv.")
    parser.add_argument("--seed", type=int, default=1601, help="Preassigned cohort order seed.")
    parser.add_argument("--system", type=Path, help="Copy a calibrated walking system JSON verbatim.")
    args = parser.parse_args()
    if not 0 <= args.seed <= 2147483647:
        parser.error("--seed must be in [0, 2147483647] for the Unity player")
    try:
        build(args.out.resolve(), args.seed, args.system)
    except (ValueError, OSError) as exc:
        parser.exit(1, f"{exc}\n")
    profile = "calibrated profile copy" if args.system else "uncalibrated 16-rig preview"
    print(f"{args.out.resolve()} ({profile}, order {args.seed}, 32 trials, 3600 scheduled seconds)")


if __name__ == "__main__":
    main()
