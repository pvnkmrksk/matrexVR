"""Publish tables and figures for the Kannadi interaction analysis."""

import argparse
from collections import defaultdict
from datetime import datetime
from pathlib import Path
import warnings

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.lines import Line2D
import numpy as np
import pandas as pd

from analyze import METRICS, PAIR_METRICS, PAIRS, PLOT_BIN_SECONDS, RIGS, SEED, divide, mean


LABELS = {
    "heading_cosine": "All-pair heading cosine",
    "nearest_heading_cosine": "Nearest-center heading cosine",
    "polarization": "Heading polarization",
    "velocity_cosine": "All-pair velocity cosine",
    "nearest_distance_cm": "Nearest-center distance (cm)",
    "speed_synchrony": "Speed synchrony",
    "turn_synchrony": "Turn-rate synchrony",
}
COLORS = {"Swarm": "#b55822", "Mirror": "#125aa0", "Mixed": "#126b65", "Unknown": "#777777"}
CONDITION_NAMES = {"Mirror": "Kannadi peer avatars", "Mirror minus Swarm": "Kannadi vs Swarm"}
NULL = "#9caabd"
PLOT_METRICS = (
    "heading_cosine", "nearest_heading_cosine", "polarization",
    "velocity_cosine", "nearest_distance_cm", "speed_synchrony", "turn_synchrony",
)


def quantile(values, q, axis=0):
    with warnings.catch_warnings():
        warnings.filterwarnings("ignore", "All-NaN slice encountered", RuntimeWarning)
        return np.nanquantile(values, q, axis=axis)


def by_day(runs):
    days = defaultdict(list)
    for run, values in sorted(runs.items()):
        days[run[:8]].append(values)
    return [np.stack(values) for values in days.values()]


def balanced(runs):
    return mean(np.stack([mean(day) for day in by_day(runs)]))


def cluster_interval(runs, replicates=2000):
    if len(runs) < 2:
        shape = next(iter(runs.values())).shape
        return np.full((2, *shape), np.nan)
    days = by_day(runs)
    rng = np.random.default_rng(SEED)
    values = []
    for _ in range(replicates):
        resampled = []
        for day_index in rng.integers(len(days), size=len(days)):
            day = days[day_index]
            resampled.append(mean(day[rng.integers(len(day), size=len(day))]))
        values.append(mean(np.stack(resampled)))
    return quantile(np.stack(values), [0.025, 0.975])


def null_results(draws):
    actual, null = draws[0], draws[1:]
    center = mean(null)
    effect = actual - center
    absolute = np.abs(null - center)
    count = np.isfinite(null).sum(axis=0)
    rank = (absolute >= np.abs(effect)).sum(axis=0)
    p = divide(rank + 1, count + 1)
    p = np.where(np.isfinite(effect) & (count >= min(19, len(null))), p, np.nan)
    bands = quantile(null, [0.025, 0.975])
    return actual, center, effect, bands[0], bands[1], p


def bh(p_values):
    values = np.asarray(p_values, dtype=float)
    finite = np.flatnonzero(np.isfinite(values))
    order = finite[np.argsort(values[finite])]
    ranked = values[order] * len(order) / np.arange(1, len(order) + 1)
    answer = np.full(values.shape, np.nan)
    answer[order] = np.minimum(1, np.minimum.accumulate(ranked[::-1])[::-1])
    return answer


def matched_run_contrasts(paired):
    trials = defaultdict(list)
    for run, epoch, side in paired:
        if side != 1 or (run, epoch, -1) not in paired:
            continue
        pre, pre_counts = paired[(run, epoch, -1)]
        post, post_counts = paired[(run, epoch, 1)]
        post_minus_pre = divide(post, post_counts) - divide(pre, pre_counts)
        eligible = (pre_counts[0] >= 10) & (post_counts[0] >= 10)
        post_minus_pre[:, ~eligible] = np.nan
        if eligible.any():
            trials[run].append(post_minus_pre)
    return {run: mean(np.stack(values)) for run, values in trials.items()}, trials


