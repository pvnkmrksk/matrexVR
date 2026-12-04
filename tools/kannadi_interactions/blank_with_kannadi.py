"""Put recorded Blank focal trajectories among matched recorded Kannadi peers."""

import argparse
import json
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import numpy as np

from avatar_encounters import matched_stimulus_pairs, prepare_seconds, write_csv
from blank_with_kannadi_plots import plot_comparison
from peer_responses import read_catalog, recorded_poses
from replay_web import BLANK_PEER_PLOT, BLANK_PEER_REPLAY, BLANK_PEER_TRACES
from virtual_kannadi import (TRACE_REDUCTIONS, adjust_holm, assign_groups, group_nearest, match_focal_tracks,
                             pair_distances, signed_rank, two_sided_p)
from virtual_kannadi_traces import plot_individual_traces


EFFECTS = ("kannadi", "blank", "difference")
LABELS = ("kannadi_same_trial", "kannadi_mixed", "blank_same_trial", "blank_mixed")


def aligned_nearest(gaps, group_ids):
    return match_focal_tracks(group_nearest(gaps, group_ids), group_ids)


def trace_scores(traces):
    # Axes are focal condition, peer grouping, trial, rig, and time.
    return {label: reduce(traces, axis=-1) for label, reduce in TRACE_REDUCTIONS}


def grouping_effects(same, mixed):
    kannadi, blank = same - mixed
    return np.stack((kannadi, blank, kannadi - blank))


def run_tests(gaps, groups, traces):
    actual = trace_scores(traces)
    if any(not np.isfinite(scores).all() for scores in actual.values()):
        raise ValueError("Every animal-trial pair needs supported seconds in all four reconstructions.")
    results, null = {}, {}
    for stat, scores in actual.items():
        differences = np.median(grouping_effects(scores[:, 0], scores[:, 1]), axis=1)
        null[stat] = np.empty((len(EFFECTS), len(groups)))
        results[stat] = [dict(effect=name, median_cm=float(np.median(values)),
                              negative_animals=int((values < 0).sum()), signed_rank=float(signed_rank(values)))
                         for name, values in zip(EFFECTS, differences)]
    close = np.empty((2, len(groups)))
    valid = np.isfinite(traces[0, 0])
    for start in range(0, len(groups), 4):
        batch = groups[start:start+4]
        null_traces = np.stack([aligned_nearest(matrix, batch) for matrix in gaps])
        null_traces[:, :, ~valid] = np.nan
        part = slice(start, start+len(batch))
        for stat, reduce in TRACE_REDUCTIONS:
            diff = grouping_effects(reduce(null_traces, axis=-1), actual[stat][:, 1, None])
            null[stat][:, part] = signed_rank(np.median(diff, axis=2))
        close[:, part] = (null_traces <= 5).sum(axis=(-3, -2, -1)) / np.isfinite(null_traces).sum(axis=(-3, -2, -1))
    for stat, records in results.items():
        for row, values in zip(records, null[stat]):
            row["p"] = float(two_sided_p(values, row["signed_rank"]))
    adjust_holm([row for records in results.values() for row in records])
    within_five = {
        label: {
            "same_trial_pct": float(100*np.mean(traces[i, 0][np.isfinite(traces[i, 0])] <= 5)),
            "mixed_pct": float(100*np.median(close[i])),
            "mixed_middle_95_pct": (100*np.quantile(close[i], [.025, .975])).tolist(),
        } for i, label in enumerate(("kannadi", "blank"))
    }
    return results, within_five


def measure(catalog_path, pairs, hz, donors, test_donors):
    geometry = pairs[0][0]
    prepared = [[prepare_seconds(recorded_poses(catalog_path.parent, b), b, geometry, hz) for b in pair]
                for pair in pairs]
    times = np.arange(1, min(len(value["pos"]) for pair in prepared for value in pair))
    pos = np.stack([[val["pos"][times] for val in pair] for pair in prepared]).transpose(1, 0, 3, 2, 4)
    fresh = np.stack([[val["fresh"][times] for val in pair] for pair in prepared]).transpose(1, 0, 3, 2)
    inside_blank = np.stack([pair[1]["inside"][times] for pair in prepared]).swapaxes(1, 2)
    _, trials, rigs, duration, _ = pos.shape
    common_fresh = fresh.all(axis=0).reshape(trials*rigs, duration)
    coordinates = pos.reshape(2, trials*rigs, duration, 2).astype(np.float32)
    k_peers = coordinates[0], fresh[0].reshape(trials*rigs, duration)
    offsets = np.asarray(geometry["offsets"], dtype=np.float32)
    gaps = [pair_distances(x, common_fresh, geometry, offsets, peers=k_peers) for x in coordinates]
    intact = np.arange(trials*rigs).reshape(1, trials, rigs)
    mixed = donors * rigs + np.arange(rigs)
    output = []
    for matrix in gaps:
        same = group_nearest(matrix, intact)[0]
        all_mixed = np.empty((len(mixed), trials, rigs, duration), dtype=np.float32)
        for start in range(0, len(mixed), 4):
            batch = mixed[start:start+4]
            all_mixed[start:start+len(batch)] = aligned_nearest(matrix, batch)
        support = np.isfinite(same) & np.isfinite(all_mixed).any(axis=0)
        ref = np.full_like(same, np.nan)
        ref[support] = np.nanmedian(all_mixed[:, support], axis=0, overwrite_input=True)
        output.append([same, ref])
    traces = np.stack(output)
    traces[..., ~np.isfinite(traces).all(axis=(0, 1))] = np.nan
    tests, close = run_tests(gaps, test_donors * rigs + np.arange(rigs), traces)
    return times, traces, tests, close, inside_blank, pos, fresh


