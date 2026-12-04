"""Compare one-second approach and separation with conditional steering baselines."""

import argparse
from collections import defaultdict
from dataclasses import dataclass
from datetime import datetime
import hashlib
import json
from pathlib import Path

import numpy as np
import pandas as pd

from analyze import RIGS, SEED, minimum_image, read_epochs

MODELS = ("Repulsion", "Independent", "Attraction")
METRICS = ("approach_cosine", "closing_cm_s")
COLORS = ("#b04b30", "#64748b", "#147a71")
BLOCK_SECONDS = 10
DISTANCE_EDGES = (0, 5, 15, 30, 60, np.inf)


@dataclass
class Blocks:
    actual: np.ndarray
    expected: np.ndarray
    counts: np.ndarray


def wrap_position(position, boundary):
    if boundary is None:
        return position
    return (position + boundary / 2) % boundary - boundary / 2


def angle(vector):
    return np.arctan2(vector[..., 1], vector[..., 0])


def wrapped_angle(value):
    return (value + np.pi) % (2 * np.pi) - np.pi


def avatar_offsets(epoch, center_only):
    config = epoch.config
    if epoch.mode != "Mirror" or center_only:
        return np.zeros((1, 2))
    if config.get("useHeadingReference"):
        raise ValueError(f"{epoch.run} uses rotated clone offsets. Its realized heading reference is required.")
    rings = config.get("numberOfRings")
    rings = 3 if rings is None else int(rings)
    radius = float(config.get("hexRadius") or config.get("spacing") or 10) * 100 / epoch.world_units_per_m
    return np.array([
        (radius * np.sqrt(3) * (q + r / 2), 2 * radius * r)
        for q in range(-rings, rings + 1)
        for r in range(max(-rings, -q - rings), min(rings, -q + rings) + 1)
    ])


def peer_mask(epoch):
    eligible = ~np.eye(RIGS, dtype=bool)
    config = epoch.config
    if epoch.mode == "Mirror":
        matrix = config.get("visibilityMatrix") or {}
        if matrix.get("enabled"):
            eligible &= np.asarray(matrix["rows"], dtype=bool)
        for rig in config.get("vrConfigs") or []:
            target = rig.get("watchIndex")
            if target is not None:
                index = rig["vrIndex"] - 1
                eligible[index] &= np.arange(RIGS) == target - 1
    return eligible


def nearest_targets(points, offsets, allowed, boundary):
    """Select the closest eligible avatar and retain its source rig and offset."""
    best = np.full(points.shape[:2], np.inf)
    source = np.zeros(points.shape[:2], dtype=np.int16)
    copy = np.zeros_like(source)
    time = np.arange(len(points))[:, None]
    for index, offset in enumerate(offsets):
        avatar = wrap_position(points + offset, boundary)
        delta = avatar[:, None] - points[:, :, None]
        distance = np.sum(delta * delta, axis=3)
        distance[:, ~allowed] = np.inf
        distance[~np.isfinite(distance) | (distance < 1e-8)] = np.inf
        neighbor = np.argmin(distance, axis=2)
        value = distance[time, np.arange(RIGS), neighbor]
        closer = value < best
        best[closer] = value[closer]
        source[closer] = neighbor[closer]
        copy[closer] = index
    return source, copy, np.isfinite(best)