def group_table(group, partner, paired):
    comparisons = defaultdict(dict)
    for (run, mode), (sums, counts) in group.items():
        comparisons[mode][run] = divide(sums, counts)
    paired_runs, trials = matched_run_contrasts(paired)
    if paired_runs:
        comparisons["Paired Swarm to Mirror"] = paired_runs
    records = []
    for condition, runs in comparisons.items():
        dates = sorted({run[:8] for run in runs})
        slices = [("All", runs)] + [(day, {r: v for r, v in runs.items() if r[:8] == day}) for day in dates]
        for date, selected in slices:
            values = null_results(balanced(selected))
            effects = {r: v[0] - mean(v[1:]) for r, v in selected.items()}
            limits = cluster_interval(effects)
            matched = {r: divide(*partner[(r, condition)]) for r in selected if (r, condition) in partner}
            partner_effects = {r: mean(v) for r, v in matched.items()}
            partner_effect = balanced(partner_effects) if matched else None
            partner_limits = cluster_interval(partner_effects) if matched else None
            for column, metric in enumerate(METRICS):
                support = [r for r, v in effects.items() if np.isfinite(v[column])]
                records.append({
                    "day": date, "comparison": condition, "metric": metric,
                    "runs": len(support), "days": len({r[:8] for r in support}),
                    "paired_switches": (
                        sum(np.isfinite(v[0, column]) for r in support for v in trials[r])
                        if condition == "Paired Swarm to Mirror" else None
                    ),
                    "observed": values[0][column], "null_mean": values[1][column],
                    "excess_vs_null": values[2][column], "null_2.5%": values[3][column],
                    "null_97.5%": values[4][column], "randomization_p": values[5][column],
                    "bootstrap_excess_2.5%": limits[0, column], "bootstrap_excess_97.5%": limits[1, column],
                    "excess_vs_cross_trial": partner_effect[column] if matched else None,
                    "bootstrap_cross_trial_2.5%": partner_limits[0, column] if matched else None,
                    "bootstrap_cross_trial_97.5%": partner_limits[1, column] if matched else None,
                    "cross_trial_runs": sum(np.isfinite(v[:, column]).any() for v in matched.values()),
                })
    result = pd.DataFrame(records)
    result["randomization_q"] = result.groupby("day")["randomization_p"].transform(bh)
    return result


def pair_table(pairwise, paired_rigs):
    records = []
    comparisons = defaultdict(dict)
    availability = defaultdict(dict)
    for (run, mode), (sums, counts) in pairwise.items():
        comparisons[mode][run] = divide(sums, counts)
        availability[mode][run] = counts[0]
    contrasts, _ = matched_run_contrasts(paired_rigs)
    comparisons["Mirror minus Swarm"] = contrasts
    for run in contrasts:
        counts = np.zeros((len(PAIR_METRICS), len(PAIRS[0])))
        for key in paired_rigs:
            trial_run, epoch, side = key
            pre = (run, epoch, -1)
            if trial_run == run and side == 1 and pre in paired_rigs:
                common = np.minimum(paired_rigs[key][1][0], paired_rigs[pre][1][0])
                counts += np.where(common >= 10, common, 0)
        availability["Mirror minus Swarm"][run] = counts
    for condition, runs in comparisons.items():
        if not runs:
            continue
        dates = sorted({r[:8] for r in runs})
        subsets = [("All", runs)] + [(day, {r: v for r, v in runs.items() if r[:8] == day}) for day in dates]
        for day, selected in subsets:
            seconds = sum(availability[condition][run] for run in selected)
            supported = seconds >= 30
            number_runs = sum(np.isfinite(v[0]) for v in selected.values())
            estimate = null_results(np.where(supported[None], balanced(selected), np.nan))
            limits = cluster_interval({r: v[0] - mean(v[1:]) for r, v in selected.items()})
            for metric_index, metric in enumerate(PAIR_METRICS):
                for pair_index, (a, b) in enumerate(zip(*PAIRS)):
                    observed, null, effect, low, high, p = [v[metric_index, pair_index] for v in estimate]
                    records.append({
                        "day": day, "condition": condition, "metric": metric, "rig_i": a + 1, "rig_j": b + 1,
                        "runs": number_runs[metric_index, pair_index],
                        "overlap_seconds": seconds[metric_index, pair_index], "observed": observed,
                        "null_mean": null, "excess_vs_null": effect, "null_2.5%": low, "null_97.5%": high,
                        "bootstrap_excess_2.5%": limits[0, metric_index, pair_index] if np.isfinite(effect) else None,
                        "bootstrap_excess_97.5%": limits[1, metric_index, pair_index] if np.isfinite(effect) else None,
                        "randomization_p": p,
                    })
    result = pd.DataFrame(records)
    result["randomization_q"] = result.groupby(["day", "condition"])["randomization_p"].transform(bh)
    return result


