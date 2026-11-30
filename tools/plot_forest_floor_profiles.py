#!/usr/bin/env python3
"""Plot the left and right longitudinal profiles measured by the Unity forest-floor validation."""
import argparse
from collections import defaultdict
from io import StringIO
import json
import math
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np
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
    4: "Terrain-following\nover flat ground",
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
    tilt_only = numbered and any(p.get("mode") == "flat-height-terrain-tilt" for p in rows)
    modes = dict(CONDITIONS) if numbered else LEGACY_MODES
    if tilt_only:
        modes[4] = "Terrain tilt over\nflat ground"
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
        note = "Arrows show measured pitch. Heights are exaggerated. In the last row the dashed line is the hidden terrain supporting the eye."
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
    """Draw the visual-floor × gaze paradigm using matched, measured eye poses."""
    section = [p for p in rows if p["layout"] == "RoughSmooth" and p["x"] == -100
               and 275 <= p["z"] <= 325]
    profiles = {mode: sorted((p for p in section if p.get("condition") == mode),
                             key=lambda p: p["z"]) for mode in CONDITIONS}
    # Identical horizontal spacing lets readers compare the direction at the same location.
    stations = (280, 290, 300, 310, 320)
    for mode, profile in profiles.items():
        if not set(stations).issubset(p["z"] for p in profile):
            raise ValueError(f"Missing measured gaze stations for condition {mode}.")
    flat_tilt = any(p.get("mode") == "flat-height-terrain-tilt" for p in profiles[4])
    heights = [p[key] for profile in profiles.values() for p in profile
               for key in ("visual", "eye", "collisionY", "slopeGround", "ground") if p.get(key) is not None]
    ylim = min(-14.7, min(heights) - 2), max(9.7, max(heights) + 3)
    text, muted = "#19363a", "#465f64"
    floor, fill = "#237267", "#daebe6"
    gaze, eye, hidden = "#41283e", "#be6a50", "#5e6b76"
    figure = plt.figure(figsize=(11.8, 8.4), facecolor="white")
    # The upper captions, square data units, and tick labels each have dedicated space.
    grid = figure.add_gridspec(2, 2, left=.155, right=.973, bottom=.145, top=.709,
                               wspace=.115, hspace=.27)
    figure.text(.04, .95, "Eye height and gaze over the forest floor", color=text,
                fontsize=23, weight="semibold", va="center")
    controls = profiles[2]
    clearance = controls[0]["eye"] - controls[0]["visual"]
    constant_clearance = all(math.isclose(p["eye"] - p["visual"], clearance, abs_tol=1e-4)
                             for profile in profiles.values() for p in profile)
    subtitle = (f"The ant moves from left to right, {clearance:.2g} cm above the visible floor."
                if constant_clearance else "The ant moves from left to right. Arrows mark its measured gaze.")
    figure.text(.041, .894, subtitle,
                color=muted, fontsize=12.5, va="center")

    handles = [
        Line2D([], [], color=floor, linewidth=2.7, label="Visible floor"),
        Line2D([], [], color=eye, linewidth=1.3, marker="o", markersize=4,
               markerfacecolor=gaze, markeredgecolor="white", markeredgewidth=.55, label="Eye path"),
        Line2D([], [], color=gaze, linestyle="none", marker=r"$\rightarrow$",
               markersize=17, label="Gaze direction"),
    ]
    figure.legend(handles=handles, loc="center left", bbox_to_anchor=(.039, .834), ncol=3,
                  borderaxespad=0, frameon=False, handlelength=2, columnspacing=2,
                  labelcolor=text, fontsize=10.7)
    for index, mode in enumerate((1, 3, 4, 2)):
        row_index, column = divmod(index, 2)
        ax = figure.add_subplot(grid[row_index, column])
        points = profiles[mode]
        z = [p["z"] for p in points]
        visible = [p["visual"] for p in points]
        ax.set(xlim=(273.5, 327), ylim=ylim)
        ax.set_aspect("equal", adjustable="box")
        ax.set_axisbelow(True)
        ax.set_xticks(stations)
        ax.yaxis.set_major_locator(MaxNLocator(nbins=5, steps=[1, 2, 5, 10]))
        ax.grid(axis="y", color="#e5ebeb", lw=.65)
        ax.spines[["top", "left", "right"]].set_visible(False)
        ax.spines["bottom"].set_color("#a9b9b8")
        ax.spines["bottom"].set_linewidth(.75)
        ax.tick_params(colors=muted, labelsize=9.3, length=0, pad=4,
                       labelleft=column == 0, labelbottom=row_index == 1)
        ax.fill_between(z, visible, ax.get_ylim()[0], color=fill, zorder=1)
        if mode == 3 or mode == 4:
            key = "collisionY" if mode == 3 else ("slopeGround" if flat_tilt else "ground")
            ax.plot(z, [p[key] for p in points], color=hidden, lw=1.4,
                    linestyle=(0, (2, 2.4)), zorder=2)
        ax.plot(z, visible, color=floor, lw=2.25, solid_capstyle="round", zorder=3)
        ax.plot(z, [p["eye"] for p in points], color=eye, lw=1.3, zorder=4)

        anchors = [p for p in points if p["z"] in stations]
        arrow_length = 3.9  # Schematic length in cm. Orientation comes from Unity's forward vector.
        vector_lengths = [math.hypot(p["forwardZ"], p["forwardY"]) for p in anchors]
        if not all(vector_lengths):
            raise ValueError("A recorded gaze has no direction in the forward/vertical plane.")
        ax.quiver([p["z"] for p in anchors], [p["eye"] for p in anchors],
                  [arrow_length * p["forwardZ"] / length for p, length in zip(anchors, vector_lengths)],
                  [arrow_length * p["forwardY"] / length for p, length in zip(anchors, vector_lengths)],
                  angles="xy", scale_units="xy", scale=1, units="inches", width=.024,
                  headwidth=4.7, headlength=5.5, headaxislength=4.8,
                  color=gaze, edgecolor="white", linewidth=.45, zorder=5)
        ax.scatter([p["z"] for p in anchors], [p["eye"] for p in anchors],
                   s=17, color=gaze, edgecolors="white", linewidths=.6, zorder=6)
        title = CONDITIONS[mode].replace("\n", " ")
        if mode == 4 and flat_tilt:
            title = "Terrain tilt over flat ground"
        ax.set_title(title, loc="left", fontsize=13.7, weight="semibold", pad=5, color=text)
        if row_index == 0:
            box = ax.get_position()
            heading = ("Gaze follows slope", "Gaze stays level")[column]
            figure.text(box.x0, .771, heading, color=muted, fontsize=11.2, weight="semibold")
            figure.add_artist(Line2D([box.x0, box.x1], [.753, .753], transform=figure.transFigure,
                                     color="#b7c9c6", lw=.9))
        if mode == 3:
            point = min(points, key=lambda p: abs(p["z"] - 315))
            ax.annotate("Flat collider", (point["z"], point["collisionY"]), xytext=(0, 4),
                        textcoords="offset points", ha="center", va="bottom", fontsize=9, color=hidden)
        if mode == 4:
            point = next(p for p in points if p["z"] == 310)
            key = "slopeGround" if flat_tilt else "ground"
            ax.annotate("Hidden terrain", (310, point[key]), xytext=(299, -9.3),
                        ha="center", va="center", fontsize=9, color=hidden,
                        arrowprops=dict(arrowstyle="-", color=hidden, lw=.75))
        if mode == 2:
            point = min(points, key=lambda p: abs(p["z"] - 285))
            x, bottom, top = point["z"], point["visual"], point["eye"]
            ax.vlines(x, bottom, top, color=text, lw=.9, zorder=5)
            ax.hlines((bottom, top), x-.48, x+.48, color=text, lw=.9, zorder=5)
            ax.annotate(f"{top-bottom:g} cm", xy=(x, top), xytext=(x+2.2, top+3.1),
                        fontsize=10, color=text, weight="semibold", ha="left", va="bottom",
                        arrowprops=dict(arrowstyle="-", color=muted, lw=.75, shrinkA=1, shrinkB=2))
        if column == 0:
            box = ax.get_position()
            figure.text(.039, (box.y0 + box.y1) / 2,
                        ("Visible\nrelief", "Flat\nfloor")[row_index], linespacing=1.13,
                        va="center", ha="left", fontsize=12, color=text, weight="semibold")
            ax.set_ylabel("Height (cm)", fontsize=9.8, color=muted, labelpad=3)

    figure.text(.54, .095, "Forward distance from runway start (cm)", ha="center",
                color=muted, fontsize=10.4)
    figure.text(.04, .034, "Measured on the rough-left track, 100 cm left of center. "
                "Heights are relative to the runway. Both axes use the same scale.",
                fontsize=9.4, color=muted)
    save_illustration(figure, output)


