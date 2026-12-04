"""Screen 5 Hz focal responses against trial-shuffled peer scenes."""

import argparse
import base64
import csv
import json
from pathlib import Path
import re
import zlib

import numpy as np

from analyze import minimum_image
from radial_baselines import wrap_position


METRICS = ("turn_toward_deg", "velocity_toward_change_cm_s", "lagged_turn_agreement")
FRESH = 4
TIME = 3
YAW = 2


def read_catalog(path):
    if path.suffix == ".json":
        return json.loads(path.read_text())
    html = path.read_text()
    content = html.split('<script type="application/json" id="catalog">', 1)[1]
    return json.loads(content.split("</script>", 1)[0])


def recorded_poses(directory, block):
    path = directory / "recording-data" / (block["dataId"] + ".js")
    payload = re.search(r'="([^"]+)";', path.read_text())[1]
    encoded = np.frombuffer(zlib.decompress(base64.b64decode(payload)), dtype=np.uint8)
    values = np.ascontiguousarray(encoded.reshape(8, -1).T).view("<f8").ravel()
    return values[:block["n"] * 16 * 5].reshape(block["n"], 16, 5)


def select_blocks(catalog, run, minimum_duration, first=None, last=None):
    rows = [b for b in catalog["blocks"] if b["run"] == run and b["condition"] == "Kannadi"
            and b["phase"] == "stimulus" and b["duration"] >= minimum_duration
            and (first is None or b["trial"] >= first) and (last is None or b["trial"] <= last)]
    if not rows or len({b["trial"] for b in rows}) != len(rows):
        raise ValueError("Select a run with one qualifying Kannadi stimulus block per trial.")
    reference = rows[0]
    geometry = ("boundary", "offsets", "walkingOnly", "seamless", "worldUnitsPerMetre", "treatment")
    if (not reference["offsets"] or reference["walkingOnly"] or any(
        b["rigs"] != list(range(1, 17)) or any(b[k] != reference[k] for k in geometry)
        for b in rows
    )):
        raise ValueError("This screen requires a consistent 16-rig treatment with unrestricted archived avatar geometry.")
    return sorted(rows, key=lambda b: b["trial"])


def prepare(raw, block, geometry, at, before, lead, after):
    boundary = np.asarray(block["boundary"], dtype=np.float32) if block["boundary"] else None
    pos = (raw[..., :2] * (100 / block["worldUnitsPerMetre"])).astype(np.float32)
    time = raw[..., TIME]
    yaw = raw[..., YAW]
    fresh = (raw[..., FRESH] == 1) & np.isfinite(pos).all(axis=2)
    pos[~fresh] = np.nan
    offsets = np.asarray(geometry["offsets"], dtype=np.float32)
    avatar_boundary = np.asarray(geometry["boundary"], dtype=np.float32) if geometry["boundary"] else None
    centers = pos[at]
    if block["blank"] and avatar_boundary is not None:
        # Match the coordinate domain and avoid folding out-of-arena Blank positions into it.
        centers = np.where((np.abs(centers) <= avatar_boundary / 2).all(axis=2)[..., None], centers, np.nan)
    avatars = wrap_position(centers[:, :, None] + offsets, avatar_boundary).reshape(len(at), -1, 2).astype(np.float32)
    step = minimum_image(np.diff(pos, axis=0), boundary)
    dt = np.diff(time, axis=0)
    # A bin must contain fresh tracking and the timestamps must support the step.
    good = fresh[:-1] & fresh[1:] & (dt >= .075) & (dt <= .35)
    good &= np.linalg.norm(step, axis=2) <= 100 * dt
    breaks = np.concatenate((np.zeros((1, 16), dtype=np.int32), np.cumsum(~good, axis=0, dtype=np.int32)))
    origin, finish = at + lead, at + lead + after
    pre_valid = breaks[at] == breaks[at - before]
    post_valid = breaks[finish] == breaks[at]

    def turn(start, end, valid):
        change = (yaw[end] - yaw[start] + 180) % 360 - 180
        return np.where(valid, change, np.nan)

    def velocity(start, end, valid):
        drift = np.stack([step[index:end_index].sum(axis=0) for index, end_index in zip(start, end)])
        return drift / np.where(valid, time[end] - time[start], np.nan)[..., None]

    return {
        "pos": centers,
        "avatars": avatars,
        "yaw": np.deg2rad(yaw[origin]),
        "turn": turn(origin, finish, post_valid),
        "peer_turn": np.sin(np.deg2rad(turn(at - before, at, pre_valid))),
        "velocity_change": velocity(origin, finish, post_valid) - velocity(at - before, at, pre_valid),
    }


