"""Plot individual transition-centered contrasts and the cropped egocentric map."""

from datetime import datetime

import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Ellipse
import numpy as np


INK = "#182c3d"
MUTED = "#466071"
COLORS = ("#08786c", "#496e98")
LABELS = ("Kannadi same-trial minus mixed", "Kannadi excess minus Blank excess")


def stamp(run):
    return datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")


def fmt_p(value):
    return f"{value:.3g}"


def plot_front_test(path, run, lags, effects, tests, draws, event="stop"):
    rigs = effects.shape[2]
    population = {row["contrast"]: row for row in tests if row["rig"]=="all"}
    per_rig = {(row["contrast"],row["rig"]): row for row in tests if row["rig"]!="all"}
    fig, grid = plt.subplots(4, 4, figsize=(13.2, 10.1), dpi=165, sharex=True, sharey=True)
    fig.subplots_adjust(left=.095, right=.972, top=.793, bottom=.13, wspace=.23, hspace=.66)
    title = "Do animals have more peer avatars in front when they start walking?" if event == "start" else \
        "Do animals have more peer avatars in front around a stop?"
    fig.text(.09, .953, title, color=INK,
             fontsize=18, fontweight="bold")
    fig.text(.09, .910, f"{stamp(run)}  ·  16 animals  ·  up to 20 paired trials  ·  counts within 10 cm ahead",
             color=MUTED, fontsize=10)
    fig.text(.09, .875, f"At the {event}, paired across trials  ·  "
             f"vs mixed adjusted p = {fmt_p(population['mixed']['p_adjusted'])}"
             f"  ·  vs Blank excess adjusted p = {fmt_p(population['blank']['p_adjusted'])}",
             color=INK, fontsize=10, fontweight="bold")
    handles=[plt.Line2D([0],[0], color=color, marker="o", lw=1.6,label=label) for color,label in zip(COLORS,LABELS)]
    fig.legend(handles=handles, loc="upper left", bbox_to_anchor=(.085,.864), ncol=2, fontsize=9, frameon=False)
    span=max(.1,np.nanmax(np.abs(np.nanmean(effects,axis=1))))
    for j, ax in enumerate(grid.flat):
        if j>=rigs:
            ax.set_visible(False)
            continue
        ax.set_title(f"VR{j+1}", loc="left", color=INK, fontsize=10, pad=5, fontweight="bold")
        ax.axhline(0,color="#80939c",linewidth=.75,linestyle="--")
        ax.axvline(0,color="#d3dde2",linewidth=.75)
        for series,color in zip(effects[:,:,j],COLORS):
            good=np.isfinite(series).any(axis=1)
            if good.any():
                ax.plot(lags,np.mean(series[good],axis=0),color=color,marker="o",ms=3.0,lw=1.4)
        ax.set_xlim(-2.2,2.2)
        ax.set_ylim(-1.12*span,1.12*span)
        ax.set_xticks(lags)
        ax.tick_params(length=0,pad=3,labelsize=8,colors=MUTED)
        ax.spines[:].set_visible(False)
        a,b=(per_rig[label,j+1] for label in ("mixed","blank"))
        ax.text(.01,-.15,f"Mixed p={fmt_p(a['p_adjusted'])} (n={a['trial_pairs']})  ·  Blank p={fmt_p(b['p_adjusted'])} (n={b['trial_pairs']})",
                transform=ax.transAxes,color=MUTED,fontsize=7.6,va="top")
    fig.supylabel("Extra avatar copies ahead", x=.033, y=.49, color=MUTED, fontsize=10)
    fig.supxlabel(f"Seconds from walking {event}", x=.53, y=.065, color=MUTED, fontsize=9)
    fig.text(.09, .042, "Lines average paired trials. Panel labels give adjusted p-values at 0 s and the number of eligible trial pairs.",
             color=MUTED, fontsize=9)
    fig.text(.09, .021, f"Two-sided paired signed ranks calibrated on {draws:,} whole-run virtual reassignments.",
             color=MUTED, fontsize=9)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def plot_body_length_heatmap(path, run, edges, values, body_length, event="stop"):
    fig, ax = plt.subplots(figsize=(7.1, 7.25), dpi=170)
    fig.subplots_adjust(left=.18, right=.90, top=.79, bottom=.225)
    fig.text(.095, .955, f"Where is the excess at a walking {event}?", color=INK, fontsize=17, fontweight="bold")
    fig.text(.095, .907, f"{stamp(run)}  ·  front is up  ·  radius {3*body_length:g} cm",
             color=MUTED, fontsize=10)
    fig.text(.095, .873, "Kannadi same-trial excess minus the projected Blank excess", color=MUTED, fontsize=9.6)
    high=max(.001,np.max(np.abs(values)))
    screen=ax.imshow(values,origin="lower",extent=[edges[0],edges[-1],edges[0],edges[-1]],
                     cmap="RdBu_r",vmin=-high,vmax=high,interpolation="nearest")
    crop=Circle((0,0),3,transform=ax.transData)
    screen.set_clip_path(crop)
    for radius in (1,2,3):
        ax.add_patch(Circle((0,0),radius,fill=False,color="#536d7e",lw=.8,alpha=.70 if radius==3 else .34))
    ax.add_patch(Ellipse((0,0),.14,1,color="#263b4a",alpha=.85))
    ax.annotate("", (0,.68),(0,.22),arrowprops=dict(arrowstyle="-|>",color="#263b4a",lw=1.3))
    ax.set_xticks(range(-3,4))
    ax.set_yticks(range(-3,4))
    ax.set_xlim(-3.07,3.07)
    ax.set_ylim(-3.07,3.07)
    ax.set_xlabel("Left ↔ right (body lengths)",color=MUTED,fontsize=9)
    ax.set_ylabel("Behind ↔ ahead (body lengths)",color=MUTED,fontsize=9)
    ax.tick_params(length=0,pad=3,labelsize=8,colors=MUTED)
    ax.spines[:].set_visible(False)
    colorbar=fig.colorbar(screen,cax=fig.add_axes([.22,.147,.60,.014]),orientation="horizontal")
    colorbar.outline.set_visible(False)
    colorbar.set_label(f"Extra avatar copies per bin per 100 {event}s",color=MUTED,fontsize=8.5,labelpad=4)
    colorbar.ax.tick_params(length=0,pad=3,labelsize=8,colors=MUTED)
    fig.text(.095, .061, f"The crop uses a nominal fifth-instar body length of {body_length:g} cm.", color=MUTED,fontsize=9)
    fig.text(.095, .035, "Red marks a larger excess in Kannadi. The outline at center marks one body length.", color=MUTED,fontsize=9)
    fig.savefig(path,facecolor="white")
    plt.close(fig)
