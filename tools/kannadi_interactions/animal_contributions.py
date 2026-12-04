"""Check whether nearby walking agreement is concentrated in a few tracked animals."""

import argparse
from datetime import datetime
import json
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

from avatar_encounters import matched_stimulus_pairs
from interaction_validation import METRIC_KEYS, gather, peer_condition_counts, rate
from interaction_validation_plot import COLORS, INK, MUTED
from peer_responses import read_catalog
from virtual_kannadi import assign_groups
from virtual_kannadi_traces import style


def trial_contrasts(counts):
    live, mixed, same_blank, mixed_blank, mixed_kannadi = rate(counts)
    valid = np.isfinite([live,mixed,same_blank,mixed_blank,mixed_kannadi]).all(axis=0)
    return np.where(valid, (live-mixed)-(same_blank-mixed_blank), np.nan)


def analyze_run(catalog_path, catalog, run, body, draws, seed, remove):
    pairs = matched_stimulus_pairs(catalog,run)
    rigs = pairs[0][0]["rigs"]
    if len(pairs) < len(rigs):
        raise ValueError(f"{run} needs at least {len(rigs)} matched trials for distinct donors.")
    donors = assign_groups(len(pairs),len(rigs),draws,np.random.default_rng(seed))
    no_calibration = donors[:0]
    index = METRIC_KEYS.index("direction")
    _, _, individuals = gather(catalog_path,pairs,catalog["hz"],donors,no_calibration,body,True)
    counts = np.stack(peer_condition_counts(individuals,0))[:,:,:,index]
    full = counts.sum(axis=2)
    original = trial_contrasts(full)
    effects = trial_contrasts(counts)
    supported = np.isfinite(effects).sum(axis=0)
    averages = np.divide(np.nansum(effects,axis=0),supported,out=np.full(len(rigs),np.nan),where=supported>0)
    strongest = sorted(np.flatnonzero(np.isfinite(averages)),key=lambda i:averages[i],reverse=True)[:remove]
    if len(strongest) != remove or not np.isfinite(original).any():
        raise ValueError(f"{run} has too little walking coverage for this sensitivity analysis.")
    one_out = [float(np.nanmean(trial_contrasts(full-counts[:,:,i]))) for i in range(len(rigs))]
    dropped, _, _ = gather(catalog_path,pairs,catalog["hz"],donors,no_calibration,body,True,
                           excluded_slots=tuple(strongest))
    recomputed = np.stack(peer_condition_counts(dropped,0))[:,:,index]
    after_removal = trial_contrasts(recomputed)
    return {"run":run, "animals":[{"rig":rig,"paired_trials":int(supported[i]),
                                    "effect_pp":float(averages[i]) if supported[i] else None,
                                    "leave_one_focal_out_pp":one_out[i]} for i,rig in enumerate(rigs)],
            "population_pp":float(np.nanmean(original)), "paired_trials":int(np.isfinite(original).sum()),
            "top_animals":[rigs[i] for i in strongest], "without_top_animals_pp":float(np.nanmean(after_removal)),
            "without_top_animals_paired_trials":int(np.isfinite(after_removal).sum())}


def plot_runs(path, results):
    n = len(results)
    fig, panels = plt.subplots((n+1)//2,2,figsize=(12,3.3*((n+1)//2)+1.4),dpi=170,squeeze=False)
    fig.subplots_adjust(left=.085,right=.97,top=.81,bottom=.17,hspace=.73,wspace=.25)
    fig.text(.085,.951,"Walking agreement by animal and run",color=INK,fontsize=19,fontweight="bold")
    fig.text(.085,.904,"Live minus mixed Kannadi, after subtracting the same-trial excess in wrapped Blank.",color=MUTED,fontsize=10)
    all_effects = [row["effect_pp"] for run in results for row in run["animals"] if row["effect_pp"] is not None]
    lo, hi = min(0,min(all_effects)), max(0,max(all_effects))
    for ax, result in zip(panels.flat,results):
        animals = result["animals"]
        values = [row["effect_pp"] for row in animals]
        good = [(i,v) for i,v in enumerate(values) if v is not None]
        positive = sum(v>0 for _,v in good)
        day = datetime.strptime(result["run"],"%Y%m%d_%H%M%S").strftime("%d %b · %H:%M:%S")
        ax.set_title(f"{day}  ·  {positive}/{len(good)} positive",loc="left",fontsize=10.5,fontweight="bold",color=INK)
        ax.axhline(0,color="#90a1ac",ls="--",lw=1)
        for i,value in good:
            color = COLORS[0] if value>0 else COLORS[2]
            ax.vlines(i,0,value,color=color,alpha=.53)
            ax.scatter(i,value,color=color,s=24,zorder=3)
        for i,value in enumerate(values):
            if value is None:
                ax.scatter(i,0,marker="x",color="#82929e",s=25,zorder=3)
        ax.set(xlim=(-.6,len(values)-.4),ylim=(lo-3,hi+3))
        ax.set_xticks(range(len(values)),[f"VR{row['rig']}" for row in animals],fontsize=6.5,rotation=40)
        ax.set_ylabel("Effect (pp)",color=MUTED,fontsize=8.5)
        style(ax)
        removed = ", ".join(f"VR{rig}" for rig in result["top_animals"])
        ax.text(0,-.30,f"Full run {result['population_pp']:+.1f} pp  ·  Without {removed} {result['without_top_animals_pp']:+.1f} pp",
                transform=ax.transAxes,fontsize=7.8,color=MUTED)
    for ax in list(panels.flat)[n:]:
        ax.set_visible(False)
    fig.text(.085,.055,"Each dot is one animal’s mean across supported paired trials. × marks an animal with no supported pair.",color=MUTED,fontsize=8.4)
    fig.text(.085,.030,"The removal check excludes the three animals with the largest estimates as both focals and peers.",color=MUTED,fontsize=8.4)
    fig.savefig(path,facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog",type=Path)
    parser.add_argument("--run",action="append",required=True)
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--body-length-cm",type=float,default=3.5)
    parser.add_argument("--draws",type=int,default=400)
    parser.add_argument("--seed",type=int,default=41119)
    args = parser.parse_args()
    catalog = read_catalog(args.catalog)
    args.output.mkdir(parents=True,exist_ok=True)
    results = []
    for run in args.run:
        row = analyze_run(args.catalog,catalog,run,args.body_length_cm,args.draws,args.seed,3)
        results.append(row)
        print(run,sum(r["effect_pp"] is not None and r["effect_pp"]>0 for r in row["animals"]),
              row["population_pp"],row["without_top_animals_pp"],flush=True)
    payload = {"body_length_cm":args.body_length_cm,"draws":args.draws,"seed":args.seed,"runs":results}
    (args.output/"animal-contributions.json").write_text(json.dumps(payload,indent=2,allow_nan=False)+"\n")
    plot_runs(args.output/"walking-agreement-by-animal.png",results)


if __name__ == "__main__":
    main()