def nearest_peer(focal, source, options, self_mask):
    dx = source["avatars"][:, None, :, 0] - focal["pos"][:, :, None, 0]
    dz = source["avatars"][:, None, :, 1] - focal["pos"][:, :, None, 1]
    if options["boundary"] and options["seamless"]:
        bx, bz = options["boundary"]
        dx -= np.round(dx / bx) * bx
        dz -= np.round(dz / bz) * bz
    distance2 = dx * dx + dz * dz
    distance2[:, self_mask] = np.inf
    distance2[~np.isfinite(distance2) | (distance2 <= 1e-8)] = np.inf
    if options["edge_margin"] and options["boundary"]:
        limit = np.asarray(options["boundary"]) / 2 - options["edge_margin"]
        focal_interior = (np.abs(focal["pos"]) <= limit).all(axis=2)
        avatar_interior = (np.abs(source["avatars"]) <= limit).all(axis=2)
        distance2[~(focal_interior[..., None] & avatar_interior[:, None])] = np.inf
    choice = np.argmin(distance2, axis=2)

    def selected(values):
        return np.take_along_axis(values, choice[..., None], axis=2)[..., 0]

    return choice, np.sqrt(selected(distance2)), selected(dx), selected(dz)


def summarize_pair(focal, source, options, self_mask):
    choice, distance, dx, dz = nearest_peer(focal, source, options, self_mask)
    close = distance <= options["radius"]
    length = np.where(close, distance, np.nan)
    x = dx / length
    z = dz / length
    turn = focal["turn"]
    ux, uz = np.sin(focal["yaw"]), np.cos(focal["yaw"])
    change = focal["velocity_change"]
    donor_rig = choice // options["copies"]
    donor_turn = np.take_along_axis(source["peer_turn"], donor_rig, axis=1)
    values = np.stack((turn * (x * uz - z * ux), change[..., 0] * x + change[..., 1] * z,
                       np.where(close, np.sin(np.deg2rad(turn)) * donor_turn, np.nan)))
    supported = np.isfinite(values)
    counts = supported.sum(axis=1)
    per_rig = np.divide(np.nansum(values, axis=1), counts,
                        out=np.full(counts.shape, np.nan), where=counts >= 5)
    return per_rig, counts


