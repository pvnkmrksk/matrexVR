#!/usr/bin/env python3
"""Build a one-hour, independently walking bilateral swarm experiment for MATREX."""

import argparse
import csv
import json
import random
import shutil
import tempfile
from collections import Counter, defaultdict
from pathlib import Path

from build_locust_cue_pilot import DURATION, ROOT, SETTLE, SIDES, WASHOUT, opposite, preview_system, scene, step, vec, write_json

EXPERIMENTS = "Examples/SwarmBarrage"
FAMILIES = {
    "carrier": ("dot_empty", "greg_empty", "greg_dot", "greg_dot"),
    "decomposition": ("blacklocust_dot", "greg_blacklocust"),
    "spatial": ("near_majority", "far_majority", "equal_near"),
    "flow": ("greg_ordered_dot_counter", "greg_counter_dot_ordered", "dot_ordered_counter"),
    "temporal": ("persistent", "churn", "pulse"),
    "identical": ("identical",),
}


def turnover(condition, seed):
    """Three states for the initially rich band. Each wrap group consists of four equal-z arrivals."""
    masks = [["D"] * 32 for _ in range(3)]
    rng = random.Random(seed)
    for parity in range(2):
        rank = list(range(4))
        rng.shuffle(rank)
        for row in range(4):
            a, b, c, d = [rank[(row + k) % 4] for k in range(4)]
            initial = (a, b, c)
            if condition == "churn":
                groups = (initial, (a, b, d), initial)
            elif condition == "persistent":
                groups = (initial, (a,), (b,))
            else:
                groups = (initial, (a,), initial)
            for mask, group in zip(masks, groups):
                for i in group:
                    mask[(2 * i + parity) * 4 + row] = "G"
    return ["".join(mask) for mask in masks]


def treatment(condition, sign, seed):
    """Return reference and opposite fields. States within one field are in chronological order."""
    g, b, dot = "G" * 32, "B" * 32, "D" * 32
    coherent = sign * 32
    reverse = "-" if sign == "+" else "+"
    counter = "".join(sign if (d + r) % 2 == 0 else reverse for d in range(8) for r in range(4))
    simple = {"dot_empty": (dot, ""), "greg_empty": (g, ""), "greg_dot": (g, dot),
              "blacklocust_dot": (b, dot), "greg_blacklocust": (g, b),
              "near_majority": ("G" * 24 + "D" * 8, "D" * 24 + "G" * 8),
              "far_majority": ("D" * 8 + "G" * 24, "G" * 8 + "D" * 24),
              "equal_near": ("G" * 16 + "D" * 16, "D" * 16 + "G" * 16),
              "identical": (g, g)}
    if condition in simple:
        return [([state] if state else [], coherent if state else "") for state in simple[condition]]
    if condition == "greg_ordered_dot_counter":
        return [([g], coherent), ([dot], counter)]
    if condition == "greg_counter_dot_ordered":
        return [([g], counter), ([dot], coherent)]
    if condition == "dot_ordered_counter":
        return [([dot], coherent), ([dot], counter)]
    rich = turnover(condition, seed)
    poor = [mask.translate(str.maketrans("GD", "DG")) for mask in rich]
    return [(poor, coherent), (rich, coherent)]


