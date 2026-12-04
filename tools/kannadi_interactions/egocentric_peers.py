"""Measure all peer-avatar positions around recorded walking starts and stops."""

import argparse
import base64
import json
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import numpy as np

from analyze import minimum_image
from avatar_encounters import arena_boundary, matched_stimulus_pairs, prepare_seconds, write_csv
from egocentric_peer_plots import plot_event_timing, plot_overview, plot_transitions
from peer_responses import read_catalog, recorded_poses
from radial_baselines import wrap_position
from replay_web import EGO_PEERS
from virtual_kannadi import assign_groups


ASSET = EGO_PEERS
CONDITIONS = ("Kannadi", "Blank")
GROUPINGS = ("same-trial", "mixed")
LAGS = np.arange(-2, 3)
WINDOWS = [("all", 0), *((event, int(lag)) for event in ("start", "stop") for lag in LAGS)]
NEAR_FEATURES = ("front", "rear")
RATE_SCALE = 100
QUANTIZATION = 1000


def walking_speed(raw, block, prepared, hz, seconds):
    rows = raw[:seconds*hz:hz]
    centers = rows[..., :2] * (100 / block["worldUnitsPerMetre"])
    step = minimum_image(np.diff(centers, axis=0), arena_boundary(block))
    dt = np.diff(rows[..., 3], axis=0)
    return np.linalg.norm(step, axis=-1) / np.where(prepared["continuous"][:seconds-1], dt, np.nan)


def transitions(speed, supported, stopped, moving):
    """Return one-second boundaries with two slow or fast intervals on either side."""
    candidates = np.arange(2, len(speed)-1)
    valid = np.all(supported[candidates[:, None] + LAGS], axis=1)
    past = speed[candidates[:, None] + [-2, -1]]
    following = speed[candidates[:, None] + [0, 1]]
    starts = (past < stopped).all(axis=1) & (following >= moving).all(axis=1)
    stops = (past >= moving).all(axis=1) & (following < stopped).all(axis=1)
    return {"start": candidates[valid & starts], "stop": candidates[valid & stops]}


def peer_weights(donors):
    draws, trials, rigs = donors.shape
    groups = donors * rigs + np.arange(rigs)
    together = np.zeros((trials*rigs, trials*rigs), dtype=np.int32)
    np.add.at(together, (groups[..., :, None], groups[..., None, :]), 1)
    np.fill_diagonal(together, 0)
    return together.astype(np.float32)/draws


def egocentric_offsets(focal, yaw, copies, bounds, seamless):
    deltas = copies - focal[:, None]
    if seamless:
        deltas = minimum_image(deltas, bounds)
    dx, dz = np.moveaxis(deltas, -1, 0)
    sine, cosine = np.sin(np.deg2rad(yaw)), np.cos(np.deg2rad(yaw))
    sideways = dx*cosine[None, :, None] - dz*sine[None, :, None]
    forward = dx*sine[None, :, None] + dz*cosine[None, :, None]
    return sideways, forward


def egocentric_bins(focal, yaw, copies, peer_valid, weights, edges, bounds, seamless):
    """Return per-second heatmaps for both peer assignments and two exact close counts."""
    sideways, forward = egocentric_offsets(focal, yaw, copies, bounds, seamless)
    bins = len(edges)-1
    i = np.searchsorted(edges, sideways, side="right")-1
    j = np.searchsorted(edges, forward, side="right")-1
    tracked = peer_valid[..., None] & np.isfinite(sideways) & np.isfinite(forward)
    in_map = tracked & (0<=i) & (i<bins) & (0<=j) & (j<bins)
    frames = focal.shape[0]
    index = (np.arange(frames)[None, :, None]*bins + j)*bins + i
    codes = index[in_map]
    close = tracked & (np.square(sideways)+np.square(forward)<=100)
    front = (close & (forward>=0)).sum(axis=-1)
    rear = (close & (forward<0)).sum(axis=-1)
    result = []
    for group_weights in weights:
        weighted = np.broadcast_to(group_weights[:, None, None], i.shape)[in_map]
        hist = np.bincount(codes, weights=weighted, minlength=frames*bins*bins).reshape(frames, bins*bins)
        result.append(np.column_stack((hist, group_weights@front, group_weights@rear)))
    return np.stack(result)


