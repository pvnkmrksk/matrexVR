"""Test front occupancy at walking starts or stops within a three-body-length map."""

import argparse
import json
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import numpy as np

from avatar_encounters import arena_boundary, matched_stimulus_pairs, prepare_seconds, write_csv
from egocentric_peers import LAGS, egocentric_offsets, peer_weights, transitions, walking_speed
from peer_responses import read_catalog, recorded_poses
from radial_baselines import wrap_position
from replay_web import START_FRONT_MAP, START_FRONT_PLOT, STOP_FRONT_MAP, STOP_FRONT_PLOT
from stop_front_plots import plot_front_test, plot_body_length_heatmap
from virtual_kannadi import adjust_holm, assign_groups, match_focal_tracks, signed_rank, two_sided_p


CONTRASTS = ("mixed", "blank")


def mean_supported(values, axis):
    count = np.isfinite(values).sum(axis=axis)
    return np.divide(np.nansum(values, axis=axis), count,
                     out=np.full(np.shape(count), np.nan), where=count > 0)


def data_for_transition(catalog_path, pairs, hz, weights, body_length, stop_speed, walk_speed, event):
    geometry = pairs[0][0]
    bounds = arena_boundary(geometry)
    raw = [[recorded_poses(catalog_path.parent, item) for item in pair] for pair in pairs]
    states = [[prepare_seconds(trace, item, geometry, hz) for trace, item in zip(traces, pair)]
              for traces, pair in zip(raw, pairs)]
    seconds = min(len(state["pos"]) for pair in states for state in pair)
    rigs = len(geometry["rigs"])
    trial_count = len(pairs)
    track_count = rigs*trial_count
    positions = np.stack([pair[0]["pos"][:seconds].swapaxes(0, 1) for pair in states]).reshape(track_count, seconds, 2)
    fresh = np.stack([pair[0]["fresh"][:seconds].T for pair in states]).reshape(track_count, seconds)
    copies = wrap_position(positions[:, :, None].astype(np.float32) + np.asarray(geometry["offsets"], dtype=np.float32), bounds).astype(np.float32)
    per_peer = np.full((2, 2, track_count, track_count, len(LAGS)), np.nan, dtype=np.float32)
    counts = np.zeros((2, 2, trial_count, rigs), dtype=int)
    edges = np.linspace(-3, 3, 25)
    maps = np.full((2, trial_count, rigs, 2, len(edges)-1, len(edges)-1), np.nan)
    for t, (pair, recordings, prep) in enumerate(zip(pairs, raw, states)):
        common = np.logical_and.reduce([item["fresh"][:seconds] & np.isfinite(item["yaw"][:seconds]) for item in prep])
        common[0] = False
        for f, (block, trace, item) in enumerate(zip(pair, recordings, prep)):
            speed = walking_speed(trace, block, item, hz, seconds)
            for r in range(rigs):
                focal = t*rigs+r
                ordinary = common[:, r]
                in_bounds = ordinary & prep[1]["inside"][:seconds, r]
                for domain, support in enumerate((ordinary, in_bounds)):
                    events = transitions(speed[:, r], support, stop_speed, walk_speed)[event]
                    counts[domain, f, t, r] = len(events)
                    if not len(events):
                        continue
                    ticks = events[:, None]+LAGS
                    take = ticks.ravel()
                    side, ahead = egocentric_offsets(item["pos"][take, r].astype(np.float32),
                                                     item["yaw"][take, r].astype(np.float32),
                                                     copies[:, take], bounds, geometry["seamless"])
                    squared = np.square(side)+np.square(ahead)
                    valid = fresh[:, take, None]
                    front = valid & (squared <= 100) & (ahead >= 0)
                    per_peer[domain, f, focal] = front.sum(axis=-1).reshape(track_count, -1, len(LAGS)).mean(axis=1)
                    per_peer[domain, f, focal, focal] = 0
                    if domain:
                        continue
                    at_event = np.arange(len(events))*len(LAGS)+2
                    side, ahead = side[:, at_event], ahead[:, at_event]
                    nearby = valid[:, at_event] & (squared[:, at_event] <= (3*body_length)**2)
                    same = np.zeros(track_count)
                    same[t*rigs:(t+1)*rigs] = 1
                    same[focal] = 0
                    for g, assignment in enumerate((same, weights[focal])):
                        weighted = np.broadcast_to(assignment[:, None, None], nearby.shape)
                        maps[f, t, r, g] = np.histogram2d(
                            ahead[nearby]/body_length, side[nearby]/body_length,
                            bins=(edges, edges), weights=weighted[nearby],
                        )[0] / len(events)
    return per_peer, counts, edges, maps