def measurements(epoch, center_only, min_speed, max_speed):
    pose = epoch.state[:, :, 8:10].astype(float)
    if len(pose) < 3:
        return None
    t, initial = np.arange(1, len(pose) - 1), pose[1:-1]
    boundary = epoch.boundary_cm
    incoming = minimum_image(initial - pose[:-2], boundary)
    outgoing = minimum_image(pose[2:] - initial, boundary)
    speed = np.linalg.norm(outgoing, axis=2)
    incoming_speed = np.linalg.norm(incoming, axis=2)
    moving = (incoming_speed >= min_speed) & (incoming_speed <= max_speed)
    moving &= (speed >= min_speed) & (speed <= max_speed)
    offsets = avatar_offsets(epoch, center_only)
    peer, offset, has_peer = nearest_targets(initial, offsets, peer_mask(epoch), boundary)
    shift = offsets[offset]
    current_target = wrap_position(initial[np.arange(len(t))[:, None], peer] + shift, boundary)
    future_target = wrap_position(pose[2:][np.arange(len(t))[:, None], peer] + shift, boundary)
    peer_delta = future_target - current_target
    # A displayed avatar can jump to the opposite side of the arena.
    # Exclude that step from the fixed-avatar counterfactual.
    good = moving & has_peer & (np.linalg.norm(peer_delta, axis=2) <= max_speed)
    if boundary is not None:
        # Compare actual and simulated motion only where all candidate focal
        # steps stay inside the display box and the selected avatar stays on
        # the same side of each wrap seam.
        good &= (np.abs(initial) + speed[:, :, None] < boundary / 2).all(axis=2)
        good &= (np.abs(peer_delta) < boundary / 2).all(axis=2)
    before_angle = angle(incoming)
    delta_angle = wrapped_angle(angle(outgoing) - before_angle)
    # The donor library uses every continuing stride in the phase, including
    # strides where no eligible peer was present. Targets do not select turns.
    donor_indices = [np.flatnonzero(moving[:, rig]) for rig in range(RIGS)]
    for rig, indices in enumerate(donor_indices):
        if len(indices) < 12:
            good[:, rig] = False
    i, rig = np.where(good)
    if len(i) < 10:
        return None
    relative = current_target[i, rig] - initial[i, rig]
    peer_relative_next = future_target[i, rig] - initial[i, rig]
    return (t[i], rig, peer[i, rig], speed[i, rig], before_angle[i, rig],
            relative, peer_relative_next, delta_angle, donor_indices, i)


def scores(direction, radial, displacement, distance, peer_relative_next):
    walk = np.stack((np.cos(direction), np.sin(direction)), axis=-1) * displacement[..., None]
    angle_score = np.cos(direction - radial)
    gap_score = distance - np.linalg.norm(peer_relative_next - walk, axis=-1)
    return np.stack((angle_score, gap_score), axis=-1)


def simulate(epoch, args, rng):
    record = measurements(epoch, args.center_only, args.speed_cm_s, args.max_speed_cm_s)
    if record is None:
        return None
    seconds, rig, peer, speed, before, relative, peer_next, turns, donors, rows = record
    radial = angle(relative)
    distance = np.linalg.norm(relative, axis=1)
    actual = scores(before + turns[rows, rig], radial, speed, distance, peer_next)
    independent = np.empty((args.replicates, len(seconds)))
    for index in np.unique(rig):
        subset = rig == index
        index_to_rank = np.searchsorted(donors[index], rows[subset])
        steps = rng.integers(5, len(donors[index]) - 4, size=(args.replicates, 1))
        donor_rows = donors[index][(index_to_rank + steps) % len(donors[index])]
        independent[:, subset] = before[subset] + turns[donor_rows, index]
    expected = []
    cap = np.deg2rad(args.max_steer_deg)
    for model in MODELS:
        if model == "Independent":
            direction = independent
        else:
            target = radial + (np.pi if model == "Repulsion" else 0)
            correction = np.clip(args.gain * wrapped_angle(target - independent), -cap, cap)
            direction = independent + correction
        expected.append(scores(direction, radial, speed, distance, peer_next))
    return seconds, rig, peer, distance, actual, np.stack(expected, axis=2)


