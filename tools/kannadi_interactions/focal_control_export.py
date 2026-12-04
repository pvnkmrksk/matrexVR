"""Prepare per-focal counts for adjustable, offline distinct-donor controls."""

import argparse
import json
from pathlib import Path

import numpy as np

from avatar_encounters import matched_stimulus_pairs
from interaction_validation import METRIC_KEYS, PEER_METRICS, aligned_matrices, paired_replay_tracks, sample_sets
from peer_responses import read_catalog
from pooled_walking_agreement import DIRECTION, focal_walking
from portable_swarm import write_replay_bytes
from virtual_kannadi import assign_groups


MANIFEST = "focal-controls.json"


def export_run(path, catalog, run, pairs, output, *, body, draws, test_draws, seed):
    rigs=pairs[0][0]["rigs"]
    n=len(rigs)
    k,b,times,shared,inside=paired_replay_tracks(path,pairs,catalog["hz"])
    distances,fractions,support,_,_=focal_walking((k,b),times,shared,n,0,0)
    rng=np.random.default_rng(seed)
    actual=np.arange(len(pairs)*n).reshape(1,len(pairs),n)
    mixed=assign_groups(len(pairs),n,draws,rng)*n+np.arange(n)
    null=assign_groups(len(pairs),n,test_draws,rng)*n+np.arange(n)
    indices=[METRIC_KEYS.index(key) if key in METRIC_KEYS else len(METRIC_KEYS) for key, *_ in PEER_METRICS]
    conditions=[[],[]]
    calibration=[]
    geometry=pairs[0][0]
    for i,(focal,peer) in enumerate(((k,k),(b,b),(b,k))):
        matrices=aligned_matrices(focal,peer,geometry,times,shared,body)
        for rows,mask in zip(conditions,(None,focal["speed"][:,times]>=1)):
            opts=dict(individual=True,extra_distance=True,metric_indices=indices,focal_seconds=mask)
            if i<2:
                rows.append(sample_sets(matrices,actual,inside,body,**opts)[0])
            rows.append(sample_sets(matrices,mixed,inside,body,**opts).sum(axis=0))
        if i<2:
            counts=sample_sets(matrices,null,inside,body,individual=True,metric_indices=(DIRECTION,))
            calibration.append(counts[...,0,:].astype("<u2"))
    data=np.asarray(conditions)
    moves=[dict(distance_cm=distances[:,i].tolist(),fraction=fractions[:,i].tolist(),screened_seconds=int(support[i]))
           for i in range(n)]
    metrics={key:dict(label=label,eligibility=eligible,unit=unit,counts=np.round(data[...,i,:],8).tolist())
             for i,(key,label,eligible,unit) in enumerate(PEER_METRICS)}
    chunk=write_replay_bytes(output/"recording-data",f"focal_null_{run}",np.stack(calibration).tobytes())
    return dict(rig_ids=rigs,trial_ids=[pair[0]["trial"] for pair in pairs],window_s=[int(times[0]),int(times[-1])],
                body_length_cm=body,walking=moves,metrics=metrics,permutation_chunk=chunk,test_draws=test_draws)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("catalog",type=Path)
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--body-length-cm",type=float,default=3.5)
    parser.add_argument("--draws",type=int,default=400)
    parser.add_argument("--test-draws",type=int,default=1999)
    parser.add_argument("--seed",type=int,default=41119)
    args=parser.parse_args()
    if not np.isfinite(args.body_length_cm) or args.body_length_cm<=0 or min(args.draws,args.test_draws)<2:
        parser.error("Use a positive body length and two or more draws per set.")
    catalog=read_catalog(args.catalog)
    (args.output/"recording-data").mkdir(parents=True,exist_ok=True)
    results={}
    for run in sorted({block["run"] for block in catalog["blocks"]}):
        try:
            pairs=matched_stimulus_pairs(catalog,run,allow_unpaired=True)
        except ValueError as error:
            print(f"{run} · {error}",flush=True)
            continue
        if len(pairs)<16:
            print(f"{run} · {len(pairs)} paired trials, 16 required",flush=True)
            continue
        results[run]=export_run(args.catalog,catalog,run,pairs,args.output,body=args.body_length_cm,draws=args.draws,
                                test_draws=args.test_draws,seed=args.seed)
        print(f"{run} · {len(pairs)} trials exported",flush=True)
    if not results:
        parser.error("No run supports sixteen distinct donor trials.")
    (args.output/MANIFEST).write_text(json.dumps(results,separators=(",", ":"),allow_nan=False)+"\n")


if __name__=="__main__":
    main()
