"""Compare recorded Kannadi groups with tracks assembled from separate trials."""

import argparse
from datetime import datetime
import json
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import matplotlib.pyplot as plt
import numpy as np

from analyze import minimum_image
from avatar_encounters import arena_boundary, prepare_seconds, write_csv
from peer_response_review import swarm_positions
from peer_responses import read_catalog, recorded_poses, select_blocks
from radial_baselines import wrap_position
from replay_web import VIRTUAL_MEANS, VIRTUAL_MEDIANS, VIRTUAL_PLOT, VIRTUAL_TRACES
from virtual_kannadi_traces import plot_individual_traces, plot_trace_summaries


TARGETS = (("avatars", "Nearest peer avatar"), ("centers", "Nearest tracked animal"))
TRACE_REDUCTIONS = (("median", np.nanmedian), ("mean", np.nanmean))


def assign_groups(trials, rigs, draws, rng):
    """Reuse each track once per draw, with one track per rig and distinct donor trials."""
    donors = np.empty((draws, trials, rigs), dtype=int)
    for draw in donors:
        slots = rng.choice(trials, rigs, replace=False)
        draw[:] = rng.permutation(trials)[(np.arange(trials)[:, None] + slots) % trials]
    return donors


def pair_distances(positions, fresh, geometry, offsets, peers=None):
    count, seconds, _ = positions.shape
    bounds = arena_boundary(geometry)
    peer_positions, peer_fresh = peers if peers is not None else (positions, fresh)
    copies = wrap_position(peer_positions[:, :, None] + offsets, bounds)
    gaps = np.empty((count, count, seconds), dtype=np.float32)
    for focal, point in enumerate(positions):
        delta = copies - point[:, None]
        if geometry["seamless"]:
            delta = minimum_image(delta, bounds)
        gap = np.sqrt(np.min(np.sum(np.square(delta), axis=-1), axis=-1))
        gaps[focal] = np.where(peer_fresh & fresh[focal], gap, np.inf)
        gaps[focal, focal] = np.inf
    return gaps


def group_nearest(distances, groups):
    nearest = distances[groups[..., :, None], groups[..., None, :]].min(axis=-2)
    return np.where(np.isfinite(nearest), nearest, np.nan)


def summarize(nearest, windows):
    # One median per group, then one median over the same number of groups in every draw.
    group_medians = {name: np.nanmedian(nearest[..., index], axis=(-2, -1)) for name, index in windows.items()}
    curves = np.nanmedian(np.nanmedian(nearest, axis=-2), axis=-2)
    return group_medians, curves


