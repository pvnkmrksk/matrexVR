"""Draw the across-block estimates for a selected recording day and run."""

import argparse
from datetime import datetime
from pathlib import Path

import numpy as np
import pandas as pd
from matplotlib.lines import Line2D
from matplotlib.ticker import PercentFormatter

from report import plt, clean_axes, save


SERIES = (
    ("order", "Movement order parameter"),
    ("nearest_cm", "Nearest tracked peer (cm)"),
    ("toward_peer", "Walking toward nearest peer"),
    ("toward_swarm", "Walking along configured μ"),
)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--analysis", type=Path, required=True)
    parser.add_argument("--run", default="20261120_145547")
    args = parser.parse_args()
    table = pd.read_csv(args.analysis / "trial_metrics.csv")
    run = table[table.run == args.run]
    if run.empty:
        raise ValueError(f"No bounded trial blocks for {args.run}")
    fig, axes = plt.subplots(len(SERIES), 1, sharex=True, figsize=(11, 9.2), layout="constrained")
    run_rows = run[run.metric == "order"].sort_values("block")
    starts = run_rows.run_offset_s / 60
    num_labels = run_rows.block.to_numpy()
    location = starts.to_numpy() + run_rows.duration_s.to_numpy() / 120
    for axis, (metric, label) in zip(axes, SERIES):
        rows = run[run.metric == metric].sort_values("block")
        for r in rows[rows.generated_count.eq(0)].itertuples():
            axis.axvspan(r.run_offset_s / 60, (r.run_offset_s + r.duration_s) / 60,
                         color="#f0ebdd", zorder=0)
        x = rows.run_offset_s / 60 + rows.duration_s / 120
        median = rows.swap_median.to_numpy()
        ymin, ymax = rows.swap_low.to_numpy(), rows.swap_high.to_numpy()
        axis.errorbar(x, median, yerr=np.maximum(0, [median-ymin, ymax-median]),
                      fmt='none', ecolor="#a4b1b8", elinewidth=2.3, zorder=2)
        for mask, color in ((rows.walking_only == False, "#16638c"), (rows.walking_only == True, "#b3502c")):
            axis.scatter(x[mask], rows.loc[mask, "observed"], s=24, color=color, zorder=3)
        if metric in {"toward_peer", "toward_swarm"}:
            axis.yaxis.set_major_formatter(PercentFormatter(1))
        if metric == "toward_swarm":
            axis.axhline(.25, color="#8f7759", linestyle=":", linewidth=1)
        axis.set_title(label, loc="left", fontsize=11, fontweight="semibold")
        clean_axes(axis)
    top = axes[0].secondary_xaxis('top')
    top.set_xticks(location, [str(n) for n in num_labels], fontsize=7)
    top.set_xlabel("Trial block", fontsize=9)
    axes[-1].set_xlabel("Minutes from start of the recorded run")
    date = datetime.strptime(args.run[:8], "%Y%m%d").strftime("%d %B").lstrip("0")
    build = run.build.iloc[0].removeprefix("MATREX VR ").removesuffix(" Linux")
    fig.suptitle(f"Kannadi · {date} · {build}", x=.03, ha="left",
                 fontsize=17, fontweight="bold")
    fig.legend(handles=[
        Line2D([0],[0], marker="o", linestyle="",color="#16638c",label="Always visible"),
        Line2D([0],[0], marker="o", linestyle="",color="#b3502c",label="Walking only"),
        Line2D([0],[0], color="#a4b1b8",label="95% within-trial swaps"),
        Line2D([0],[0], color="#c7b995",linewidth=4,label="0 generated locusts"),
    ], loc="outside lower center", ncol=4, fontsize=8, frameon=False)
    save(fig, args.analysis / f"{args.run}_across_trials.png")


if __name__ == "__main__":
    main()
