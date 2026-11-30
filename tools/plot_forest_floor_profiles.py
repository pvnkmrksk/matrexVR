#!/usr/bin/env python3
"""Plot the left and right longitudinal profiles measured by the Unity forest-floor validation."""
import argparse
from collections import defaultdict
import json
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.lines import Line2D
from matplotlib import patheffects
from matplotlib.ticker import MaxNLocator

LAYOUTS = {
    "RoughRough": "Both rough",
    "RoughSmooth": "Rough left\nSmooth right",
    "SmoothRough": "Smooth left\nRough right",
    "SmoothSmooth": "Both smooth",
}
LEGACY_MODES = {
    "matched-terrain": "Visual and\nnavigational",
    "visual-terrain_navigation-flat": "Visual only",
    "visual-flat_navigation-terrain": "Navigational\nonly",
    "matched-flat": "No rugosity",
}
CONDITIONS = {
    1: "Terrain-following\nwalk",
    2: "Flat level\nwalk",
    3: "Level gaze\nover terrain",
    4: "Terrain tilt over\nflat ground",
}
TRACES = {
    "visual": ("Visible ground", "#20809a", "-", 2.7),
    "ground": ("Height reference", "#d97323", (0, (3, 2)), 1.5),
    "eye": ("Ant eye", "#662d91", "-", 1.2),
}


