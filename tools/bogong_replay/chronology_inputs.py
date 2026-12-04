"""Prepare the historical apparatus illustrations and associated recorded room paths."""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image

from evidence import read_pose


def prepare(visual):
    output = visual / "trajectory-study/assets"
    output.mkdir(parents=True,exist_ok=True)
    cases=json.loads((visual/"coverage-stills.json").read_text())["cases"]
    result={}
    for key in ["angular-64","field-replay-mw","aligned","reduced"]:
        case=next(c for c in cases if c["key"]==key)
        m=case["metadata"]
        pose=read_pose(m["pose"],m["wall_start"],m["presentation_duration"])
        keep=(pose.t>=0)&(pose.t<m["presentation_duration"])
        t=pose.t[keep]
        xz=pose.positions[keep][:,[0,2]]
        xz=xz-xz[0]
        breaks=np.split(np.arange(len(t)),np.flatnonzero(np.diff(t)>.25)+1)
        segs=[]
        for segment in breaks:
            if len(segment)<2:continue
            local=t[segment]
            take=np.r_[True,np.diff(np.floor(local))>0]
            take[-1]=True
            idx=segment[take]
            segs.append(np.round(np.column_stack([t[idx],xz[idx]]),3).tolist())
        result[key]={"presentation":m["id"],"duration":float(t[-1]),"run":m["run"],"rig":m["rig"],
                     "segments":segs,"source":str(Path(m["pose"]).relative_to((visual.parent/"Raw recordings").resolve())),
                     "caseMode":m["mode"],"count":len(t),"range":np.round(np.ptp(xz,axis=0),3).tolist()}
        with Image.open(visual/"stills"/(key+".png")) as photo:
            if photo.size!=(1440,810):raise ValueError("Unexpected illustrative replay geometry")
            photo.crop((40,142,916,612)).save(output/(key+"-view.png"))
    (output/"historical-paths.json").write_text(json.dumps(result,allow_nan=False))
    for k,r in result.items():print(k,r["presentation"],r["count"],r["range"],len(r["segments"]))


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__);p.add_argument("--visual",required=True,type=Path)
    prepare(p.parse_args().visual)
