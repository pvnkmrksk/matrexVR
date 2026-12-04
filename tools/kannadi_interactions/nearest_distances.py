"""Compare nearest-neighbor distances in paired Kannadi and Blank stages."""

import argparse
from datetime import datetime
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import matplotlib.pyplot as plt
import numpy as np

from avatar_encounters import COLORS, geometry_at_seconds, matched_stimulus_pairs, prepare_seconds, write_csv
from peer_response_review import swarm_positions
from peer_responses import read_catalog, recorded_poses
from replay_web import NEIGHBOR_PLOT


def nearest_median(samples, geometry, eligible):
    _, gaps = geometry_at_seconds(samples, geometry, eligible)
    nearest = np.where(np.isfinite(gaps), gaps, np.inf).min(axis=(2, 3))
    supported = nearest[np.isfinite(nearest)]
    if not len(supported):
        raise ValueError("A trial has no seconds with two jointly tracked animals.")
    return float(np.median(supported))


def measure(catalog_path, pairs, hz):
    rows = []
    geometry = pairs[0][0]
    centers = {**geometry, "offsets": [[0, 0]]}
    for blocks in pairs:
        samples = [prepare_seconds(recorded_poses(catalog_path.parent, block), block, geometry, hz) for block in blocks]
        seconds = min(len(item["pos"]) for item in samples)
        for sample in samples:
            sample["pos"] = sample["pos"][:seconds]
        shared_tracking = samples[0]["fresh"][:seconds] & samples[1]["fresh"][:seconds]
        shared_arena = shared_tracking & samples[0]["inside"][:seconds] & samples[1]["inside"][:seconds]
        row = dict(trial=blocks[0]["trial"], kannadi_block=blocks[0]["block"], blank_block=blocks[1]["block"])
        for label, sample in zip(("kannadi", "blank"), samples):
            row[f"{label}_avatar_cm"] = nearest_median(sample, geometry, shared_tracking)
            row[f"{label}_center_cm"] = nearest_median(sample, centers, shared_tracking)
            row[f"{label}_in_bounds_avatar_cm"] = nearest_median(sample, geometry, shared_arena)
        rows.append(row)
    return rows


def distances(rows, target):
    return np.asarray([[row[f"{condition}_{target}_cm"] for row in rows] for condition in ("kannadi", "blank")])


def plot(path, rows, run):
    fig, axes = plt.subplots(1, 2, figsize=(10.5, 5), dpi=165)
    fig.subplots_adjust(left=.085, right=.97, top=.73, bottom=.25, wspace=.34)
    when = datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    fig.text(.08, .92, "How close was the nearest neighbor?", color="#182c3d", fontsize=20, fontweight="bold")
    fig.text(.08, .85, f"{when}  ·  {len(rows)} paired trials  ·  one sample per second",
             color="#466071", fontsize=10)
    for ax, target, title in zip(axes, ("avatar", "center"), ("Nearest peer avatar", "Nearest tracked animal center")):
        values = distances(rows, target)
        ax.set_title(title, fontsize=11, loc="left", fontweight="bold", color="#182c3d", pad=10)
        ax.set_ylabel("Distance (cm)", color="#466071")
        ax.set_xticks([0, 1], ["Kannadi", "Blank"])
        ax.set_xlim(-.58, 1.58)
        ax.tick_params(colors="#466071", length=0, pad=6)
        ax.spines[:].set_visible(False)
        ax.set_axisbelow(True)
        ax.grid(axis="y", color="#dce6e9", linewidth=.7)
        for i, (group, color) in enumerate(zip(values, COLORS)):
            if np.ptp(group):
                violin = ax.violinplot(group, positions=[i], widths=.56, showextrema=False)
                violin["bodies"][0].set(facecolor=color, edgecolor="none", alpha=.28)
        ax.autoscale_view(scalex=False)
        fig.canvas.draw()
        for i, (group, color) in enumerate(zip(values, COLORS)):
            ax.hlines(np.median(group), i-.28, i+.28, color=color, linewidth=1.6, zorder=3)
            ax.scatter(swarm_positions(ax, group, i), sorted(group), s=19, c=color,
                       edgecolor="white", linewidth=.65, zorder=4)
        closer = int((values[0] < values[1]).sum())
        ax.text(.5, -.215, f"Closer in Kannadi in {closer}/{len(rows)} trials",
                transform=ax.transAxes, ha="center", color="#466071", fontsize=10)
    fig.text(.08, .085, "Each dot is the median distance for one stage. Bars mark the median across trials.",
             color="#466071", fontsize=9.5)
    fig.text(.08, .045, "Both stages use the same arena wrapping. Blank avatars were calculated from the recorded tracks and were never displayed.",
             color="#466071", fontsize=9.5)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--publish", action="store_true", help="Show the plot beside the saved local replay.")
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    try:
        pairs = matched_stimulus_pairs(catalog, args.run)
        rows = measure(args.catalog, pairs, catalog["hz"])
    except ValueError as error:
        parser.error(str(error))
    args.output.mkdir(parents=True, exist_ok=True)
    write_csv(args.output / "nearest-neighbor-distance-trials.csv", rows)
    figure = args.output / NEIGHBOR_PLOT
    plot(figure, rows, args.run)
    if args.publish:
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            path = Path(temp) / NEIGHBOR_PLOT
            path.write_bytes(figure.read_bytes())
            path.replace(args.catalog.parent / path.name)
    for target in ("avatar", "center", "in_bounds_avatar"):
        values = distances(rows, target)
        print(f"{target}: Kannadi/Blank {np.median(values, axis=1).round(3)} cm; "
              f"median paired difference {np.median(values[0]-values[1]):+.3f} cm; "
              f"closer in {int((values[0] < values[1]).sum())}/{len(rows)} Kannadi trials")


if __name__ == "__main__":
    main()
