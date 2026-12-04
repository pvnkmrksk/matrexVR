"""Compare recorded movement and spacing across Blank, Swarm and Kannadi stages."""

import argparse
from collections import defaultdict
from datetime import datetime
from pathlib import Path
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import matplotlib.pyplot as plt
import numpy as np

from analyze import minimum_image
from avatar_encounters import arena_boundary, prepare_seconds, write_csv
from nearest_distances import nearest_median
from peer_response_review import swarm_positions
from peer_responses import read_catalog, recorded_poses, select_blocks
from replay_web import STAGE_PLOT


CONDITIONS = ("Blank", "Swarm", "Kannadi")
COLORS = ("#496e98", "#b96b20", "#08786c")
METRICS = (
    ("speed_cm_s", "Typical movement speed", "Median speed (cm/s)"),
    ("along_swarm_cm_s", "Speed in the swarm direction", "Mean signed speed (cm/s)"),
    ("nearest_center_cm", "Nearest tracked animal", "Median distance (cm)"),
)
MARCHING_METRICS = (
    ("walking_pct", "Time spent walking", "Walking animal-seconds (%)"),
    ("walking_alignment", "Agreement among walkers", "Mean pairwise cosine"),
    ("along_swarm_cm_s", "Movement along the swarm cue", "Signed speed (cm/s)"),
)


def complete_trials(catalog, run):
    kannadi = select_blocks(catalog, run, 110)
    stages = defaultdict(list)
    for block in catalog["blocks"]:
        if block["run"] == run and block["phase"] == "stimulus" and block["duration"] >= 110:
            stages[block["trial"], block["condition"]].append(block)
    trials = []
    for anchor in kannadi:
        groups = [stages[anchor["trial"], condition] for condition in CONDITIONS]
        if any(len(group) != 1 or group[0]["rigs"] != anchor["rigs"] for group in groups):
            raise ValueError(f"Trial {anchor['trial']} needs one complete stage per condition with the same rigs.")
        if not groups[1][0].get("swarmFlow"):
            raise ValueError(f"Trial {anchor['trial']} has no programmed swarm direction in the catalog.")
        trials.append(tuple(group[0] for group in groups))
    return kannadi[0], trials


def velocity_1s(raw, block, hz, seconds, eligible):
    frames = raw[:seconds * hz:hz]
    centers = frames[..., :2] * (100 / block["worldUnitsPerMetre"])
    dx = minimum_image(np.diff(centers, axis=0), arena_boundary(block))
    elapsed = np.diff(frames[..., 3], axis=0)
    return dx[eligible] / elapsed[eligible, None], centers


def walking_alignment(motion, eligible):
    """Return a direction-free measure whose expectation is zero for independent uniform headings."""
    speed = np.linalg.norm(motion, axis=-1)
    walking = eligible & (speed >= 1.)
    unit = np.divide(motion, speed[..., None], out=np.zeros_like(motion), where=walking[..., None])
    count = walking.sum(axis=-1)
    total = unit.sum(axis=-2)
    dot_sum = np.square(total).sum(axis=-1) - count
    return walking.sum() / eligible.sum() * 100, np.divide(
        dot_sum, count * (count - 1), out=np.full(len(count), np.nan), where=count > 1,
    )


def measure(directory, catalog, geometry, trials):
    hz = catalog["hz"]
    center_geometry = {**geometry, "offsets": [[0, 0]], "seamless": True}
    raw_geometry = {**center_geometry, "boundary": None, "seamless": False}
    rows = []
    for blocks in trials:
        raw = [recorded_poses(directory, block) for block in blocks]
        samples = [prepare_seconds(recording, block, geometry, hz) for recording, block in zip(raw, blocks)]
        seconds = min(len(item["pos"]) for item in samples)
        fresh = np.logical_and.reduce([item["fresh"][:seconds] for item in samples])
        inside = fresh & np.logical_and.reduce([item["inside"][:seconds] for item in samples])
        continuous = np.logical_and.reduce([item["continuous"][:seconds-1] for item in samples])
        if not continuous.any():
            raise ValueError(f"Trial {blocks[0]['trial']} has no one-second motion samples common to all stages.")
        mu = np.deg2rad(blocks[1]["swarmFlow"]["mu"])
        direction = np.array([np.sin(mu), np.cos(mu)])
        alignment = []
        for recording, block, sample in zip(raw, blocks, samples):
            motion, positions = velocity_1s(recording, block, hz, seconds, continuous)
            speed = np.linalg.norm(motion, axis=1)
            velocity = np.zeros((*continuous.shape, 2))
            velocity[continuous] = motion
            walking_pct, walking_cosine = walking_alignment(velocity, continuous)
            alignment.append(walking_cosine)
            wrapped = {"pos": sample["pos"][:seconds]}
            rows.append(dict(
                trial=block["trial"], condition=block["condition"], block=block["block"], step=block["step"],
                speed_cm_s=float(np.median(speed)), mean_speed_cm_s=float(np.mean(speed)),
                along_swarm_cm_s=float(np.mean(motion @ direction)),
                nearest_center_cm=nearest_median(wrapped, center_geometry, fresh),
                nearest_center_unwrapped_cm=nearest_median({"pos": positions}, raw_geometry, fresh),
                nearest_center_in_bounds_cm=nearest_median(wrapped, center_geometry, inside),
                motion_animal_seconds=int(continuous.sum()), swarm_direction_deg=blocks[1]["swarmFlow"]["mu"],
                walking_pct=float(walking_pct),
            ))
        common = np.isfinite(alignment).all(axis=0)
        for row, cosine in zip(rows[-len(blocks):], alignment):
            row["walking_alignment"] = float(cosine[common].mean()) if common.any() else None
    return rows