def summarize(traces):
    metrics = {}
    for stat, scores in trace_scores(traces).items():
        diff = grouping_effects(scores[:, 0], scores[:, 1])
        paired_mixed = scores[1, 1] - scores[0, 1]
        by_animal = np.nanmedian(diff, axis=1)
        metrics[stat] = dict(
            trace_medians_cm={label: float(np.nanmedian(values))
                              for label, values in zip(LABELS, scores.reshape(4, *scores.shape[2:]))},
            grouping_effect_cm=dict(zip(EFFECTS, np.nanmedian(by_animal, axis=1).tolist())),
            blank_minus_kannadi_with_same_mixed_peers_cm=float(np.nanmedian(np.nanmedian(paired_mixed, axis=0))),
        )
    return metrics


def replay_example(pairs, times, pos, fresh, inside_blank, donors):
    trial_id = min(3, len(pairs)-1)
    rig = min(7, len(pairs[trial_id][0]["rigs"])-1)
    donor_group = donors[0, np.flatnonzero(donors[0, :, rig] == trial_id)[0]]
    geometry, blank = pairs[trial_id]
    peers = []
    for index, donor in enumerate(donor_group):
        if index != rig:
            peers.append({
                "rig": index+1, "trial": pairs[donor][0]["trial"], "block": pairs[donor][0]["block"],
                "positions": [list(np.round(value, 3)) if valid else None
                              for value, valid in zip(pos[0, donor, index], fresh[0, donor, index])],
            })
    return dict(
        trial=geometry["trial"], rig=rig+1, times=times.tolist(), peers=peers,
        boundary=geometry["boundary"], offsets=geometry["offsets"], seamless=geometry["seamless"],
        blank_block=blank["block"], kannadi_block=geometry["block"],
        foci=[[list(np.round(value, 3)) if valid else None for value, valid in zip(scene, valid_scene)]
              for scene, valid_scene in zip(pos[:, trial_id, rig], fresh[:, trial_id, rig])],
        blank_inside=inside_blank[trial_id, rig].tolist(),
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--draws", type=int, default=400)
    parser.add_argument("--test-draws", type=int, default=1999)
    parser.add_argument("--seed", type=int, default=41119)
    parser.add_argument("--publish", action="store_true")
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    try:
        pairs = matched_stimulus_pairs(catalog, args.run)
        rigs = pairs[0][0]["rigs"]
        if len(pairs) < len(rigs) or min(args.draws, args.test_draws) < 2:
            raise ValueError(f"Need at least {len(rigs)} trials and two draws per virtual sample.")
        rng = np.random.default_rng(args.seed)
        donors = assign_groups(len(pairs), len(rigs), args.draws, rng)
        test_donors = assign_groups(len(pairs), len(rigs), args.test_draws, rng)
        times, traces, tests, close, inside, pos, fresh = measure(args.catalog, pairs, catalog["hz"], donors, test_donors)
    except ValueError as error:
        parser.error(str(error))
    args.output.mkdir(parents=True, exist_ok=True)
    scores = trace_scores(traces)
    summary = dict(
        run=args.run, groups=len(pairs), rigs=len(rigs), virtual_reference_draws=args.draws, test_draws=args.test_draws,
        whole=summarize(traces), after_10_s=summarize(traces[..., times >= 10]),
        shared_in_bounds=summarize(np.where(inside, traces, np.nan)), tests=tests, within_five=close,
    )
    text = json.dumps(summary, indent=2, allow_nan=False) + "\n"
    (args.output / "summary.json").write_text(text)
    (args.output / BLANK_PEER_REPLAY).write_text(json.dumps(replay_example(pairs, times, pos, fresh, inside, donors), allow_nan=False))
    flat = traces.reshape(4, *traces.shape[2:])
    write_csv(args.output / "traces-1s.csv", [
        {"trial": block["trial"], "rig": rig, "second": int(second), "blank_in_bounds": bool(inside[i, j, k]),
         **{label+"_cm": float(data[i, j, k]) for label, data in zip(LABELS, flat)}}
        for i, (block, _) in enumerate(pairs) for j, rig in enumerate(rigs)
        for k, second in enumerate(times) if np.isfinite(flat[0, i, j, k])
    ])
    write_csv(args.output / "trace-summaries.csv", [
        {"trial": block["trial"], "rig": rig,
         **{f"{label}_{stat}_cm": float(data[i, j])
            for stat, values in scores.items()
            for label, data in zip(LABELS, values.reshape(4, *values.shape[2:]))}}
        for i, (block, _) in enumerate(pairs) for j, rig in enumerate(rigs)
    ])
    plot_comparison(args.output / BLANK_PEER_PLOT, args.run, scores, summary)
    plot_individual_traces(args.output / BLANK_PEER_TRACES, args.run, rigs, times, *traces[1],
                           labels=("Blank focal + same-trial Kannadi peers", "Blank focal + mixed Kannadi peers"),
                           caption="Each blue trace keeps the same Blank path and takes the median across its virtual peer groups each second.",
                           title="Recorded Blank animals placed among Kannadi peers")
    if args.publish:
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            for name in (BLANK_PEER_PLOT, BLANK_PEER_TRACES, BLANK_PEER_REPLAY):
                path = Path(temp) / name
                path.write_bytes((args.output / name).read_bytes())
                path.replace(args.catalog.parent / name)
    print(text, end="")


if __name__ == "__main__":
    main()
