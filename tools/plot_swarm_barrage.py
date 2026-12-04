#!/usr/bin/env python3
"""Plot exported full-swarm stimuli and their programmed replacement counts."""

import argparse
import csv
import json
from collections import defaultdict
from pathlib import Path

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.collections import PolyCollection
from matplotlib.lines import Line2D
from matplotlib.patches import Rectangle
import numpy as np

from locust_cue_assets import decode_glb


INK = "#20343a"
MUTED = "#53686e"
GREG = "#ad6916"
DOT = "#263033"
FOCAL = "#a34165"
LOW = "#097873"
HIGH = "#7a5896"


def read_fields(root, rows, condition, reference):
    row = next(r for r in rows if r["condition"] == condition and r["reference_side"] == reference)
    cfg = json.loads((root / "config" / row["config_file"]).read_text())
    fields = {}
    for obj in cfg["objects"]:
        cx = obj["position"]["x"]
        side = "left" if cx < 0 else "right"
        gl, binary = decode_glb((root / "config" / obj["modelPath"]).read_bytes())
        extra = gl["extras"]
        if (extra["side"] != side or extra["states"] != row[side + "_states"].split("|")
                or sorted(i for group in extra["groups"] for i in group["slots"]) != list(range(32))):
            raise ValueError(f"{condition} field membership disagrees with plan")
        fields[side] = (cx, gl, binary)
    return fields


def array(gl, binary, accessor):
    desc = gl["accessors"][accessor]
    dtype = {5123: "<u2", 5126: "<f4", 5125: "<u4"}[desc["componentType"]]
    dims = {"SCALAR": 1, "VEC3": 3}[desc["type"]]
    view = gl["bufferViews"][desc["bufferView"]]
    offset = view.get("byteOffset", 0) + desc.get("byteOffset", 0)
    return np.frombuffer(binary, dtype=dtype, count=desc["count"] * dims, offset=offset).reshape(-1, dims)


def draw_band(ax, field):
    cx, gl, binary = field
    extras = gl["extras"]
    # Project actual exported triangles from the programmed t=0 pose. UnityGLTF
    # reflects local X at import. Each group's carrier contributes the Z offset.
    groups = gl["nodes"][0]["children"]
    if len(groups) != len(extras["groups"]):
        raise ValueError("Field hierarchy and archived carrier groups disagree")
    for idx, info in zip(groups, extras["groups"]):
        track = gl["nodes"][idx]
        for body_index in track["children"]:
            body = gl["nodes"][body_index]
            if min(body.get("scale", [1, 1, 1])) < .5:
                continue
            for primitive in gl["meshes"][body["mesh"]]["primitives"]:
                mesh = array(gl, binary, primitive["attributes"]["POSITION"])
                faces = array(gl, binary, primitive["indices"]).reshape(-1, 3)
                plan = np.column_stack((cx - mesh[:, 0], info["initialZ"] + mesh[:, 2]))
                ax.add_collection(PolyCollection(plan[faces], facecolor=GREG if primitive["material"] == 0 else DOT,
                                                 edgecolors="none", antialiased=False, rasterized=True, zorder=2))
    ax.add_patch(Rectangle((cx - 21.6, -14.05), 43.2, 28.1, facecolor="#f4f6f5",
                           edgecolor="#c5d0cf", lw=.8, zorder=0))


def plan_panel(ax, fields, labels):
    for side in ("left", "right"):
        field = fields[side]
        draw_band(ax, field)
        ax.text(field[0], 16.9, labels[side], ha="center", color=INK, fontsize=11, weight="medium")
    ax.scatter([0], [0], marker="D", s=32, color=FOCAL, linewidths=0, zorder=3)
    ax.set(xlim=(-54, 54), ylim=(-16.5, 21), aspect="equal")
    ax.set_xticks([-45, -30, -15, 0, 15, 30, 45])
    ax.set_yticks([-10, 0, 10])
    ax.tick_params(colors=MUTED, labelsize=9, length=3)
    ax.spines[["top", "right"]].set_visible(False)
    for spine in ("left", "bottom"):
        ax.spines[spine].set_color("#a3b0b0")


def count_curve(field):
    _, gl, _ = field
    extra = gl["extras"]
    states = extra["states"]
    initial = states[0].count("G")
    changes = defaultdict(int)
    for group in extra["groups"]:
        previous = sum(states[0][i] == "G" for i in group["slots"])
        for state, t in zip(states[1:], group["changeTimes"]):
            current = sum(state[i] == "G" for i in group["slots"])
            changes[t] += current - previous
            previous = current
    times, counts = [0.0], [initial]
    for t, delta in sorted(changes.items()):
        times.append(t)
        counts.append(counts[-1] + delta)
    return np.array(times + [60]), np.array(counts + counts[-1:])


