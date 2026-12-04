"""Prepare and render the private case catalog, then write the native capture job list."""

import argparse
from concurrent.futures import ProcessPoolExecutor, as_completed
import json
from pathlib import Path

import pandas as pd

from evidence import read_ledger, read_pose, rig_source
from prepare_capture import event_center, packet
from render_flight import render


def case_result(study,output,case,video,reuse):
    key,idx=case["key"],case["id"]
    step=output/"work"/key
    seconds=case["seconds"]
    fps,speed=24,.25
    if not reuse:
        rows,_=read_ledger(study)
        record=rows.loc[idx]
        if "event" in case:
            source=rig_source(record,study/"Raw recordings")
            pose=read_pose(source,record.wall_start,record.duration)
            target=float(record.target_deg) if pd.notna(record.target_deg) else None
            center=event_center(pose,target,case["event"])
            start=max(1,center-seconds*.52)
        else:
            start=case["start"]
        tracks=study/"Raw recordings"/case["trackSource"] if case.get("trackSource") else None
        packet(study,step,idx,start,seconds,fps,speed,illustrate=case.get("illustrate",False),tracks=tracks)
    meta=json.loads((step/"capture.json").read_text())
    if meta["id"]!=idx or meta["seconds"]!=seconds or meta["fps"]!=fps or meta["speed"]!=speed:
        raise ValueError(f"{key} does not match the saved packet.")
    out=output/"clips"/f"{key}.mp4" if video else None
    poster=output/"stills"/f"{key}.png"
    when=min(meta["frame_count"]-1,int(case.get("poster",seconds*.68)*fps/speed))
    render(step,out,poster,"compare",case["title"],poster_at=when)
    return dict(case,metadata=meta,still=str(poster),clip=str(out) if out else None,native_jobs=[])


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study",required=True,type=Path)
    parser.add_argument("--out",required=True,type=Path)
    parser.add_argument("--cases",required=True,type=Path)
    parser.add_argument("--workers",type=int,default=3)
    parser.add_argument("--video",action="store_true")
    parser.add_argument("--reuse-packets",action="store_true")
    parser.add_argument("--select",nargs="+")
    a=parser.parse_args()
    output=a.out.resolve()
    catalog=json.loads(a.cases.read_text())
    cases=catalog
    if a.select:
        cases=[c for c in cases if c["key"] in a.select]
    for folder in ("work","clips","stills"):
        (output/folder).mkdir(parents=True,exist_ok=True)
    by_key={}
    errors={}
    with ProcessPoolExecutor(max_workers=a.workers) as pool:
        futures={pool.submit(case_result,a.study.resolve(),output,c,a.video,a.reuse_packets):c for c in cases}
        for fut in as_completed(futures):
            case=futures[fut]
            try:
                result=fut.result()
            except Exception as exc:
                errors[case["key"]]=repr(exc)
                print(f"{case['key']}  {exc}",flush=True)
            else:
                by_key[case["key"]]=result
                print(f"{case['key']}  {result['metadata']['mode']}",flush=True)
    ordered=[by_key[c["key"]] for c in cases if c["key"] in by_key]
    name="video" if a.video else "stills"
    cover=output/f"coverage-{name}.json"
    if a.select and cover.exists():
        prior=json.loads(cover.read_text())
        old={v["key"]:v for v in prior["cases"]}
        for c in cases:
            old.pop(c["key"],None)
            prior["errors"].pop(c["key"],None)
        old.update(by_key)
        all_cases=[old[c["key"]] for c in catalog if c["key"] in old]
        all_errors={**prior["errors"],**errors}
    else:
        all_cases,all_errors=ordered,errors
    cover.write_text(json.dumps(dict(cases=all_cases,errors=all_errors),indent=2)+"\n")
    jobs=[]
    for case in ordered:
        if not case.get("native"):
            continue
        key=case["key"]
        faces=case["metadata"]["faces"] or "DFRBLU"
        jobs.append(dict(packet=str(output/"work"/key),output=str(output/"work/native"/key),
                         panelSize=case["metadata"]["panel_width"] or 64,faces=faces))
    (output/f"native-jobs-{name}.json").write_text(json.dumps(jobs,indent=2)+"\n")
    if errors:
        raise SystemExit(1)


if __name__=="__main__":
    main()
