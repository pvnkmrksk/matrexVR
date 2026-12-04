"""Estimate synchronization of tracked Kannadi channels against trajectory surrogates."""

import argparse
from collections import defaultdict
from dataclasses import dataclass
import hashlib
import json
from pathlib import Path

import numpy as np
import pandas as pd

from extract import RIG_FILE, SAMPLE_HZ
from replay_inputs import pose_clock_offset, wall_seconds


RIGS = 16
PAIRS = np.triu_indices(RIGS, 1)
METRICS = (
    "heading_cosine",
    "nearest_heading_cosine",
    "polarization",
    "velocity_cosine",
    "nearest_distance_cm",
    "speed_synchrony",
    "turn_synchrony",
)
PAIR_METRICS = ("heading_cosine", "velocity_cosine", "speed_synchrony", "turn_synchrony")
MIN_PHASE_SECONDS = 20
PLOT_BIN_SECONDS = 10
SEED = 4318


@dataclass
class Epoch:
    run: str
    number: int
    context: tuple
    mode: str
    config: dict
    start: float
    duration: float
    state: np.ndarray
    world_units_per_m: float
    discontinuity_rig_seconds: int = 0
    simultaneous_jump_seconds: int = 0
    review_poses: np.ndarray | None = None
    review_recorded_time: np.ndarray | None = None
    review_wall_start: float | None = None

    @property
    def frame_count(self):
        return len(self.review_poses)

    @property
    def day(self):
        return self.run[:8]

    @property
    def boundary_cm(self):
        if self.mode in {"Mirror", "Mixed"} and self.config.get("periodicBoundary", True):
            return np.array(
                [self.config.get("boundaryLengthX", 200), self.config.get("boundaryLengthZ", 200)],
                dtype=np.float32,
            ) * (100 / self.world_units_per_m)
        return None

    @property
    def match_key(self):
        digest = hashlib.sha256(json.dumps(self.config, sort_keys=True).encode()).hexdigest()
        return self.day, self.mode, digest


def divide(num, den):
    shape = np.broadcast_shapes(np.shape(num), np.shape(den))
    return np.divide(num, den, out=np.full(shape, np.nan, dtype=np.float64), where=den > 0)


def mean(values, axis=0):
    return divide(np.nansum(values, axis=axis), np.sum(np.isfinite(values), axis=axis))


def minimum_image(delta, boundary):
    if boundary is not None:
        delta -= boundary * np.rint(delta / boundary)
    return delta


def config_for(folder, context, sequence):
    _, step, _, ref, phase = context
    root = folder / "Configs" / "Files"
    path = (root / ref.replace("\\", "/")).resolve()
    archived = None
    if ref and path.is_relative_to(root.resolve()) and path.is_file():
        archived = json.loads(path.read_bytes())
    elif ref:
        manifest_path = folder / "config_manifest.json"
        if manifest_path.is_file():
            manifest = json.loads(manifest_path.read_bytes())
            readable = {
                file["readablePath"] for file in manifest.get("files", [])
                if file.get("readablePath") and (
                    file.get("sourcePath") == ref or ref in (file.get("references") or [])
                )
            }
            if len(readable) == 1:
                candidate = (folder / readable.pop()).resolve()
                if candidate.is_relative_to(root.resolve()) and candidate.is_file():
                    archived = json.loads(candidate.read_bytes())
    entries = sequence.get("sequences", [])
    parameters = entries[step].get("parameters", {}) if 0 <= step < len(entries) else {}
    if parameters.get("configFile") != ref:
        parameters = next(
            (entry["parameters"] for entry in entries if entry.get("parameters", {}).get("configFile") == ref),
            {},
        )
    if archived is not None and phase in archived and isinstance(archived[phase], dict):
        config = {**parameters, **archived[phase]}
    else:
        config = {**(archived or {}), **parameters}
    mode = str(config.get("populationMode", "")).capitalize()
    return mode if mode in {"Swarm", "Mirror", "Mixed"} else "Unknown", config


def standardized(value):
    centered = value - mean(value)
    deviation = np.sqrt(mean(centered * centered))
    return divide(centered, np.where(deviation > 1e-7, deviation, np.nan))


