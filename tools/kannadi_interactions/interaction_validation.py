"""Validate behavior in live Kannadi against matched mixed peers and projected Blank."""

import argparse
import json
from math import comb
from pathlib import Path
import sys
from tempfile import TemporaryDirectory

import matplotlib

matplotlib.use("Agg")

import numpy as np

from analyze import minimum_image
from avatar_encounters import arena_boundary, matched_stimulus_pairs, prepare_seconds, write_csv
from egocentric_peers import transitions
from interaction_validation_plot import plot_blank_peer_controls, plot_direction_validation, plot_validation
from peer_responses import read_catalog, recorded_poses
from radial_baselines import wrap_position
from replay_web import BLANK_PEER_CONTROLS_DATA, BLANK_PEER_CONTROLS_PLOT, INTERACTION_DIRECTION_PLOT, INTERACTION_VALIDATION_PLOT
from virtual_kannadi import adjust_holm, assign_groups, match_focal_tracks, two_sided_p


METRICS = (
    ("close", "Within one body length", "All tracked animal-seconds"),
    ("stay", "Still near the same avatar 1 s later", "Initially within one body length"),
    ("direction", "Walking in the same direction", "Both walking within two body lengths"),
    ("start", "Started after a nearby peer started", "Focal was resting and peer started"),
    ("stop", "Stopped after a nearby peer stopped", "Focal was walking and peer stopped"),
    ("turn", "Turned toward a closing neighbor", "A peer copy crossed into two body lengths"),
)
DIRECTION_BANDS = (
    ("direction_0_1", "Within one body length", 0, 1),
    ("direction_1_2", "One to two body lengths", 1, 2),
    ("direction_2_4", "Two to four body lengths", 2, 4),
)
METRIC_KEYS = [row[0] for row in METRICS] + [row[0] for row in DIRECTION_BANDS]
PEER_METRICS = (("direction", "Walking agreement", "Both walking within two body lengths", "%"),
                ("distance", "Nearest avatar distance", "All tracked animal-seconds", "cm"),
                *((*row, "%") for row in METRICS if row[0] != "direction"))
CONDITIONS = ("Kannadi", "Blank")


def tracks_for_pair(raw, item, geometry, hz, seconds):
    sample = prepare_seconds(raw, item, geometry, hz)
    frames = raw[:seconds*hz:hz]
    centers = frames[..., :2] * (100 / item["worldUnitsPerMetre"])
    step = minimum_image(np.diff(centers, axis=0), arena_boundary(item))
    supported = sample["continuous"][:seconds-1]
    elapsed = np.diff(frames[..., 3], axis=0)
    velocity = step / np.where(supported, elapsed, np.nan)[..., None]
    speed = np.linalg.norm(velocity, axis=-1)
    step_cm = np.linalg.norm(step, axis=-1)
    events = np.zeros((2, seconds, len(item["rigs"])), dtype=bool)
    for r in range(len(item["rigs"])):
        changes = transitions(speed[:,r], sample["fresh"][:seconds,r], .5, 1.)
        for k, label in enumerate(("start","stop")):
            events[k,changes[label],r] = True
    return dict(pos=sample["pos"][:seconds], yaw=sample["yaw"][:seconds], fresh=sample["fresh"][:seconds],
                inside=sample["inside"][:seconds], velocity=velocity, speed=speed, step_cm=step_cm, events=np.moveaxis(events,0,-1))


def flatten(prepared, condition):
    return {key: np.concatenate([pair[condition][key].swapaxes(0,1) for pair in prepared]).astype(
                bool if key in ("fresh","inside","events") else np.float32)
            for key in prepared[0][condition]}


def angle_error(yaw, target):
    return np.abs((yaw-target+180)%360-180)


