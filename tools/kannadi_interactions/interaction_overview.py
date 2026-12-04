"""Screen every archived Kannadi block for proximity and directional bias."""

import argparse
from concurrent.futures import ProcessPoolExecutor
from itertools import islice
from pathlib import Path

import numpy as np
import pandas as pd

from analyze import RIGS, SEED, mean, read_epochs
from bounded_trials import (
    ANGLE, WINDOW, configured_avatar_options, kinematics, nearest_peer_avatars,
    quantile, swap_indices,
)


MEASURES = ("gap_cm", "steering_pp", "toward_pp")
REF_FIELDS = ("whole_low", "whole_median", "whole_high", "local_low", "local_median", "local_high")


def frame_scores(state, boundary, geometry):
    moving = np.isfinite(state[..., 2])
    gap, dx, dz, _, _ = nearest_peer_avatars(state[..., :2], moving, boundary, geometry)
    bearing = np.divide(dx * state[..., 2] + dz * state[..., 3], gap,
                        out=np.full(gap.shape, np.nan), where=gap > 1e-5)
    towards = bearing >= ANGLE
    away = bearing <= -ANGLE
    valid = np.isfinite(bearing)
    return np.stack((mean(gap, axis=-1),
                     100 * mean(np.where(valid, towards.astype(float) - away, np.nan), axis=-1),
                     100 * mean(np.where(valid, towards, np.nan), axis=-1)), axis=-1)


def swap_scores(state, indices, boundary, geometry):
    return np.concatenate([
        mean(frame_scores(state[group, np.arange(RIGS)], boundary, geometry), axis=1)
        for group in np.array_split(indices, int(np.ceil(len(indices) / 12)))
    ])


def score(task):
    label, state, boundary, geometry, indices, local_indices = task
    if indices is None:
        return label, None, None
    observed = frame_scores(state[None], boundary, geometry)[0]
    if np.isfinite(observed[:, :2]).sum(axis=0).min() < 20:
        return {**label, "status": "Too few usable avatar bearings"}, None, None
    actual = mean(observed, axis=0)
    whole = swap_scores(state, indices, boundary, geometry)
    local = swap_scores(state, local_indices, boundary, geometry)
    if not np.isfinite(whole).all() or not np.isfinite(local).all():
        return {**label, "status": "Incomplete swap reference"}, None, None
    limits = np.concatenate((quantile(whole, [.025, .5, .975]), quantile(local, [.025, .5, .975])))
    label["status"] = "Scored"
    for i, metric in enumerate(MEASURES):
        label[metric] = actual[i]
        label.update({f"{metric}_{field}": limits[k, i] for k, field in enumerate(REF_FIELDS)})
    return label, whole, local


def unrestricted(config):
    matrix = config.get("visibilityMatrix") or {}
    if not matrix.get("enabled"):
        return True
    rows = np.asarray(matrix.get("rows"), dtype=bool)
    return rows.shape == (RIGS, RIGS) and rows[~np.eye(RIGS, dtype=bool)].all()


def tasks(archive, atlas, draws):
    meta = {(row.run, row.block): row for row in atlas.itertuples()}
    inventory = pd.read_csv(archive / "run_inventory.csv", dtype={"date": str})
    random = {"Mixed": np.random.default_rng(SEED), "Mirror": np.random.default_rng(SEED + 1)}
    for row in inventory[inventory.run.isin(atlas.run)].itertuples():
        epochs, audit = read_epochs(archive / "cache" / row.run, archive / "annotations" / row.run, .5, 100)
        if len(audit) != row.pose_csvs:
            raise ValueError(f"{row.run} pose cache is incomplete")
        for epoch in epochs:
            key = row.run, epoch.number + 1
            if key not in meta:
                continue
            expected = meta.pop(key)
            if epoch.mode != expected.mode:
                raise ValueError(f"Configuration mode changed for {key}")
            state, active = kinematics(epoch, .5)
            eligible = len(state) >= 30 and (active.sum(axis=1) >= 2).sum() >= 20
            geometry = configured_avatar_options(epoch.config, epoch.world_units_per_m, epoch.mode)
            status = "Too little simultaneous tracking"
            indices, local_indices = None, None
            if eligible:
                # Match the existing bounded analysis draw stream for mixed blocks.
                rng = random[epoch.mode]
                indices = swap_indices(state, active, draws, rng)
                local_indices = swap_indices(state, active, draws, rng, 60)
                windows = (len(state) + WINDOW - 1) // WINDOW
                rng.integers(windows, size=(499, windows))
                if geometry is None or not unrestricted(epoch.config):
                    status = "Avatar geometry or visibility unresolved"
                    indices, local_indices = None, None
            yield ({
                "date": row.date, "run": row.run, "block": key[1],
                "condition": "Peer avatars only" if epoch.mode == "Mirror" else "Shared-swarm series",
                "generated_locusts": 0 if epoch.mode == "Mirror" else epoch.config.get("agentCount"),
                "extra_copies_per_peer": len(geometry[0]) - 1 if geometry is not None else None,
                "walking_only": epoch.config.get("hideStationaryAnimals"),
                "duration_s": epoch.duration, "run_offset_s": epoch.start, "status": status,
            }, state, epoch.boundary_cm, geometry, indices, local_indices)
    if meta:
        raise ValueError(f"Could not match {len(meta)} archived Kannadi blocks")


def classify(table, metric, low, high):
    observed = table[metric]
    return np.select(
        [table.status.ne("Scored"),
         observed.lt(table[[f"{metric}_whole_low", f"{metric}_local_low"]].min(axis=1)),
         observed.gt(table[[f"{metric}_whole_high", f"{metric}_local_high"]].max(axis=1))],
        ["Unscored", low, high], default="Within at least one band",
    )


def run(args):
    atlas = pd.read_csv(args.archive / "atlas" / "block_review_index.csv", dtype={"date": str})
    atlas = atlas[atlas["mode"].isin(["Mirror", "Mixed"])]
    source = tasks(args.archive, atlas, args.draws)
    with ProcessPoolExecutor(max_workers=args.workers) as pool:
        scored = []
        while batch := list(islice(source, args.workers * 4)):
            for result in pool.map(score, batch):
                scored.append(result)
                if len(scored) % 25 == 0:
                    print(f"Checked {len(scored)} of {len(atlas)} blocks", flush=True)
    table = pd.DataFrame(row for row, _, _ in scored)
    for metric in MEASURES:
        for field in (metric, *(f"{metric}_{field}" for field in REF_FIELDS)):
            if field not in table:
                table[field] = np.nan
    table["proximity"] = classify(table, "gap_cm", "Closer", "Farther")
    table["steering"] = classify(table, "steering_pp", "Away", "Toward")
    table["toward_fraction"] = classify(table, "toward_pp", "Less toward", "More toward")
    table.to_csv(args.output / "interaction_block_screen.csv", index=False)
    scored_rows = np.flatnonzero(table.status.eq("Scored"))
    empty = np.empty((0, args.draws, len(MEASURES)))
    whole, local = (np.stack([scored[i][j] for i in scored_rows]) if len(scored_rows) else empty
                    for j in (1, 2))
    np.savez_compressed(args.output / "interaction_swap_draws.npz", rows=scored_rows, draws=args.draws,
                        whole=whole, local=local)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--draws", default=199, type=int)
    parser.add_argument("--workers", default=4, type=int)
    args = parser.parse_args()
    if args.draws < 39 or args.workers < 1:
        parser.error("Use at least 39 draws and one worker.")
    args.output.mkdir(parents=True, exist_ok=True)
    run(args)


if __name__ == "__main__":
    main()
