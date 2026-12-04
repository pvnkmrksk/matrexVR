"""Publish a trial violin plot and replay bookmarks for a peer-response screen."""

import argparse
import csv
from datetime import datetime
import json
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import matplotlib.pyplot as plt
import numpy as np

from peer_responses import METRICS, nearest_peer, prepare, read_catalog, recorded_poses
from replay_web import PEER_PLOT, PEER_REVIEW


COLORS = ("#08786c", "#496e98", "#08786c")


def angle_error(dx, dz, yaw):
    bearing = np.rad2deg(np.arctan2(dx, dz))
    return np.abs((bearing - yaw + 180) % 360 - 180)


def candidates(directory, item, radius, min_start, edge_margin):
    raw = recorded_poses(directory, item)
    at = np.arange(3, item["n"] - 4)
    focal = prepare(raw, item, item, at, 3, 1, 3)
    copies = len(item["offsets"])
    options = dict(radius=radius, boundary=item["boundary"], seamless=item["seamless"],
                   copies=copies, edge_margin=edge_margin)
    choice, gap, dx, dz = nearest_peer(focal, focal, options, np.eye(16, dtype=bool).repeat(copies, axis=1))
    indexes = np.arange(len(at) - 4)
    tick = at[indexes]
    same_copy = np.ones_like(choice[indexes], dtype=bool)
    for offset in range(1, 5):
        same_copy &= choice[indexes] == choice[indexes + offset]
        same_copy &= (gap[indexes + offset] >= 2) & (gap[indexes + offset] <= radius)
    source = choice[indexes] // copies
    source_supported = np.isfinite(np.take_along_axis(focal["turn"][indexes], source, axis=1))
    start_yaw, end_yaw = raw[tick + 1, :, 2], raw[tick + 4, :, 2]
    start = angle_error(dx[indexes + 1], dz[indexes + 1], start_yaw)
    end = angle_error(dx[indexes + 4], dz[indexes + 4], end_yaw)
    cue_start = angle_error(dx[indexes], dz[indexes], start_yaw)
    cue_end = angle_error(dx[indexes], dz[indexes], end_yaw)
    bearing_start = np.rad2deg(np.arctan2(dx[indexes + 1], dz[indexes + 1]))
    bearing_drift = angle_error(dx[indexes + 4], dz[indexes + 4], bearing_start)
    improvement = start - end
    turn = focal["turn"][indexes]
    valid = (same_copy & source_supported & (gap[indexes] >= 2) & (gap[indexes] <= radius)
             & (start >= 35) & (start <= 130) & (end <= 30) & (improvement >= 25)
             & (cue_start - cue_end >= 30) & (bearing_drift <= 25)
             & (np.abs(turn) >= 30) & (np.abs(turn) <= 120)
             & (tick[:, None] >= min_start * 5))
    for index, rig in np.argwhere(valid):
        yield {
            "block": item["block"], "trial": item["trial"], "focal": int(rig + 1),
            "source": int(source[index, rig] + 1), "copy": int(choice[index, rig] % copies),
            "cue": float(tick[index] / 5), "start_error": float(start[index, rig]),
            "end_error": float(end[index, rig]), "turn": float(turn[index, rig]),
            "gap": float(gap[index, rig]),
        }


def choose_examples(directory, items, result):
    events = sorted((event for item in items for event in candidates(
        directory, item, result["radius_cm"], max(10, result["start_seconds"]),
        max(5, result["edge_margin_cm"]))),
        key=lambda event: event["start_error"] - event["end_error"], reverse=True)
    examples = []
    for event in events:
        if any(event["block"] == other["block"] or event["focal"] == other["focal"]
               or event["source"] == other["source"] for other in examples):
            continue
        examples.append(event)
        if len(examples) == 3:
            break
    return examples


def swarm_positions(ax, samples, center, clearance=13, max_steps=8):
    """Place points by display-space distance while preserving their measured values."""
    points = []
    steps = np.arange(1, max_steps+1)
    offsets = np.r_[0, np.column_stack((-steps, steps)).ravel()]
    for value in sorted(samples):
        x, y = ax.transData.transform((center, value))
        for offset in offsets:
            candidate = x + offset * clearance * .87
            if all((candidate - px)**2 + (y - py)**2 >= clearance**2 for px, py in points):
                break
        points.append((candidate, y))
    return ax.transData.inverted().transform(points)[:, 0]


