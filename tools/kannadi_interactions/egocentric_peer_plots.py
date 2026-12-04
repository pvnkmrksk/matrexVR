"""Plot egocentric peer-occupancy maps and movement-transition profiles."""

from datetime import datetime

import matplotlib.pyplot as plt
import numpy as np


INK = "#182c3d"
MUTED = "#466071"
FOCAL = ("Kannadi focal", "Blank focal")


def clock(run):
    return datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")


def decorate(ax, edges, label_x=False, label_y=False, dark=False):
    extent = max(abs(edges[0]), abs(edges[-1]))
    guide = "#e5e6e9" if dark else "#566b7a"
    ax.set_xticks([-20, 0, 20], labels=["−20", "0", "20"] if label_x else [])
    ax.set_yticks([-20, 0, 20], labels=["−20", "0", "20"] if label_y else [])
    ax.tick_params(length=0, pad=3, colors=MUTED, labelsize=8)
    ax.axhline(0, color=guide, lw=.5, alpha=.40)
    ax.axvline(0, color=guide, lw=.5, alpha=.40)
    ax.annotate("", (0, extent*.14), (0, -extent*.06),
                arrowprops=dict(arrowstyle="-|>", color=guide, linewidth=1.1))
    ax.set_xlim(edges[0], edges[-1])
    ax.set_ylim(edges[0], edges[-1])
    ax.spines[:].set_visible(False)


def raster(ax, values, edges, *, dark, limit):
    return ax.imshow(values, origin="lower", extent=[edges[0], edges[-1], edges[0], edges[-1]],
                     cmap="magma" if dark else "RdBu_r", vmin=0 if dark else -limit,
                     vmax=limit, interpolation="nearest", aspect="equal")