def curve_fields(draws):
    lower, upper = quantile(draws[1:], [0.025, 0.975])
    return draws[0], mean(draws[1:]), lower, upper


def timeline_table(timeline):
    for epoch, seconds, draws, active in timeline:
        for i, second in enumerate(seconds):
            fields = curve_fields(draws[:, i])
            for column, metric in enumerate(METRICS):
                yield {
                    "day": epoch.day, "run": epoch.run, "epoch": epoch.number, "mode": epoch.mode,
                    "run_elapsed_s": epoch.start + second, "epoch_elapsed_s": second, "metric": metric,
                    "observed": fields[0][column], "null_mean": fields[1][column],
                    "null_low": fields[2][column], "null_high": fields[3][column],
                    "mean_moving_rigs": np.mean(active[second:second + PLOT_BIN_SECONDS]),
                }


def swap_table(swap_time):
    values = defaultdict(lambda: defaultdict(list))
    for epoch, slot, curves in swap_time:
        values[("All switches", slot)][epoch.run].append(curves)
    long_runs = {
        (epoch.run, epoch.context[:3]) for epoch, slot, _ in swap_time
        if slot <= -30 and epoch.mode == "Swarm"
    }
    for epoch, slot, curves in swap_time:
        if (epoch.run, epoch.context[:3]) in long_runs:
            values[("Long lead-in (matched trials)", slot)][epoch.run].append(curves)
    for (cohort, slot), runs in sorted(values.items()):
        run_draws, observed = {}, {}
        for run, curves in runs.items():
            stacked = np.stack(curves)
            observed[run] = stacked[:, 0]
            supported = np.isfinite(stacked[:, 0]) & np.isfinite(stacked[:, 1:]).any(axis=1)
            run_draws[run] = mean(np.where(supported[:, None, :], stacked, np.nan))
        fields = curve_fields(balanced(run_draws))
        all_observed = balanced({r: mean(v) for r, v in observed.items()})
        for column, metric in enumerate(METRICS):
            yield {
                "cohort": cohort, "seconds_from_switch": slot, "metric": metric,
                "observed": fields[0][column], "observed_all": all_observed[column],
                "null_mean": fields[1][column], "null_low": fields[2][column], "null_high": fields[3][column],
                "runs": sum(np.isfinite(v[0, column]) for v in run_draws.values()),
                "runs_observed": sum(np.isfinite(v[:, column]).any() for v in observed.values()),
            }


def clean_axes(axis):
    axis.spines[["top", "right"]].set_visible(False)
    axis.grid(axis="y", color="#e5e9ef", linewidth=0.7)
    axis.set_axisbelow(True)


def save(fig, target):
    fig.savefig(target, dpi=185, bbox_inches="tight", facecolor="white")
    plt.close(fig)