def trajectory(raw, boundary, units, speed_cutoff, max_speed):
    # The central 0.8 s displacement suppresses small tracker fluctuations.
    # Both endpoints and the center must carry freshly advancing tracker input.
    stride = 2
    raw = raw.astype(np.float64, copy=True)
    raw[:, :, :2] *= 100 / units
    center = raw[0 : len(raw) : SAMPLE_HZ]
    state = np.full((*center.shape[:2], 10), np.nan, dtype=np.float32)
    center_index = np.arange(0, len(raw), SAMPLE_HZ)
    if len(raw) < 2 * stride + 1:
        return state, 0, 0
    use = (center_index >= stride) & (center_index + stride < len(raw))
    indices = center_index[use]
    before, after = raw[indices - stride], raw[indices + stride]
    mid = raw[indices]
    elapsed = after[:, :, 3] - before[:, :, 3]
    valid = (elapsed >= 0.50) & (elapsed <= 1.10) & np.isfinite(mid[:, :, 3])
    velocity = minimum_image(after[:, :, :2] - before[:, :, :2], boundary) / np.where(
        valid, elapsed, np.nan
    )[:, :, None]
    speed = np.linalg.norm(velocity, axis=2)
    # Multi-meter pose jumps can occur while trackers still report fresh input.
    # Exclude windows spanning a discontinuity and all rigs near shared jumps.
    steps = minimum_image(np.diff(raw[:, :, :2], axis=0), boundary)
    fast_steps = np.linalg.norm(steps, axis=2) * SAMPLE_HZ > max_speed
    contaminated = np.lib.stride_tricks.sliding_window_view(
        fast_steps, 2 * stride, axis=0
    )[indices - stride].any(axis=2)
    simultaneous = (fast_steps.sum(axis=1) >= 3)
    padded = np.pad(simultaneous, (SAMPLE_HZ, SAMPLE_HZ + 1))
    shared = np.lib.stride_tricks.sliding_window_view(padded, 2 * SAMPLE_HZ + 1).any(axis=1)[indices]
    contaminated |= shared[:, None] | (speed > max_speed)
    screened = int((valid & contaminated).sum())
    valid &= ~contaminated
    velocity[~valid] = np.nan
    speed[~valid] = np.nan
    turning = (after[:, :, 2] - before[:, :, 2] + 180) % 360 - 180
    turning = divide(turning, np.where(valid, elapsed, np.nan))
    moving = (speed >= speed_cutoff) & np.isfinite(mid[:, :, 2])
    yaw = np.deg2rad(mid[:, :, 2])
    heading = np.stack((np.sin(yaw), np.cos(yaw)), axis=2)
    state[use] = np.concatenate(
        (
            np.where(moving[:, :, None], mid[:, :, :2], np.nan),
            np.where(moving[:, :, None], heading, np.nan),
            np.where(moving[:, :, None], divide(velocity, speed[:, :, None]), np.nan),
            standardized(speed)[:, :, None],
            standardized(turning)[:, :, None],
            np.where(valid[:, :, None], mid[:, :, :2], np.nan),
        ),
        axis=2,
    )
    return state, screened, int(shared.sum())