def analyze(path, pairs, hz, args):
    geometry = pairs[0][0]
    bounds = arena_boundary(geometry)
    raw = [[recorded_poses(path.parent, block) for block in pair] for pair in pairs]
    prepared = [[prepare_seconds(trace, block, geometry, hz) for trace, block in zip(traces, pair)]
                for traces, pair in zip(raw, pairs)]
    seconds = min(len(sample["pos"]) for pair in prepared for sample in pair)
    pos = np.stack([[val["pos"][:seconds] for val in pair] for pair in prepared]).transpose(1, 0, 2, 3, 4)
    yaw = np.stack([[val["yaw"][:seconds] for val in pair] for pair in prepared]).transpose(1, 0, 2, 3)
    fresh = np.stack([[val["fresh"][:seconds] for val in pair] for pair in prepared]).transpose(1, 0, 2, 3)
    in_bounds = np.stack([pair[1]["inside"][:seconds] for pair in prepared])
    _, trials, _, rigs, _ = pos.shape
    donors = assign_groups(trials, rigs, args.draws, np.random.default_rng(args.seed))
    mixed = peer_weights(donors)
    shape = (2, 2, rigs, len(WINDOWS))
    counts = np.zeros(shape, dtype=np.int64)
    totals = np.zeros((*shape, 2, args.bins**2 + 2))
    edges = np.linspace(-args.extent, args.extent, args.bins+1)
    peers = pos[0].transpose(0, 2, 1, 3).reshape(trials*rigs, seconds, 2).astype(np.float32)
    copies = wrap_position(peers[:, :, None] + np.asarray(geometry["offsets"], dtype=np.float32), bounds).astype(np.float32)
    peer_valid = fresh[0].transpose(0, 2, 1).reshape(trials*rigs, seconds)
    tracking = (fresh & np.isfinite(yaw)).all(axis=0)
    tracking[:, 0] = False  # The first cache bin can contain samples from the preceding stage.
    events = []
    for t, (pair, recordings, samples) in enumerate(zip(pairs, raw, prepared)):
        for f, (block, trace, sample) in enumerate(zip(pair, recordings, samples)):
            speed = walking_speed(trace, block, sample, hz, seconds)
            for r in range(rigs):
                focal_id = t*rigs+r
                same = np.zeros(trials*rigs, dtype=np.float32)
                same[t*rigs:(t+1)*rigs] = 1
                same[focal_id] = 0
                weights = np.stack((same, mixed[focal_id]))
                use = np.any(weights, axis=0)
                hist = egocentric_bins(pos[f, t, :, r].astype(np.float32), yaw[f, t, :, r].astype(np.float32),
                                       copies[use], peer_valid[use], weights[:, use], edges, bounds, geometry["seamless"])
                for domain, supported in enumerate((tracking[t, :, r], tracking[t, :, r] & in_bounds[t, :, r])):
                    changes = transitions(speed[:, r], supported, args.stopped, args.moving)
                    if domain == 0:
                        for name, ticks in changes.items():
                            events.extend({"condition": CONDITIONS[f], "event": name, "trial": block["trial"],
                                           "block": block["block"], "rig": r+1, "second": int(tick),
                                           "blank_in_bounds_window": bool(in_bounds[t, tick+LAGS, r].all())}
                                          for tick in ticks)
                    for w, (event, lag) in enumerate(WINDOWS):
                        ticks = np.flatnonzero(supported) if event=="all" else changes[event]+lag
                        counts[domain, f, r, w] += len(ticks)
                        totals[domain, f, r, w] += hist[:, ticks].sum(axis=1)
    if not counts[:, :, :, 0].all():
        raise ValueError("A rig is missing paired tracking for an entire focal condition.")
    # Pool by adding focal seconds, so each observed second has the same weight.
    counts = np.concatenate((counts.sum(axis=2, keepdims=True), counts), axis=2)
    totals = np.concatenate((totals.sum(axis=2, keepdims=True), totals), axis=2)
    rate = np.divide(totals, counts[..., None, None], out=np.zeros_like(totals), where=counts[..., None, None]>0)
    return edges, rate, counts, events