def collect_front(peers, weights, trial_count, rigs):
    intact = np.repeat(np.eye(trial_count), rigs, axis=0).repeat(rigs, axis=1)
    np.fill_diagonal(intact, 0)
    # Shape is domain, focal condition, peer grouping, trial, rig, time.
    return np.stack((np.einsum("xyift,if->xyit", peers, intact, optimize=True),
                     np.einsum("xyift,if->xyit", peers, weights, optimize=True)), axis=2).reshape(
                         2, 2, 2, trial_count, rigs, len(LAGS))


def contrasts(same, mixed):
    kopp, bopp = same - mixed
    return np.stack((kopp, kopp-bopp))


def test_pairs(per_peer, front, donor_sets, trials, rigs, event="stop"):
    groups = donor_sets * rigs + np.arange(rigs)
    output = {}
    for d, domain in enumerate(("wrapped", "shared-in-bounds")):
        baseline = front[d, :, 1]
        observed = contrasts(front[d, :, 0], baseline)
        simulated = np.empty((2, len(groups), trials, rigs))
        before_event = np.empty_like(simulated)
        matrices = per_peer[d]
        for start in range(0, len(groups), 8):
            batch = groups[start:start+8]
            values = np.stack([
                match_focal_tracks(matrix[batch[..., :, None], batch[..., None, :]].sum(axis=-2), batch)
                for matrix in matrices
            ])
            effects = contrasts(values, baseline[:, None])
            batch_slice = slice(start,start+len(batch))
            simulated[:, batch_slice] = effects[..., 2]
            before_event[:, batch_slice] = effects[..., :2].mean(axis=-1)
        output[domain] = []
        for i, label in enumerate(CONTRASTS):
            paired = observed[i, ..., 2]
            null = simulated[i]
            population_deltas = mean_supported(paired, axis=1)
            choose = np.isfinite(population_deltas)
            pop_null = mean_supported(null, axis=2)[:, choose]
            pop_stat = signed_rank(population_deltas[choose])
            rises = paired - observed[i, ..., :2].mean(axis=-1)
            rise_by_trial = mean_supported(rises, axis=1)[choose]
            rise_null = mean_supported(null-before_event[i], axis=2)[:, choose]
            rows = [{
                "contrast": label, "rig": "all", "trial_pairs": int(choose.sum()),
                "extra_copies": float(np.mean(population_deltas[choose])),
                "trials_positive": int((population_deltas[choose] > 0).sum()),
                "p": float(two_sided_p(signed_rank(pop_null), pop_stat)),
                f"rise_from_before_{event}_copies": float(np.mean(rise_by_trial)),
                "rise_p": float(two_sided_p(signed_rank(rise_null), signed_rank(rise_by_trial))),
            }]
            for r in range(rigs):
                delta = paired[:, r]
                choose = np.isfinite(delta)
                rows.append(dict(contrast=label, rig=r+1, trial_pairs=int(choose.sum()),
                                 extra_copies=float(np.mean(delta[choose])) if choose.any() else None,
                                 trials_positive=int((delta[choose]>0).sum()),
                                 p=float(two_sided_p(signed_rank(null[:, choose, r]), signed_rank(delta[choose]))) if choose.any() else 1.))
            output[domain].extend(rows)
        for groups_to_adjust in (
            [row for row in output[domain] if row["rig"]=="all"],
            [row for row in output[domain] if row["rig"]!="all"],
        ):
            adjust_holm(groups_to_adjust)
        rise = [{"p": row["rise_p"], "row": row} for row in output[domain] if row["rig"]=="all"]
        adjust_holm(rise)
        for result in rise:
            result["row"]["rise_p_adjusted"] = result["p_adjusted"]
    return output


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--body-length-cm", type=float, required=True)
    parser.add_argument("--event", choices=("start", "stop"), default="stop")
    parser.add_argument("--draws", type=int, default=400)
    parser.add_argument("--test-draws", type=int, default=1999)
    parser.add_argument("--seed", type=int, default=41119)
    parser.add_argument("--stopped", type=float, default=.5)
    parser.add_argument("--moving", type=float, default=1.)
    parser.add_argument("--publish", action="store_true")
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    try:
        pairs = matched_stimulus_pairs(catalog, args.run)
        trials, rigs = len(pairs), len(pairs[0][0]["rigs"])
        if args.body_length_cm<=0 or not 0<args.stopped<args.moving or trials<rigs or min(args.draws,args.test_draws)<2:
            raise ValueError("Use a positive body length, valid speed thresholds, and enough distinct trials and draws.")
        rng = np.random.default_rng(args.seed)
        weights = peer_weights(assign_groups(trials, rigs, args.draws, rng))
        donors = assign_groups(trials, rigs, args.test_draws, rng)
        peers, counts, edges, maps = data_for_transition(args.catalog, pairs, catalog["hz"], weights,
                                                        args.body_length_cm, args.stopped, args.moving, args.event)
        front = collect_front(peers, weights, trials, rigs)
        tests = test_pairs(peers, front, donors, trials, rigs, args.event)
    except ValueError as error:
        parser.error(str(error))
    args.output.mkdir(parents=True, exist_ok=True)
    event = args.event
    plot_name, map_name = (START_FRONT_PLOT, START_FRONT_MAP) if event == "start" else (STOP_FRONT_PLOT, STOP_FRONT_MAP)
    summary = dict(run=args.run, event=event, body_length_cm=args.body_length_cm, front_radius_cm=10, draws=args.test_draws,
                   **{f"{event}s": counts.sum(axis=(2, 3)).tolist()}, results=tests)
    text = json.dumps(summary, indent=2, allow_nan=False)+"\n"
    (args.output/"summary.json").write_text(text)
    write_csv(args.output/f"{event}-front-tests.csv", [dict(domain=domain, **row) for domain, rows in tests.items() for row in rows])
    write_csv(args.output/f"{event}-front-trials.csv", [
        dict(domain=domain, trial=pair[0]["trial"], rig=r+1, lag_s=int(lag),
             **{f"kannadi_{event}s": int(counts[d,0,t,r]), f"blank_{event}s": int(counts[d,1,t,r])},
             **{label: float(v) if np.isfinite(v) else "" for label,v in
                zip(("kannadi_same","kannadi_mixed","blank_same","blank_mixed"), front[d,:,:,t,r,s].ravel())})
        for d,domain in enumerate(tests) for t,pair in enumerate(pairs) for r in range(rigs) for s,lag in enumerate(LAGS)
    ])
    effects = np.stack([contrasts(values[:,0], values[:,1]) for values in front])
    plot_front_test(args.output/plot_name, args.run, LAGS, effects[0], tests["wrapped"], args.test_draws, event)
    # Average the map on matched animals within trial before averaging across trials.
    map_excess = (maps[0,:,:,0]-maps[0,:,:,1])-(maps[1,:,:,0]-maps[1,:,:,1])
    heatmap = mean_supported(mean_supported(map_excess, axis=1), axis=0)
    plot_body_length_heatmap(args.output/map_name, args.run, edges, heatmap*100, args.body_length_cm, event)
    if args.publish:
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            for name in (plot_name, map_name):
                path = Path(temp)/name
                path.write_bytes((args.output/name).read_bytes())
                path.replace(args.catalog.parent/name)
    print(text, end="")


if __name__ == "__main__":
    main()