def summarize(scores, counts, steps, rng, draws):
    strata = [np.flatnonzero(steps == step) for step in np.unique(steps)]
    allowed = steps[:, None] == steps
    rig_support = (np.isfinite(scores) | ~allowed[:, :, None, None]).all(axis=1)
    filled = np.where(rig_support[:, None], scores, np.nan)
    active = np.isfinite(filled).sum(axis=3)
    means = np.divide(np.nansum(filled, axis=3), active,
                      out=np.full(active.shape, np.nan), where=active > 0)
    n = len(steps)
    index = np.arange(n)
    permutations = np.tile(index, (draws, 1))
    for stratum in strata:
        permutations[:, stratum] = stratum[np.argsort(rng.random((draws, len(stratum))), axis=1)]
    observed = means[index, index]
    expected, expected_by_rig = [], []
    for i, step in enumerate(steps):
        eligible = np.flatnonzero((steps == step) & (index != i))
        if not len(eligible):
            raise ValueError(f"Need at least two trials for each step, including step {step}.")
        expected.append(means[i, eligible].mean(axis=0))
        expected_by_rig.append(filled[i, eligible].mean(axis=0))
    expected = np.asarray(expected)
    if not np.isfinite(observed).all() or not np.isfinite(expected).all():
        raise ValueError("Insufficient supported focal samples in the matched trial matrix.")
    null = means[index, permutations].mean(axis=1)
    stats = []
    diffs = observed - expected
    for j, name in enumerate(METRICS):
        center = null[:, j].mean()
        p = (1 + (np.abs(null[:, j] - center) >= abs(observed[:, j].mean() - center)).sum()) / (draws + 1)
        stats.append({"metric": name, "observed": float(observed[:, j].mean()),
                      "other_trial": float(expected[:, j].mean()), "difference": float(diffs[:, j].mean()),
                      "positive_trials": int((diffs[:, j] > 0).sum()), "p": float(p),
                      "observed_samples": int(np.where(rig_support[:, j], counts[index, index, j], 0).sum()),
                      "focal_trials": int(rig_support[:, j].sum())})
    running = 0
    for rank, row in enumerate(sorted(stats, key=lambda row: row["p"])):
        running = max(running, (len(stats) - rank) * row["p"])
        row["p_holm"] = min(1, running)
    return stats, observed, expected, filled[index, index] - np.asarray(expected_by_rig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--min-duration", type=float, default=110)
    parser.add_argument("--first-trial", type=int)
    parser.add_argument("--last-trial", type=int)
    parser.add_argument("--radius", type=float, default=10)
    parser.add_argument("--start-seconds", type=float, default=0, help="Omit an initial interval from each stimulus block.")
    parser.add_argument("--edge-margin", type=float, default=0, help="Minimum distance of the focal and avatar from a periodic seam, in cm.")
    parser.add_argument("--blank-control", action="store_true", help="Evaluate unshown avatar bearings in the same trials' Blank blocks.")
    parser.add_argument("--draws", type=int, default=9999)
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    if catalog["hz"] != 5:
        raise ValueError("This response screen uses the 5 Hz replay samples.")
    rows = select_blocks(catalog, args.run, args.min_duration, args.first_trial, args.last_trial)
    if len(rows) < 6:
        raise ValueError("Need at least six complete trials.")
    if args.start_seconds < 0 or args.edge_margin < 0 or args.radius <= 0 or args.draws < 1:
        raise ValueError("Choose positive counts and a supported response window.")
    geometry = rows[0]
    if args.blank_control:
        trials = {b["trial"] for b in rows}
        rows = sorted((b for b in catalog["blocks"] if b["run"] == args.run and b["blank"]
                       and b["duration"] >= args.min_duration and b["phase"] == "stimulus" and b["trial"] in trials),
                      key=lambda b: b["trial"])
        if [b["trial"] for b in rows] != sorted(trials) or any(b["rigs"] != list(range(1, 17)) for b in rows):
            raise ValueError("The Blank control requires one complete 16-rig Blank block for each selected trial.")
    at = np.arange(max(3, int(np.ceil(args.start_seconds * catalog["hz"]))), min(b["n"] for b in rows) - 4)
    if not len(at):
        raise ValueError("No complete response windows after the requested start time.")
    phases = [prepare(recorded_poses(args.catalog.parent, b), b, geometry, at, 3, 1, 3) for b in rows]
    options = dict(radius=args.radius, boundary=geometry["boundary"], seamless=geometry["seamless"],
                   copies=len(geometry["offsets"]), edge_margin=args.edge_margin)
    self_mask = np.eye(16, dtype=bool).repeat(options["copies"], axis=1)
    n = len(rows)
    scores = np.empty((n, n, len(METRICS), 16))
    counts = np.empty(scores.shape, dtype=np.int32)
    for i, focal in enumerate(phases):
        for j, source in enumerate(phases):
            if rows[i]["step"] == rows[j]["step"]:
                scores[i, j], counts[i, j] = summarize_pair(focal, source, options, self_mask)
            else:
                scores[i, j], counts[i, j] = np.nan, 0
        if (i + 1) % 5 == 0:
            print(f"Compared peer scenes for {i + 1}/{n} focal trials", flush=True)
    steps = np.asarray([b["step"] for b in rows])
    summary, observed, expected, by_rig = summarize(scores, counts, steps, np.random.default_rng(41119), args.draws)
    args.output.mkdir(parents=True, exist_ok=True)
    result = dict(run=args.run, condition="Blank with unshown avatar geometry" if args.blank_control else "Kannadi",
                  trials=n, blocks=[b["block"] for b in rows], radius_cm=args.radius,
                  start_seconds=args.start_seconds, edge_margin_cm=args.edge_margin,
                  within_trial_steps={int(step): int((steps == step).sum()) for step in np.unique(steps)},
                  lag_s=.2, before_s=.6, after_s=.6, permutations=args.draws, metrics=summary)
    (args.output / "peer_response_summary.json").write_text(json.dumps(result, indent=2) + "\n")
    with (args.output / "peer_response_trials.csv").open("w", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["trial", "block", "step", "metric", "observed", "other_trial", "difference"])
        for i, row in enumerate(rows):
            for j, name in enumerate(METRICS):
                writer.writerow([row["trial"], row["block"], row["step"], name, observed[i, j],
                                 expected[i, j], observed[i, j] - expected[i, j]])
    with (args.output / "peer_response_rigs.csv").open("w", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["rig", "metric", "supported_trials", "mean_observed_minus_other_trial"])
        for j, name in enumerate(METRICS):
            for rig, values in enumerate(by_rig[:, j].T, 1):
                samples = values[np.isfinite(values)]
                writer.writerow([rig, name, len(samples), float(samples.mean()) if len(samples) else ""])
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()