def export(args, catalog, pairs, edges, rate, counts, events):
    args.output.mkdir(parents=True, exist_ok=True)
    rigs = pairs[0][0]["rigs"]
    bins = len(edges)-1
    maps = rate[..., :bins*bins].reshape(*rate.shape[:-1], bins, bins) * RATE_SCALE
    directional = rate[..., -2:]
    palette = (matplotlib.colormaps["magma"](np.linspace(0, 1, 256))[:, :3]*255).round().astype(int).tolist()
    scale = min(QUANTIZATION, 65000 / max(1., maps.max()))
    encoded = np.rint(maps * scale)
    report = dict(run=args.run, rigs=rigs, edges=edges.tolist(), windows=WINDOWS, counts=counts.tolist(),
                  close=directional.tolist(), colors=palette, scale=scale,
                  rates=base64.b64encode(encoded.astype("<u2").tobytes()).decode(),
                  stopped=args.stopped, moving=args.moving, trials=len(pairs), draws=args.draws,
                  examples=[row for row in events if row["second"]>=10])
    (args.output / ASSET).write_text(json.dumps(report, allow_nan=False, separators=(",", ":")))
    write_csv(args.output / "walking-events.csv", events)
    summary = []
    for d, domain in enumerate(("wrapped", "shared-in-bounds")):
        for f, condition in enumerate(CONDITIONS):
            for r, rig in enumerate(["all", *rigs]):
                for w, (event, lag) in enumerate(WINDOWS):
                    for g, group in enumerate(GROUPINGS):
                        anterior, posterior = directional[d, f, r, w, g]
                        summary.append(dict(domain=domain, condition=condition, rig=rig, window=event, lag_s=lag, peers=group,
                                            focal_seconds=int(counts[d, f, r, w]), peers_front_10cm=float(anterior),
                                            peers_rear_10cm=float(posterior)))
    write_csv(args.output / "peer-occupancy-summary.csv", summary)
    np.savez_compressed(args.output / "egocentric-occupancy.npz", rates=maps, counts=counts, edges=edges)
    plot_overview(args.output / "egocentric-overview.png", args.run, len(pairs), rigs, edges, maps[0, :, 0, 0])
    plot_transitions(args.output / "egocentric-transitions.png", args.run, edges, maps[0, :, 0], counts[0, :, 0])
    plot_event_timing(args.output / "walking-event-timing.png", args.run, rigs, events)
    if args.publish:
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            path = Path(temp) / ASSET
            path.write_bytes((args.output / ASSET).read_bytes())
            path.replace(args.catalog.parent / ASSET)
    for f, condition in enumerate(CONDITIONS):
        print(condition, "start", counts[0, f, 0, 3], "stop", counts[0, f, 0, 8])
        for w in (0, 3, 8):
            print(WINDOWS[w], np.round(directional[0, f, 0, w], 3).tolist(),
                  "in bounds", np.round(directional[1, f, 0, w], 3).tolist())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--draws", type=int, default=400)
    parser.add_argument("--seed", type=int, default=41119)
    parser.add_argument("--stopped", type=float, default=.5)
    parser.add_argument("--moving", type=float, default=1.)
    parser.add_argument("--bins", type=int, default=24)
    parser.add_argument("--extent", type=float, default=30.)
    parser.add_argument("--publish", action="store_true")
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    try:
        pairs = matched_stimulus_pairs(catalog, args.run)
        if len(pairs)<len(pairs[0][0]["rigs"]) or args.draws<2:
            raise ValueError("Need one distinct source trial per rig and at least two virtual sets.")
        if not (0 < args.stopped < args.moving and args.bins >= 4 and args.extent >= 10):
            raise ValueError("Use 0 < stopped < moving, at least four bins, and an extent of at least 10 cm.")
        export(args, catalog, pairs, *analyze(args.catalog, pairs, catalog["hz"], args))
    except ValueError as error:
        parser.error(str(error))


if __name__ == "__main__":
    main()