def draw_gaze(axis, samples, every, length):
    """Show the recorded forward direction projected into the Z/Y plane, at each sampled eye."""
    points = samples[every // 2::every]
    arrows = axis.quiver([p["z"] for p in points], [p["eye"] for p in points],
                [p["forwardZ"] for p in points], [p["forwardY"] for p in points],
                # Screen-space directions keep the true pitch despite the exaggerated height scale.
                angles="uv", scale_units="inches", scale=1/length, units="inches",
                width=.014, headwidth=3.8, headlength=4.8, color="#352d48", zorder=4)
    arrows.set_path_effects([patheffects.Stroke(linewidth=1.3, foreground="white"), patheffects.Normal()])


def plot(rows, output):
    numbered = all("condition" in row for row in rows)
    tilt_only = numbered and all("slopeGround" in p for p in rows if p["condition"] == 4)
    modes = dict(CONDITIONS) if numbered else LEGACY_MODES
    if numbered and not tilt_only:
        modes[4] = "Lowered plane\n+ terrain pose"
    condition_field = "condition" if numbered else "mode"
    profiles = defaultdict(list)
    for row in rows:
        if row["layout"] in LAYOUTS and row[condition_field] in modes:
            profiles[row["layout"], row[condition_field], row["x"]].append(row)
    tracks = sorted({key[2] for key in profiles})
    if len(tracks) < 2 or tracks[0] >= 0 or tracks[-1] <= 0:
        raise ValueError("Both left and right longitudinal profiles are required.")
    sides = (tracks[0], tracks[-1])
    figure = plt.figure(figsize=(14, 8.5), facecolor="white")
    grid = figure.add_gridspec(len(modes), len(LAYOUTS), top=.78, bottom=.15,
                               left=.15, right=.985, wspace=.18, hspace=.34)
    first = None
    for column, (layout, title) in enumerate(LAYOUTS.items()):
        for row_index, (mode, label) in enumerate(modes.items()):
            pair = grid[row_index, column].subgridspec(1, 2, wspace=.12)
            for side, x in enumerate(sides):
                samples = sorted(profiles[layout, mode, x], key=lambda row: row["z"])
                z = [sample["z"] for sample in samples]
                if len(z) < 2 or len(set(z)) != len(z):
                    raise ValueError(f"Missing or duplicate positions for {layout}, {mode}, x={x}.")
                axis = figure.add_subplot(pair[0, side], sharex=first, sharey=first)
                if first is None:
                    first = axis
                for key, (_, color, style, width) in TRACES.items():
                    axis.plot(z, [sample[key] for sample in samples], color=color,
                              linestyle=style, linewidth=width)
                if numbered and mode == 3:
                    axis.plot(z, [p["collisionY"] for p in samples], color="#5a6270", ls=":", lw=1.1)
                if tilt_only and mode == 4:
                    axis.plot(z, [p["slopeGround"] for p in samples], color="#5a6270", ls=":", lw=1.2)
                if numbered:
                    draw_gaze(axis, samples, every=17, length=.105)
                axis.spines[["top", "right", "left"]].set_visible(False)
                axis.spines["bottom"].set_color("#b4babc")
                axis.grid(axis="y", color="#dce2e4", linewidth=.6)
                axis.set_axisbelow(True)
                axis.margins(x=.025)
                axis.set_xticks((z[0], (z[0] + z[-1]) / 2, z[-1]))
                axis.yaxis.set_major_locator(MaxNLocator(nbins=4, integer=True))
                axis.tick_params(length=0, pad=3, labelsize=8, labelcolor="#455355",
                                 labelleft=column == 0 and side == 0, labelbottom=row_index == len(modes) - 1)
                if row_index == len(modes) - 1:
                    ticks = axis.get_xticklabels()
                    ticks[0].set_ha("left")
                    ticks[-1].set_ha("right")
                if row_index == 0:
                    axis.set_title("Left track" if side == 0 else "Right track", fontsize=9, color="#455355")
                if side == 0 and column == 0:
                    axis.text(-.32, .50, label, transform=axis.transAxes, ha="right", va="center",
                              fontsize=11, weight="semibold", color="#193138")
        group_box = grid[0, column].get_position(figure)
        figure.text(group_box.x0 + group_box.width / 2, .858, title, ha="center", va="center",
                    fontsize=12, weight="semibold", color="#193138")
    legend = [Line2D([0], [0], color=color, linestyle=style, linewidth=width, label=name)
              for name, color, style, width in TRACES.values()]
    figure.text(.025, .962, "Ant-height profiles across the forest floor", fontsize=23, weight="semibold",
                color="#193138", va="center")
    figure.legend(handles=legend, loc="upper right", bbox_to_anchor=(.99, .985), ncol=3, frameon=False,
                  handlelength=2.1, columnspacing=1.3, fontsize=10)
    figure.text(.025, .913, f"Unity samples along the approach, at x = {sides[0]:g} cm (left) and "
                f"+{sides[1]:g} cm (right). All panels share the same height scale.", fontsize=12,
                color="#455355")
    figure.text(.025, .807, "Height (cm)", fontsize=10, color="#455355")
    figure.text(.555, .087, "Forward distance from the runway start (cm)", ha="center", fontsize=12,
                color="#193138")
    if tilt_only:
        note = "Arrows show true gaze pitch. Heights are exaggerated. Dotted lines show the underlying flat collider or the hidden terrain used for tilt."
    elif numbered:
        note = "Arrows show measured pitch. Dotted lines show the flat collider. This earlier survey used a lowered floor."
    else:
        note = "Earlier treatment definitions. The dashed line marks the navigation ground. Heights are relative to the runway."
    figure.text(.125, .046, note, fontsize=10, color="#455355")
    figure.savefig(output, dpi=160)
    plt.close(figure)


def plot_conflict(rows, output):
    modes = ("visual-terrain_navigation-flat", "visual-flat_navigation-terrain")
    selected = [point for point in rows if point["layout"] == "RoughSmooth" and point["x"] == -100]
    paths = [sorted((p for p in selected if p["mode"] == mode), key=lambda p: p["z"]) for mode in modes]
    if not all(paths):
        raise ValueError("Both cue-conflict modes are required on the rough left track at x = −100 cm.")
    # Label the deepest measured crossing for each cue conflict on this transect.
    crossings = [max(path, key=lambda p: p["visual"] - p["eye"]) for path in paths]
    if any(p["eye"] >= p["visual"] for p in crossings):
        raise ValueError("The sample has no eye/visible-ground crossing for one or both modes.")
    start = max(paths[0][0]["z"], min(p["z"] for p in crossings) - 35)
    stop = min(paths[0][-1]["z"], max(p["z"] for p in crossings) + 25)
    figure, axes = plt.subplots(1, 2, figsize=(10, 4.6), sharex=True, sharey=True)
    figure.subplots_adjust(left=.085, right=.98, top=.715, bottom=.24, wspace=.12)
    titles = ("Visual only", "Navigational only")
    for ax, path, crossing, title in zip(axes, paths, crossings, titles):
        points = [p for p in path if start <= p["z"] <= stop]
        z = [p["z"] for p in points]
        for key, (_, color, style, width) in TRACES.items():
            ax.plot(z, [p[key] for p in points], color=color, linestyle=style, linewidth=width,
                    marker="." if key == "eye" else None, markersize=4)
        xx, top, bottom = crossing["z"], crossing["visual"], crossing["eye"]
        ax.annotate("", xy=(xx, top), xytext=(xx, bottom),
                    arrowprops={"arrowstyle": "|-|", "lw": 1.25, "color": "#202d31"})
        ax.set_title(title, fontsize=13, loc="left", fontweight="semibold", color="#193138")
        ax.text(.01, -.31, f"At z = {xx:g} cm, the eye is {top-bottom:.2f} cm below visible ground.",
                transform=ax.transAxes, fontsize=9.5, color="#193138")
        ax.spines[["right", "top", "left"]].set_visible(False)
        ax.spines["bottom"].set_color("#aab6b9")
        ax.tick_params(length=0, pad=4, labelsize=9)
        ax.grid(axis="y", color="#dce2e4", lw=.65)
        ax.set_axisbelow(True)
        ax.margins(y=.1)
    axes[0].set_ylabel("Height above runway (cm)", fontsize=10)
    figure.text(.033, .946, "Where the eye crosses the visible ground", fontsize=21,
                weight="semibold", color="#193138")
    figure.text(.034, .889, "Rough-left, smooth-right forest floor  ·  measured left track (x = −100 cm)",
                fontsize=11, color="#455355")
    handles = [Line2D([0], [0], color=color, linestyle=style, linewidth=width, label=name)
               for name, color, style, width in TRACES.values()]
    figure.legend(handles=handles, loc="upper left", bbox_to_anchor=(.025, .87), ncol=3,
                  frameon=False, fontsize=10)
    figure.text(.53, .132, "Forward distance from the runway start (cm)", ha="center", fontsize=11)
    figure.savefig(output, dpi=160)
    plt.close(figure)


def plot_condition_example(rows, output):
    """Compare all four poses along the same rough transect, including a ridge and a depression."""
    if not rows or any("condition" not in p for p in rows):
        raise ValueError("Re-run the Unity terrain survey to capture forward vectors for the gaze diagram.")
    sample = [p for p in rows if p["layout"] == "RoughSmooth" and p["x"] == -100 and 275 <= p["z"] <= 325]
    tilt_only = all("slopeGround" in p for p in sample if p["condition"] == 4)
    titles = [label.replace("\n", " ") for label in CONDITIONS.values()]
    if not tilt_only:
        titles[3] = "Lowered plane with terrain tilt"
    figure, axes = plt.subplots(2, 2, figsize=(10, 6.7), sharex=True, sharey=True)
    figure.subplots_adjust(left=.088, right=.98, top=.765, bottom=.16, wspace=.13, hspace=.36)
    for condition, (ax, title) in enumerate(zip(axes.flat, titles), 1):
        points = sorted((p for p in sample if p["condition"] == condition), key=lambda p: p["z"])
        if len(points) < 3:
            raise ValueError(f"Missing rough-left measurements for condition {condition}.")
        z = [p["z"] for p in points]
        for key, (_, color, style, width) in TRACES.items():
            ax.plot(z, [p[key] for p in points], color=color, linestyle=style, linewidth=width)
        if condition == 3:
            ax.plot(z, [p["collisionY"] for p in points], color="#5a6270", ls=":", lw=1.5)
        if condition == 4 and tilt_only:
            ax.plot(z, [p["slopeGround"] for p in points], color="#5a6270", ls=":", lw=1.5)
        draw_gaze(ax, points, every=2, length=.24)
        ax.set_title(title, loc="left", weight="semibold", color="#193138", fontsize=12)
        ax.grid(axis="y", color="#dce2e4", lw=.6)
        ax.set_axisbelow(True)
        ax.spines[["right", "top", "left"]].set_visible(False)
        ax.spines["bottom"].set_color("#aab6b9")
        ax.tick_params(length=0, pad=3, labelsize=9)
        ax.margins(x=.055, y=.1)
        ax.set_aspect("equal", adjustable="box")
    figure.text(.032, .95, "Eye height and gaze over the same forest-floor ridge", fontsize=18,
                weight="semibold", color="#193138")
    figure.text(.032, .895, "Measured Unity poses along the rough-left track, 100 cm left of the runway centerline.",
                fontsize=11, color="#455355")
    handles = [Line2D([0], [0], color=color, linestyle=style, linewidth=width, label=name)
               for name, color, style, width in TRACES.values()]
    handles.append(Line2D([0], [0], color="#5a6270", ls=":", lw=1.5, label="Hidden reference"))
    handles.append(Line2D([0], [0], marker=r"$\rightarrow$", color="#352d48", ls="none",
                          markersize=16, label="Gaze direction"))
    figure.legend(handles=handles, loc="upper left", bbox_to_anchor=(.024, .882), ncol=5, frameon=False,
                  handlelength=2.0, columnspacing=1.35, fontsize=10)
    figure.supylabel("Height above runway (cm)", x=.017, fontsize=11)
    figure.text(.53, .089, "Forward distance from the runway start (cm)", ha="center", fontsize=12)
    note = ("Dotted lines show the flat collider or the hidden terrain supplying tilt."
            if tilt_only else "The dotted line shows the flat collider.")
    figure.text(.087, .038, "Both axes use the same physical scale. " + note, fontsize=9, color="#455355")
    figure.savefig(output, dpi=160)
    plt.close(figure)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report", type=Path, help="results.json from the forest-floor Unity validation")
    examples = parser.add_mutually_exclusive_group()
    examples.add_argument("--condition-example", action="store_true", help="Plot height and gaze in the four forest-floor experiments")
    examples.add_argument("--conflict-example", action="store_true", help="Plot the older unnumbered cue-conflict survey")
    parser.add_argument("--output", type=Path, help="Image path (default beside the report)")
    args = parser.parse_args()
    report = json.loads(args.report.read_text())
    if args.condition_example:
        output = args.output or args.report.with_name("forest-floor-eye-and-gaze.png")
        plot_condition_example(report["rows"], output)
    elif args.conflict_example:
        if any("condition" in p for p in report["rows"]):
            parser.error("--conflict-example is for older surveys; use --condition-example for a forest-floor report.")
        output = args.output or args.report.with_name("forest-floor-cue-conflicts.png")
        plot_conflict(report["rows"], output)
    else:
        output = args.output or args.report.with_name("forest-floor-profiles.png")
        plot(report["rows"], output)
    print(output.resolve())


if __name__ == "__main__":
    main()
