"""Write a frame packet for the Unity batch renderer without editing source data."""

import argparse
import json
from pathlib import Path
import struct

import numpy as np
import pandas as pd

from evidence import ConfigurationPreview, TrajectorySource, info, read_ledger, read_pose, resolve_population, rig_source, sky_path, wall_seconds, wrap_deg
from lighting_serialized import for_capture


def event_center(pose, target, time):
    """Choose an illustrative short interval around a known precomputed event."""
    search=np.arange(max(pose.t[0],time-15),min(pose.t[-1],time+15),.05)
    if target is None or len(search)<30:
        return time
    yaw=np.interp(search,pose.t,pose.angles[:,1])
    error=np.abs(wrap_deg(target-yaw))
    ahead=error[20:]
    before=error[:-20]
    return float(search[int(np.argmax(before-ahead))+10])


def packet(study, frame_dir, presentation, start, duration, fps, speed, *, illustrate=False, tracks=None):
    rows,configs=read_ledger(study)
    record=rows.loc[presentation]
    source=rig_source(record,study/"Raw recordings")
    config=configs[record.configuration_id]
    pose=read_pose(source,record.wall_start,record.duration)
    end=start+duration
    if start<pose.t[0] or end>pose.t[-1]+.05:
        raise ValueError(f"Outside the measured pose recording: {start:g}–{end:g} s")
    pop=(resolve_population(source,record.rig,wall_seconds(record.wall_start),(start,end))
         if pd.notna(record.swarm_motion) else None)
    if pop is None and illustrate and record.swarm_motion=="generated":
        pop=ConfigurationPreview(record,config,pose)
    if pop is None and tracks is not None and record.swarm_motion=="recorded":
        pop=TrajectorySource(tracks,config,pose,end)
    if pd.notna(record.swarm_motion) and pop is None:
        raise ValueError(f"No recorded population stream for {presentation}")
    times=start+np.arange(int(duration*fps/speed-.000001)+1)*speed/fps
    meta=info(record,config,source,pose,pop)
    meta.update(wall_start=str(record.wall_start),presentation_duration=float(record.duration),
                id=int(presentation),frame_count=len(times),start=start,seconds=duration,fps=fps,speed=speed)
    active_skies=sorted(set(str(pose.sample(t)[2]) for t in times))
    images=[str(sky_path(source.parent,k)) if k else "" for k in active_skies]
    idx={k:i for i,k in enumerate(active_skies)}
    meta.update(sky_files=images, sky_ids=active_skies,clock="Pose and spawn clocks aligned on recorded local wall stamps.",
                wing_phase="Illustrative phase offsets; no per-agent wing phase was logged.")
    lighting = for_capture(meta)
    if lighting is not None:
        meta["sceneLighting"] = lighting
    frame_dir.mkdir(parents=True,exist_ok=True)
    (frame_dir/"capture.json").write_text(json.dumps(meta,indent=2)+"\n")
    with (frame_dir/"frames.bin").open("wb") as stream:
        stream.write(b"BOGONG01")
        stream.write(struct.pack("<I",len(times)))
        for t in times:
            position,euler,sky,flight=pose.sample(t)
            coords,directions,phases = pop.sample(t,position) if pop else ([],[],[])
            stream.write(struct.pack("<d6fii",t,*position,*euler,idx[str(sky)],len(coords)))
            for center,axis,phase in zip(coords,directions,phases):
                stream.write(struct.pack("<7f",*center,*axis,phase))


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study",required=True,type=Path)
    parser.add_argument("--out",required=True,type=Path)
    parser.add_argument("--id",required=True,type=int)
    parser.add_argument("--start",required=True,type=float)
    parser.add_argument("--seconds",default=6.0,type=float)
    parser.add_argument("--fps",default=30,type=int)
    parser.add_argument("--speed",default=.25,type=float)
    parser.add_argument("--illustrate",action="store_true",help="Illustrate generated positions if an archived stream is absent.")
    parser.add_argument("--tracks",type=Path,help="Archived source track file for the optional opening playback reconstruction.")
    a=parser.parse_args()
    if a.seconds<=0 or a.fps<=0 or a.speed<=0:
        parser.error("seconds, fps, and speed must be positive")
    packet(a.study,a.out,a.id,a.start,a.seconds,a.fps,a.speed,illustrate=a.illustrate,tracks=a.tracks)


if __name__=="__main__":
    main()
