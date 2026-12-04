"""Attribute close-avatar blocks to focal rigs, source rigs and elapsed-time windows."""

import argparse
from pathlib import Path
import json

import numpy as np
import pandas as pd

from analyze import RIGS, SEED, mean, read_epochs, config_for
from bounded_trials import (
    WINDOW, configured_avatar_options, kinematics, nearest_peer_avatars,
    pack_numeric, quantile, swap_indices,
)


def nearest(state, boundary, avatar_options):
    moving = np.isfinite(state[..., 2])
    return nearest_peer_avatars(state[..., :2], moving, boundary, avatar_options)


def pair_counts(sources, closed, starts):
    """Count focal→source assignments for each draw and time window."""
    code = np.arange(RIGS)[None, None, :] * RIGS + sources
    code = np.where(closed, code, -1)
    draws = np.arange(len(sources))[:, None, None] * RIGS**2
    windows = []
    for lo, hi in zip(starts, (*starts[1:], sources.shape[1])):
        segment = code[:, lo:hi]
        keys = (segment + draws)[segment >= 0]
        windows.append(np.bincount(keys, minlength=len(sources) * RIGS**2)
                       .reshape(len(sources), RIGS, RIGS))
    return np.stack(windows, axis=1).astype(np.int16)


def walking_cosine(state, gap, dx, dz):
    return np.divide(dx * state[..., 2] + dz * state[..., 3], gap,
                     out=np.full(gap.shape, np.nan), where=gap > 1e-5)


def encounter_counts(state, avatars, close_cm, starts):
    gap, dx, dz, sources, _ = avatars
    close = gap <= close_cm
    cosine = walking_cosine(state, gap, dx, dz)
    cone = np.sqrt(.5)
    return np.stack([pair_counts(sources, mask, starts)
                     for mask in (close, close & (cosine >= cone), close & (cosine <= -cone))])


def reference(state, indices, boundary, avatar_options, close_cm, starts):
    distance, counts = [], []
    for group in np.array_split(indices, max(1, int(np.ceil(len(indices) / 12)))):
        swapped = state[group, np.arange(RIGS)]
        avatars = nearest(swapped, boundary, avatar_options)
        distance.append(avatars[0])
        counts.append(encounter_counts(swapped, avatars, close_cm, starts))
    return np.concatenate(distance), np.concatenate(counts, axis=1)


def rig_level(gap, null, local, label):
    observed, whole, near = (mean(values, axis=0) for values in (gap, null, local))
    for focal in range(RIGS):
        if not np.isfinite(observed[focal]):
            continue
        yield {
            **label, "focal_rig": focal + 1, "scored_seconds": int(np.isfinite(gap[:, focal]).sum()),
            "observed_cm": observed[focal], "whole_median_cm": whole[focal], "local_median_cm": near[focal],
            "whole_gap_reduction_cm": whole[focal] - observed[focal],
            "local_gap_reduction_cm": near[focal] - observed[focal],
        }


def encounter_rows(state, avatars, expected, offsets, label):
    gaps, dx, dz, source, copy = avatars
    cosine = walking_cosine(state, gaps, dx, dz)
    for t, rig in zip(*np.where(np.isfinite(gaps))):
        x, z = offsets[copy[t, rig]]
        yield {
            **label, "elapsed_s": int(t), "focal_rig": rig + 1, "peer_rig": source[t, rig] + 1,
            "copy_id": int(copy[t, rig]), "copy_offset_x_cm": x, "copy_offset_z_cm": z,
            "target_dx_cm": dx[t, rig], "target_dz_cm": dz[t, rig],
            "distance_cm": gaps[t, rig], "walking_toward_cosine": cosine[t, rig],
            "whole_median_cm": expected[0][t, rig], "local_median_cm": expected[1][t, rig],
        }


