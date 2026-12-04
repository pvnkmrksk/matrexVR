"""Plot a static overview of the proximity and steering screen."""

import argparse
from pathlib import Path

import pandas as pd
from matplotlib.patches import Rectangle

from report import plt


INK = "#172b39"
MUTED = "#536773"
TEAL = "#00796d"
RUST = "#ac4e31"
FAINT = "#e7edf0"
GOLD = "#fff1ce"


def day_name(date):
    return pd.to_datetime(str(date), format="%Y%m%d").strftime("%d %b").lstrip("0")


def plot_days(axis, blocks, focus_day):
    dates = sorted(blocks.date.unique())
    axis.set(xlim=(0, 1), ylim=(len(dates) + .75, -.25))
    axis.axis("off")
    columns = (.01, .17, .29, .41, .53, .65, .77, .92)
    labels = ("Date", "Scored", "Closer", "Farther", "Toward", "Away", "Closer + toward", "Unscored")
    for i, (x, label) in enumerate(zip(columns, labels)):
        axis.text(x, 0, label, fontsize=11, weight="bold", color=INK, ha="left" if i == 0 else "center")
    axis.hlines(.26, .01, .99, color="#aebec5", linewidth=1)
    for index, date in enumerate(dates, 1):
        day = blocks[blocks.date.eq(date)]
        scored = day.status.eq("Scored").sum()
        closer, farther = (day.proximity.eq(key) for key in ("Closer", "Farther"))
        toward, away = (day.steering.eq(key) for key in ("Toward", "Away"))
        if date == focus_day:
            axis.axhspan(index-.44, index+.41, xmin=.01, xmax=.99, color="#eaf5f3", linewidth=0)
        axis.hlines(index+.44, .01, .99, color=FAINT, linewidth=.6)
        axis.text(columns[0], index, day_name(date), va="center", color=INK, fontsize=12,
                  weight="bold" if date == focus_day else "normal")
        for x, val, color in zip(columns[1:],
                                 (scored, closer.sum(), farther.sum(), toward.sum(), away.sum(),
                                  (closer & toward).sum(), len(day) - scored),
                                 (INK, TEAL, RUST, TEAL, RUST, TEAL, MUTED)):
            axis.text(x, index, f"{val:d}" if val else "–", color=color if val else "#84949c",
                      ha="center", va="center", fontsize=12, weight="bold" if val else "normal")


def draw_cells(axis, blocks):
    colors = {"Closer": TEAL, "Farther": RUST, "Toward": TEAL, "Away": RUST,
              "Within at least one band": "#c5cfd4", "Unscored": "white"}
    axis.set(xlim=(-.55, len(blocks)-.45), ylim=(-.62, 1.65))
    axis.spines[:].set_visible(False)
    axis.set_yticks([1, 0], ["Avatar gap", "Steering"])
    axis.set_xticks(range(len(blocks)), [str(b) for b in blocks.block])
    axis.tick_params(axis="both", length=0, labelcolor=INK, labelsize=10, pad=5)
    for i, block in enumerate(blocks.itertuples()):
        if block.generated_locusts == 0:
            axis.axvspan(i-.47, i+.47, color=GOLD, linewidth=0)
        for y, status in ((1, block.proximity), (0, block.steering)):
            axis.add_patch(Rectangle((i-.32, y-.26), .64, .52, facecolor=colors[status],
                                     edgecolor="#aebbc2" if status == "Unscored" else "none",
                                     hatch="//" if status == "Unscored" else None))


def plot(blocks, run, path):
    focus = blocks[blocks.run.eq(run)].sort_values("block")
    if focus.empty:
        raise ValueError(f"No Kannadi blocks found for {run}")
    focus_day = focus.date.iloc[0]
    count_scored = blocks.status.eq("Scored").sum()
    day_count = blocks.date.nunique()
    closer = blocks.proximity.eq("Closer")
    toward = blocks.steering.eq("Toward")
    fig = plt.figure(figsize=(13, 7.7), facecolor="white")
    fig.text(.055, .958, "Do animals respond to Kannadi avatars?", fontsize=23, weight="bold",
             color=INK, va="top")
    fig.text(.055, .898, f"{closer.sum()} blocks closer   ·   {toward.sum()} with toward steering   ·   "
             f"{(closer & toward).sum()} with both", color=INK, fontsize=12, weight="semibold")
    fig.text(.055, .865, f"{count_scored} of {len(blocks)} archived blocks scored across {day_count} days. "
             "A signal must exceed both 95% swap bands on the same side.",
             color=MUTED, fontsize=11)
    fig.text(.055, .827, "All recording days", fontsize=15, color=INK, weight="bold")
    fig.text(.945, .829, "Number of blocks", fontsize=10, color=MUTED, ha="right")
    days = fig.add_axes((.055, .370, .89, .423))
    plot_days(days, blocks, focus_day)
    clock = ":".join(run[i:i+2] for i in (9, 11, 13))
    fig.text(.055, .315, f"{day_name(focus_day)} · {clock} run", fontsize=15, color=INK, weight="bold")
    fig.text(.055, .278, "Blocks are numbered in run order. Yellow marks zero generated locusts.",
             fontsize=10, color=MUTED)
    for x, color, label in ((.54, TEAL, "Closer / toward"), (.68, RUST, "Farther / away"),
                            (.805, "#c5cfd4", "No clear departure")):
        fig.add_artist(Rectangle((x, .274), .012, .015, transform=fig.transFigure, color=color, linewidth=0))
        fig.text(x+.016, .273, label, color=INK, fontsize=10)
    draw_cells(fig.add_axes((.119, .111, .826, .147)), focus)
    fig.text(.055, .047, "Steering is the share of walking samples headed toward the nearest eligible avatar "
             "minus the share headed away (±45° cones).", color=MUTED, fontsize=9.5)
    fig.text(.055, .022, "Whole-block and 60 s swaps preserve who was walking at each second. "
             "These are per-block screening bands. Actual screen visibility remains unverified.",
             color=MUTED, fontsize=9.5)
    fig.savefig(path, dpi=175, facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--analysis", required=True, type=Path)
    parser.add_argument("--run", default="20261120_145547")
    args = parser.parse_args()
    blocks = pd.read_csv(args.analysis / "interaction_block_screen.csv", dtype={"date": str})
    plot(blocks, args.run, args.analysis / "kannadi_interaction_overview.png")


if __name__ == "__main__":
    main()
