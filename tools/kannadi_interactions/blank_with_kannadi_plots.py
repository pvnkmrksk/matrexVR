"""Plot the measured distance from Blank trajectories to reconstructed Kannadi peers."""

from datetime import datetime

import matplotlib.pyplot as plt
import numpy as np

from virtual_kannadi_traces import plot_swarm, style


COND_COLORS = ("#08786c", "#639c91", "#a45b21", "#d39969")
EFFECT_COLORS = ("#08786c", "#a45b21", "#496e98")
INK = "#182c3d"
MUTED = "#466071"


def plot_comparison(path, run, scores, summary):
    fig, axes = plt.subplots(2, 2, figsize=(12, 8.5), dpi=165)
    fig.subplots_adjust(left=.085, right=.97, top=.80, bottom=.16, hspace=.65, wspace=.28)
    when = datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    fig.text(.085, .945, "What if the Blank animal had Kannadi neighbors?", color=INK,
             fontsize=18, fontweight="bold")
    fig.text(.085, .900, f"{when}  ·  {summary['groups']} trials × {summary['rigs']} animals  ·  one-second samples",
             color=MUTED, fontsize=10)
    fig.text(.085, .863, "Both focal tracks are evaluated against the same Kannadi peers, aligned by elapsed time.",
             color=MUTED, fontsize=10)
    for column, (stat, values) in enumerate(scores.items()):
        panel, effect = axes[:, column]
        panel.set_title(f"Full-trace {stat}s", loc="left", color=INK, fontsize=11, fontweight="bold")
        panel.set_xticks(np.arange(4), ["Kannadi\nsame trial", "Kannadi\nmixed peers",
                                       "Blank\nsame trial", "Blank\nmixed peers"])
        panel.set_xlim(-.55, 3.55)
        panel.set_ylim(0, np.ceil(np.max(values) * 1.05))
        panel.set_ylabel("Nearest-avatar distance (cm)", color=MUTED, fontsize=9)
        same_minus_mixed = values[:, 0] - values[:, 1]
        contrast = np.median(np.stack((*same_minus_mixed, same_minus_mixed[0] - same_minus_mixed[1])), axis=1)
        effect.set_title("Paired changes per animal", loc="left", color=INK, fontsize=11, fontweight="bold")
        effect.set_xticks(np.arange(3), ["Kannadi\nsame − mixed", "Blank\nsame − mixed",
                                        "Kannadi − Blank\ngrouping effect"])
        effect.set_xlim(-.59, 2.59)
        spans = np.r_[0, contrast.ravel()]
        pad = .13 * np.ptp(spans)
        effect.set_ylim(spans.min()-pad, spans.max()+pad)
        effect.set_ylabel("Distance difference (cm)", color=MUTED, fontsize=9)
        effect.axhline(0, color="#758b96", linewidth=.9, linestyle="--")
        for ax in (panel, effect):
            style(ax)
        fig.canvas.draw()
        for i, (group, color) in enumerate(zip(values.reshape(4, -1), COND_COLORS)):
            plot_swarm(panel, i, group, color, width=.66, clearance=4, max_steps=14, size=4)
        for i, (group, color, row) in enumerate(zip(contrast, EFFECT_COLORS, summary["tests"][stat])):
            plot_swarm(effect, i, group, color, width=.53, clearance=8, max_steps=7, size=13)
            effect.text(i, -.23, f"adjusted p = {row['p_adjusted']:.3g}",
                        transform=effect.get_xaxis_transform(), ha="center", color=MUTED, fontsize=8)
    fig.text(.085, .065, "Top dots are full traces. Bottom dots are animal medians across paired trials. All peers came from recorded Kannadi.",
             color=MUTED, fontsize=9)
    fig.text(.085, .037, "Blank paths are recorded. The avatars existed only in this reconstruction. Tests use whole-run virtual reassignments.",
             color=MUTED, fontsize=9)
    fig.savefig(path, facecolor="white")
    plt.close(fig)