def plot_runway_schematic(output):
    """Illustrate the four cue combinations using one identical runway and rough profile."""
    # Draw a level approach, then alternate crests and troughs. The straight part
    # of each face is longer than its arrow, even after rounding both ends.
    # Each rounded join starts and ends the same horizontal distance from its vertex.
    round_x = .7
    runway_end = 14.
    run = np.array([0, runway_end + round_x, 21, 28, 35, 42, 49, 56, 63])
    rise = np.array([0, 0, 1.0, -3.7, .65, -1.85, 1.15, -4.2, -.3])
    corners = np.column_stack((run, rise))
    profile = [corners[0]]
    t = np.linspace(0, 1, 19)[:, None]
    for previous, corner, following in zip(corners, corners[1:], corners[2:]):
        approach, departure = corner - previous, following - corner
        entry = corner - round_x * approach / approach[0]
        exit_point = corner + round_x * departure / departure[0]
        profile.extend((1 - t)**2 * entry + 2 * (1 - t) * t * corner + t**2 * exit_point)
    profile.append(corners[-1])
    x, rough = np.array(profile).T
    flat = np.zeros_like(x)

    clearance = 1.7  # Default vertical eye clearance in the four forest-floor presets (cm).
    # Each shaft lies entirely within one straight face. Derive its direction
    # from the very same two vertices used to draw that face.
    stations = np.arange(2.35, run[-1], 7.)
    faces = np.searchsorted(run[1:], stations)
    slope = np.diff(rise)[faces] / np.diff(run)[faces]
    relief_at_eye = rise[faces] + slope * (stations - run[faces])
    ink, muted = "#183438", "#486569"
    green, fill = "#22695d", "#e0eee7"
    arrow_color, eye_color, ghost = "#452a40", "#bc745d", "#667480"
    fig = plt.figure(figsize=(12.3, 9.3), facecolor="white")
    grid = fig.add_gridspec(4, 1, left=.264, right=.976, bottom=.077, top=.78, hspace=.25,
                            height_ratios=(8.4, 8.4, 8.4, 16.2))
    fig.text(.044, .948, "Eye height and gaze over the forest floor", va="center",
             fontsize=23, weight="semibold", color=ink)
    fig.text(.045, .888, "The ant walks to the right. Each bracket measures eye height above the surface the ant follows.",
             fontsize=11.6, color=muted)
    handles = [
        Line2D([], [], color=green, lw=2.4, label="Visible floor"),
        Line2D([], [], color=eye_color, lw=1.3, label="Eye path"),
        Line2D([], [], color=arrow_color, ls="none", marker=r"$\rightarrow$", markersize=17, label="Gaze"),
        Line2D([], [], color=ghost, lw=1.3, ls=(0, (2.4, 2.6)), label="Hidden reference"),
    ]
    fig.legend(handles=handles, loc="center left", bbox_to_anchor=(.043, .837), ncol=4,
               borderaxespad=0, handlelength=2.1, columnspacing=1.8, frameon=False, labelcolor=ink)

    # Illustrate the measured rough-left / smooth-right shelf to the nearest cm.
    # The rough transect is schematic. The runtime bakes the shelf from the whole layout.
    low_plane = -11.
    experiments = (
        ("1   Terrain-following walk", "The eye rises, falls and tilts\nwith the visible terrain.", rough, rough, True),
        ("2   Flat level walk", "The eye stays level above\nthe flat runway-height floor.", flat, flat, False),
        ("3   Level gaze over terrain", "The eye rises and falls.\nGaze stays horizontal.", rough, rough, False),
        ("4   Terrain-following\n     over flat ground", "The eye rises, falls and tilts\nwith the hidden terrain.", flat + low_plane, rough, True),
    )
    for row, (title, description, visible, support, tilt) in enumerate(experiments):
        ax = fig.add_subplot(grid[row, 0])
        bottom = low_plane - 1.6 if row == 3 else -4.8
        ax.set(xlim=(-.35, 63.4), ylim=(bottom, 3.6))
        ax.set_aspect("equal", adjustable="box")
        ax.set_axis_off()
        ax.fill_between(x, visible, bottom, color=fill, zorder=1)
        ax.axvline(runway_end, color="#aec4bb", lw=.85, ls=(0, (2, 3)), zorder=2)
        if row == 2:
            terrain_part = x >= runway_end
            ax.plot(x[terrain_part], flat[terrain_part], color=ghost, lw=1.2,
                    ls=(0, (2.4, 2.6)), zorder=3)
        if row == 3:
            ax.plot(x, support, color=ghost, lw=1.5, ls=(0, (2.4, 2.6)), zorder=3)
            ax.text(62.5, low_plane+.55, "Visible plane  ·  1st percentile", ha="right",
                    va="bottom", color=green, fontsize=9.4)
        ax.plot(x, visible, color=green, lw=2.3, solid_capstyle="round", zorder=4)
        ax.plot(x, support + clearance, color=eye_color, lw=1.15, zorder=4)
        direction = slope if tilt else np.zeros_like(slope)
        length = 2.55 / np.hypot(1., direction)
        eye = (relief_at_eye if support is rough else np.zeros_like(stations)) + clearance
        ax.quiver(stations, eye, length, length * direction, angles="xy", scale_units="xy", scale=1,
                  units="inches", width=.027, headwidth=4, headlength=4.3, headaxislength=3.8,
                  color=arrow_color, pivot="tail", zorder=6)
        marker_x = 6.7
        ax.vlines(marker_x, 0, clearance, color=ink, lw=.9, zorder=7)
        ax.hlines([0, clearance], marker_x-.30, marker_x+.30, color=ink, lw=.9, zorder=7)
        ax.annotate(f"{clearance:g} cm", (marker_x, clearance), xytext=(0, 3.0),
                    ha="center", va="bottom", textcoords="offset points", color=ink, fontsize=8.3)
        box = ax.get_position()
        center = .5 * (box.y0 + box.y1)
        fig.text(.044, center+.012, title, ha="left", va="bottom", color=ink,
                 fontsize=12.3, weight="semibold", linespacing=1.08)
        fig.text(.044, center-.002, description, ha="left", va="top",
                 color=muted, fontsize=9.3, linespacing=1.25)
        if row == 0:
            trans = ax.get_xaxis_transform()
            for start, stop, label in [(0, runway_end, "Level runway"), (runway_end, run[-1], "Rough patch")]:
                ax.plot([start+.25, stop-.25], [1.07, 1.07], transform=trans, clip_on=False,
                        color="#bbcac5", lw=1)
                ax.text((start+stop)/2, 1.135, label, transform=trans, ha="center", va="bottom",
                        color=muted, fontsize=10.4, weight="semibold")

    fig.text(.044, .039, "Side view of a schematic transect. The fourth floor is about 11 cm below the runway in the rough-left / smooth-right layout.",
             color=muted, fontsize=9.3)
    save_illustration(fig, output)


