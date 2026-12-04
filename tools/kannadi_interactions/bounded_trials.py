"""Analyze the later bounded Kannadi blocks using activity-matched trajectory swaps."""

import argparse
from collections import defaultdict
import json
from pathlib import Path
import warnings

import numpy as np
import pandas as pd

from analyze import RIGS, SEED, mean, minimum_image, read_epochs


METRICS = (
    ("order", "Movement order parameter", "", [0, 1]),
    ("body_order", "Body heading order", "", [0, 1]),
    ("nearest_cm", "Nearest tracked peer", "cm", None),
    ("neighbor_alignment", "Nearest moving peer cosine", "", [-1, 1]),
    ("toward_peer", "Walking toward nearest peer", "fraction", [0, 1]),
    ("away_from_peer", "Walking away from nearest peer", "fraction", [0, 1]),
    ("approach_cosine", "Direction toward nearest peer", "cosine", [-1, 1]),
    ("toward_swarm", "Walking along configured μ", "fraction", [0, 1]),
    ("opposite_swarm", "Walking opposite configured μ", "fraction", [0, 1]),
    ("avatar_distance_cm", "Nearest reconstructed peer avatar", "cm", None),
    ("toward_avatar", "Walking toward reconstructed peer avatar", "fraction", [0, 1]),
)
WINDOW = 10
ANGLE = np.cos(np.pi / 4)


def kinematics(epoch, speed_cutoff):
    positions = epoch.state[:, :, 8:10].copy()
    if not len(positions):
        return np.empty((0, RIGS, 6), dtype=np.float32), np.zeros((0, RIGS), dtype=bool)
    motion = minimum_image(positions[1:] - positions[:-1], epoch.boundary_cm)
    speed = np.linalg.norm(motion, axis=2)
    moving = (speed >= speed_cutoff) & (speed <= 100)
    direction = np.full_like(motion, np.nan)
    np.divide(motion, speed[:, :, None], where=moving[:, :, None], out=direction)
    activity = np.vstack((moving, np.zeros((1, RIGS), dtype=bool)))
    unit = np.concatenate((direction, np.full((1, RIGS, 2), np.nan, dtype=np.float32)))
    body = np.where(activity[:, :, None], epoch.state[:, :, 2:4], np.nan)
    return np.concatenate((positions, unit, body), axis=2), activity


def norm_fraction(vectors):
    count = np.isfinite(vectors[..., 0]).sum(axis=2)
    length = np.linalg.norm(np.nansum(vectors, axis=2), axis=-1)
    return np.divide(length, count, out=np.full_like(length, np.nan), where=count >= 2)


def nearest_peer_avatars(position, moving, boundary, avatar_options):
    """Find the nearest eligible copy and the tracked rig that drives it."""
    offsets, walking_only, seamless = avatar_options
    valid_peer = moving if walking_only else np.isfinite(position[..., 0])
    best = np.full(moving.shape, np.inf, dtype=np.float32)
    best_x = np.full_like(best, np.nan)
    best_z = np.full_like(best, np.nan)
    source = np.full(moving.shape, -1, dtype=np.int16)
    copy = np.full_like(source, -1)
    for number, offset in enumerate(offsets):
        targets = position + offset
        if boundary is not None:
            targets = (targets + boundary / 2) % boundary - boundary / 2
        dx = targets[:, :, None, :, 0] - position[:, :, :, None, 0]
        dz = targets[:, :, None, :, 1] - position[:, :, :, None, 1]
        if boundary is not None and seamless:
            minimum_image(dx, boundary[0])
            minimum_image(dz, boundary[1])
        distance = dx * dx + dz * dz
        distance[..., np.arange(RIGS), np.arange(RIGS)] = np.inf
        distance[~np.isfinite(distance) | ~valid_peer[:, :, None, :]] = np.inf
        closest = np.argmin(distance, axis=-1)[..., None]
        candidate = np.take_along_axis(distance, closest, axis=-1)[..., 0]
        take = candidate < best
        best[take] = candidate[take]
        best_x[take] = np.take_along_axis(dx, closest, axis=-1)[..., 0][take]
        best_z[take] = np.take_along_axis(dz, closest, axis=-1)[..., 0][take]
        source[take] = closest[..., 0][take]
        copy[take] = number
    distance = np.sqrt(best)
    eligible = moving & np.isfinite(distance)
    return (np.where(eligible, distance, np.nan), best_x, best_z,
            np.where(eligible, source, -1), np.where(eligible, copy, -1))


