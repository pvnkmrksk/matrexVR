"""Plot walking agreement with distinct donor trials and screened focal animals."""

import argparse
import json
from pathlib import Path

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

from avatar_encounters import matched_stimulus_pairs
from interaction_validation import METRIC_KEYS, blank_peer_statistics, gather, paired_replay_tracks, peer_condition_counts, rate
from interaction_validation_plot import COLORS, INK, MUTED
from peer_responses import read_catalog
from virtual_kannadi import assign_groups
from virtual_kannadi_traces import plot_swarm, style


CONDITIONS = ("Live\nKannadi", "Mixed\nKannadi", "Blank\nsame Blank", "Blank\nmixed Blank", "Blank\nmixed Kannadi")
DIRECTION = METRIC_KEYS.index("direction")


def focal_walking(tracks, times, shared, rigs, distance_percentile, minimum_fraction):
    speeds = [track["speed"][:,times] for track in tracks]
    valid = shared & np.isfinite(speeds).all(axis=0)
    shape = (-1,rigs,len(times))
    supported = valid.reshape(shape).sum(axis=(0,2))
    walking = [(speed>=1) & valid for speed in speeds]
    seconds = np.stack([mask.reshape(shape).sum(axis=(0,2)) for mask in walking])
    distances = np.stack([np.where(mask,track["step_cm"][:,times],0).reshape(shape).sum(axis=(0,2),dtype=np.float64)
                          for mask,track in zip(walking,tracks)])
    fraction = np.divide(seconds,supported,out=np.zeros_like(distances),where=supported>0)
    if not supported.any():
        raise ValueError("No matched walking samples for the focal filter.")
    shorter_distance = distances.min(axis=0)
    cutoff = float(np.percentile(shorter_distance[supported>0],distance_percentile))
    excluded = np.flatnonzero((supported==0) | (shorter_distance<cutoff) | (fraction.min(axis=0)<minimum_fraction))
    return distances,fraction,supported,cutoff,tuple(excluded)


def paired_means(counts):
    rates = rate(counts)
    common = np.isfinite(rates).all(axis=0)
    support = common.sum(axis=0)
    means = np.divide(np.where(common,rates,0).sum(axis=1),support,
                      out=np.full(rates.shape[:1]+rates.shape[2:],np.nan),where=support>0)
    return means,support


def corrected(values):
    return (values[0]-values[1])-(values[2]-values[3])


def analyze_run(args, catalog, run, pairs):
    rigs = pairs[0][0]["rigs"]
    k,b,times,shared,_ = paired_replay_tracks(args.catalog,pairs,catalog["hz"])
    distances,fractions,supported,cutoff,excluded = focal_walking((k,b),times,shared,len(rigs),args.distance_percentile,
                                                                args.minimum_walking_fraction)
    rng = np.random.default_rng(args.seed)
    donors = assign_groups(len(pairs),len(rigs),args.draws,rng)
    null = assign_groups(len(pairs),len(rigs),args.test_draws,rng)
    outcomes, _, individuals = gather(args.catalog,pairs,catalog["hz"],donors,null,args.body_length_cm,True,
                                     excluded_focals=excluded)
    counts = np.stack(peer_condition_counts(individuals,0))[:,:,:,DIRECTION]
    animal_rates, animal_support = paired_means(counts)
    summary = blank_peer_statistics(outcomes,DIRECTION,args.test_draws)["wrapped"]
    if not summary["paired_trials"]:
        raise ValueError(f"{run} has no walking-agreement trial with support in all five conditions.")
    run_rates = np.array(summary["mean_rates_pct"])
    return {"run":run,"trial_ids":[item[0]["trial"] for item in pairs],"window_s":[int(times[0]),int(times[-1])],
            "paired_trials":summary["paired_trials"],"run_rates_pct":run_rates.tolist(),"correction_pp":float(corrected(run_rates)),
            "distance_cutoff_cm":cutoff,"excluded_focals":[rigs[i] for i in excluded],"tests":summary["tests"],
            "animals":[{"rig":rig,"paired_trials":int(n),"rates_pct":animal_rates[:,i].tolist() if n else None,
                        "walking_distance_cm":distances[:,i].tolist(),"walking_fraction":fractions[:,i].tolist(),
                        "matched_tracking_seconds":int(supported[i])}
                       for i,(rig,n) in enumerate(zip(rigs,animal_support))]}