def count_records(observed, whole, local, label):
    total, toward, away = observed
    global_mid, local_mid = (np.mean(counts[0], axis=0) for counts in (whole, local))
    for i, j in zip(*np.where((total > 0) | (global_mid > 0) | (local_mid > 0))):
        direction = {}
        for prefix, ref in (("whole", whole), ("local", local)):
            close_s, toward_s, away_s = ref[:, :, i, j].sum(axis=1)
            direction[f"{prefix}_toward_fraction"] = float(toward_s / close_s) if close_s else None
            direction[f"{prefix}_away_fraction"] = float(away_s / close_s) if close_s else None
        yield {
            **label, "focal_rig": int(i + 1), "peer_rig": int(j + 1),
            "observed_close_s": int(total[i, j]),
            "whole_expected_close_s": global_mid[i, j], "local_expected_close_s": local_mid[i, j],
            "excess_close_s_vs_both": float(total[i, j] - max(global_mid[i, j], local_mid[i, j])),
            "observed_toward_s": int(toward[i, j]), "observed_away_s": int(away[i, j]), **direction,
        }


def attribute(state, indices, local_indices, epoch, expected_row, close_cm):
    options = configured_avatar_options(epoch.config, epoch.world_units_per_m, epoch.mode)
    boundary = epoch.boundary_cm
    starts = np.arange(0, len(state), WINDOW)
    observed_batched = nearest(state[None], boundary, options)
    all_observed = tuple(vector[0] for vector in observed_batched)
    distance, dx, dz, source, copy = all_observed
    whole, pair_whole = reference(state, indices, boundary, options, close_cm, starts)
    local, pair_local = reference(state, local_indices, boundary, options, close_cm, starts)
    pair_obs = encounter_counts(state[None], observed_batched, close_cm, starts)[:, 0]
    observed_mean = mean(mean(distance, axis=1))
    whole_scores = mean(mean(whole, axis=2), axis=1)
    local_scores = mean(mean(local, axis=2), axis=1)
    np.testing.assert_allclose(
        [observed_mean, np.quantile(whole_scores, .025), np.quantile(local_scores, .025)],
        [expected_row.observed, expected_row.swap_low, expected_row.local_swap_low],
        atol=3e-5,
        err_msg=f"Reproducing selection for {epoch.run} block {epoch.number + 1}",
    )
    whole_med, local_med = quantile(whole, .5), quantile(local, .5)
    label = {
        "run": epoch.run, "block": epoch.number + 1,
        "generated_count": epoch.config.get("agentCount"),
        "walking_only": epoch.config.get("hideStationaryAnimals"),
    }
    rig_rows = list(rig_level(distance, whole_med, local_med, label))
    encounter = list(encounter_rows(state, all_observed, (whole_med, local_med), options[0], label))
    pairs = list(count_records(pair_obs.sum(axis=1), pair_whole.sum(axis=2), pair_local.sum(axis=2), label))
    windows = []
    for b, start in enumerate(starts):
        end = min(start + WINDOW, len(state))
        windows.extend(count_records(pair_obs[:, b], pair_whole[:, :, b], pair_local[:, :, b],
                                     {**label, "start_s": int(start), "end_s": int(end)}))

    # Offer a cursor jump to the closest actual encounter for this pair in the
    # window, with the exact source copy available in the per-second payload.
    good_windows = []
    for row in windows:
        if row["observed_close_s"] < 3 or row["excess_close_s_vs_both"] <= 0:
            continue
        lo, hi, rig = row["start_s"], row["end_s"], row["focal_rig"] - 1
        gaps = np.where(source[lo:hi, rig] == row["peer_rig"] - 1, distance[lo:hi, rig], np.nan)
        where = int(np.nanargmin(gaps))
        good_windows.append({
            **row, "seek_s": lo + where, "closest_cm": round(float(gaps[where]), 3),
            "copy_id": int(copy[lo + where, rig]),
        })
    good_windows.sort(key=lambda row: (-row["excess_close_s_vs_both"], row["closest_cm"]))
    ranked_pairs = sorted((row for row in pairs if row["excess_close_s_vs_both"] > 0),
                          key=lambda row: -row["excess_close_s_vs_both"])

    # Serialize only the fields needed to inspect each focal rig at the cursor.
    packed = np.stack((source + 1, copy, dx, dz, distance, whole_med, local_med), axis=-1).astype(float)
    packed[~np.isfinite(distance)] = np.nan
    summary = {
        **label, "observed_cm": float(observed_mean),
        "whole_low_cm": float(expected_row.swap_low), "local_low_cm": float(expected_row.local_swap_low),
        "whole_median_cm": float(expected_row.swap_median), "local_median_cm": float(expected_row.local_swap_median),
        "encounters": pack_numeric(packed, 3),
        "jumps": good_windows,
        "pairs": ranked_pairs,
    }
    return summary, rig_rows, encounter, pairs, windows, good_windows