def avatar_measures(position, direction, moving, boundary, avatar_options):
    shape = moving.shape[:2]
    if avatar_options is None:
        return np.full(shape, np.nan), np.full(shape, np.nan)
    distance, best_x, best_z, _, _ = nearest_peer_avatars(position, moving, boundary, avatar_options)
    dot = best_x * direction[..., 0] + best_z * direction[..., 1]
    cosine = np.divide(dot, distance, out=np.full_like(distance, np.nan),
                       where=distance > 1e-5)
    return mean(distance, axis=2), mean(
        np.where(np.isfinite(cosine), cosine >= ANGLE, np.nan), axis=2
    )


def configured_avatar_options(config, world_units_per_m, mode="Mixed"):
    """Use explicit mixed offsets or the configured Kannadi ring geometry."""
    if mode == "Mirror":
        if config.get("useHeadingReference"):
            return None
        rings = config.get("numberOfRings")
        rings = 3 if rings is None else int(rings)
        radius = float(config.get("hexRadius") or config.get("spacing") or 10)
        points = [(radius * np.sqrt(3) * (q + r / 2), 2 * radius * r)
                  for q in range(-rings, rings + 1)
                  for r in range(max(-rings, -q - rings), min(rings, -q + rings) + 1)
                  if q != 0 or r != 0]
    else:
        points = [(offset["x"], offset["z"]) for offset in config.get("avatarCopyOffsets") or []]
    offsets = np.array([(0, 0), *points], dtype=np.float32) * (100 / world_units_per_m)
    return offsets, bool(config.get("hideStationaryAnimals")), bool(config.get("seamlessPeriodicView"))


def frames(state, boundary, swarm, avatar_options=None):
    position, direction = state[..., :2], state[..., 2:4]
    moving = np.isfinite(direction[..., 0])
    dx = position[:, :, None, :, 0] - position[:, :, :, None, 0]
    dz = position[:, :, None, :, 1] - position[:, :, :, None, 1]
    if boundary is not None:
        minimum_image(dx, boundary[0])
        minimum_image(dz, boundary[1])
    distance_squared = dx * dx + dz * dz
    distance_squared[..., np.arange(RIGS), np.arange(RIGS)] = np.inf
    distance_squared[~np.isfinite(distance_squared)] = np.inf
    closest = np.argmin(distance_squared, axis=-1)[..., None]
    distance = np.sqrt(np.take_along_axis(distance_squared, closest, axis=-1)[..., 0])
    eligible = moving & np.isfinite(distance)
    selected_x = np.take_along_axis(dx, closest, axis=-1)[..., 0]
    selected_z = np.take_along_axis(dz, closest, axis=-1)[..., 0]
    dot = selected_x * direction[..., 0] + selected_z * direction[..., 1]
    toward = np.divide(dot, distance, out=np.full_like(distance, np.nan), where=eligible & (distance > 1e-5))

    moving_dist = np.where(moving[:, :, None, :], distance_squared, np.inf)
    other = np.argmin(moving_dist, axis=-1)
    matched = np.isfinite(np.take_along_axis(moving_dist, other[..., None], axis=-1)[..., 0])
    aligned = np.sum(
        direction * direction[np.arange(len(state))[:, None, None], np.arange(state.shape[1])[None, :, None], other],
        axis=-1,
    )
    tracked_direction = np.isfinite(toward)
    if swarm is None:
        along = np.full(moving.shape[:2], np.nan)
        opposite = along
    else:
        swarm_dot = direction @ swarm
        along = mean(np.where(moving, swarm_dot >= ANGLE, np.nan), axis=2)
        opposite = mean(np.where(moving, swarm_dot <= -ANGLE, np.nan), axis=2)
    avatar_dist, avatar_toward = avatar_measures(position, direction, moving, boundary, avatar_options)
    return np.stack((
        norm_fraction(direction), norm_fraction(state[..., 4:6]),
        mean(np.where(eligible, distance, np.nan), axis=2),
        mean(np.where(matched, aligned, np.nan), axis=2),
        mean(np.where(tracked_direction, toward >= ANGLE, np.nan), axis=2),
        mean(np.where(tracked_direction, toward <= -ANGLE, np.nan), axis=2),
        mean(toward, axis=2), along, opposite, avatar_dist, avatar_toward,
    ), axis=-1)