def summarize_blocks(seconds, actual, expected, mask):
    if not mask.any():
        return None
    sec, obs, predictions = seconds[mask], actual[mask], expected[:, mask]
    _, first, counts = np.unique(sec // BLOCK_SECONDS, return_index=True, return_counts=True)
    return Blocks(
        np.add.reduceat(obs, first, axis=0),
        np.add.reduceat(predictions, first, axis=1).astype(np.float32),
        counts,
    )


def experiment_name(epoch):
    cfg = epoch.config
    if epoch.mode == "Mirror":
        rings = cfg.get("numberOfRings", 3)
        radius = cfg.get("hexRadius", cfg.get("spacing", 10))
        wrap = epoch.boundary_cm
        arena = f"wrap {wrap[0]:g}×{wrap[1]:g} cm" if wrap is not None else "open"
        spawn = cfg.get("mirrorSpawn") or {}
        grid = f" · grid {spawn['width']:g}×{spawn['depth']:g}" if "width" in spawn and "depth" in spawn else ""
        spacing = f" · radius {radius:g}" if rings and isinstance(radius, (int, float)) else ""
        return f"{rings} rings · {arena}{spacing}{grid}"
    if epoch.mode == "Swarm":
        count, speed = cfg.get("agentCount"), cfg.get("agentSpeed")
        protocol = "lead-in" if epoch.context[4] == "preStimulus" else "standalone"
        if count is not None and speed is not None:
            return f"{count:g} agents · {speed:g} cm/s · {protocol}"
        return f"{Path(epoch.context[3]).stem} · {protocol}"
    return "Unknown"


def condition_key(epoch, lead_in):
    settings = {k: v for k, v in epoch.config.items()
                if k not in {"comments", "description", "title", "configFile"}}
    settings["recorded_lead_in_s"] = lead_in
    digest = hashlib.sha256(json.dumps(settings, sort_keys=True).encode()).hexdigest()[:10]
    label = experiment_name(epoch)
    if lead_in is not None:
        label += f" · {lead_in:g}s lead-in"
    return label, digest


def bootstrap(runs, replicates, rng):
    run_samples = []
    observed_values = []
    coverage = []
    for blocks in runs.values():
        actual = np.concatenate([b.actual for b in blocks])
        expected = np.concatenate([b.expected for b in blocks], axis=1)
        counts = np.concatenate([b.counts for b in blocks])
        observed_values.append(actual.sum(axis=0) / counts.sum())
        coverage.append(counts.sum())
        index = rng.integers(len(counts), size=(replicates, len(counts)))
        weight = counts[index].sum(axis=1)
        actual_sample = actual[index].sum(axis=1) / weight[:, None]
        expected_sample = expected[np.arange(replicates)[:, None], index].sum(axis=1) / weight[:, None, None]
        run_samples.append(np.concatenate((actual_sample[:, None], expected_sample), axis=1))
    candidates = np.stack(run_samples, axis=1)
    run_choices = rng.integers(len(runs), size=(replicates, len(runs)))
    values = candidates[np.arange(replicates)[:, None], run_choices].mean(axis=1)
    return np.mean(observed_values, axis=0), values, int(sum(coverage))


def summarize_groups(groups, replicates, rng, level):
    rows, distributions = [], []
    for (day, mode, condition), runs in sorted(groups.items()):
        observed, samples, count = bootstrap(runs, replicates, rng)
        q05, median, q95 = np.quantile(samples, [.025, .5, .975], axis=0)
        paired_effect = samples[:, 0] - samples[:, 2]
        effect_low, effect_high = np.quantile(paired_effect, [.025, .975], axis=0)
        for col, metric in enumerate(METRICS):
            if count < 30:
                continue
            row = {
                "level": level, "day": day, "mode": mode, "experiment": condition,
                "metric": metric, "runs": len(runs), "focal_seconds": count,
                "observed": observed[col], "observed_low": q05[0, col], "observed_high": q95[0, col],
                "null_percentile": np.mean(samples[:, 2, col] <= observed[col]) * 100,
                "observed_minus_independent": observed[col] - median[2, col],
                "paired_effect_low": effect_low[col], "paired_effect_high": effect_high[col],
            }
            for index, name in enumerate(MODELS, start=1):
                prefix = name.lower()
                row[prefix] = median[index, col]
                row[prefix + "_low"] = q05[index, col]
                row[prefix + "_high"] = q95[index, col]
            rows.append(row)
            for i, sample in enumerate(samples[:, :, col]):
                distributions.append({
                    **{k: row[k] for k in ("level", "day", "mode", "experiment", "metric")},
                    "draw": i, "observed_bootstrap": sample[0],
                    **{name.lower(): sample[j] for j, name in enumerate(MODELS, start=1)},
                })
    return rows, distributions


def date_label(day):
    return datetime.strptime(day, "%Y%m%d").strftime("%d %b")


def distribution_plot(draws, panels, target, title, xlabel, height=2.1):
    if not panels:
        return
    from report import plt, clean_axes, save

    fig_height = sum(max(height, len(frame) * .44 + .65) for _, frame in panels)
    ratios = [max(height, len(frame) * .44 + .65) for _, frame in panels]
    fig, axes = plt.subplots(len(panels), 1, figsize=(10.7, fig_height + .7), sharex=True,
                             squeeze=False, layout="constrained", height_ratios=ratios)
    for (section, rows), axis in zip(panels, axes.flat):
        clean_axes(axis)
        axis.axvline(0, color="#b4becb", linewidth=1)
        axis.set_title(section, loc="left", fontsize=12, fontweight="semibold")
        for index, (_, row) in enumerate(rows.iterrows()):
            group = draws
            for key in ("level", "day", "mode", "experiment", "metric"):
                group = group[group[key] == row[key]]
            for offset, model, color in zip((.25, 0, -.25), MODELS, COLORS):
                key = model.lower()
                vals = group[key].to_numpy()
                if len(np.unique(vals)) >= 2:
                    violin = axis.violinplot(vals, positions=[index + offset], widths=.22,
                                             orientation="horizontal", showextrema=False)
                    for body in violin["bodies"]:
                        body.set_facecolor(color)
                        body.set_alpha(.34)
                        body.set_edgecolor("none")
                axis.hlines(index + offset, row[key+"_low"], row[key+"_high"], color=color, linewidth=1.6)
            axis.errorbar(row["observed"], index, xerr=[[max(0, row["observed"]-row["observed_low"])],
                          [max(0, row["observed_high"]-row["observed"])]],
                          fmt="D", color="#172334", markersize=4, linewidth=1.15, zorder=5)
        axis.set_yticks(range(len(rows)), [
            f"{r.experiment}  ({r.runs} run{'s' if r.runs != 1 else ''})"
            for r in rows.itertuples()
        ], fontsize=8.5)
        axis.invert_yaxis()
    axes[-1, 0].set_xlabel(xlabel)
    handles = [
        plt.Line2D([0], [0], color=c, linewidth=5, alpha=.65, label=m) for c, m in zip(COLORS, MODELS)
    ] + [plt.Line2D([0], [0], color="#172334", marker="D", label="Observed and 95% interval")]
    fig.legend(handles=handles, ncol=4, loc="outside lower center", frameon=False, fontsize=8.5)
    fig.suptitle(title, x=.02, ha="left", fontweight="bold", fontsize=15)
    save(fig, target)


def plot_pairs(pairs, output):
    if pairs.empty:
        return
    from report import plt, save

    days = sorted(pairs.day.unique())
    fig, axes = plt.subplots(1, len(days), figsize=(3.5 * len(days) + .8, 3.8),
                             squeeze=False, layout="constrained")
    supported = pairs[pairs.focal_seconds >= 30]
    if supported.empty:
        return
    scale = max(.035, float(supported.excess_vs_independent.abs().quantile(.97)))
    cmap = plt.get_cmap("RdBu_r").copy()
    cmap.set_bad("#eef1f5")
    for day, axis in zip(days, axes.flat):
        x = supported[supported.day == day]
        values = np.full((RIGS, RIGS), np.nan)
        values[x.focal_rig.to_numpy() - 1, x.peer_rig.to_numpy() - 1] = x.excess_vs_independent
        image = axis.imshow(values, cmap=cmap, vmin=-scale, vmax=scale)
        axis.set_title(date_label(day), fontweight="semibold")
        ticks = np.arange(0, RIGS, 3)
        axis.set_xticks(ticks, ticks + 1)
        axis.set_yticks(ticks, ticks + 1)
        axis.set_xlabel("Peer driving the avatar")
    axes[0, 0].set_ylabel("Focal rig")
    fig.colorbar(image, ax=axes.ravel(), shrink=.72, label="Observed minus independent approach cosine")
    fig.suptitle("Directed approach by rig pair", fontsize=15, fontweight="bold", x=.02, ha="left")
    save(fig, output / "directed_matrix.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", required=True, type=Path)
    parser.add_argument("--annotations", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--speed-cm-s", type=float, default=.5)
    parser.add_argument("--max-speed-cm-s", type=float, default=100)
    parser.add_argument("--gain", type=float, default=.35)
    parser.add_argument("--max-steer-deg", type=float, default=30)
    parser.add_argument("--replicates", type=int, default=299)
    parser.add_argument("--center-only", action="store_true")
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    run_files = sorted(p for p in args.cache.iterdir() if p.is_dir())
    groups = {key: defaultdict(lambda: defaultdict(list)) for key in ("experiment", "day", "distance")}
    pair_summaries = defaultdict(lambda: np.zeros(5))
    conditions = defaultdict(set)
    coverage = []
    rng = np.random.default_rng(SEED)
    for index, run in enumerate(run_files):
        epochs, _ = read_epochs(run, args.annotations / run.name, args.speed_cm_s, args.max_speed_cm_s)
        prior = None
        for epoch in epochs:
            if epoch.mode not in ("Swarm", "Mirror"):
                continue
            lead_in = None
            if (epoch.mode == "Mirror" and prior and prior.mode == "Swarm"
                    and prior.context[:3] == epoch.context[:3]):
                lead_in = (prior.config.get("durationSeconds") or round(prior.duration))
            prior = epoch
            condition, config_id = condition_key(epoch, lead_in)
            indexed_condition = condition + " | " + config_id
            result = simulate(epoch, args, rng)
            coverage.append({
                "day": epoch.day, "run": epoch.run, "epoch": epoch.number, "mode": epoch.mode,
                "experiment": indexed_condition, "config_id": config_id, "config_file": epoch.context[3],
                "expected_eligible": result is not None,
                "focal_seconds": 0 if result is None else len(result[0]),
                "recorded_seconds": epoch.duration,
            })
            if result is None:
                continue
            conditions[epoch.day, epoch.mode, condition].add(config_id)
            seconds, rigs, peers, distance, actual, predicted = result
            all_data = summarize_blocks(seconds, actual, predicted, np.ones(len(seconds), dtype=bool))
            groups["experiment"][epoch.day, epoch.mode, indexed_condition][epoch.run].append(all_data)
            groups["day"][epoch.day, epoch.mode, epoch.mode][epoch.run].append(all_data)
            if epoch.mode == "Mirror":
                for low, high in zip(DISTANCE_EDGES[:-1], DISTANCE_EDGES[1:]):
                    selected = (distance >= low) & (distance < high)
                    by_distance = summarize_blocks(seconds, actual, predicted, selected)
                    if by_distance:
                        label = f"{low}–{high:g} cm" if np.isfinite(high) else f"≥{low} cm"
                        groups["distance"][epoch.day, epoch.mode, label][epoch.run].append(by_distance)
                expected_cosine = predicted[:, :, :, 0].mean(axis=0)
                pairs = rigs * RIGS + peers
                stats = np.column_stack([
                    np.bincount(pairs, weights=actual[:, 0], minlength=RIGS**2),
                    *(np.bincount(pairs, weights=mode, minlength=RIGS**2) for mode in expected_cosine.T),
                    np.bincount(pairs, minlength=RIGS**2),
                ])
                for pair in np.flatnonzero(stats[:, 4]):
                    focal, peer = divmod(pair, RIGS)
                    pair_summaries[epoch.day, indexed_condition, focal+1, peer+1] += stats[pair]
        if (index + 1) % 10 == 0:
            print(f"Processed {index+1}/{len(run_files)} runs", flush=True)

    labels = {
        (day, mode, condition + " | " + key): condition if len(configs) == 1 else f"{condition} · setting {i + 1}"
        for (day, mode, condition), configs in conditions.items()
        for i, key in enumerate(sorted(configs))
    }
    coverage = pd.DataFrame(coverage)
    coverage["experiment"] = [
        labels.get((row.day, row.mode, row.experiment), row.experiment.split(" | ")[0])
        for row in coverage.itertuples()
    ]
    coverage.to_csv(args.output / "coverage.csv", index=False)
    groups["experiment"] = {
        (day, mode, labels[day, mode, condition]): runs
        for (day, mode, condition), runs in groups["experiment"].items()
    }
    detail, draws = [], []
    for level, by_group in groups.items():
        rows, samples = summarize_groups(by_group, args.replicates, rng, level)
        detail.extend(rows)
        draws.extend(samples)
    table, distributions = pd.DataFrame(detail), pd.DataFrame(draws)
    table.to_csv(args.output / "baseline_summary.csv", index=False)
    distributions.to_csv(args.output / "bootstrap_distributions.csv", index=False)
    pair_data = pd.DataFrame([
        {"day": day, "experiment": labels[day, "Mirror", exp], "focal_rig": focal, "peer_rig": peer,
         "observed_sum": value[0], "repulsion_sum": value[1], "independent_sum": value[2],
         "attraction_sum": value[3], "focal_seconds": int(value[4])}
        for (day, exp, focal, peer), value in sorted(pair_summaries.items())
    ])
    if not pair_data.empty:
        by_pair = pair_data.groupby(["day", "focal_rig", "peer_rig"], as_index=False)[
            ["observed_sum", "repulsion_sum", "independent_sum", "attraction_sum", "focal_seconds"]
        ].sum()
        for pairs in (pair_data, by_pair):
            for name in ("observed", "repulsion", "independent", "attraction"):
                pairs[name] = pairs[name + "_sum"] / pairs.focal_seconds
            pairs["excess_vs_independent"] = pairs.observed - pairs.independent
        pair_data.to_csv(args.output / "directed_pairs_by_experiment.csv", index=False)
        by_pair.to_csv(args.output / "directed_pairs_by_day.csv", index=False)
        plot_pairs(by_pair, args.output)

    if table.empty:
        return
    approach_label = "Mean approach cosine   ← away · toward →"
    for mode in ("Mirror", "Swarm"):
        selected = table[(table.level == "experiment") & (table["mode"] == mode)
                         & (table.metric == METRICS[0])]
        panels = [(date_label(day), frame.sort_values("experiment")) for day, frame in selected.groupby("day")]
        title = "Kannadi experiments · reconstructed peer avatars" if mode == "Mirror" else (
            "Swarm experiments · unseen peer rig control"
        )
        distribution_plot(distributions, panels, args.output / f"{mode.lower()}_by_experiment.png",
                          title, approach_label)
    selected = table[(table.level == "experiment") & (table["mode"] == "Mirror") & (table.metric == METRICS[1])]
    panels = [(date_label(day), frame.sort_values("experiment")) for day, frame in selected.groupby("day")]
    distribution_plot(distributions, panels, args.output / "mirror_closing_by_experiment.png",
                      "Kannadi experiments · gap closure", "Mean closing rate (cm/s)   ← separating · closing →")
    for metric, file, label in [
        (METRICS[0], "approach_by_day.png", approach_label),
        (METRICS[1], "closing_by_day.png", "Mean closing rate (cm/s)   ← separating · closing →"),
    ]:
        selected = table[(table.level == "day") & (table.metric == metric)]
        panels = [(date_label(day), frame) for day, frame in selected.groupby("day")]
        distribution_plot(distributions, panels, args.output / file,
                          ("Approach" if metric == METRICS[0] else "Gap closure") + " by recording day", label,
                          height=1.25)
    selected = table[(table.level == "distance") & (table.metric == METRICS[0])]
    order = {"0–5 cm": 0, "5–15 cm": 1, "15–30 cm": 2, "30–60 cm": 3, "≥60 cm": 4}
    panels = [(date_label(day), frame.sort_values("experiment", key=lambda c: c.map(order)))
              for day, frame in selected.groupby("day")]
    distribution_plot(distributions, panels, args.output / "mirror_by_distance.png",
                      "Kannadi · approach by starting avatar distance", approach_label)
    print(table[(table.level == "day")].round(4).to_string(index=False), flush=True)


if __name__ == "__main__":
    main()
