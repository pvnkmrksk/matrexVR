"""Show trial distributions and effect sizes for the MATREX behavior checks."""

from datetime import datetime

import matplotlib.pyplot as plt
import numpy as np

from virtual_kannadi_traces import plot_swarm, style


INK = "#182c3d"
MUTED = "#466071"
COLORS = ("#08786c", "#639c91", "#a45b21", "#d39969")
LABELS = ("Kannadi\nlive", "Kannadi\nmixed", "Blank\nsame trial", "Blank\nmixed")


def plot_validation(path, report, metrics, outcomes):
    when=datetime.strptime(report["run"],"%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    results={(row["metric"],row["contrast"]):row for row in report["results"] if row["domain"]=="shared-in-bounds"}
    fig, grid=plt.subplots(2,3,figsize=(14.5,8.9),dpi=165)
    fig.subplots_adjust(left=.077,right=.975,top=.76,bottom=.19,hspace=.78,wspace=.31)
    fig.text(.073,.947,"Behavioral checks for interaction in MATREX",color=INK,fontsize=19,fontweight="bold")
    fig.text(.073,.905,f"{when}  ·  {report['rigs']} animals × {report['trials']} trials  ·  paired recordings and virtual peers",
             color=MUTED,fontsize=10)
    fig.text(.073,.872,"All panels use shared in-bounds focal positions. Mixed groups retain whole trajectories from distinct trials.",
             color=MUTED,fontsize=9.5)
    for m, (ax,(key,title,denom)) in enumerate(zip(grid.flat,metrics)):
        values=[]
        for actual,ref,_ in outcomes:
            for counts in (actual,ref):
                hit,total=counts[1,:,m].T
                values.append(100*hit[total>0]/total[total>0])
        maxval=max(np.max(v,initial=0.) for v in values)
        ax.set_ylim(0,max(10,min(105,1.10*maxval)))
        ax.set_xlim(-.58,3.58)
        ax.set_xticks(np.arange(4),LABELS,fontsize=8)
        ax.set_ylabel("Percent",color=MUTED,fontsize=8)
        ax.set_title(title,loc="left",color=INK,fontsize=10,fontweight="bold",y=1.09)
        ax.text(0,1.025,denom,transform=ax.transAxes,color=MUTED,fontsize=8)
        style(ax)
        fig.canvas.draw()
        for i,(group,color) in enumerate(zip(values,COLORS)):
            if len(group):
                plot_swarm(ax,i,group,color,width=.53,clearance=6,max_steps=8,size=9)
        mixed=results[key,"mixed"]
        blank=results[key,"blank"]
        for y,label,row in ((-.29,"Live − mixed",mixed),(-.39,"After Blank correction",blank)):
            p=row["p_adjusted"]
            note=f"{row['effect_pp']:+.1f} pp  ·  adj. p={p:.3g}" if p is not None else "test unavailable"
            significant=p is not None and p<.05
            ax.text(0,y,f"{label} {note}",transform=ax.transAxes,color=INK if significant else MUTED,
                    fontsize=8,fontweight="bold" if significant else "normal")
    fig.text(.073,.071,"Each dot is an eligible trial. Lines mark medians. Effect sizes use matched percentages of eligible observations.",
             color=MUTED,fontsize=9)
    fig.text(.073,.042,
             f"Two-sided tests use {report['test_draws']:,} whole-run reassignments. Adjusted p-values cover all 12 comparisons.",
             color=MUTED,fontsize=9)
    fig.savefig(path,facecolor="white")
    plt.close(fig)


def plot_direction_validation(path, report, metric_index, outcomes, bands):
    when=datetime.strptime(report["run"],"%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    results={(row["metric"],row["contrast"]):row for row in report["results"] if row["domain"]=="shared-in-bounds"}
    fig,(left,right)=plt.subplots(1,2,figsize=(11.5,5.75),dpi=165)
    fig.subplots_adjust(left=.085,right=.97,top=.72,bottom=.245,wspace=.31)
    fig.text(.078,.945,"Nearby animals walked in the same direction more often in live MATREX",
             color=INK,fontsize=15.5,fontweight="bold")
    fig.text(.078,.899,f"{when}  ·  {report['rigs']} animals × {report['trials']} trials  ·  nearest peer when both were walking",
             color=MUTED,fontsize=9.7)
    fig.text(.078,.858,"A match means the two one-second movement directions were within 45°.",color=MUTED,fontsize=9.4)
    values=[]
    for actual,ref,_ in outcomes:
        for counts in (actual,ref):
            hit,total=counts[1,:,metric_index].T
            values.append(100*hit[total>0]/total[total>0])
    left.set_title("Within two body lengths",loc="left",color=INK,fontsize=10.5,fontweight="bold",pad=9)
    left.set_ylim(0,1.12*max(np.max(group) for group in values))
    left.set_xlim(-.58,3.58)
    left.set_xticks(np.arange(4),LABELS,fontsize=8)
    left.set_ylabel("Same direction (%)",color=MUTED,fontsize=9)
    style(left)
    fig.canvas.draw()
    for i,(group,color) in enumerate(zip(values,COLORS)):
        plot_swarm(left,i,group,color,width=.53,clearance=7,max_steps=8,size=11)
    mixed=results["direction","mixed"]
    actual=mixed["kannadi_recorded_pct"]
    virtual=mixed["kannadi_mixed_pct"]
    blank=results["direction","blank"]
    fig.text(.085,.116,f"Pooled rates {actual:.1f}% live, {virtual:.1f}% mixed  ·  adjusted p = {mixed['p_adjusted']:.3g}",
             color=INK,fontsize=8.4,fontweight="bold")
    fig.text(.085,.081,f"After Blank correction {blank['effect_pp']:+.1f} percentage points  ·  adjusted p = {blank['p_adjusted']:.3g}",
             color=MUTED,fontsize=8)
    xs=np.arange(len(bands))
    right.set_title("Agreement by distance",loc="left",color=INK,fontsize=10.5,fontweight="bold",pad=9)
    right.axhline(0,color="#90a1ac",lw=.8,ls="--")
    for key,label,color,offset in (("mixed","Live − mixed",COLORS[0],-.08),("blank","After Blank correction","#496e98",.08)):
        rows=[results[band[0],key] for band in bands]
        ys=[row["effect_pp"] for row in rows]
        right.plot(xs+offset,ys,"o-",label=label,color=color,ms=4.5,lw=1.5)
        for x,y,row in zip(xs+offset,ys,rows):
            right.annotate(f"{y:+.1f}", (x,y), xytext=(0,7 if key=="blank" else -13), textcoords="offset points",
                           ha="center",fontsize=8,color=color)
    span_values=[results[band[0],key]["effect_pp"] for band in bands for key in ("mixed","blank")]
    lower,upper=min(0,*span_values),max(0,*span_values)
    padding=max(1.,.20*(upper-lower))
    right.set_ylim(lower-padding,upper+padding)
    right.set_xlim(-.40,2.4)
    right.set_xticks(xs,["0–1", "1–2", "2–4"])
    right.set_ylabel("Extra agreements (percentage points)",color=MUTED,fontsize=9)
    right.set_xlabel("Distance (nominal body lengths)",color=MUTED,fontsize=8)
    right.legend(loc="lower left",fontsize=8,frameon=False,bbox_to_anchor=(0,.21))
    style(right)
    fig.text(.085,.035,"Dots on the left show individual trials. The controls retain the original focal paths and use recorded Kannadi peers.",
             color=MUTED,fontsize=8.5)
    fig.savefig(path, facecolor="white")
    plt.close(fig)


def plot_blank_peer_controls(path, report):
    result = report["blank_peer_controls"]["wrapped"]
    data = [np.array([value for value in group if value is not None]) for group in result["trial_rates_pct"]]
    fig, ax = plt.subplots(figsize=(11.5, 6.2), dpi=165)
    fig.subplots_adjust(left=.085, right=.965, top=.765, bottom=.32)
    fig.text(.085,.939,"Nearby walking agreement with wrapped Blank controls",color=INK,fontsize=17,fontweight="bold")
    when = datetime.strptime(report["run"],"%Y%m%d_%H%M%S").strftime("%d %B %Y at %H:%M:%S")
    fig.text(.085,.897,f"{when}  ·  {report['rigs']} animals × {result['paired_trials']} paired trials",color=MUTED,fontsize=10)
    fig.text(.085,.861,
             f"Within {2*report['body_length_cm']:g} cm, both walking, one-second directions within 45°",
             color=MUTED,fontsize=9.5)
    fig.text(.085,.826,"Three Blank controls use the same wrapped focal tracks.",color=MUTED,fontsize=9.5)
    labels = ("Live\nKannadi peers", "Mixed\nKannadi peers", "Same-trial\nBlank peers", "Mixed\nBlank peers", "Mixed\nKannadi peers")
    ax.set_xticks(np.arange(len(data)), [f"{label}\n{mean:.1f}% mean" for label,mean in zip(labels,result["mean_rates_pct"])],fontsize=9)
    ax.set_xlim(-.58,len(data)-.42)
    ax.set_ylim(0,1.21*max(group.max() for group in data))
    ax.set_ylabel("Same direction (%)",color=MUTED,fontsize=10)
    ax.axvline(1.5,color="#d9e3e7",linewidth=1)
    ax.text(.31,.98,"Kannadi focal",transform=ax.get_xaxis_transform(),ha="left",va="top",color=COLORS[0],fontsize=9.2,fontweight="bold")
    ax.text(2.07,.98,"Wrapped Blank focal",transform=ax.get_xaxis_transform(),ha="left",va="top",color=COLORS[2],fontsize=9.2,fontweight="bold")
    style(ax)
    fig.canvas.draw()
    for i,(group,color) in enumerate(zip(data,(*COLORS,"#ae774c"))):
        plot_swarm(ax,i,group,color,width=.58,clearance=8,max_steps=10,size=15)
    tests = {row["contrast"]:row for row in result["tests"]}
    for x,y,key,label in ((.085,.170,"live","Live Kannadi − mixed Kannadi"),
                          (.085,.120,"blank","Same-trial Blank − mixed Blank"),
                          (.515,.170,"excess","Kannadi excess − Blank excess"),
                          (.515,.120,"peer_pool","Blank focal: mixed Blank − mixed Kannadi")):
        row = tests[key]
        p = f"adj. p={row['p_adjusted']:.3g}" if "p_adjusted" in row else "test unavailable"
        fig.text(x,y,f"{label}   {row['effect_pp']:+.1f} pp   ·   {p}",
                 color=INK,fontsize=8.5,fontweight="bold" if key=="excess" else "normal")
    fig.text(.085,.062,"Dots are paired trial rates. Lines show medians. Effects are means of the trial-paired differences.",color=MUTED,fontsize=8.3)
    fig.text(.085,.033,f"Whole-run regroupings ({result['test_draws']:,}) or a paired sign test for the mixed donor comparison. Holm-adjusted p-values.",
             color=MUTED,fontsize=8.3)
    fig.savefig(path,facecolor="white")
    plt.close(fig)