def save_illustration(figure, output):
    if output.suffix.lower() == ".svg":
        with matplotlib.rc_context({"svg.fonttype": "none", "svg.hashsalt": "forest-floor-gaze"}):
            svg = StringIO()
            figure.savefig(svg, format="svg", metadata={"Date": None})
            output.write_text("\n".join(line.rstrip() for line in svg.getvalue().splitlines()) + "\n",
                              encoding="utf-8")
    else:
        figure.savefig(output, dpi=175)
    plt.close(figure)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("report", type=Path, nargs="?", help="results.json from the forest-floor Unity validation")
    examples = parser.add_mutually_exclusive_group()
    examples.add_argument("--schematic", action="store_true", help="Draw the runway-to-relief paradigm schematic")
    examples.add_argument("--condition-example", action="store_true", help="Plot height and gaze in the four forest-floor experiments")
    examples.add_argument("--conflict-example", action="store_true", help="Plot the older unnumbered cue-conflict survey")
    parser.add_argument("--output", type=Path, help="Image path (default beside the report)")
    args = parser.parse_args()
    if args.schematic:
        output = args.output or Path("forest-floor-runway-schematic.png")
        plot_runway_schematic(output)
        print(output.resolve())
        return
    if args.report is None:
        parser.error("Provide a Unity survey report or choose --schematic.")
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