def make_schedule(seed):
    if not 0 <= seed <= 2**31 - 1:
        raise ValueError("Order seed must be in [0, 2147483647]")
    rng = random.Random(seed)
    phase_seed = rng.randrange(2**31)
    # Consecutive cohort seeds reverse the carrier. The direct G/D condition is also crossed within animal.
    usual_sign = "+" if seed % 2 else "-"
    reverse = "-" if usual_sign == "+" else "+"
    pairs = [[], []]
    pair_index = 0
    for family, conditions in FAMILIES.items():
        seen_direct = False
        group = []
        for condition in conditions:
            sign = reverse if condition == "greg_dot" and seen_direct else usual_sign
            seen_direct |= condition == "greg_dot"
            group.append((family, condition, sign))
        rng.shuffle(group)
        for pair in group:
            pairs[pair_index % 2].append(pair)
            pair_index += 1
    quarters = [[] for _ in range(4)]
    for i, batch in enumerate(pairs):
        starts = ["left"] * 4 + ["right"] * 4
        rng.shuffle(starts)
        for pair, side in zip(batch, starts):
            quarters[i].append((*pair, side))
            quarters[i + 2].append((*pair, opposite(side)))
    schedule = []
    for block, quarter in enumerate(quarters, 1):
        rng.shuffle(quarter)
        for family, condition, sign, reference in quarter:
            fields = treatment(condition, sign, phase_seed)
            number = len(schedule) + 1
            dynamic = family == "temporal"
            row = dict(trial=number, block=block, order_seed=seed, phase_seed=phase_seed,
                       family=family, condition=condition, reference_side=reference,
                       event_s=16 if dynamic else "", second_event_s=38 if dynamic else "",
                       carrier_sign=sign)
            for side, (states, directions) in zip((reference, opposite(reference)), fields):
                row[side + "_states"] = "|".join(states)
                row[side + "_directions"] = directions
            row.update(sequence_title=f"Swarm {number:02d} {condition} · {reference} {sign}Z · {seed}",
                       config_file=f"{EXPERIMENTS}/{number:02d}-{condition}-{reference}.json",
                       planned_start_s=SETTLE + (number - 1) * (DURATION + WASHOUT))
            schedule.append(row)
    validate(schedule)
    return schedule


def validate(rows):
    if len(rows) != 32 or sum(r["condition"] == "equal_near" for r in rows) != 2:
        raise ValueError("Swarm protocol must contain 32 trials and two primary mirror trials")
    mirrors = defaultdict(list)
    for row in rows:
        mirrors[row["condition"], row["carrier_sign"]].append(row)
        for side in SIDES:
            states = row[side + "_states"].split("|") if row[side + "_states"] else []
            speeds = row[side + "_directions"]
            if not states:
                if not row["condition"].endswith("_empty") or side == row["reference_side"] or speeds:
                    raise ValueError("Unexpected empty comparison field")
                continue
            if len(speeds) != 32 or not set(speeds) <= {"+", "-"}:
                raise ValueError("Every visible neighbour must have an explicit carrier direction")
            if any(len(s) != 32 or not set(s) <= {"G", "D", "B"} for s in states):
                raise ValueError("Invalid 32-neighbour field")
            if row["family"] == "temporal":
                if len(states) != 3:
                    raise ValueError("Temporal trials require three assignment states")
                for parity in range(2):
                    for r in range(4):
                        slots = [di * 4 + r for di in range(parity, 8, 2)]
                        for old, new in zip(states, states[1:]):
                            if sum(old[i] != new[i] for i in slots) != 2:
                                raise ValueError("All temporal treatments change exactly two entrants per wrap group")
                        expected = [1, 1, 1] if row["condition"] == "churn" else [1, 3, 3 if row["condition"] == "persistent" else 1]
                        if side != row["reference_side"]:
                            expected = [4 - n for n in expected]
                        if [sum(s[i] == "G" for i in slots) for s in states] != expected:
                            raise ValueError("Temporal count evidence differs from the intended treatment")
            elif len(states) != 1:
                raise ValueError("Static trials require one identity assignment")
    for pair in mirrors.values():
        if len(pair) != 2 or {r["reference_side"] for r in pair} != set(SIDES):
            raise ValueError("Every contrast and carrier sign must have a bilateral mirror")
        a, b = pair
        for side in SIDES:
            for field in ("states", "directions"):
                if a[side + "_" + field] != b[opposite(side) + "_" + field]:
                    raise ValueError("Unequal identities or paths across a mirror pair")
    for block in range(1, 5):
        if Counter(r["reference_side"] for r in rows if r["block"] == block) != {"left": 4, "right": 4}:
            raise ValueError("Each quarter must balance the side assignment")


def arena(title, settle=False):
    cfg = scene(title, settle=settle)
    cfg.update(closedLoopPosition=True, walkingPositionGain=1)
    return cfg