def match_focal_tracks(group_values, track_ids):
    """Return virtual distances in original trial and rig order for every set."""
    by_track = np.empty_like(group_values)
    rig_count = track_ids.shape[-1]
    by_track[np.arange(len(track_ids))[:, None, None], track_ids // rig_count, np.arange(rig_count)] = group_values
    return by_track


def signed_rank(differences):
    """Sum signed absolute ranks, averaging ties and dropping zero differences."""
    magnitude = np.abs(differences)
    x, y = magnitude[..., :, None], magnitude[..., None, :]
    nonzero = y > 0
    lesser = ((x > y) & nonzero).sum(axis=-1)
    tied = ((x == y) & nonzero).sum(axis=-1)
    return (np.sign(differences) * (lesser + (tied + 1) / 2)).sum(axis=-1)


def two_sided_p(null, observed):
    below, above = (null <= observed).sum(), (null >= observed).sum()
    return min(1., 2 * (1 + min(below, above)) / (len(null) + 1))


def adjust_holm(results):
    running = 0.
    for remaining, result in zip(range(len(results), 0, -1), sorted(results, key=lambda row: row["p"])):
        running = max(running, min(1., remaining * result["p"]))
        result["p_adjusted"] = running


def paired_regrouping_test(distances, donors, recorded, reference, times):
    """Calibrate the animal-level signed ranks using intact, jointly reassigned tracks."""
    rigs = recorded.shape[1]
    groups = donors * rigs + np.arange(rigs)
    windows = {"whole": slice(None), "after_10_s": times >= 10}
    tests = {}
    for window, index in windows.items():
        tests[window] = {}
        for label, reduce in TRACE_REDUCTIONS:
            baseline = reduce(reference[..., index], axis=-1)
            paired = reduce(recorded[..., index], axis=-1) - baseline
            by_animal = np.median(paired, axis=0)
            tests[window][label] = dict(baseline=baseline, observed=signed_rank(by_animal),
                                        by_animal=by_animal, null=np.empty(len(groups)))
    close_null = np.empty(len(groups))
    close_recorded = (recorded <= 5).sum() / np.isfinite(recorded).sum()
    for start in range(0, len(groups), 4):
        batch = groups[start:start+4]
        aligned = match_focal_tracks(group_nearest(distances, batch), batch)
        aligned[:, ~np.isfinite(reference)] = np.nan
        interval = slice(start, start+len(batch))
        for window, index in windows.items():
            for label, reduce in TRACE_REDUCTIONS:
                result = tests[window][label]
                paired = reduce(aligned[..., index], axis=-1) - result["baseline"]
                result["null"][interval] = signed_rank(np.median(paired, axis=1))
        close_null[interval] = (aligned <= 5).sum(axis=(1, 2, 3)) / np.isfinite(aligned).sum(axis=(1, 2, 3))

    for results in tests.values():
        for result in results.values():
            result["p"] = two_sided_p(result["null"], result["observed"])
        adjust_holm(list(results.values()))
    close = dict(recorded_pct=float(close_recorded*100), virtual_pct=float(np.median(close_null)*100),
                 virtual_middle_95_pct=(np.quantile(close_null, [.025, .975])*100).tolist())
    return tests, close


def compute(directory, blocks, hz, donors, test_donors):
    geometry = blocks[0]
    samples = [prepare_seconds(recorded_poses(directory, block), block, geometry, hz) for block in blocks]
    seconds = min(len(item["pos"]) for item in samples)
    # Omit the first cache bin, which can still partially contain the previous stage.
    times = np.arange(1, seconds)
    pos = np.stack([item["pos"][times] for item in samples]).swapaxes(1, 2)
    fresh = np.stack([item["fresh"][times] for item in samples]).swapaxes(1, 2)
    count, rigs, duration, _ = pos.shape
    coordinates = pos.reshape(count*rigs, duration, 2).astype(np.float32)
    available = fresh.reshape(count*rigs, duration)
    windows = {"whole": np.ones(duration, dtype=bool), "after_10_s": times >= 10}
    complete = available.all(axis=0)
    if complete.any():
        windows["all_tracks_fresh"] = complete
    observed = np.arange(count*rigs).reshape(1, count, rigs)
    virtual = donors * rigs + np.arange(rigs)
    offsets = np.asarray(geometry["offsets"], dtype=np.float32)
    outcomes = {}
    for key, _ in TARGETS:
        gaps = pair_distances(coordinates, available, geometry, offsets if key == "avatars" else offsets[:1] * 0)
        recorded_nearest = group_nearest(gaps, observed)
        real_groups, real_curve = summarize(recorded_nearest, windows)
        draw_groups = {name: [] for name in windows}
        draw_curves = []
        focal_draws = []
        trace_draws = np.empty((len(virtual), count, rigs, duration), dtype=np.float32) if key == "avatars" else None
        for start in range(0, len(virtual), 4):
            batch = virtual[start:start+4]
            nearest = group_nearest(gaps, batch)
            groups, curves = summarize(nearest, windows)
            for name in windows:
                draw_groups[name].append(np.median(groups[name], axis=1))
            draw_curves.append(curves)
            focal_draws.append(match_focal_tracks(np.nanmedian(nearest, axis=-1), batch))
            if trace_draws is not None:
                trace_draws[start:start+len(batch)] = match_focal_tracks(nearest, batch)
        focal_intervals = np.quantile(np.concatenate(focal_draws), [.025, .5, .975], axis=0)
        outcomes[key] = dict(real_groups=real_groups, real_curve=real_curve[0],
                             virtual={name: np.concatenate(parts) for name, parts in draw_groups.items()},
                             virtual_curves=np.concatenate(draw_curves),
                             recorded_focal=np.nanmedian(recorded_nearest[0], axis=-1),
                             virtual_focal=focal_intervals[1], virtual_focal_95=focal_intervals[[0, 2]])
        if trace_draws is not None:
            recorded_trace = recorded_nearest[0]
            supported = np.isfinite(recorded_trace) & np.isfinite(trace_draws).any(axis=0)
            virtual_trace = np.full_like(recorded_trace, np.nan)
            virtual_trace[supported] = np.nanmedian(trace_draws[:, supported], axis=0, overwrite_input=True)
            outcomes[key].update(recorded_trace=np.where(supported, recorded_trace, np.nan), virtual_trace=virtual_trace)
            del trace_draws
            tests, close = paired_regrouping_test(gaps, test_donors, outcomes[key]["recorded_trace"], virtual_trace, times)
            outcomes[key].update(trace_tests=tests, close_seconds=close)
    return times, windows, outcomes


def plot_run_overview(path, run, times, outcomes, trials, rigs, draws):
    fig, axes = plt.subplots(2, 2, figsize=(10.7, 7.6), dpi=165)
    fig.subplots_adjust(left=.095, right=.97, top=.78, bottom=.15, wspace=.28, hspace=.66)
    when = datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    fig.text(.09, .945, "Recorded Kannadi groups vs. mixed-trial virtual groups",
             color="#182c3d", fontsize=17, fontweight="bold")
    fig.text(.09, .898, f"{when}  ·  {trials} recorded groups  ·  {rigs} tracks per group  ·  one-second samples",
             color="#466071", fontsize=10)
    fig.text(.09, .862, "Every virtual group has one track per rig, each from a different Kannadi trial.",
             color="#466071", fontsize=10)
    for column, (key, name) in enumerate(TARGETS):
        xax, ax = axes[:, column]
        result = outcomes[key]
        lower, center, upper = np.quantile(result["virtual_curves"], [.025, .5, .975], axis=0)
        xax.set_title(name + " over time", fontsize=11, loc="left", fontweight="bold", color="#182c3d")
        xax.fill_between(times, lower, upper, color="#496e98", alpha=.17, label="Middle 95% of virtual sets")
        xax.plot(times, center, color="#496e98", lw=1.2, label="Virtual sets")
        xax.plot(times, result["real_curve"], color="#08786c", lw=1.6, label="Recorded groups")
        xax.set_xlabel("Seconds into Kannadi stimulus", color="#466071", fontsize=9)
        xax.set_ylabel("Distance (cm)", color="#466071", fontsize=9)
        xax.set_xlim(times[0], times[-1])
        if column == 0:
            xax.legend(frameon=False, loc="upper right", fontsize=8)
        ax.set_title(name + " across a full run", fontsize=11, loc="left", fontweight="bold", color="#182c3d")
        virtual = result["virtual"]["whole"]
        actual = np.median(result["real_groups"]["whole"][0])
        if np.ptp(virtual):
            violin = ax.violinplot(virtual, positions=[1], widths=.55, showextrema=False)
            violin["bodies"][0].set(facecolor="#496e98", edgecolor="none", alpha=.28)
        ax.scatter([0], [actual], s=41, color="#08786c", zorder=4)
        ax.hlines(np.median(virtual), .72, 1.28, color="#496e98", linewidth=1.7)
        ax.set_xlim(-.48, 1.53)
        ax.set_xticks([0, 1], ["Recorded run", "Virtual sets"])
        ax.set_ylabel("Median distance (cm)", color="#466071", fontsize=9)
        fig.canvas.draw()
        ax.scatter(swarm_positions(ax, virtual, 1, clearance=6, max_steps=24), sorted(virtual),
                   s=6, color="#496e98", alpha=.48, edgecolor="none", zorder=4)
        for panel in (xax, ax):
            panel.tick_params(colors="#466071", length=0, pad=5, labelsize=9)
            panel.spines[:].set_visible(False)
            panel.set_axisbelow(True)
            panel.grid(axis="y", color="#dce6e9", linewidth=.7)
    fig.text(.09, .076, f"Bottom dots are medians across {trials} groups. Each blue dot is one virtual set, formed by reassigning the same tracks.",
             color="#466071", fontsize=9)
    fig.text(.09, .048, f"{draws:,} virtual sets use the same arena wrapping, avatar offsets and elapsed times as the recorded groups.",
             color="#466071", fontsize=9)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def plot_focal_tracks(path, run, trials, result, draws):
    recorded, virtual = result["recorded_focal"], result["virtual_focal"]
    columns = 10
    bands = (len(trials) + columns - 1) // columns
    fig, axes = plt.subplots(bands, 1, figsize=(12, 2.85*bands + 1.65), dpi=165, squeeze=False, sharey=True)
    fig.subplots_adjust(left=.085, right=.97, top=.80, bottom=.15, hspace=.36)
    when = datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    fig.text(.085, .940, "Nearest-avatar distance for every animal in every trial",
             color="#182c3d", fontsize=18, fontweight="bold")
    fig.text(.085, .895, f"{when}  ·  {len(trials)} trials × {recorded.shape[1]} tracks  ·  one-second samples",
             color="#466071", fontsize=10)
    colors = ("#08786c", "#496e98")
    limits = np.array([recorded.min(), virtual.min()]).min(), np.array([recorded.max(), virtual.max()]).max()
    pad = max(.15, .06 * (limits[1] - limits[0]))
    for band, ax in enumerate(axes[:, 0]):
        start = band * columns
        stop = min(start + columns, len(trials))
        xs = np.arange(stop-start)
        ax.set_xlim(-.52, columns-.48)
        ax.set_ylim(limits[0] - pad, limits[1] + pad)
        ax.set_ylabel("Median nearest-avatar\ndistance (cm)", color="#466071", fontsize=9)
        ax.set_xticks(xs, [f"Trial {trial}" for trial in trials[start:stop]])
        ax.tick_params(colors="#466071", length=0, pad=6, labelsize=9)
        ax.spines[:].set_visible(False)
        ax.set_axisbelow(True)
        ax.grid(axis="y", color="#dce6e9", linewidth=.7)
        for x in xs[1:]:
            ax.axvline(x-.5, color="#ecf0f3", lw=.7)
        fig.canvas.draw()
        for x in xs:
            pair_values = (recorded[start+x], virtual[start+x])
            pair_centers = (x-.205, x+.205)
            point_locations = []
            for center, values, color in zip(pair_centers, pair_values, colors):
                if np.ptp(values):
                    violin = ax.violinplot(values, positions=[center], widths=.32, showextrema=False)
                    violin["bodies"][0].set(facecolor=color, edgecolor="none", alpha=.22)
                position = np.empty(len(values))
                position[np.argsort(values, kind="stable")] = swarm_positions(ax, values, center, clearance=8, max_steps=4)
                point_locations.append(position)
                ax.scatter(position, values, s=12, c=color, edgecolor="white", linewidth=.45, zorder=4)
            ax.plot(point_locations, pair_values, color="#879aab", alpha=.23, linewidth=.55, zorder=2)
    labels = [plt.Line2D([0], [0], color=color, marker="o", linestyle="none", label=label)
              for color, label in zip(colors, ("Recorded", "Same focal track in virtual groups"))]
    fig.legend(handles=labels, loc="upper left", bbox_to_anchor=(.08, .875), ncol=2, frameon=False, fontsize=9.5)
    fig.text(.085, .076, "Each thin line connects the same animal track in the same trial. Green is its recorded median distance.",
             color="#466071", fontsize=9.5)
    fig.text(.085, .045, f"Blue is the median across {draws:,} groups with that track and 15 peers from 15 other trials.",
             color="#466071", fontsize=9.5)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--draws", type=int, default=400)
    parser.add_argument("--test-draws", type=int, default=1999)
    parser.add_argument("--seed", type=int, default=41119)
    parser.add_argument("--publish", action="store_true", help="Show the plot beside the saved local replay.")
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    try:
        blocks = select_blocks(catalog, args.run, 110)
        rigs = len(blocks[0]["rigs"])
        if len(blocks) < rigs or min(args.draws, args.test_draws) < 2:
            raise ValueError(f"Need at least {rigs} distinct trials and at least two draws per virtual sample.")
        rng = np.random.default_rng(args.seed)
        donors = assign_groups(len(blocks), rigs, args.draws, rng)
        test_donors = assign_groups(len(blocks), rigs, args.test_draws, rng)
        times, windows, outcomes = compute(args.catalog.parent, blocks, catalog["hz"], donors, test_donors)
    except ValueError as error:
        parser.error(str(error))
    args.output.mkdir(parents=True, exist_ok=True)
    summary = {}
    for key, result in outcomes.items():
        summary[key] = {}
        for window, index in windows.items():
            actual = float(np.median(result["real_groups"][window]))
            virtual = result["virtual"][window]
            summary[key][window] = dict(seconds=int(index.sum()), recorded=actual, virtual_median=float(np.median(virtual)),
                                       virtual_middle_95=np.quantile(virtual, [.025, .975]).tolist(),
                                       virtual_at_or_below_recorded=int((virtual <= actual).sum()), virtual_sets=len(virtual))
        paired = result["recorded_focal"] - result["virtual_focal"]
        summary[key]["paired_focal_tracks"] = dict(total=int(paired.size), closer_recorded=int((paired < 0).sum()),
                                                   trials_closer_recorded=int((np.median(paired, axis=1) < 0).sum()),
                                                   median_recorded_minus_virtual_cm=float(np.median(paired)))
    trials = np.asarray([block["trial"] for block in blocks])
    rig_ids = blocks[0]["rigs"]
    write_csv(args.output / "virtual-groups.csv", [
        {"set": draw+1, "group": group+1, **{f"VR{rig+1}_trial": int(trial) for rig, trial in enumerate(sources)}}
        for draw, groups in enumerate(trials[donors]) for group, sources in enumerate(groups)
    ])
    write_csv(args.output / "recorded-groups.csv", [
        {"trial": int(trial), **{key+"_cm": float(result["real_groups"]["whole"][0, i])
                               for key, result in outcomes.items()}} for i, trial in enumerate(trials)
    ])
    write_csv(args.output / "paired-focal-tracks.csv", [
        {"trial": int(trial), "block": block["block"], "rig": rig,
         **{f"{target}_{label}_cm": float(values[i, j])
            for target, result in outcomes.items()
            for label, values in (("recorded", result["recorded_focal"]), ("virtual", result["virtual_focal"]),
                                  ("virtual_p025", result["virtual_focal_95"][0]), ("virtual_p975", result["virtual_focal_95"][1]))}}
        for i, (trial, block) in enumerate(zip(trials, blocks)) for j, rig in enumerate(block["rigs"])
    ])
    write_csv(args.output / "virtual-set-distances.csv", [
        {"set": draw+1, **{key+"_"+window+"_cm": float(result["virtual"][window][draw])
                          for key, result in outcomes.items() for window in windows}}
        for draw in range(args.draws)
    ])
    avatar_result = outcomes["avatars"]
    traces = avatar_result["recorded_trace"], avatar_result["virtual_trace"]
    trace_summaries = {label: [reduce(trace, axis=-1) for trace in traces] for label, reduce in TRACE_REDUCTIONS}
    for label, (actual, virtual) in trace_summaries.items():
        delta = actual - virtual
        summary["avatars"][f"trace_{label}"] = dict(
            tracks=int(delta.size), closer_recorded=int((delta < 0).sum()),
            recorded_median_cm=float(np.median(actual)), virtual_median_cm=float(np.median(virtual)),
            median_recorded_minus_virtual_cm=float(np.median(delta)),
            paired_middle_50_cm=np.quantile(delta, [.25, .75]).tolist(),
        )
    tests = avatar_result["trace_tests"]
    summary["avatars"]["close_seconds"] = avatar_result["close_seconds"]
    summary["avatars"]["paired_trace_tests"] = {
        window: {label: dict(
            animals=rigs, trials=len(blocks), test_draws=args.test_draws,
            recorded_signed_rank=float(result["observed"]), virtual_signed_rank_middle_95=np.quantile(result["null"], [.025, .975]).tolist(),
            p=float(result["p"]), p_adjusted=float(result["p_adjusted"]),
            animals_closer=int((result["by_animal"] < 0).sum()),
            animal_median_delta_cm=float(np.median(result["by_animal"])),
            animal_middle_50_cm=np.quantile(result["by_animal"], [.25, .75]).tolist(),
        ) for label, result in results.items()}
        for window, results in tests.items()
    }
    write_csv(args.output / "trace-tests-by-animal.csv", [
        {"window": window, "statistic": label, "rig": rig, "recorded_minus_virtual_cm": float(result["by_animal"][j])}
        for window, results in tests.items() for label, result in results.items() for j, rig in enumerate(rig_ids)
    ])
    write_csv(args.output / "trace-tests-null.csv", [
        {"window": window, "statistic": label, "draw": i+1, "signed_rank": float(value)}
        for window, results in tests.items() for label, result in results.items() for i, value in enumerate(result["null"])
    ])
    valid_seconds = np.isfinite(traces[0]).sum(axis=-1)
    write_csv(args.output / "trace-summaries.csv", [
        {"trial": int(trial), "block": block["block"], "rig": rig, "seconds": int(valid_seconds[i, j]),
         **{f"{condition}_{statistic}_cm": float(values[i, j])
            for statistic, pair in trace_summaries.items()
            for condition, values in zip(("recorded", "virtual"), pair)}}
        for i, (trial, block) in enumerate(zip(trials, blocks)) for j, rig in enumerate(rig_ids)
    ])
    write_csv(args.output / "traces-1s.csv", [
        {"trial": int(trial), "block": block["block"], "rig": rig, "second": int(second),
         "recorded_cm": float(traces[0][i, j, k]), "virtual_cm": float(traces[1][i, j, k])}
        for i, (trial, block) in enumerate(zip(trials, blocks)) for j, rig in enumerate(rig_ids)
        for k, second in enumerate(times) if np.isfinite(traces[0][i, j, k])
    ])
    text = json.dumps(summary, indent=2, allow_nan=False) + "\n"
    (args.output / "summary.json").write_text(text)
    figure = args.output / VIRTUAL_PLOT
    plot_focal_tracks(figure, args.run, trials, avatar_result, args.draws)
    plot_run_overview(args.output / "run-overview.png", args.run, times, outcomes, len(blocks), rigs, args.draws)
    plot_individual_traces(args.output / VIRTUAL_TRACES, args.run, rig_ids, times, *traces)
    for label, filename in (("median", VIRTUAL_MEDIANS), ("mean", VIRTUAL_MEANS)):
        plot_trace_summaries(args.output / filename, args.run, rig_ids, *trace_summaries[label], label.title(),
                             summary["avatars"]["paired_trace_tests"]["whole"][label])
    if args.publish:
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            for name in (VIRTUAL_PLOT, VIRTUAL_TRACES, VIRTUAL_MEDIANS, VIRTUAL_MEANS):
                path = Path(temp) / name
                path.write_bytes((args.output / name).read_bytes())
                path.replace(args.catalog.parent / name)
    print(text, end="")


if __name__ == "__main__":
    main()