def plot_swap(table, output):
    selected = table[table["cohort"] == "Long lead-in (matched trials)"]
    if selected.empty:
        selected = table[table["cohort"] == "All switches"]
    if selected.empty:
        return
    fig, axes = plt.subplots(4, 2, sharex=True, figsize=(12, 11), layout="constrained")
    for metric, axis in zip(PLOT_METRICS, axes.flat):
        series = selected[selected["metric"] == metric].sort_values("seconds_from_switch")
        for mode, segment in (("Swarm", series[series["seconds_from_switch"] < 0]),
                              ("Mirror", series[series["seconds_from_switch"] >= 0])):
            x = segment["seconds_from_switch"].to_numpy() + PLOT_BIN_SECONDS / 2
            axis.fill_between(x, segment["null_low"], segment["null_high"], color=NULL, alpha=.30, linewidth=0)
            axis.plot(x, segment["null_mean"], color="#66768c", linestyle="--", linewidth=1)
            axis.plot(x, segment["observed"], "o-", color=COLORS[mode], linewidth=1.6, markersize=2.5)
        axis.axvline(0, color="#253348", alpha=.55, linewidth=1)
        axis.set_title(LABELS[metric], loc="left", fontsize=11, fontweight="semibold")
        clean_axes(axis)
    support = selected[selected["metric"] == "heading_cosine"].sort_values("seconds_from_switch")
    axis = axes[-1, -1]
    for mode, segment in (("Swarm", support[support["seconds_from_switch"] < 0]),
                          ("Mirror", support[support["seconds_from_switch"] >= 0])):
        axis.step(segment["seconds_from_switch"] + PLOT_BIN_SECONDS / 2, segment["runs"],
                  where="mid", color=COLORS[mode], linewidth=1.6)
    axis.axvline(0, color="#253348", alpha=.55, linewidth=1)
    axis.set_ylim(bottom=0)
    axis.set_title("Runs contributing to heading cosine", loc="left", fontsize=11, fontweight="semibold")
    clean_axes(axis)
    for axis in axes[-1, :]:
        axis.set_xlabel("Seconds from switch to Kannadi peer avatars")
    fig.suptitle("Tracking coordination before and after the switch", x=.025, ha="left",
                 fontsize=17, fontweight="bold")
    axes[0, 0].legend(
        handles=[Line2D([0], [0], color=COLORS[m], label=CONDITION_NAMES.get(m, m)) for m in ("Swarm", "Mirror")] +
        [Line2D([0], [0], color="#66768c", linestyle="--", label="Shifted null (95% band)")],
        loc="best", frameon=False, fontsize=8,
    )
    save(fig, output / "switch_aligned.png")


def plot_days(table, output):
    fields = (*PLOT_METRICS[:3], "speed_synchrony", "mean_moving_rigs")
    present = table[(table["metric"] == "heading_cosine") & table["observed"].notna()]
    days = sorted(present["day"].unique())
    if not days:
        return
    missing = sorted(set(table["day"]) - set(days))
    fig, axes = plt.subplots(len(days), len(fields), figsize=(15, 2.0 * len(days) + .4),
                             squeeze=False, layout="constrained")
    for row, day in enumerate(days):
        day_data = table[table["day"] == day]
        per_run = day_data.groupby("run")["run_elapsed_s"].max()
        offsets = (per_run + PLOT_BIN_SECONDS).cumsum().shift(fill_value=0)
        duration = ((per_run + PLOT_BIN_SECONDS).sum()) / 60
        for col, metric in enumerate(fields):
            axis = axes[row, col]
            clean_axes(axis)
            axis.set_xlim(0, max(duration, .2))
            if row == 0:
                title = LABELS.get(metric, "Moving rigs")
                axis.set_title(title, fontsize=10, fontweight="semibold")
            if col == 0:
                axis.set_ylabel(datetime.strptime(day, "%Y%m%d").strftime("%d %b"), fontsize=9)
            if row == len(days) - 1:
                axis.set_xlabel("Recorded minutes", fontsize=9)
            subset = day_data[day_data["metric"] == (metric if metric in METRICS else METRICS[0])]
            for (run, _), segment in subset.groupby(["run", "epoch"], sort=False):
                x = (segment["run_elapsed_s"].to_numpy() + offsets[run] + PLOT_BIN_SECONDS / 2) / 60
                mode = segment["mode"].iloc[0]
                if metric in METRICS:
                    axis.fill_between(x, segment["null_low"], segment["null_high"],
                                      color=NULL, alpha=.38, linewidth=0)
                    axis.plot(x, segment["null_mean"], "--", color="#7f8ea5", linewidth=.7)
                    y = segment["observed"]
                else:
                    y = segment["mean_moving_rigs"]
                    axis.set_ylim(-.3, 16.3)
                axis.plot(x, y, ".-", markersize=1.7, color=COLORS[mode], linewidth=.53)
            if metric in METRICS and metric != "speed_synchrony":
                axis.set_ylim((-.04, 1.04) if metric == "polarization" else (-1.04, 1.04))
            for x in offsets.iloc[1:] / 60:
                axis.axvline(x, color="#dce1e9", linewidth=.6, zorder=0)
    title = "Coordination by recording day"
    if missing:
        missing_labels = ", ".join(datetime.strptime(day, "%Y%m%d").strftime("%d %b") for day in missing)
        title += f"\nNo moving rig pairs on {missing_labels}"
    fig.suptitle(title, x=.02, ha="left", fontsize=15, fontweight="bold")
    axes[0, -1].legend(
        handles=[Line2D([0], [0], color=COLORS[m], label=CONDITION_NAMES.get(m, m)) for m in ("Swarm", "Mirror")] +
        [Line2D([0], [0], color="#66768c", linestyle="--", label="Shifted null")],
        loc="upper left", frameon=False, fontsize=7,
    )
    save(fig, output / "by_day.png")


