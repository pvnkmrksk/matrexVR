#!/usr/bin/env python3
"""Plot native render timing from verified swarm recordings. Each frame is counted once across rigs."""
import argparse
import math
import re
import statistics
from collections import defaultdict
from pathlib import Path

from validate_swarm_barrage_recording import audit_state, check, presentations, read_models, streams


LABELS = {"greg_dot": "Gregarious vs dots", "pulse": "Mixed pulse", "equal_near": "Equal-count depth",
          "dot_empty": "Dots vs empty"}


def observed_seconds(run):
    entries = presentations(run)
    models = read_models(run, entries)
    previous, seconds, all_intervals = {}, defaultdict(list), defaultdict(list)
    for pid, rig, frame, clip_t, row in streams(run, entries, models, audit_state()):
        entry = entries[pid][0]
        if rig != entry["rigsAfterApply"][0]["id"]:
            continue
        step = Path(entry["parameters"]["configFile"]).name
        arm = re.fullmatch(r"\d+-(.+)-(?:left|right)\.json", step).group(1)
        key = arm, len(entry["rigsAfterApply"])
        wall = float(row["monotonicTime"])
        old = previous.get(pid)
        if old is not None:
            f, t, w = old
            check(frame == f + 1 and wall > w and clip_t >= t, "Discontinuous frame clock")
            dt = wall-w
            # Each adjacent pair contributes to exactly one exposure-time bin.
            second = math.floor((clip_t + t)/2)
            seconds[key, pid, second].append(dt)
            all_intervals[key].append(dt)
        previous[pid] = frame, clip_t, wall
    pooled = defaultdict(list)
    for (key, _, _), intervals in seconds.items():
        pooled[key].append(1/statistics.median(intervals))
    return pooled, all_intervals


def swarm_y(axis, values, y):
    """Pack every observation at its measured horizontal location, in display pixels."""
    points = axis.transData.transform([(x, y) for x in sorted(values)])
    max_height = abs(axis.transData.transform((0,y+.38))[1] - points[0][1])
    gap = 3.8
    while True:
        centers = []
        for x0,y0 in points:
            nearby = [p for p in centers if abs(p[0]-x0) < gap]
            candidates = [0] + [s*gap*.51*i for i in range(1,len(nearby)*2+3) for s in (-1,1)]
            dy = next(v for v in candidates if all(math.hypot(x0-a,y0+v-b) >= gap for a,b in nearby))
            if abs(dy) > max_height:
                break
            centers.append((x0,y0+dy))
        if len(centers) == len(points):
            return axis.transData.inverted().transform(centers), (gap*.95*72/axis.figure.dpi)**2
        gap *= .78


def plot(out, seconds, intervals, acquisition_note):
    import matplotlib
    matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    order = {c:i for i,c in enumerate(LABELS)}
    keys = sorted(seconds, key=lambda k:(order.get(k[0],99),k[0],k[1]))
    rows = len(keys)
    fig, axis = plt.subplots(figsize=(9.1, 2.45+.65*rows), dpi=160)
    fig.patch.set_facecolor("#fafaf7")
    axis.set_facecolor("#fafaf7")
    fig.subplots_adjust(left=.26, right=.9, top=.79, bottom=.22)
    top = max(max(s) for s in seconds.values())
    axis.set_xlim(0, max(65,top+8))
    axis.set_ylim(-.65, rows-.35)
    axis.set_yticks(range(rows), [f"{LABELS.get(c, c.replace('_',' '))}   ·   {n} rig{'s' if n!=1 else ''}"
                                 for c,n in keys])
    axis.invert_yaxis()
    axis.grid(axis="x",color="#ddddda",linewidth=.7)
    axis.set_axisbelow(True)
    axis.set_xlabel("Native Unity frames per second")
    for name in ("left","right","top"):
        axis.spines[name].set_visible(False)
    axis.spines["bottom"].set_color("#9b9d96")
    axis.tick_params(length=0, pad=6, labelsize=9)
    fig.text(.045,.94,"Native render cadence during synthetic walking",fontsize=17,weight="bold",color="#263933")
    fig.text(.045,.885,acquisition_note,fontsize=10,weight="bold",color="#263933")
    fig.text(.045,.84,"Each dot is the median frame rate in one observed second of stimulus animation.",
             fontsize=10,color="#49554f")
    fig.canvas.draw()
    for y,key in enumerate(keys):
        v = seconds[key]
        color = "#287468" if key[1]==1 else "#985126"
        if len(set(v))>1:
            body, = axis.violinplot(v, positions=[y], vert=False, widths=.62,showextrema=False)["bodies"]
            body.set(facecolor=color,edgecolor="none",alpha=.22)
        xy, area = swarm_y(axis, v, y)
        axis.scatter(xy[:,0],xy[:,1],s=area,marker="o",linewidths=0,color=color,zorder=3)
        median = 1/statistics.median(intervals[key])
        axis.scatter([median], [y], s=18, marker="D", color=color, edgecolors="white", linewidths=.6, zorder=4)
        axis.text(1.015,y,f"{median:.1f} Hz",transform=axis.get_yaxis_transform(),ha="left",va="center",
                  fontsize=9,fontweight="bold",color=color)
    fig.text(.045,.065,"Diamonds and right labels summarize all frame intervals, including presentation onset. "
             "One shared frame clock per run.",fontsize=8,color="#555e59")
    fig.savefig(out,facecolor=fig.get_facecolor())
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("runs", type=Path, nargs="+")
    parser.add_argument("--out",type=Path,required=True)
    parser.add_argument("--acquisition-note", default="", help="Displayed hardware, acquisition or protocol details")
    args = parser.parse_args()
    check(len({r.resolve() for r in args.runs})==len(args.runs), "Duplicate acquisition directory")
    check(all(r.resolve() not in args.out.resolve().parents for r in args.runs),
          "Write derived figures outside the acquisition")
    seconds, intervals = defaultdict(list), defaultdict(list)
    for run in args.runs:
        per_second, per_frame = observed_seconds(run)
        for key in per_second:
            seconds[key].extend(per_second[key])
            intervals[key].extend(per_frame[key])
    check(seconds,"No consecutive verified render frames")
    args.out.parent.mkdir(parents=True,exist_ok=True)
    plot(args.out,seconds,intervals,args.acquisition_note)
    print(f"{sum(map(len, intervals.values()))} frame intervals, {sum(map(len, seconds.values()))} observed seconds")


if __name__ == "__main__":
    main()