def read_epochs(run_cache, annotations, speed_cutoff, max_speed, *, include_review=False, pose_folder=None):
    raw_rigs = {}
    audit = []
    codes = {}
    for path in sorted(run_cache.glob("*.npz")):
        rig = int(RIG_FILE.fullmatch(path.stem + ".csv").group(1)) - 1
        with np.load(path, allow_pickle=False) as data:
            tick = data["tick"]
            if not len(tick):
                continue
            fields = [
                data[name] for name in
                ("CurrentTrial", "CurrentStep", "cumulativeStep", "ConfigFile", "experimentPhase")
            ]
            splits = np.r_[0, np.flatnonzero(np.any(np.diff(fields, axis=1), axis=0)) + 1, len(tick)]
            context_ids = np.empty(len(tick), np.int32)
            files, phases = data["ConfigFile_labels"], data["experimentPhase_labels"]
            for start, end in zip(splits[:-1], splits[1:]):
                trial, step, cumulative, file_id, phase_id = (int(field[start]) for field in fields)
                context = (
                    trial, step, cumulative, str(files[file_id]) if file_id >= 0 else "",
                    str(phases[phase_id]) if phase_id >= 0 else "",
                )
                context_ids[start:end] = codes.setdefault(context, len(codes))
            recorded_time = data["monotonicTime"]
            raw = np.column_stack([data["GameObjectPosX"], data["GameObjectPosZ"],
                                   data["GameObjectRotY"], recorded_time])
            valid = data["valid"]
            raw[~valid, 3] = np.nan
            wall_offset = None
            if include_review and "first_monotonic" in data:
                try:
                    wall_offset = wall_seconds(str(data["first_wall"])) - float(data["first_monotonic"])
                except ValueError:
                    pass
            if include_review and wall_offset is None and pose_folder is not None:
                wall_offset = pose_clock_offset(pose_folder / (path.stem + ".csv"))
            previous = raw_rigs.get(rig)
            if previous is not None:
                old_tick, old_context, old_raw, old_time, old_offset = previous
                tick = np.concatenate((old_tick, tick))
                order = np.argsort(tick, kind="stable")
                order = order[np.r_[np.diff(tick[order]) != 0, True]]
                tick = tick[order]
                context_ids = np.concatenate((old_context, context_ids))[order]
                raw = np.concatenate((old_raw, raw))[order]
                if include_review:
                    recorded_time = np.concatenate((old_time, recorded_time))[order]
                    wall_offset = old_offset if old_offset is not None else wall_offset
            raw_rigs[rig] = (tick, context_ids, raw, recorded_time if include_review else None, wall_offset)
            audit.append({
                "run": run_cache.name, "rig": rig + 1, "rows": int(data["rows"]),
                "filename": path.stem + ".csv",
                "rejected_rows": int(data["rejected_rows"]), "source_bytes": int(data["source_bytes"]),
                "swap_rows": int(data["swap_rows"]), "samples_with_tracker": int(valid.sum()),
                "samples": len(tick), "first_wall": str(data["first_wall"]), "last_wall": str(data["last_wall"]),
            })
    if not raw_rigs:
        return [], audit
    sequence_path = annotations / "sequenceConfig.json"
    if not sequence_path.is_file():
        sequence_path = next(iter(sorted(annotations.glob("*_sequenceConfig.json"))), sequence_path)
    sequence = json.loads(sequence_path.read_bytes()) if sequence_path.is_file() else {}
    contexts = list(codes)
    ref_tick, ref_codes, _, _, wall_offset = max(raw_rigs.values(), key=lambda entry: len(entry[0]))
    splits = np.r_[
        0,
        np.flatnonzero((np.diff(ref_codes) != 0) | (np.diff(ref_tick) > 5 * SAMPLE_HZ)) + 1,
        len(ref_tick),
    ]
    epochs = []
    for number, (a, b) in enumerate(zip(splits[:-1], splits[1:])):
        start, stop = ref_tick[a], ref_tick[b - 1] + 1
        context = contexts[ref_codes[a]]
        mode, config = config_for(annotations, context, sequence)
        units = float(config.get("worldUnitsPerMetre") or 100)
        raw = np.full((stop - start, RIGS, 4), np.nan)
        review_time = np.full(raw.shape[:2], np.nan) if include_review else None
        for rig, (tick, context_ids, values, recorded_time, _) in raw_rigs.items():
            first, final = np.searchsorted(tick, [start, stop])
            same_context = context_ids[first:final] == ref_codes[a]
            ix = tick[first:final][same_context] - start
            raw[ix, rig] = values[first:final][same_context]
            if include_review:
                review_time[ix, rig] = recorded_time[first:final][same_context]
        epoch = Epoch(run_cache.name, number, context, mode, config,
                      (start - ref_tick[0]) / SAMPLE_HZ, (stop - start) / SAMPLE_HZ,
                      np.empty(0), units)
        epoch.state, epoch.discontinuity_rig_seconds, epoch.simultaneous_jump_seconds = trajectory(
            raw, epoch.boundary_cm, units, speed_cutoff, max_speed
        )
        if include_review:
            epoch.review_poses = raw
            epoch.review_recorded_time = review_time
            if wall_offset is not None:
                epoch.review_wall_start = start / SAMPLE_HZ + wall_offset
        epochs.append(epoch)
    return epochs, audit