def plot_matrix(table, output):
    metrics = ["heading_cosine", "velocity_cosine", "speed_synchrony", "turn_synchrony"]
    modes = ["Swarm", "Mirror", "Mirror minus Swarm"]
    selected = table[table["day"] == "All"]
    fig, axes = plt.subplots(len(metrics), len(modes), figsize=(11, 12.5), layout="constrained")
    cmap = matplotlib.colormaps["RdBu_r"].copy()
    cmap.set_bad("#eef1f5")
    for row, metric in enumerate(metrics):
        per_metric = selected[selected["metric"] == metric]
        effects = per_metric["excess_vs_null"]
        scale = max(.035, float(effects.abs().quantile(.97))) if effects.notna().any() else .1
        for col, mode in enumerate(modes):
            axis = axes[row, col]
            matches = per_metric[per_metric["condition"] == mode]
            matrix = np.full((RIGS, RIGS), np.nan)
            i = matches["rig_i"].to_numpy(dtype=int) - 1
            j = matches["rig_j"].to_numpy(dtype=int) - 1
            matrix[i, j] = matrix[j, i] = matches["excess_vs_null"].to_numpy()
            image = axis.imshow(matrix, vmin=-scale, vmax=scale, cmap=cmap)
            if row == 0:
                axis.set_title(CONDITION_NAMES.get(mode, mode), fontsize=11, fontweight="semibold")
            if col == 0:
                axis.set_ylabel(LABELS[metric], fontsize=9)
            marks = np.arange(0, RIGS, 3)
            axis.set_xticks(marks, marks + 1, fontsize=7)
            axis.set_yticks(marks, marks + 1, fontsize=7)
            axis.tick_params(length=0)
            axis.spines[:].set_visible(False)
        fig.colorbar(image, ax=axes[row, :], shrink=.7, aspect=24).ax.tick_params(labelsize=8)
    fig.suptitle("Pairwise rig interaction above the time-shift baseline",
                 fontsize=15, fontweight="bold", x=.03, ha="left")
    save(fig, output / "interaction_matrix.png")


def deliver(args, group, pairwise, partner, paired, paired_rigs, timeline, swap_time):
    output = args.output
    groups = group_table(group, partner, paired)
    groups.to_csv(output / "bootstrap_comparisons.csv", index=False)
    pairs = pair_table(pairwise, paired_rigs)
    pairs.to_csv(output / "interaction_matrix.csv", index=False)
    times = pd.DataFrame.from_records(timeline_table(timeline))
    times.to_csv(output / "timeline.csv", index=False)
    switches = pd.DataFrame.from_records(swap_table(swap_time))
    switches.to_csv(output / "switch_timeline.csv", index=False)
    plot_matrix(pairs, output)
    plot_days(times, output)
    plot_swap(switches, output)
    print(groups.loc[groups["day"] == "All"].to_string(index=False), flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Redraw figures from existing analysis tables.")
    parser.add_argument("output", type=Path)
    directory = parser.parse_args().output
    plot_matrix(pd.read_csv(directory / "interaction_matrix.csv", dtype={"day": str}), directory)
    plot_days(pd.read_csv(directory / "timeline.csv", dtype={"day": str}), directory)
    plot_swap(pd.read_csv(directory / "switch_timeline.csv"), directory)