def plot_trials(path, trials, result):
    values = np.asarray([[row[key] for row in trials] for key in ("observed", "other_trial", "difference")])
    fig, axes = plt.subplots(1, 2, figsize=(10, 4.65), dpi=175, width_ratios=(1.45, 1))
    fig.subplots_adjust(left=.093, right=.968, top=.73, bottom=.22, wspace=.28)
    fig.text(.09, .929, "Turning toward nearby Kannadi avatars", fontsize=18,
             fontweight="bold", color="#182c3d")
    stamp = datetime.strptime(result["run"], "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    fig.text(.09, .873, f"{stamp}  ·  {len(trials)} repeated stimulus trials",
             color="#466071", fontsize=10)
    fig.text(.09, .055, "Each point is one trial. Other-trial scenes use the same stage step and elapsed time.",
             fontsize=9, color="#466071")
    for ax, groups, labels, colors, title in (
        (axes[0], values[:2], ["Actual scene", "Other-trial scenes"], COLORS[:2], "Turning score (°)"),
        (axes[1], values[2:], ["Actual − other trial"], COLORS[2:], "Within-trial difference (°)"),
    ):
        positions = np.arange(len(groups))
        ax.set_title(title, fontsize=11, loc="left", fontweight="bold", pad=10, color="#182c3d")
        ax.set_xlim(-.65, len(groups) - .35)
        ax.set_xticks(positions, labels, color="#284354")
        ax.tick_params(axis="both", colors="#466071", labelsize=10, length=0, pad=7)
        ax.set_axisbelow(True)
        ax.grid(axis="y", alpha=.55, color="#cddade", linewidth=.7)
        ax.axhline(0, color="#758b96", linewidth=.9, linestyle="--")
        ax.spines[:].set_visible(False)
        for group, pos, color in zip(groups, positions, colors):
            if np.ptp(group):
                violin = ax.violinplot(group, positions=[pos], widths=.54, showextrema=False)
                violin["bodies"][0].set(facecolor=color, edgecolor="none", alpha=.26)
        ax.autoscale_view(scalex=False)
        fig.canvas.draw()
        for group, pos, color in zip(groups, positions, colors):
            ax.hlines(group.mean(), pos - .28, pos + .28, color=color, linewidth=1.8, zorder=3)
            ax.scatter(swarm_positions(ax, group, pos), sorted(group), s=19, c=color,
                       edgecolor="white", linewidth=.65, zorder=4)
    direction = int((values[2] > 0).sum())
    axes[1].text(.5, -.20, f"{direction}/{len(trials)} trials above zero",
                 transform=axes[1].transAxes, ha="center", color="#08786c", fontsize=10)
    axes[0].text(.5, -.20, "Line marks the across-trial mean",
                 transform=axes[0].transAxes, ha="center", color="#466071", fontsize=9)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path, help="Imported catalog or saved replay HTML")
    parser.add_argument("results", type=Path, help="Output directory from peer_responses.py")
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    result = json.loads((args.results / "peer_response_summary.json").read_text())
    if catalog["hz"] != 5 or result["condition"] != "Kannadi" or (result["lag_s"], result["after_s"]) != (.2, .6):
        parser.error("Use a Kannadi response screen from a 5 Hz catalog.")
    with (args.results / "peer_response_trials.csv").open(newline="") as stream:
        trials = [{key: int(row[key]) for key in ("trial", "block", "step")} |
                  {key: float(row[key]) for key in ("observed", "other_trial", "difference")}
                  for row in csv.DictReader(stream) if row["metric"] == METRICS[0]]
    items = {b["block"]: b for b in catalog["blocks"] if b["run"] == result["run"]}
    if ([row["block"] for row in trials] != result["blocks"] or len(trials) != result["trials"]
            or any(row["block"] not in items or any(
                row[key] != items[row["block"]][key] for key in ("trial", "step"))
                or items[row["block"]]["phase"] != "stimulus"
                or items[row["block"]]["condition"] != "Kannadi" for row in trials)):
        parser.error("The trial results do not match this replay catalog.")
    selected = [items[row["block"]] for row in trials]
    examples = choose_examples(args.catalog.parent, selected, result)
    review = dict(run=result["run"], trials=len(trials), radius=result["radius_cm"],
                  lag=result["lag_s"], window=result["after_s"], examples=examples)
    with TemporaryDirectory(dir=args.catalog.parent) as temp:
        plot, sidecar = Path(temp) / PEER_PLOT, Path(temp) / PEER_REVIEW
        plot_trials(plot, trials, result)
        sidecar.write_text(json.dumps(review, allow_nan=False, indent=2) + "\n")
        plot.replace(args.catalog.parent / plot.name)
        sidecar.replace(args.catalog.parent / sidecar.name)
    print(f"Published {len(trials)} trials and {len(examples)} replay examples beside {args.catalog.name}.")
    for event in examples:
        print(json.dumps(event))


if __name__ == "__main__":
    main()