def frame_metrics(state, boundary):
    active = np.isfinite(state[:, :, 2])
    n = active.sum(axis=1)
    n_pairs = n * (n - 1)
    heading = np.nan_to_num(state[:, :, 2:4])
    velocity = np.nan_to_num(state[:, :, 4:6])
    heading_length = np.sum(heading.sum(axis=1) ** 2, axis=1)
    velocity_length = np.sum(velocity.sum(axis=1) ** 2, axis=1)
    distances = state[:, :, None, 0] - state[:, None, :, 0]
    depth = state[:, :, None, 1] - state[:, None, :, 1]
    if boundary is not None:
        minimum_image(distances, boundary[0])
        minimum_image(depth, boundary[1])
    distances *= distances
    distances += depth * depth
    distances[:, np.arange(RIGS), np.arange(RIGS)] = np.inf
    distances[~np.isfinite(distances)] = np.inf
    nearest = np.argmin(distances, axis=2)
    nearest_distance = np.take_along_axis(distances, nearest[:, :, None], axis=2)[:, :, 0]
    has_neighbor = np.isfinite(nearest_distance)
    nearest_heading = heading[np.arange(len(state))[:, None], nearest]
    local_alignment = np.sum(heading * nearest_heading, axis=2)
    result = [
        divide(heading_length - n, n_pairs),
        mean(np.where(has_neighbor, local_alignment, np.nan), axis=1),
        divide(np.sqrt(heading_length), np.where(n >= 2, n, 0)),
        divide(velocity_length - n, n_pairs),
        mean(np.where(has_neighbor, np.sqrt(nearest_distance), np.nan), axis=1),
    ]
    for column in (6, 7):
        z = np.nan_to_num(state[:, :, column])
        count = np.isfinite(state[:, :, column]).sum(axis=1)
        result.append(divide(z.sum(axis=1) ** 2 - (z * z).sum(axis=1), count * (count - 1)))
    return np.column_stack(result), n


def pair_totals(state):
    sums, counts = [], []
    for start, width in ((2, 2), (4, 2), (6, 1), (7, 1)):
        mask = np.isfinite(state[:, :, start]).astype(np.float32)
        values = np.nan_to_num(state[:, :, start : start + width])
        dot = sum(values[:, :, index].T @ values[:, :, index] for index in range(width))
        sums.append(dot[PAIRS])
        counts.append((mask.T @ mask)[PAIRS])
    return np.asarray(sums), np.asarray(counts)


def accumulate(target, key, sums, counts):
    if key not in target:
        target[key] = (sums.copy(), counts.copy())
    else:
        target[key][0][...] += sums
        target[key][1][...] += counts


def summarize_frames(values, start=0, stop=None):
    selected = values[start:stop]
    return np.nansum(selected, axis=0), np.isfinite(selected).sum(axis=0)


def binned(values, right_aligned=False):
    padding = (-len(values)) % PLOT_BIN_SECONDS
    sides = (padding, 0) if right_aligned else (0, padding)
    if padding:
        values = np.pad(values, (sides, (0, 0)), constant_values=np.nan)
    return mean(values.reshape(-1, PLOT_BIN_SECONDS, len(METRICS)), axis=1)


def draw_state(epoch, draw, rng):
    n = len(epoch.state)
    if draw == 0:
        return epoch.state
    offsets = rng.integers(5, n - 4, size=RIGS)
    return epoch.state[(np.arange(n)[:, None] + offsets) % n, np.arange(RIGS)]