def write_design(output, seed, system_path=None, rig_count=16):
    from swarm_barrage_assets import write_field
    cfgdir = output / "config"
    cfgdir.mkdir(parents=True, exist_ok=True)
    if system_path:
        system = json.loads(system_path.read_text(encoding="utf-8-sig"))
        modes = {"0", "3", "fictrac", "hejjetrac", "hejjétrac", "hejjetrak"}
        rigs = system.get("configs", [])
        if not rigs or any(str(r.get("closedLoopMode", "FicTrac")).casefold() not in modes for r in rigs):
            raise ValueError("Each configured rig must use a walking tracker")
        shutil.copyfile(system_path, cfgdir / "system_config.json")
    else:
        system = preview_system()
        system["configs"] = system["configs"][:rig_count]
        write_json(cfgdir / "system_config.json", system)
    for name in ("settle", "blank"):
        write_json(cfgdir / EXPERIMENTS / f"{name}.json", arena(name, settle=(name == "settle")))
    steps = [step("Settling", f"{EXPERIMENTS}/settle.json", SETTLE, reload=True)]
    schedule = make_schedule(seed)
    cache = {}
    for row in schedule:
        cfg = arena(row["sequence_title"])
        kind = "turnover" if row["family"] == "temporal" else "static"
        for side in SIDES:
            state = row[side + "_states"]
            directions = row[side + "_directions"]
            key = (side, state, directions, kind)
            if key not in cache:
                cache[key] = write_field(cfgdir, side, state.split("|") if state else [],
                                         directions, kind, row["phase_seed"])
            model = cache[key]
            row[side + "_model"] = str(model) if model else ""
            if model:
                if not (cfgdir / model).is_file():
                    raise ValueError(f"Missing generated field {model}")
                cfg["objects"].append(dict(modelPath=str(model), animationClip="March", animationSpeed=1,
                                           position=vec(-29.6 if side == "left" else 29.6, 0, 0),
                                           rotation=vec(0, 0, 0), scale=vec(1, 1, 1),
                                           lockAgentWithAnimalPosition=True))
        write_json(cfgdir / row["config_file"], cfg)
        steps.extend([step(row["sequence_title"], row["config_file"], DURATION),
                      step(f"Washout {row['trial']:02d}", f"{EXPERIMENTS}/blank.json", WASHOUT)])
    if sum(s["duration"] for s in steps) != 3600:
        raise ValueError("Full session must schedule exactly 3600 seconds")
    write_json(cfgdir / "sequenceConfig.json", dict(title=f"Swarm barrage · order {seed}", autoStart=False,
               loop=False, randomise=False, randomSeedMode="Fixed", randomSeed=seed, sequences=steps))
    with (output / "trial_manifest.csv").open("w", newline="", encoding="utf-8") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(schedule[0]))
        writer.writeheader()
        writer.writerows(schedule)


def build(output, seed, system_path=None, rig_count=16):
    if not 1 <= rig_count <= 16:
        raise ValueError("Select between one and sixteen preview rigs")
    if output.exists():
        raise FileExistsError(f"Choose a new output directory to preserve the existing profile: {output}")
    output.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
        stage = Path(tmp) / "swarm-barrage"
        write_design(stage, seed, system_path, rig_count)
        stage.rename(output)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--out", type=Path, default=ROOT / ".local/swarm-barrage", help="New output directory")
    parser.add_argument("--seed", type=int, default=1601, help="Preassigned cohort seed (consecutive seeds reverse the carrier)")
    apparatus = parser.add_mutually_exclusive_group()
    apparatus.add_argument("--system", type=Path, help="Copy a calibrated walking system JSON verbatim into the new bundle")
    apparatus.add_argument("--rig-count", type=int, default=16, help="Number of uncalibrated preview rigs (1–16)")
    args = parser.parse_args()
    try:
        build(args.out.resolve(), args.seed, args.system, args.rig_count)
    except (OSError, ValueError, ImportError) as exc:
        parser.exit(1, f"{exc}\n")
    print(f"{args.out.resolve()} · 32 trials · 3600 scheduled seconds · "
          + ("calibrated profile copy" if args.system else f"uncalibrated {args.rig_count}-rig preview"))


if __name__ == "__main__":
    main()