def by_condition(rows, metric):
    return np.array([[row[metric] for row in rows if row["condition"] == condition] for condition in CONDITIONS])


def plot(path, rows, run, trial_count, *, marching=False):
    fig, axes = plt.subplots(1, 3, figsize=(12.5, 5), dpi=165)
    fig.subplots_adjust(left=.077, right=.985, top=.73, bottom=.22, wspace=.37)
    when = datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    title = "Marching in Blank, Swarm and Kannadi" if marching else "What changed between Blank, Swarm and Kannadi?"
    fig.text(.073, .931, title,
             color="#182c3d", fontsize=18, fontweight="bold")
    fig.text(.073, .866, f"{when}  ·  16 tracked animals  ·  {trial_count} paired trials  ·  one-second samples",
             color="#466071", fontsize=10)
    for ax, (metric, title, unit) in zip(axes, MARCHING_METRICS if marching else METRICS):
        values = by_condition(rows, metric)
        values = np.asarray(values, dtype=float)
        ax.set_title(title, fontsize=11, loc="left", fontweight="bold", color="#182c3d", pad=10)
        ax.set_ylabel(unit, color="#466071", fontsize=9.5)
        ax.set_xticks(np.arange(len(CONDITIONS)), CONDITIONS)
        ax.set_xlim(-.60, 2.60)
        ax.tick_params(colors="#466071", length=0, pad=6)
        ax.spines[:].set_visible(False)
        ax.set_axisbelow(True)
        ax.grid(axis="y", color="#dce6e9", linewidth=.7)
        if metric in ("along_swarm_cm_s", "walking_alignment"):
            ax.axhline(0, color="#758b96", linewidth=.9, linestyle="--")
        for i, (group, color) in enumerate(zip(values, COLORS)):
            group = group[np.isfinite(group)]
            if group.size and np.ptp(group):
                violin = ax.violinplot(group, positions=[i], widths=.62, showextrema=False)
                violin["bodies"][0].set(facecolor=color, edgecolor="none", alpha=.28)
        ax.autoscale_view(scalex=False)
        fig.canvas.draw()
        for i, (group, color) in enumerate(zip(values, COLORS)):
            group = group[np.isfinite(group)]
            if not group.size:
                continue
            ax.hlines(np.median(group), i-.30, i+.30, color=color, linewidth=1.6, zorder=3)
            ax.scatter(swarm_positions(ax, group, i), sorted(group), s=19, c=color,
                       edgecolor="white", linewidth=.65, zorder=4)
    fig.text(.073, .086, "Each dot is one stage from a paired trial. Bars mark the median across trials.",
             color="#466071", fontsize=9.5)
    note = ("Walking is ≥1 cm/s. Agreement averages matched seconds with ≥2 walkers in each scene. Zero is chance for random directions."
            if marching else "The same tracked animals and sample times are used in each trial. Spacing uses the same wrapped distance in all three stages.")
    fig.text(.073, .045, note,
             color="#466071", fontsize=9.5)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog", type=Path)
    parser.add_argument("--run", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--publish", action="store_true", help="Show the plot beside the saved local replay.")
    parser.add_argument("--marching", action="store_true", help="Plot walking time, group direction agreement and signed motion along the swarm cue.")
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    try:
        geometry, trials = complete_trials(catalog, args.run)
        if not geometry["boundary"]:
            raise ValueError("This comparison needs the Kannadi arena dimensions for a common spacing rule.")
        rows = measure(args.catalog.parent, catalog, geometry, trials)
    except ValueError as error:
        parser.error(str(error))
    args.output.mkdir(parents=True, exist_ok=True)
    write_csv(args.output / "stage-comparison-trials.csv", rows)
    figure = args.output / ("marching-comparison.png" if args.marching else STAGE_PLOT)
    plot(figure, rows, args.run, len(trials), marching=args.marching)
    if args.publish:
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            path = Path(temp) / STAGE_PLOT
            path.write_bytes(figure.read_bytes())
            path.replace(args.catalog.parent / path.name)
    audit = [metric for metric, _, _ in METRICS] + [
        "mean_speed_cm_s", "nearest_center_unwrapped_cm", "nearest_center_in_bounds_cm",
    ]
    if args.marching:
        audit = [metric for metric, _, _ in MARCHING_METRICS]
    for metric in audit:
        values = by_condition(rows, metric)
        values = np.asarray(values, dtype=float)
        print(f"{metric}: {dict(zip(CONDITIONS, np.nanmedian(values, axis=1).round(3).tolist()))}")
        for first, second in ((1, 0), (2, 0), (1, 2)):
            delta = values[first] - values[second]
            print(f"  {CONDITIONS[first]} vs {CONDITIONS[second]}: median paired difference "
                  f"{np.nanmedian(delta):+.3f}; higher in {int((delta > 0).sum())}/{np.isfinite(delta).sum()} trials")


if __name__ == "__main__":
    main()