def plot(path, runs, by_animal, body, percentile, walking_fraction):
    if by_animal:
        rows = [row["rates_pct"] for run in runs for row in run["animals"] if row["rates_pct"] is not None]
        label = f"{len(rows)} animal estimates across {len(runs)} runs"
        title = "Nearby walking agreement · one dot per animal"
    else:
        rows = [run["run_rates_pct"] for run in runs]
        label = f"{len(runs)} population runs · {sum(run['paired_trials'] for run in runs)} paired trials"
        title = "Nearby walking agreement · one dot per population run"
    if not rows:
        return
    values = np.array(rows).T
    effects = corrected(values)
    fig,(left,right)=plt.subplots(1,2,figsize=(12,5.9),dpi=165,width_ratios=(2.4,1))
    fig.subplots_adjust(left=.082,right=.97,top=.755,bottom=.265,wspace=.31)
    fig.text(.082,.944,title,color=INK,fontsize=18,fontweight="bold")
    fig.text(.082,.897,f"{label} · within {2*body:g} cm · both walking · directions within 45° over 1 s",
             color=MUTED,fontsize=9.8)
    fig.text(.082,.856,"Each virtual group uses 16 distinct source trials. Walking filters apply to focal animals only.",color=MUTED,fontsize=9.2)
    left.set_title("Walking direction agreement",loc="left",color=INK,fontweight="bold",fontsize=10.5)
    left.set_xlim(-.55,4.55)
    left.set_ylim(0,max(40,min(100,np.max(values)*1.14)))
    left.set_xticks(np.arange(5),[f"{name}\n{np.median(group):.1f}% median" for name,group in zip(CONDITIONS,values)],fontsize=8)
    left.set_ylabel("Eligible observations in agreement (%)",color=MUTED,fontsize=8.6)
    right.set_title("Blank-corrected Kannadi excess",loc="left",color=INK,fontweight="bold",fontsize=10.5)
    right.set_xlim(-.6,.6)
    lo,hi=min(0,effects.min()),max(0,effects.max())
    pad=max(1.,(hi-lo)*.13)
    right.set_ylim(lo-pad,hi+pad)
    right.axhline(0,color="#90a1ac",ls="--",lw=1)
    right.set_xticks([0],[f"{np.median(effects):+.1f} pp median"],fontsize=8)
    right.set_ylabel("Effect (percentage points)",color=MUTED,fontsize=8.6)
    for ax in (left,right):
        style(ax)
    fig.canvas.draw()
    for position,(group,color) in enumerate(zip(values,(*COLORS,"#ae774c"))):
        plot_swarm(left,position,group,color,width=.65,clearance=5,max_steps=20,size=11 if by_animal else 26)
    plot_swarm(right,0,effects,COLORS[0],width=.55,clearance=5,max_steps=22,size=11 if by_animal else 26)
    fig.text(.082,.083,"The corrected effect is live minus mixed Kannadi, minus the same-trial versus mixed difference in wrapped Blank.",
             color=MUTED,fontsize=8.6)
    fig.text(.082,.048,f"Focals meet the {percentile:g}th-percentile distance cutoff and walk in at least {walking_fraction:.0%} of screened seconds in both stages.",
             color=MUTED,fontsize=8.6)
    fig.savefig(path,facecolor="white")
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog",type=Path)
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--body-length-cm",type=float,default=3.5)
    parser.add_argument("--draws",type=int,default=400)
    parser.add_argument("--test-draws",type=int,default=1999)
    parser.add_argument("--seed",type=int,default=41119)
    parser.add_argument("--distance-percentile",type=float,default=5)
    parser.add_argument("--minimum-walking-fraction",type=float,default=.05)
    args = parser.parse_args()
    if not np.isfinite(args.body_length_cm) or args.body_length_cm<=0 or min(args.draws,args.test_draws)<2:
        parser.error("Use a positive body length and at least two draws per set.")
    if not 0<=args.distance_percentile<100 or not 0<=args.minimum_walking_fraction<=1:
        parser.error("Use a percentile in [0,100) and a walking fraction in [0,1].")
    catalog = read_catalog(args.catalog)
    results, excluded_runs = [], []
    for run in sorted({block["run"] for block in catalog["blocks"]}):
        try:
            pairs = matched_stimulus_pairs(catalog,run,allow_unpaired=True)
        except ValueError as error:
            excluded_runs.append({"run":run,"reason":str(error)})
            print(run,f"skipped · {error}",flush=True)
            continue
        if len(pairs)<16:
            excluded_runs.append({"run":run,"paired_trials":len(pairs),"minimum_distinct_trials":16})
            print(run,f"skipped · {len(pairs)} complete trial pairs, 16 required",flush=True)
            continue
        result = analyze_run(args,catalog,run,pairs)
        results.append(result)
        print(run,result["paired_trials"],result["excluded_focals"],round(result["correction_pp"],3),flush=True)
    if not results:
        parser.error("No run supports strict grouping across 16 distinct trials.")
    args.output.mkdir(parents=True,exist_ok=True)
    report = {"distance_percentile":args.distance_percentile,"minimum_walking_fraction":args.minimum_walking_fraction,
              "runs":results,"excluded_runs":excluded_runs}
    (args.output/"pooled-walking-agreement.json").write_text(json.dumps(report,indent=2,allow_nan=False)+"\n")
    for name,by_animal in (("animal",True),("run",False)):
        plot(args.output/f"walking-agreement-pooled-by-{name}.png",results,by_animal,args.body_length_cm,
             args.distance_percentile,args.minimum_walking_fraction)


if __name__=="__main__":
    main()
