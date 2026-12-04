"""Plot recorded and matched virtual nearest-avatar traces and their summaries."""

from datetime import datetime

import matplotlib.pyplot as plt
import numpy as np

from peer_response_review import swarm_positions


COLORS = ("#08786c", "#496e98")
INK = "#182c3d"
MUTED = "#466071"
LABELS = ("Recorded", "Virtual reference")


def date_label(run, trials, rigs):
    when = datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    return f"{when}  ·  {trials} trials per animal  ·  {len(rigs)} tracked animals"


def style(ax):
    ax.tick_params(colors=MUTED, length=0, pad=5, labelsize=8)
    ax.spines[:].set_visible(False)
    ax.set_axisbelow(True)
    ax.grid(axis="y", color="#dce6e9", linewidth=.7)


def add_legend(fig, x, y, marker, labels=LABELS):
    handles = [
        plt.Line2D([0], [0], color=color, marker="o" if marker else None,
                   linestyle="none" if marker else "-", lw=2, label=label)
        for color, label in zip(COLORS, labels)
    ]
    fig.legend(handles=handles, loc="upper left", bbox_to_anchor=(x, y), ncol=2, frameon=False, fontsize=9.5)


def plot_individual_traces(path, run, rigs, times, recorded, virtual, *, labels=LABELS,
                           caption="Each blue trace keeps the same focal animal and takes the median across its virtual groups at each second.",
                           title="Nearest-avatar distance over time for each animal"):
    trials = len(recorded)
    fig, axes = plt.subplots(4, 4, figsize=(13.2, 9.4), dpi=165, sharex=True, sharey=True)
    fig.subplots_adjust(left=.085, right=.973, top=.835, bottom=.131, wspace=.23, hspace=.36)
    fig.text(.085, .95, title, color=INK,
             fontsize=18, fontweight="bold")
    fig.text(.085, .907, date_label(run, trials, rigs), color=MUTED, fontsize=10)
    add_legend(fig, .081, .894, marker=False, labels=labels)
    upper = np.ceil(max(np.nanmax(recorded), np.nanmax(virtual)) / 5) * 5
    for index, (rig, ax) in enumerate(zip(rigs, axes.flat)):
        style(ax)
        ax.set_title(f"VR{rig}", loc="left", color=INK, fontsize=11, fontweight="bold")
        ax.set_xlim(times[0], times[-1])
        ax.set_ylim(0, upper)
        for values, color in zip((virtual[:, index], recorded[:, index]), reversed(COLORS)):
            ax.plot(times, values.T, color=color, lw=.52, alpha=.19)
            supported = np.isfinite(values).any(axis=0)
            center = np.full(len(times), np.nan)
            center[supported] = np.nanmedian(values[:, supported], axis=0)
            ax.plot(times, center, color=color, lw=1.6)
    fig.supylabel("Distance to nearest peer avatar (cm)", x=.036, y=.49, color=MUTED, fontsize=10)
    fig.supxlabel("Seconds into stimulus", x=.53, y=.076, color=MUTED, fontsize=10)
    fig.text(.085, .044, f"Thin lines show {trials} trial traces per condition. Thick lines show the median across those trials.",
             color=MUTED, fontsize=9.5)
    fig.text(.085, .023, caption, color=MUTED, fontsize=9.5)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def plot_trace_summaries(path, run, rigs, recorded, virtual, statistic, test):
    trials = len(recorded)
    fig = plt.figure(figsize=(13.2, 7.3), dpi=165)
    grid = fig.add_gridspec(2, 4, width_ratios=(1, 1, 1, 1.14),
                           left=.085, right=.979, top=.768, bottom=.155, hspace=.46, wspace=.27)
    fig.text(.085, .945, f"{statistic} nearest-avatar distance across each full trace",
             color=INK, fontsize=18, fontweight="bold")
    fig.text(.085, .897, date_label(run, trials, rigs), color=MUTED, fontsize=10)
    fig.text(.085, .860,
             f"Paired signed-rank test  ·  adjusted p = {test['p_adjusted']:.3g}  ·  "
             f"{test['animals_closer']}/{test['animals']} animals typically closer  ·  "
             f"Median animal difference {test['animal_median_delta_cm']:+.2f} cm (recorded − virtual)",
             color=INK, fontsize=9.7, fontweight="bold")
    add_legend(fig, .081, .843, marker=True)
    limit = float(np.nanmax((recorded, virtual)))
    ymin, ymax = 0, np.ceil(limit * 1.08)
    individual = [fig.add_subplot(grid[row, :3]) for row in range(2)]
    pooled = fig.add_subplot(grid[:, 3])
    for ax in (*individual, pooled):
        style(ax)
        ax.set_ylim(ymin, ymax)
    for ax in individual:
        ax.set_ylabel("Distance (cm)", color=MUTED, fontsize=9)
    for start, ax in zip((0, 8), individual):
        stop = min(start + 8, len(rigs))
        ax.set_xlim(-.53, 7.53)
        ax.set_xticks(np.arange(stop-start), [f"VR{rig}" for rig in rigs[start:stop]])
        for i in range(1, stop-start):
            ax.axvline(i-.5, color="#ecf0f3", lw=.65)
    pooled.set_xlim(-.60, 1.60)
    pooled.set_xticks([0, 1], LABELS)
    pooled.set_title(f"All {recorded.size} traces per condition", color=INK, loc="left", fontsize=10, fontweight="bold")

    fig.canvas.draw()
    for start, ax in zip((0, 8), individual):
        for i in range(start, min(start + 8, len(rigs))):
            for values, offset, color in zip((recorded[:, i], virtual[:, i]), (-.21, .21), COLORS):
                position = i - start + offset
                plot_swarm(ax, position, values, color, width=.33, clearance=8, max_steps=4, size=12)
    for position, (values, color) in enumerate(zip((recorded.ravel(), virtual.ravel()), COLORS)):
        plot_swarm(pooled, position, values, color, width=.72, clearance=5, max_steps=18, size=5)
    fig.text(.085, .089, f"Each dot is the {statistic.lower()} of one full trace. The right panel pools the same dots across animals and trials.",
             color=MUTED, fontsize=9.5)
    fig.text(.085, .059, f"The test summarizes the {trials} paired differences once per animal and uses {test['test_draws']:,} whole-run virtual reassignments.",
             color=MUTED, fontsize=9.5)
    fig.text(.085, .029, "Two-sided p-values are adjusted for testing both trace medians and trace means. Bars mark the median in each violin.",
             color=MUTED, fontsize=9.5)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def plot_swarm(ax, position, values, color, width, clearance, max_steps, size):
    if np.ptp(values):
        violin = ax.violinplot(values, positions=[position], widths=width, showextrema=False)
        violin["bodies"][0].set(facecolor=color, edgecolor="none", alpha=.23)
    ax.hlines(np.median(values), position-width/2, position+width/2, color=color, linewidth=1.3, zorder=3)
    ax.scatter(swarm_positions(ax, values, position, clearance, max_steps), sorted(values),
               s=size, c=color, edgecolor="white", linewidth=.32 if size>5 else .10, alpha=.82, zorder=4)