def plot_overview(path, run, trials, rigs, edges, values):
    fig, grid = plt.subplots(2, 3, figsize=(10.8, 8.3), dpi=165)
    fig.subplots_adjust(left=.146, right=.95, top=.80, bottom=.229, wspace=.23, hspace=.29)
    fig.text(.10, .949, "Where were the peer avatars around each animal?", color=INK,
             fontsize=18, fontweight="bold")
    fig.text(.10, .903, f"{clock(run)}  ·  {trials} trials × {len(rigs)} animals  ·  body heading points up",
             color=MUTED, fontsize=10)
    fig.text(.10, .868, "Each map counts all peer-avatar copies in the plotted area. The focal animal is at the arrow.",
             color=MUTED, fontsize=9.6)
    rates = np.max(values)
    delta = values[:, 0]-values[:, 1]
    limit = max(np.max(np.abs(delta)), .001)
    for i, row in enumerate(grid):
        for j, ax in enumerate(row):
            shown = raster(ax, values[i, j] if j<2 else delta[i], edges, dark=j<2, limit=rates if j<2 else limit)
            decorate(ax, edges, label_x=i==1, label_y=j==0, dark=j<2)
            if i==0:
                ax.set_title(("Same-trial peers", "Mixed peers", "Same trial − mixed")[j],
                             loc="left", color=INK, fontsize=10, fontweight="bold", pad=7)
            if j==0:
                ax.set_ylabel(FOCAL[i], color=INK, fontsize=10, fontweight="bold")
            if j==1:
                raw_color = shown
            elif j==2:
                diff_color = shown
    raw_bar = fig.colorbar(raw_color, cax=fig.add_axes([.176, .152, .431, .012]), orientation="horizontal")
    diff_bar = fig.colorbar(diff_color, cax=fig.add_axes([.697,.152,.227,.012]), orientation="horizontal")
    for bar, text in ((raw_bar, "Copies per bin per 100 focal-seconds"), (diff_bar, "Difference in copies")):
        bar.outline.set_visible(False)
        bar.ax.tick_params(labelsize=8, length=0, pad=3, colors=MUTED)
        bar.set_label(text, color=MUTED, fontsize=8.5, labelpad=5)
    fig.text(.10, .078, "Every map uses recorded Kannadi peers. Mixed groups take one trajectory per peer from distinct other trials.",
             color=MUTED, fontsize=9)
    fig.text(.10, .050, "The same arena wrap and copy offsets are applied to the Blank paths. The Blank avatars were never displayed.",
             color=MUTED, fontsize=9)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def plot_transitions(path, run, values_edges, values, counts):
    rows = ((0, "Start", 3), (1, "Start", 3), (0, "Stop", 8), (1, "Stop", 8))
    fig, grid = plt.subplots(4, 3, figsize=(9.7, 11.6), dpi=165)
    fig.subplots_adjust(left=.195, right=.92, top=.84, bottom=.16, wspace=.12, hspace=.30)
    fig.text(.105, .964, "Peer positions around walking starts and stops", color=INK,
             fontsize=17, fontweight="bold")
    fig.text(.105, .931, f"{clock(run)}  ·  same-trial peers minus mixed Kannadi peers",
             color=MUTED, fontsize=10)
    fig.text(.105, .904, "Red shows more copies with same-trial peers. Blue shows more copies with mixed peers.",
             color=MUTED, fontsize=9.5)
    delta = values[..., 0, :, :] - values[..., 1, :, :]
    limit = max(.001, max(np.max(np.abs(delta[f, t-1:t+2])) for f, _, t in rows))
    for i, ((condition, event, index), axes) in enumerate(zip(rows, grid)):
        for j, (ax, offset) in enumerate(zip(axes, (-1, 0, 1))):
            plotted = raster(ax, delta[condition, index+offset], values_edges, dark=False, limit=limit)
            decorate(ax, values_edges, label_x=i==len(rows)-1, label_y=j==0)
            if i==0:
                ax.set_title(("1 s before", "At transition", "1 s after")[j], color=INK, fontsize=10, fontweight="bold")
            if j==0:
                ax.set_ylabel(f"{FOCAL[condition]}\n{event} · {counts[condition,index]} events", color=INK,
                              fontsize=9.2, fontweight="bold")
    cb = fig.colorbar(plotted, cax=fig.add_axes([.24, .106, .59, .011]), orientation="horizontal")
    cb.outline.set_visible(False)
    cb.ax.tick_params(labelsize=8, length=0, pad=3, colors=MUTED)
    cb.set_label("Difference in copies per bin per 100 focal-seconds", color=MUTED, fontsize=9, labelpad=5)
    fig.text(.105, .046, "The arrow marks the focal animal. The maps are rotated with its recorded body heading at each second.",
             color=MUTED, fontsize=9)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def plot_event_timing(path, run, rigs, events):
    fig, axes = plt.subplots(1, 2, figsize=(10.8, 5.3), dpi=165, sharex=True, sharey=True)
    fig.subplots_adjust(left=.095, right=.97, top=.79, bottom=.16, wspace=.16)
    fig.text(.09, .945, "When each animal started and stopped walking", color=INK,
             fontsize=18, fontweight="bold")
    fig.text(.09, .891, f"{clock(run)}  ·  elapsed time within each recorded stimulus stage", color=MUTED, fontsize=10)
    trials = max((event["trial"] for event in events), default=1)
    for ax, condition in zip(axes, ("Kannadi", "Blank")):
        ax.set_title(condition, loc="left", color=INK, fontsize=11, fontweight="bold")
        ax.set_yticks(rigs, [f"VR{rig}" for rig in rigs])
        ax.set_ylim(len(rigs)+.55, .45)
        ax.set_xlim(0, max(120, max((event["second"] for event in events), default=0)+1))
        ax.set_xlabel("Seconds into stimulus", color=MUTED, fontsize=9)
        ax.tick_params(length=0, pad=5, colors=MUTED, labelsize=8)
        ax.spines[:].set_visible(False)
        ax.set_axisbelow(True)
        ax.grid(axis="y", color="#e7edf0", linewidth=.65)
        for marker, kind, color in (("^", "start", "#08786c"), ("v", "stop", "#a55829")):
            subset = [row for row in events if row["condition"]==condition and row["event"]==kind]
            ax.scatter([row["second"] for row in subset],
                       [row["rig"]+.62*(row["trial"]-.5)/trials-.31 for row in subset],
                       s=10, marker=marker, c=color, alpha=.62, linewidth=0, label=f"{len(subset)} {kind}s")
        ax.legend(loc="upper right", fontsize=8.5, framealpha=.95)
    fig.text(.09, .053, "Each marker is one recorded transition. Rows contain all trials for an animal.", color=MUTED, fontsize=9)
    fig.savefig(path, facecolor="white")
    plt.close(fig)