def aligned_matrices(focal, peer, geometry, times, shared, body):
    """Cache per-source nearest copies and eligibility or success of each behavior."""
    bounds = arena_boundary(geometry)
    copies = wrap_position(peer["pos"][:, :, None] + np.asarray(geometry["offsets"], dtype=np.float32), bounds).astype(np.float32)
    n = len(copies)
    gaps = np.empty((n,n,len(times)), dtype=np.float32)
    flags = np.empty(gaps.shape, dtype=np.uint16)
    peer_valid = peer["fresh"][:,times]
    nxt = copies[:,times+1]
    prev = copies[:,times-1]
    positions = copies[:,times]
    ps = peer["speed"][:,times]
    near_source = np.arange(n)[:,None]

    def distance(delta):
        return minimum_image(delta, bounds) if geometry["seamless"] else delta

    for i, pos in enumerate(focal["pos"]):
        delta = distance(positions-pos[times,None])
        squared = np.square(delta).sum(axis=-1)
        nearest = np.argmin(squared, axis=-1)
        coord = np.arange(len(times))[None,:]
        d2 = squared[near_source,coord,nearest]
        valid = peer_valid & shared[i] & np.isfinite(d2)
        valid[i] = False
        gaps[i] = np.where(valid,d2,np.inf)
        close = valid & (d2 <= body**2)
        local = valid & (d2 <= (2*body)**2)
        same_next = distance(nxt[near_source,coord,nearest]-pos[times+1])
        same_prev = distance(prev[near_source,coord,nearest]-pos[times-1])
        fs = focal["speed"][i,times]
        follow_supported = np.isfinite(fs) & np.isfinite(ps)
        walking = (fs>=1) & (ps>=1)
        projected = (peer["velocity"][:,times]*focal["velocity"][i,times]).sum(axis=-1)
        same_direction = projected >= np.float32(np.cos(np.pi/4))*fs*ps
        flags[i] = 0

        def store(k, eligible, successful):
            flags[i] |= (eligible.astype(np.uint16)+(eligible & successful).astype(np.uint16)) << (2*k)

        store(0,valid,close)
        store(1,close & follow_supported,np.square(same_next).sum(axis=-1)<=body**2)
        store(2,valid & walking,same_direction)
        focal_recent = focal["speed"][i,times[:,None]+[-2,-1]]
        response_supported = np.isfinite(focal["speed"][i,times[:,None]+[0,1,2,3]]).all(axis=1)
        for k, was_eligible in enumerate(((focal_recent<.5).all(axis=1),(focal_recent>=1).all(axis=1))):
            subsequent = focal["events"][i,times[:,None]+[1,2],k].any(axis=1)
            store(3+k,local & peer["events"][:,times,k] & was_eligible & response_supported,subsequent)
        cue = delta[near_source,coord,nearest]
        bearing = np.rad2deg(np.arctan2(cue[:,:,0],cue[:,:,1]))
        error = angle_error(focal["yaw"][i,times],bearing)
        after = angle_error(focal["yaw"][i,times+1],bearing)
        enters = np.square(same_prev).sum(axis=-1)>(2*body)**2
        continuity = follow_supported & np.isfinite(focal["speed"][i,times-1]) & np.isfinite(peer["speed"][:,times-1])
        small_step = (np.linalg.norm(same_prev-cue, axis=-1)<=30) & (np.linalg.norm(same_next-cue, axis=-1)<=30)
        store(5,local & (d2>=1) & enters & continuity & small_step & (error>=30) & (error<=150) & np.isfinite(after),
              (error-after>=30) & (after<=30))
    return gaps, flags


def rate(counts):
    return 100*np.divide(counts[...,0],counts[...,1],out=np.full(counts.shape[:-1],np.nan),where=counts[...,1]>0)


def finite_value(value):
    return float(value) if np.isfinite(value) else None