def replay_selected_swaps(archive, data, selection, close_cm):
    inventory = pd.read_csv(archive / "run_inventory.csv", dtype={"date": str})
    rng = np.random.default_rng(SEED)
    todo = {(row.run, row.block): row for row in selection.itertuples()}
    trials = {(t["run"], t["block"]): t for t in data["trials"]}
    for row in inventory.itertuples():
        if not todo:
            break
        if row.run not in {run for run, _ in trials}:
            continue
        epochs, _ = read_epochs(archive / "cache" / row.run, archive / "annotations" / row.run, .5, 100)
        for epoch in epochs:
            key = row.run, epoch.number + 1
            if key not in trials or not trials[key]["swap_eligible"]:
                continue
            state, active = kinematics(epoch, .5)
            whole = swap_indices(state, active, data["draws"], rng)
            local = swap_indices(state, active, data["draws"], rng, 60)
            blocks = len(np.arange(0, len(state), WINDOW))
            # The original trial summary draws a 10 s block bootstrap here.
            rng.integers(blocks, size=(499, blocks))
            if key in todo:
                yield attribute(state, whole, local, epoch, todo.pop(key), close_cm)
    if todo:
        raise ValueError(f"Could not locate selected close-avatar blocks: {sorted(todo)}")


def avatar_catalog(archive, data):
    annotation = archive / "annotations"
    sequences, catalog = {}, {}
    for t in data["trials"]:
        run = t["run"]
        if run not in sequences:
            sequences[run] = json.loads((annotation / run / "sequenceConfig.json").read_bytes())
        key = f"{run}/{t['block']}"
        sequence = sequences[run]
        step = t["step"] - 1
        if not 0 <= step < len(sequence.get("sequences", [])):
            raise ValueError(f"Unmapped sequence step {key}")
        ref = sequence["sequences"][step].get("parameters", {}).get("configFile", "")
        mode, cfg = config_for(annotation / run, (t["trial"] - 1, step, 0, ref, "stimulus"), sequence)
        geometry = configured_avatar_options(cfg, cfg.get("worldUnitsPerMetre") or 100, mode)
        if geometry is None:
            continue
        offsets, walking_only, seamless = geometry
        if len(offsets) != t["extra_copies_per_peer"] + 1 and mode == "Mixed":
            raise ValueError(f"Copy count differs between trial and geometry {key}")
        catalog[key] = {"offsets": pack_numeric(offsets, 4), "walkingOnly": walking_only, "seamless": seamless}
    return catalog


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--analysis", required=True, type=Path)
    parser.add_argument("--date", default=20261120, type=int)
    parser.add_argument("--close-cm", default=5.0, type=float)
    args = parser.parse_args()
    base = args.analysis
    data = json.loads((base / "explorer_payload.json").read_text())
    table = pd.read_csv(base / "trial_metrics.csv")
    selection = table[(table.date == args.date) & table.metric.eq("avatar_distance_cm")
                      & (table.observed < table.swap_low) & (table.observed < table.local_swap_low)]
    if selection.empty:
        raise ValueError("No blocks are below the lower limits of both avatar-distance references.")

    selected, rig_rows, points, pairs, windows = {}, [], [], [], []
    for brief, rigs, point, pair, blocks, _ in replay_selected_swaps(args.archive, data, selection, args.close_cm):
        selected[f"{brief['run']}/{brief['block']}"] = brief
        rig_rows.extend(rigs)
        points.extend(point)
        pairs.extend(pair)
        windows.extend(blocks)
        print(f"Verified block {brief['block']:02d} · {len(point)} scored focal seconds", flush=True)

    for name, rows in (
        ("close_avatar_rigs.csv", rig_rows), ("avatar_encounters_1s.csv", points),
        ("close_avatar_pairs.csv", pairs), ("close_avatar_windows.csv", windows),
    ):
        pd.DataFrame(rows).to_csv(base / name, index=False)
    (base / "avatar_review.json").write_text(json.dumps({
        "distanceCm": args.close_cm, "blocks": selected, "geometry": avatar_catalog(args.archive, data),
    }, allow_nan=False, separators=(",", ":")))


if __name__ == "__main__":
    main()
