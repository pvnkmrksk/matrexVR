"""Synchronize quarter-speed acquisition reconstructions with their own logged X/Z paths."""
import argparse
import json
from pathlib import Path
import subprocess

import numpy as np
from PIL import Image, ImageDraw, ImageFont

W, H = 1600, 900
PW, PH = 736, 414
FPS = 24
PALETTE = ("#b2c5fe", "#ffc27d")
PAPER, MUTED, BG, RULE = "#f4f0e7", "#b3b8c5", "#10131a", "#323b4a"
FONTS = Path("/System/Library/Fonts/Supplemental")


def typeface(size, serif=False):
    return ImageFont.truetype(str(FONTS / ("Georgia.ttf" if serif else "Arial.ttf")), size)


def decoder(path):
    return subprocess.Popen(["ffmpeg","-v","error","-i",str(path),"-vf",f"scale={PW}:{PH}:flags=lanczos",
                             "-f","rawvideo","-pix_fmt","rgb24","pipe:1"], stdout=subprocess.PIPE)


def movie(visual):
    cinema = visual / "cinema"
    out = visual / "trajectory-study/assets"
    out.mkdir(parents=True, exist_ok=True)
    ex = json.loads((cinema / "study.json").read_text())["example"]
    cycle = next(c for c in ex["cycles"] if c["illustrated"])
    meta = {r["id"]:r for r in json.loads((cinema / "cinema-media.json").read_text())}
    clip = ex["clip"]
    start, speed = clip["recording_start_s"],clip["playback_speed"]
    count = round(clip["playback_seconds"] * FPS)
    base = Image.new("RGB",(W,H),BG)
    pen = ImageDraw.Draw(base)
    pen.text((51,22),"The same six seconds in two flights",font=typeface(48,True),fill=PAPER)
    pen.text((1547,47),f'ID261    /    cycle {cycle["cycle"]}    /    quarter speed',font=typeface(23),fill=MUTED,anchor="ra")
    paths = []
    inputs = []
    shift = cycle["reference_world_deg"] - cycle["phases"]["A"]["mean_yaw_world_deg"]
    cs, sn = np.cos(np.radians(shift)), np.sin(np.radians(shift))
    for j,key in enumerate(("A","B")):
        ph = cycle["phases"][key]
        item = meta[ph["id"]]
        assert item["source_start"] == start and item["speed"] == speed and item["fps"] == FPS
        inputs.append(cinema / item["video"])
        tr = np.asarray(ph["clip_trace"], dtype=float)
        assert np.all(np.diff(tr[:,0])>0) and np.all(tr[:,5]) and not np.any(tr[1:,6])
        x,z = (tr[:,1:3]-tr[0,1:3]).T
        paths.append((tr[:,0], np.stack([cs*x+sn*z,-sn*x+cs*z],axis=1), tr[:,4]+shift))
        left = (48,816)[j]
        pen.text((left,103),("Milky Way only","Milky Way and rightward swarm")[j], font=typeface(29),fill=PALETTE[j])
        pen.line((left,586,left+PW,586),fill=RULE,width=2)
    pen.text((50,855),"Recorded virtual displacement at 7 m/s programmed forward speed. Up is the mean bearing of the preceding sky-only phase.",font=typeface(22),fill=MUTED)
    origins = [(440,645),(1204,645)]
    scale = 4.65
    for j,(cx,cy) in enumerate(origins):
        pen.line((cx-90,cy,cx+222,cy),fill=RULE,width=2)
        pen.line((cx,cy-36,cx,805),fill=RULE,width=2)
        pen.text((cx-8,610),"MW",font=typeface(16),fill=MUTED,anchor="ra")
        pen.text((cx+215,cy-26),"right",font=typeface(18),fill=MUTED,anchor="ra")
        pen.text(((48,816)[j],623),"Heading relative to",font=typeface(23),fill=MUTED)
        pen.text(((48,816)[j],655),("the hypothetical target","the crossing swarm")[j],font=typeface(23),fill=MUTED)
        pen.line((cx-78,806,cx-78+10*scale,806),fill=MUTED,width=2)
        pen.text((cx-78,813),"10 virtual m",font=typeface(15),fill=MUTED)
    sources=[decoder(f) for f in inputs]
    temp=out/"pov-and-path.partial.mp4"
    encoder=subprocess.Popen(["ffmpeg","-loglevel","error","-y","-f","rawvideo","-pix_fmt","rgb24","-s",f"{W}x{H}","-r",str(FPS),"-i","pipe:0","-c:v","libx264","-threads","3","-preset","veryfast","-crf","17","-pix_fmt","yuv420p","-movflags","+faststart",str(temp)],stdin=subprocess.PIPE)
    fonts = {s:typeface(s,s==50) for s in (21,50)}
    try:
        for i in range(count):
            at=start+speed*i/FPS
            frame=base.copy()
            for j,(times,coords,yaws) in enumerate(paths):
                raw=sources[j].stdout.read(PW*PH*3)
                if len(raw)!=PW*PH*3: raise ValueError(f"Short camera clip, frame {i}")
                left=(48,816)[j]
                frame.paste(Image.frombytes("RGB",(PW,PH),raw),(left,153))
                d=ImageDraw.Draw(frame)
                d.rectangle((left,528,left+137,567),fill="#0b1019")
                d.text((left+10,536),f"{at:.2f} s",fill=PAPER,font=fonts[21])
                origin=np.array(origins[j])
                xy=origin+scale*coords*np.array([1,-1])
                point=np.array([np.interp(at,times,xy[:,k]) for k in (0,1)])
                trail=xy[times<at].tolist()+[point.tolist()]
                if len(trail)>1: d.line([tuple(p) for p in trail],fill=PALETTE[j],width=4)
                d.ellipse((origin[0]-4,origin[1]-4,origin[0]+4,origin[1]+4),fill=PAPER)
                yaw=np.interp(at,times,yaws)
                dtheta=np.deg2rad(yaw)
                forward=np.array([np.sin(dtheta),-np.cos(dtheta)])
                side=np.array([-forward[1],forward[0]])
                tri=[point+11*forward,point-7*forward+5*side,point-7*forward-5*side]
                d.polygon([tuple(p) for p in tri],fill=PALETTE[j])
                error=(yaw-(cycle["swarm_deg"]+shift)+180)%360-180
                value=f"{error:+.0f}°".replace("-","−")
                d.text((left,697),value,font=fonts[50],fill=PALETTE[j])
            encoder.stdin.write(frame.tobytes())
            if i==round(count*.80): frame.save(out/"pov-and-path.png")
        encoder.stdin.close()
        if encoder.wait()!=0 or any(src.wait()!=0 for src in sources): raise RuntimeError("Movie encoding failed")
        temp.replace(out/"pov-and-path.mp4")
    finally:
        for child in [encoder,*sources]:
            if child.poll() is None: child.kill(); child.wait()
    return count


if __name__=="__main__":
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--visual",required=True,type=Path)
    print(f"{movie(parser.parse_args().visual)} synchronized frames",flush=True)