def paired_replay_tracks(catalog_path,pairs,hz):
    geometry = pairs[0][0]
    raw = [[recorded_poses(catalog_path.parent,item) for item in pair] for pair in pairs]
    seconds = min((len(track)-1)//hz+1 for pair in raw for track in pair)
    times = np.arange(10, seconds-4)
    if not len(times):
        raise ValueError("Recording does not have enough supported stimulus seconds.")
    prepared = [[tracks_for_pair(track,item,geometry,hz,seconds) for track,item in zip(pair,items)]
                for pair,items in zip(raw,pairs)]
    k,b = (flatten(prepared,f) for f in (0,1))
    shared = k["fresh"][:,times] & b["fresh"][:,times]
    inside = b["inside"][:,times-1] & b["inside"][:,times] & b["inside"][:,times+1]
    return k,b,times,shared,inside


def gather(catalog_path, pairs, hz, donors, draws, body, include_blank_peers=False, *, excluded_slots=(), excluded_focals=()):
    geometry = pairs[0][0]
    k,b,times,shared,inside = paired_replay_tracks(catalog_path,pairs,hz)
    trials,rigs = len(pairs),len(pairs[0][0]["rigs"])
    real = np.arange(trials*rigs).reshape(1,trials,rigs)
    mix = donors*rigs+np.arange(rigs)
    null = draws*rigs+np.arange(rigs)
    outcomes, individuals = [], []
    pairings = [(k,k), (b,k)]
    if include_blank_peers:
        pairings.append((b,b))
    for focal, peers in pairings:
        values = aligned_matrices(focal,peers,geometry,times,shared,body)
        options = dict(extra_distance=include_blank_peers, excluded_slots=excluded_slots, excluded_focals=excluded_focals)
        actual = sample_sets(values,real,inside,body,individual=include_blank_peers,**options)[0]
        # Map each focal's contribution back to its own trial before making paired rates.
        # Each virtual set uses every trajectory once. Count per original cohort
        # rather than treating virtual groups or focal-seconds as replicates.
        reference = sample_sets(values,mix,inside,body,individual=include_blank_peers,**options)
        reference_counts = reference.sum(axis=0)
        if include_blank_peers:
            individuals.append((actual,reference_counts))
            actual,reference_counts = (rows.sum(axis=2) for rows in (actual,reference_counts))
        calibration = sample_sets(values,null,inside,body,**options)
        outcomes.append((actual,reference_counts,calibration))
    return outcomes,times,individuals


def sample_sets(matrices, groups, bounded, body, *, individual=False, extra_distance=False, excluded_slots=(),
                excluded_focals=(), focal_seconds=None, metric_indices=None):
    # Return counts indexed by each focal's source trial in every whole-run assignment.
    gaps, flags = matrices
    batch_size=4
    draws,trials,rigs=groups.shape
    indices = range(len(METRIC_KEYS)+int(extra_distance)) if metric_indices is None else metric_indices
    n_metrics = len(indices)
    shape = (draws,2,trials,rigs,n_metrics,2) if individual else (draws,2,trials,n_metrics,2)
    out=np.zeros(shape,dtype=np.float64 if extra_distance else np.int32)
    for start in range(0,draws,batch_size):
        batch=groups[start:start+batch_size]
        selected=gaps[batch[..., :,None],batch[..., None,:]]
        if excluded_slots:
            selected[:,:,:,excluded_slots,:]=np.inf
        nearest=np.argmin(selected,axis=-2)
        peer=batch[np.arange(len(batch))[:,None,None,None],np.arange(trials)[None,:,None,None],nearest]
        state=flags[batch[...,None],peer,np.arange(gaps.shape[-1])]
        distance=gaps[batch[...,None],peer,np.arange(gaps.shape[-1])]
        if excluded_slots:
            distance=np.take_along_axis(selected,nearest[...,None,:],axis=-2).squeeze(-2)
            distance[:,:,excluded_slots,:]=np.inf
            state[~np.isfinite(distance)]=0
        if focal_seconds is not None:
            # Keep the selected nearest peer, then restrict the scored focal moments.
            included=focal_seconds[batch]
            state[~included]=0
            distance[~included]=np.inf
        inside=bounded[batch]
        per_focal=np.empty((len(batch),trials,rigs,2,n_metrics,2),dtype=np.float64 if extra_distance else np.int16)
        for slot,m in enumerate(indices):
            if m==len(METRIC_KEYS):
                eligible=np.isfinite(distance)
                # rate() multiplies the stored ratio by 100, yielding cm.
                cm=np.sqrt(np.where(eligible,distance,0))/100
                per_focal[:,:,:,0,slot,0]=cm.sum(axis=-1,dtype=np.float64)
                per_focal[:,:,:,0,slot,1]=eligible.sum(axis=-1)
                per_focal[:,:,:,1,slot,0]=np.where(inside,cm,0).sum(axis=-1,dtype=np.float64)
                per_focal[:,:,:,1,slot,1]=(eligible & inside).sum(axis=-1)
                continue
            code=m if m<len(METRICS) else 2
            values=(state>>(2*code)) & 3
            ok,hit=values>0,values==2
            if code==2:
                if m<len(METRICS):
                    support=distance<=(2*body)**2
                else:
                    _,_,lo,hi=DIRECTION_BANDS[m-len(METRICS)]
                    support=(distance>(lo*body)**2) & (distance<=(hi*body)**2)
                    if lo==0:
                        support|=distance==0
                ok &= support
                hit &= support
            per_focal[:,:,:,0,slot,0]=hit.sum(axis=-1)
            per_focal[:,:,:,0,slot,1]=ok.sum(axis=-1)
            per_focal[:,:,:,1,slot,0]=(hit & inside).sum(axis=-1)
            per_focal[:,:,:,1,slot,1]=(ok & inside).sum(axis=-1)
        if excluded_focals:
            # Mask the scored focal observations after selecting peers. The excluded rigs still supply candidates.
            per_focal[:,:,excluded_focals,:,:,:] = 0
        matched=match_focal_tracks(per_focal,batch)
        out[start:start+len(batch)] = (matched.swapaxes(2,3) if individual else matched.sum(axis=2,dtype=out.dtype)).swapaxes(1,2)
    return out


def statistics(outcomes):
    """Compare trial-standardized rates using complete virtual regroupings as the null."""
    results=[]
    for d,domain in enumerate(("wrapped","shared-in-bounds")):
        observed=np.stack([values[0][d] for values in outcomes])
        expected=np.stack([values[1][d] for values in outcomes])
        calibration=np.stack([values[2][:,d] for values in outcomes])
        domain_results=[]
        for m,key in enumerate(METRIC_KEYS):
            # In sparse endpoints a null arm may have zero opportunities for a trial.
            # Center and pool successes using the eligible denominator in each draw.
            baseline=rate(expected[:, :,m])
            active=np.isfinite(baseline)
            base=np.where(active,baseline,0.)
            def centered_counts(c):
                c=np.where(active[...,None],c,0)
                hit,total=np.moveaxis(c,-1,0)
                denom=total.sum(axis=-1)
                return np.divide((100*hit-total*base).sum(axis=-1),denom,
                                 out=np.full(np.shape(denom),np.nan),where=denom>0)
            effects=centered_counts(observed[:,:,m])
            reference=rate(expected[:,:,m].sum(axis=1))
            actual=rate(observed[:,:,m].sum(axis=1))
            null=centered_counts(calibration[:,:,:,m].swapaxes(0,1))
            for contrast,point,virtual in (("mixed",effects[0],null[:,0]),
                                           ("blank",effects[0]-effects[1],null[:,0]-null[:,1])):
                supported=np.isfinite(virtual)
                available = supported.any() and np.isfinite(point)
                domain_results.append(dict(metric=key,contrast=contrast,domain=domain,effect_pp=finite_value(point),
                                         p=float(two_sided_p(virtual[supported],point)) if available else None,
                                         null_middle_95_pp=np.quantile(virtual[supported],[.025,.975]).tolist() if available else [],
                                         kannadi_recorded_pct=finite_value(actual[0]),kannadi_mixed_pct=finite_value(reference[0]),
                                         blank_same_pct=finite_value(actual[1]),blank_mixed_pct=finite_value(reference[1]),
                                         kannadi_observations=int(observed[0,:,m,1].sum()),
                                         blank_observations=int(observed[1,:,m,1].sum()),
                                         virtual_sets=int(supported.sum())))
        main={row[0] for row in METRICS}
        adjust_holm([row for row in domain_results if row["metric"] in main and row["p"] is not None])
        adjust_holm([row for row in domain_results if row["metric"] not in main and row["p"] is not None])
        for row in domain_results:
            row.setdefault("p_adjusted",None)
        results.extend(domain_results)
    return results


def peer_condition_counts(outcomes, domain):
    kannadi, blank_with_kannadi, blank = outcomes
    return [kannadi[0][domain], kannadi[1][domain], blank[0][domain], blank[1][domain], blank_with_kannadi[1][domain]]


def blank_peer_statistics(outcomes, metric, test_draws):
    """Use equal trial weights and the same complete regrouping in both scenes."""
    kannadi, _, blank = outcomes
    results = {}
    for i, domain in enumerate(("wrapped", "shared-in-bounds")):
        counts = [row[:,metric] for row in peer_condition_counts(outcomes,i)]
        live, mixed, same_blank, mixed_blank, mixed_kannadi = rates = [rate(row) for row in counts]
        common = np.isfinite(rates).all(axis=0)
        if not common.any():
            results[domain] = dict(tests=[], paired_trials=0, trial_rates_pct=[[] for row in counts])
            continue
        live_excess = live[common] - mixed[common]
        blank_excess = same_blank[common] - mixed_blank[common]
        null_live = rate(kannadi[2][:,i,common,metric]) - mixed[common]
        null_blank = rate(blank[2][:,i,common,metric]) - mixed_blank[common]
        tests = []
        for key, paired, virtual in (("live",live_excess,null_live), ("blank",blank_excess,null_blank),
                                     ("excess",live_excess-blank_excess,null_live-null_blank)):
            effect = paired.mean()
            null = virtual.mean(axis=1)
            null = null[np.isfinite(null)]
            tests.append(dict(contrast=key, effect_pp=float(effect), p=float(two_sided_p(null,effect)) if len(null) else None,
                              method="whole-run regrouping", virtual_sets=len(null)))
        diff = (mixed_blank - mixed_kannadi)[common]
        positive = int((diff > 0).sum())
        negative = int((diff < 0).sum())
        nonzero = positive + negative
        p = min(1., 2 * sum(comb(nonzero,k) for k in range(min(positive,negative)+1)) / 2**nonzero)
        tests.append(dict(contrast="peer_pool", effect_pp=float(diff.mean()), p=p,
                          method="paired trial sign test", positive=positive, negative=negative))
        adjust_holm([row for row in tests if row["p"] is not None])
        results[domain] = dict(tests=tests, paired_trials=int(common.sum()), test_draws=test_draws,
                               mean_rates_pct=[float(row[common].mean()) for row in rates],
                               pooled_rates_pct=[float(rate(row[common].sum(axis=0))) for row in counts],
                               opportunities=[int(row[common,1].sum()) for row in counts], paired_mask=common.tolist(),
                               trial_rates_pct=[[float(x) if ok else None for x,ok in zip(row,common)] for row in rates])
    return results


def peer_control_data(report, pairs, outcomes, individuals):
    metrics = {}
    for key, label, eligibility, unit in PEER_METRICS:
        index = METRIC_KEYS.index(key) if key in METRIC_KEYS else len(METRIC_KEYS)
        domains = blank_peer_statistics(outcomes,index,report["test_draws"])
        for i, domain in enumerate(domains.values()):
            rows = np.stack([rate(counts[:,:,index]).T for counts in peer_condition_counts(individuals,i)])
            domain["individual_rates"] = np.where(np.isfinite(rows),np.round(rows,6),None).tolist()
        metrics[key] = dict(label=label, eligibility=eligibility, unit=unit, domains=domains)
    return dict(trial_ids=[pair[0]["trial"] for pair in pairs], rig_ids=pairs[0][0]["rigs"],
                body_length_cm=report["body_length_cm"], window_s=report["window_s"], metrics=metrics)


def analyze_run(args, catalog, run, pairs, output):
    n,rigs=len(pairs),len(pairs[0][0]["rigs"])
    if n < rigs:
        raise ValueError(f"{run} has {n} matched trials. Mixing {rigs} peers requires at least {rigs} distinct trials.")
    rng=np.random.default_rng(args.seed)
    donors=assign_groups(n,rigs,args.draws,rng)
    draws=assign_groups(n,rigs,args.test_draws,rng)
    outcomes,times,individuals=gather(args.catalog,pairs,catalog["hz"],donors,draws,args.body_length_cm,args.blank_peers)
    results=statistics(outcomes[:2])
    output.mkdir(parents=True,exist_ok=True)
    report=dict(run=run,trials=n,rigs=rigs,body_length_cm=args.body_length_cm,draws=args.draws,
                test_draws=args.test_draws,window_s=[int(times[0]),int(times[-1])],results=results)
    peer_data = peer_control_data(report,pairs,outcomes,individuals) if args.blank_peers else None
    if peer_data is not None:
        report["blank_peer_controls"] = {
            key: {field: value for field,value in domain.items() if field != "individual_rates"}
            for key,domain in peer_data["metrics"]["direction"]["domains"].items()}
    (output/"summary.json").write_text(json.dumps(report,indent=2,allow_nan=False)+"\n")
    write_csv(output/"interaction-validation-tests.csv",results)
    write_csv(output/"interaction-validation-trials.csv",[
        dict(trial=pair[0]["trial"],domain=domain,focal=CONDITIONS[f],metric=key,
             recorded_numerator=int(actual[d,t,m,0]),recorded_denominator=int(actual[d,t,m,1]),
             mixed_numerator=int(reference[d,t,m,0]),mixed_denominator=int(reference[d,t,m,1]))
        for f,(actual,reference,_) in enumerate(outcomes[:2])
        for d,domain in enumerate(("wrapped","shared-in-bounds"))
        for t,pair in enumerate(pairs) for m,key in enumerate(METRIC_KEYS)])
    plot_validation(output/INTERACTION_VALIDATION_PLOT,report,METRICS,outcomes[:2])
    plots = [INTERACTION_VALIDATION_PLOT]
    if all(row.get("p_adjusted") is not None for row in results
           if row["domain"] == "shared-in-bounds" and row["metric"].startswith("direction")):
        plot_direction_validation(output/INTERACTION_DIRECTION_PLOT,report,METRIC_KEYS.index("direction"),outcomes[:2],DIRECTION_BANDS)
        plots.append(INTERACTION_DIRECTION_PLOT)
    blank_peers = report.get("blank_peer_controls")
    if blank_peers and blank_peers["wrapped"]["paired_trials"]:
        names = ("kannadi_live", "kannadi_mixed", "blank_same", "blank_mixed", "blank_mixed_kannadi")
        write_csv(output/"blank-peer-control-trials.csv",[
            dict(domain=domain, trial=pair[0]["trial"], **{name: values[t] for name,values in zip(names,control["trial_rates_pct"])})
            for domain,control in blank_peers.items() if control["paired_trials"] for t,pair in enumerate(pairs)])
        plot_blank_peer_controls(output/BLANK_PEER_CONTROLS_PLOT,report)
        plots.append(BLANK_PEER_CONTROLS_PLOT)
    return report, peer_data, plots


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog",type=Path)
    selection = parser.add_mutually_exclusive_group(required=True)
    selection.add_argument("--run")
    selection.add_argument("--all-runs",action="store_true",help="Analyze each 16-rig run with enough matched trials in this catalog.")
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--body-length-cm",type=float,default=3.5)
    parser.add_argument("--draws",type=int,default=400)
    parser.add_argument("--test-draws",type=int,default=1999)
    parser.add_argument("--seed",type=int,default=41119)
    parser.add_argument("--blank-peers",action="store_true",help="Compare same-trial and mixed Blank peers on the same wrapped Blank focals.")
    parser.add_argument("--publish",action="store_true")
    args=parser.parse_args()
    catalog=read_catalog(args.catalog)
    if not np.isfinite(args.body_length_cm) or args.body_length_cm<=0 or min(args.draws,args.test_draws)<2:
        parser.error("Use a positive body length and at least two draws per set.")
    runs = {}
    for run in sorted({block["run"] for block in catalog["blocks"]}) if args.all_runs else (args.run,):
        try:
            pairs = matched_stimulus_pairs(catalog,run)
        except ValueError as error:
            if not args.all_runs:
                parser.error(str(error))
            continue
        if args.all_runs and (len(pairs[0][0]["rigs"]) != 16 or len(pairs) < 16):
            continue
        runs[run] = pairs
    if not runs:
        parser.error("No 16-animal run has at least 16 paired Kannadi and Blank trials in this catalog.")
    reports, data, plot_files = [], {}, []
    for run,pairs in runs.items():
        output = args.output/run if args.all_runs else args.output
        try:
            report, peer_data, plots = analyze_run(args,catalog,run,pairs,output)
        except (OSError, ValueError) as error:
            if not args.all_runs:
                parser.error(str(error))
            print(f"Skipped {run}: {error}",file=sys.stderr)
            continue
        reports.append(report)
        plot_files.append((output,plots))
        if peer_data is not None:
            data[run] = peer_data
    if not reports:
        parser.error("The catalog contains no readable eligible runs.")
    if data:
        (args.output/BLANK_PEER_CONTROLS_DATA).write_text(json.dumps(data,allow_nan=False))
    if args.publish:
        with TemporaryDirectory(dir=args.catalog.parent) as temp:
            if len(plot_files) == 1:
                output, plots = plot_files[0]
                for name in plots:
                    path=Path(temp)/name
                    path.write_bytes((output/name).read_bytes())
                    path.replace(args.catalog.parent/name)
            if data:
                target = args.catalog.parent/BLANK_PEER_CONTROLS_DATA
                existing = json.loads(target.read_text()) if target.is_file() else {}
                path = Path(temp)/BLANK_PEER_CONTROLS_DATA
                path.write_text(json.dumps(existing | data,allow_nan=False))
                path.replace(target)
    print(json.dumps(reports if args.all_runs else reports[0],indent=2,allow_nan=False))


if __name__=="__main__":
    main()