def cross_trial_metrics(epoch, donor):
    # Each cross-trial pair contains a focal rig and a different rig from
    # another trial. The actual group polarization has no cross-trial analogue.
    length = min(len(epoch.state), len(donor.state))
    actual, other = epoch.state[:length], donor.state[:length]
    same_rig = np.eye(RIGS, dtype=bool)
    result = np.full((length, len(METRICS)), np.nan)
    heading_products = None
    for metric, start, width in ((0, 2, 2), (3, 4, 2), (5, 6, 1), (6, 7, 1)):
        products = sum(
            actual[:, :, None, column] * other[:, None, :, column]
            for column in range(start, start + width)
        )
        products[:, same_rig] = np.nan
        result[:, metric] = mean(products, axis=(1, 2))
        if metric == 0:
            heading_products = products
    delta = actual[:, :, None, :2] - other[:, None, :, :2]
    minimum_image(delta, epoch.boundary_cm)
    distance = np.sum(delta * delta, axis=3)
    distance[:, same_rig] = np.nan
    distance[~np.isfinite(distance)] = np.inf
    index = np.argmin(distance, axis=2)[:, :, None]
    nearest = np.take_along_axis(distance, index, axis=2)[:, :, 0]
    eligible = np.isfinite(nearest)
    cosine = np.take_along_axis(heading_products, index, axis=2)[:, :, 0]
    result[:, 1] = mean(np.where(eligible, cosine, np.nan), axis=1)
    result[:, 4] = mean(np.where(eligible, np.sqrt(nearest), np.nan), axis=1)
    return result