def chart_panel(ax, fields, condition):
    # For all temporal rows reference='left', so left begins with eight gregarious bodies.
    t, low = count_curve(fields["left"])
    u, high = count_curve(fields["right"])
    if not np.allclose(t, u) or not np.all(low + high == 32):
        raise ValueError("An exchange changes the combined number of gregarious bodies")
    if condition == "churn" and not np.all(low == 8):
        raise ValueError("Sham generated a transient count change")
    expected = {"persistent": 24, "churn": 8, "pulse": 8}
    if low[0] != 8 or low[-1] != expected[condition] or (condition == "pulse" and max(low) != 24):
        raise ValueError(f"Incorrect count evolution for {condition}")
    for event in (16, 38):
        ax.axvline(event, color="#a6b0b2", dashes=(3, 3), lw=1, zorder=1)
    ax.step(t, low, color=LOW, lw=2.2, where="post")
    ax.step(u, high, color=HIGH, lw=2.2, where="post")
    ax.set(xlim=(0, 60), ylim=(0, 32))
    ax.set_xticks([0, 16, 38, 60])
    ax.set_yticks([0, 8, 16, 24, 32])
    ax.set_axisbelow(True)
    ax.grid(axis="y", color="#e1e7e5", linewidth=.7)
    ax.tick_params(colors=MUTED, labelsize=9, length=0, pad=5)
    ax.spines[:].set_visible(False)


def render(design, output):
    with (design / "trial_manifest.csv").open(newline="", encoding="utf-8-sig") as file:
        rows = list(csv.DictReader(file))
    equal = read_fields(design, rows, "equal_near", "left")
    conflict = read_fields(design, rows, "far_majority", "right")
    temporal = {c: read_fields(design, rows, c, "left") for c in ("persistent", "churn", "pulse")}
    plt.rcParams.update({"font.family": "DejaVu Sans", "text.color": INK,
                         "axes.labelcolor": MUTED, "svg.fonttype": "none"})
    fig = plt.figure(figsize=(14, 8.3), dpi=145, facecolor="white")
    fig.text(.063, .945, "Which neighbours guide the turn?", fontsize=25, weight="bold")
    fig.text(.064, .901, "Programmed stimuli  ·  32 neighbours per band  ·  one focal animal between the bands",
             fontsize=13, color=MUTED)
    for x, name, fields, labels in (
            (.065, "Equal counts across depth", equal, {"left": "16 gregarious on near tracks", "right": "16 gregarious on far tracks"}),
            (.548, "Nearby minority versus distant majority", conflict,
             {"left": "8 gregarious on near tracks", "right": "24 gregarious on far tracks"})):
        fig.text(x, .814, name, fontsize=15, weight="bold")
        ax = fig.add_axes([x, .529, .4, .265])
        plan_panel(ax, fields, labels)
        ax.set_xlabel("Lateral distance from focal animal (cm)", fontsize=10)
        if x < .5:
            ax.set_ylabel("Fore–aft (cm)", fontsize=10)
    legend = [Line2D([], [], marker="s", ls="", color=GREG, label="Animated gregarious locust"),
              Line2D([], [], marker="o", ls="", color=DOT, label="Black sphere"),
              Line2D([], [], marker="D", ls="", color=FOCAL, label="Focal animal")]
    fig.legend(handles=legend, loc="center", bbox_to_anchor=(.50, .47), ncol=3, frameon=False,
               fontsize=11, handlelength=1, columnspacing=2.4)
    fig.add_artist(Line2D([.064, .948], [.452, .452], transform=fig.transFigure, lw=.9, color="#c6d0ce"))
    fig.text(.064, .391, "When evidence arrives", fontsize=17, weight="bold")
    fig.text(.064, .351, "Changes requested at 16 and 38 seconds appear as neighbours wrap to the start of their tracks.",
             fontsize=11, color=MUTED)
    for i, (cond, title) in enumerate((("persistent", "Persistent reversal"), ("churn", "Count-preserving exchange"),
                                       ("pulse", "Reversal and return"))):
        ax = fig.add_axes([.09 + i * .30, .106, .255, .18])
        ax.set_title(title, fontsize=12, weight="medium", loc="left", pad=7)
        chart_panel(ax, temporal[cond], cond)
        if i == 0:
            ax.set_ylabel("Gregarious neighbours", fontsize=10)
        if i == 1:
            ax.set_xlabel("Trial time (s)", fontsize=10)
    fig.legend(handles=[Line2D([], [], color=LOW, lw=2.3, label="Band starting with 8 gregarious"),
                        Line2D([], [], color=HIGH, lw=2.3, label="Band starting with 24 gregarious")],
               loc="center", bbox_to_anchor=(.50, .026), ncol=2, frameon=False, fontsize=10.5)
    output.parent.mkdir(parents=True, exist_ok=True)
    fig.savefig(output, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("design", type=Path, help="Generated barrage directory containing config/ and trial_manifest.csv")
    parser.add_argument("--out", type=Path, help="Output figure, defaults to DESIGN/design.png")
    args = parser.parse_args()
    render(args.design, args.out or args.design / "design.png")


if __name__ == "__main__":
    main()