def swap_indices(state, active, reps, rng, maximum_span=None):
    """Shift the moving and paused sequences separately to match coverage."""
    length = len(state)
    index = np.broadcast_to(np.arange(length)[None, :, None], (reps, length, RIGS)).copy()
    tracked = np.isfinite(state[..., 0])
    width = maximum_span or max(length, 1)
    for start in range(0, length, width):
        stop = min(start + width, length)
        for rig in range(RIGS):
            for mask in (active[:, rig], tracked[:, rig] & ~active[:, rig]):
                where = np.flatnonzero(mask[start:stop]) + start
                if len(where) < 2:
                    continue
                margin = min(10, max(1, len(where) // 4))
                offset = rng.integers(margin, len(where) - margin + 1, size=(reps, 1))
                index[:, where, rig] = where[(np.arange(len(where)) + offset) % len(where)]
    return index


def average_windows(values):
    count = values.shape[1]
    padding = (-count) % WINDOW
    padded = np.pad(values, ((0, 0), (0, padding), (0, 0)), constant_values=np.nan)
    return mean(padded.reshape(len(values), -1, WINDOW, len(METRICS)), axis=2)


def quantile(values, q, axis=0):
    with warnings.catch_warnings():
        warnings.filterwarnings("ignore", "All-NaN slice encountered", RuntimeWarning)
        return np.nanquantile(values, q, axis=axis)


def pair_alignment(state, count):
    vectors = np.nan_to_num(state[..., 2:4]).transpose(0, 2, 1, 3).reshape(len(state), RIGS, -1)
    dot = vectors @ vectors.transpose(0, 2, 1)
    pair = np.divide(dot, count, where=count >= 20, out=np.full_like(dot, np.nan))
    pair[..., np.arange(RIGS), np.arange(RIGS)] = np.nan
    return pair


def baseline(state, active, boundary, swarm, reps, rng, count, avatar_options=None, maximum_span=None):
    index = swap_indices(state, active, reps, rng, maximum_span)
    rigs = np.arange(RIGS)
    result, pairs = [], []
    for group in np.array_split(index, max(1, int(np.ceil(reps / 12)))):
        swapped = state[group, rigs]
        result.append(frames(swapped, boundary, swarm, avatar_options))
        pairs.append(pair_alignment(swapped, count))
    return np.concatenate(result), np.concatenate(pairs)


def summarize(observed, references, local, rng):
    point = mean(observed, axis=0)
    samples = mean(references, axis=1)
    lo, mid, hi = quantile(samples, [.025, .5, .975])
    local_mean = mean(local, axis=1)
    local_lo, local_mid, local_hi = quantile(local_mean, [.025, .5, .975])
    difference = point - mid
    at_least = (np.abs(samples - mid) >= np.abs(difference)).sum(axis=0)
    p = (at_least + 1) / (np.isfinite(samples).sum(axis=0) + 1)
    # Bootstrap the observed excess over serially consecutive seconds.
    ref_center = mean(references, axis=0)
    excess = observed - ref_center
    groups = np.arange(0, len(excess), WINDOW)
    stats = np.add.reduceat(np.nan_to_num(excess), groups, axis=0)
    n = np.add.reduceat(np.isfinite(excess), groups, axis=0)
    index = rng.integers(len(groups), size=(499, len(groups)))
    counts = n[index].sum(axis=1)
    draws = np.divide(stats[index].sum(axis=1), counts,
                      out=np.full(counts.shape, np.nan), where=counts > 0)
    ci = quantile(draws, [.025, .975])
    return point, lo, mid, hi, local_lo, local_mid, local_hi, difference, p, ci


def config_metadata(row, epoch):
    c = epoch.config
    count, mu, kappa = c.get("agentCount"), c.get("mu"), c.get("kappa")
    directional = mu is not None and bool(kappa)
    swarm_present = bool(count and directional and c.get("agentSpeed"))
    return {
        "date": row.date, "run": epoch.run, "block": epoch.number + 1,
        "trial": epoch.context[0] + 1, "step": epoch.context[1] + 1, "build": row.build,
        "duration_s": round(float(epoch.duration), 2), "run_offset_s": round(float(epoch.start), 2),
        "generated_count": count, "extra_copies_per_peer": len(c.get("avatarCopyOffsets") or []),
        "walking_only": c.get("hideStationaryAnimals"), "seamless_view": c.get("seamlessPeriodicView"),
        "swarm_present": swarm_present, "mu_deg": mu if directional else None, "kappa": kappa if directional else None,
        "swarm_speed_cm_s": (100 * c.get("agentSpeed") / epoch.world_units_per_m) if swarm_present else None,
        "direction_distribution": c.get("directionDistribution") if swarm_present else None,
        "boundary_cm": epoch.boundary_cm.tolist() if epoch.boundary_cm is not None else None,
    }


def pack_numeric(array, decimals=4):
    return np.where(np.isfinite(array), np.asarray(array, dtype=float).round(decimals), None).tolist()


def process(args):
    from report import bh

    build = pd.read_csv(args.archive / "run_inventory.csv", dtype={"date": str})
    results, trials, catalog = [], [], []
    rng = np.random.default_rng(SEED)
    for row in build[build.date >= args.since].itertuples():
        if not row.pose_csvs:
            continue
        epochs, audit = read_epochs(args.archive / "cache" / row.run,
                                    args.archive / "annotations" / row.run, args.speed, 100)
        if len(audit) != row.pose_csvs:
            raise ValueError(f"{row.run} pose cache is incomplete")
        for epoch in epochs:
            if epoch.mode != "Mixed":
                continue
            meta = config_metadata(row, epoch)
            state, active = kinematics(epoch, args.speed)
            swarm = None
            if meta["mu_deg"] is not None:
                mu = np.deg2rad(meta["mu_deg"])
                swarm = np.array([np.sin(mu), np.cos(mu)], dtype=np.float32)
            avatar_options = None
            if row.date == args.avatar_date:
                avatar_options = configured_avatar_options(epoch.config, epoch.world_units_per_m, epoch.mode)
            observed = frames(state[None], epoch.boundary_cm, swarm, avatar_options)[0]
            active_float = active.astype(np.float32)
            pair_count = active_float.T @ active_float
            observed_pairs = pair_alignment(state[None], pair_count)[0]
            eligible = len(state) >= 30 and (active.sum(axis=1) >= 2).sum() >= 20
            meta["seconds_two_walkers"] = int((active.sum(axis=1) >= 2).sum())
            meta["seconds_fresh"] = int(np.isfinite(state[..., 0]).any(axis=1).sum())
            meta["rigs_seen_walking"] = int(active.any(axis=0).sum())
            meta["swap_eligible"] = bool(eligible)
            catalog.append(meta)
            binned = average_windows(observed[None])[0]
            if eligible:
                null, pairs = baseline(state, active, epoch.boundary_cm, swarm, args.draws, rng,
                                       pair_count, avatar_options)
                local_null, local_pairs = baseline(state, active, epoch.boundary_cm, swarm, args.draws, rng,
                                                   pair_count, avatar_options, 60)
                pair_excess = [observed_pairs - quantile(data, .5) for data in (pairs, local_pairs)]
                bands = quantile(average_windows(null), [.025, .5, .975])
                local_bands = quantile(average_windows(local_null), [.025, .5, .975])
                point, lo, mid, hi, loc_lo, loc_mid, loc_hi, diff, p, ci = summarize(observed, null, local_null, rng)
            else:
                bands = np.full((3, *binned.shape), np.nan)
                local_bands = bands
                point = mean(observed, axis=0)
                lo = mid = hi = loc_lo = loc_mid = loc_hi = diff = p = np.full(len(METRICS), np.nan)
                ci = np.full((2, len(METRICS)), np.nan)
                pair_excess = np.full((2, RIGS, RIGS), np.nan)
            for i, (metric, *_ ) in enumerate(METRICS):
                supported = int(np.isfinite(observed[:, i]).sum())
                entry = {
                    "metric": metric, "observed": point[i], "swap_low": lo[i], "swap_median": mid[i],
                    "swap_high": hi[i], "local_swap_low": loc_lo[i], "local_swap_median": loc_mid[i],
                    "local_swap_high": loc_hi[i], "observed_minus_swap": diff[i],
                    "excess_bootstrap_low": ci[0, i], "excess_bootstrap_high": ci[1, i],
                    "swap_p": p[i] if supported >= 20 and i < 7 else np.nan, "valid_seconds": supported,
                }
                results.append({**meta, **entry})
            trials.append({
                **meta,
                "position": pack_numeric(state[..., :2], 2),
                "moving": active.astype(int).tolist(),
                "metrics": pack_numeric(binned),
                "bands": pack_numeric(bands),
                "localBands": pack_numeric(local_bands),
                "summary": pack_numeric(np.stack((point, lo, mid, hi, loc_lo, loc_mid, loc_hi))),
                "pairExcess": pack_numeric(pair_excess),
            })
        print(f"{row.date} {row.run}  •  {len(trials)} bounded blocks scored", flush=True)
    stats = pd.DataFrame(results)
    stats["swap_q_by_day"] = stats.groupby("date")["swap_p"].transform(bh)
    stats.to_csv(args.output / "trial_metrics.csv", index=False)
    pd.DataFrame(catalog).to_csv(args.output / "trial_coverage.csv", index=False)
    time_rows = []
    for trial in trials:
        for index, observed in enumerate(trial["metrics"]):
            bounds = [draw[index] for draw in trial["bands"]]
            local_bounds = [draw[index] for draw in trial["localBands"]]
            start = index * WINDOW
            for metric_index, (name, *_) in enumerate(METRICS):
                time_rows.append((
                    trial["date"], trial["run"], trial["block"], start, min(start + WINDOW, trial["duration_s"]),
                    name, observed[metric_index], *(x[metric_index] for x in bounds),
                    *(x[metric_index] for x in local_bounds),
                ))
    pd.DataFrame(time_rows, columns=[
        "date", "run", "block", "start_s", "stop_s", "metric", "observed", "swap_low", "swap_median", "swap_high",
        "local_swap_low", "local_swap_median", "local_swap_high",
    ]).to_csv(args.output / "within_trial_metrics.csv", index=False)
    with (args.output / "explorer_payload.json").open("w") as stream:
        json.dump({"window": WINDOW, "metrics": METRICS, "trials": trials, "draws": args.draws},
                  stream, separators=(",", ":"), allow_nan=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--since", default="20261116")
    parser.add_argument("--speed", type=float, default=.5)
    parser.add_argument("--draws", type=int, default=199)
    parser.add_argument("--avatar-date", default="20261120")
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    process(args)


if __name__ == "__main__":
    main()