def eligible_for_null(epoch, observed):
    return (
        epoch.mode in ("Mirror", "Swarm")
        and epoch.duration >= MIN_PHASE_SECONDS
        and np.isfinite(observed[:, 0]).sum() >= 10
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", required=True, type=Path)
    parser.add_argument("--annotations", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--surrogates", default=199, type=int)
    parser.add_argument("--partner-surrogates", default=49, type=int)
    parser.add_argument("--speed-cm-s", default=0.5, type=float)
    parser.add_argument("--max-speed-cm-s", default=100.0, type=float)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    epochs, audit = [], []
    for folder in sorted(args.cache.iterdir()):
        if folder.is_dir():
            phases, rows = read_epochs(
                folder, args.annotations / folder.name, args.speed_cm_s, args.max_speed_cm_s
            )
            epochs.extend(phases)
            audit.extend(rows)
    pd.DataFrame(audit).to_csv(args.output / "input_audit.csv", index=False)
    print(f"Loaded {len(audit)} rig files and {len(epochs)} recorded epochs", flush=True)
    calculate(epochs, args)


def calculate(epochs, args):
    rng = np.random.default_rng(SEED)
    by_config = defaultdict(list)
    by_trial = {}
    observed = {}
    for epoch in epochs:
        frame, active = frame_metrics(epoch.state, epoch.boundary_cm)
        observed[(epoch.run, epoch.number)] = (frame, active)
        if eligible_for_null(epoch, frame):
            by_config[epoch.match_key].append(epoch)
        by_trial[(epoch.run, epoch.number)] = epoch
    swap_pairs = {}
    for epoch in epochs:
        previous = by_trial.get((epoch.run, epoch.number - 1))
        if (previous and previous.mode == "Swarm" and epoch.mode == "Mirror"
                and previous.context[:3] == epoch.context[:3]
                and abs(previous.start + previous.duration - epoch.start) <= 1.0):
            swap_pairs[(epoch.run, epoch.number)] = previous
    swap_index = {}
    for (run, number), previous in swap_pairs.items():
        epoch = by_trial[(run, number)]
        swap_index[(run, previous.number)] = (number, -1, previous.duration, epoch.duration)
        swap_index[(run, number)] = (number, 1, previous.duration, epoch.duration)

    group, pairwise, partner, paired, paired_rigs = {}, {}, {}, {}, {}
    audit, timeline, swap_time = [], [], []
    for index, epoch in enumerate(epochs):
        key = epoch.run, epoch.mode
        phase_id = epoch.run, epoch.number
        frame, active = observed[phase_id]
        can_shuffle = eligible_for_null(epoch, frame)
        donors = [other for other in by_config[epoch.match_key] if other is not epoch]
        cross_run = [other for other in donors if other.run != epoch.run]
        donors = cross_run or donors
        swap = swap_index.get(phase_id)
        use_paired = swap and swap[2] >= 22 and swap[3] >= 22 and can_shuffle
        audit.append({
            "run": epoch.run, "day": epoch.day, "epoch": epoch.number, "mode": epoch.mode,
            "trial": epoch.context[0], "step": epoch.context[1], "phase": epoch.context[4],
            "config": epoch.context[3], "start_s": epoch.start, "duration_s": epoch.duration,
            "mirror_rings": epoch.config.get("numberOfRings"),
            "wrap_x_cm": None if epoch.boundary_cm is None else epoch.boundary_cm[0],
            "agent_count": epoch.config.get("agentCount"), "agent_speed": epoch.config.get("agentSpeed"),
            "peak_moving_rigs": int(active.max(initial=0)), "seconds_two_movers": int((active >= 2).sum()),
            "discontinuity_rig_seconds": epoch.discontinuity_rig_seconds,
            "simultaneous_jump_seconds": epoch.simultaneous_jump_seconds,
            "shuffle": can_shuffle, "partner_donors": len(donors) if can_shuffle else 0,
            "partner_cross_run_donors": len(cross_run) if can_shuffle else 0,
            "swap_epoch": swap[0] if swap else None,
        })
        bins = np.arange(0, len(frame), PLOT_BIN_SECONDS)
        time_shape = (args.surrogates + 1, len(bins), len(METRICS))
        time_curves = np.full(time_shape, np.nan, dtype=np.float32)
        swap_curves = {}
        g_sums, g_counts, p_sums, p_counts = [], [], [], []
        for draw in range(args.surrogates + 1 if can_shuffle else 1):
            state = draw_state(epoch, draw, rng)
            metrics, _ = (frame, active) if draw == 0 else frame_metrics(state, epoch.boundary_cm)
            time_curves[draw] = binned(metrics)
            if swap:
                number, side, pre_duration, post_duration = swap
                relative = binned(metrics, right_aligned=side < 0)
                slots = range(0, len(relative)) if side > 0 else range(-len(relative), 0)
                for slot, estimates in zip(slots, relative):
                    if -12 <= slot < 30:
                        curves = swap_curves.setdefault(slot, np.full((time_shape[0], len(METRICS)), np.nan))
                        curves[draw] = estimates
                if use_paired:
                    window = min(62, int(pre_duration), int(post_duration))
                    a, b = (2, window) if side > 0 else (len(metrics) - window, len(metrics) - 2)
                    sums, counts = paired.setdefault(
                        (epoch.run, number, side),
                        (np.zeros((time_shape[0], len(METRICS))), np.zeros((time_shape[0], len(METRICS)))),
                    )
                    sums[draw], counts[draw] = summarize_frames(metrics, a, b)
                    pair_shape = (time_shape[0], len(PAIR_METRICS), len(PAIRS[0]))
                    sums, counts = paired_rigs.setdefault(
                        (epoch.run, number, side),
                        (np.zeros(pair_shape, dtype=np.float32), np.zeros(pair_shape, dtype=np.float32)),
                    )
                    sums[draw], counts[draw] = pair_totals(state[a:b])
            if can_shuffle:
                sums, counts = summarize_frames(metrics)
                g_sums.append(sums)
                g_counts.append(counts)
                sums, counts = pair_totals(state)
                p_sums.append(sums)
                p_counts.append(counts)
        timeline.append((epoch, bins, time_curves, active))
        if swap:
            swap_time.extend((epoch, slot * PLOT_BIN_SECONDS, curves) for slot, curves in swap_curves.items())
        if can_shuffle:
            accumulate(group, key, np.stack(g_sums), np.stack(g_counts))
            accumulate(pairwise, key, np.stack(p_sums), np.stack(p_counts))
        if can_shuffle and donors and args.partner_surrogates:
            # Analyze matched onset-relative trajectories. Actual and synthetic values are
            # averaged over seconds with finite values in both for each comparison.
            differences = np.full((args.partner_surrogates, len(METRICS)), np.nan)
            overlap = np.zeros_like(differences)
            for draw in range(args.partner_surrogates):
                reference = cross_trial_metrics(epoch, donors[rng.integers(len(donors))])
                diff = frame[:len(reference)] - reference
                overlap[draw] = np.isfinite(diff).sum(axis=0)
                differences[draw] = np.nansum(diff, axis=0)
            accumulate(partner, key, differences, overlap)
        if (index + 1) % 25 == 0 or index + 1 == len(epochs):
            print(f"Scored {index + 1}/{len(epochs)} epochs", flush=True)

    pd.DataFrame(audit).to_csv(args.output / "epochs.csv", index=False)
    from report import deliver
    deliver(args, group, pairwise, partner, paired, paired_rigs, timeline, swap_time)


if __name__ == "__main__":
    main()
