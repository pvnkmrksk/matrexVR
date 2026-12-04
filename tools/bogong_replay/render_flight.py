"""Render slide-ready synchronized first-person, overhead, and raw-heading views."""

import argparse
from dataclasses import dataclass
from functools import lru_cache
import json
from pathlib import Path
import struct
import subprocess

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from evidence import read_pose, wrap_deg

INK = "#14322f"
MUTED = "#4d6c66"
GRID = "#dce7e2"
PAPER = "#f4f8f6"
BROWN = "#a14733"
TEAL = "#297e75"
SKY = "#465981"
SILVER = "#bacbc7"
FACINGS = {"F":(0,0), "R":(0,90), "B":(0,180), "L":(0,270), "U":(-90,0), "D":(90,0)}
FONT_DIR = Path("/System/Library/Fonts/Supplemental")


@lru_cache(maxsize=24)
def font(size,bold=False):
    return ImageFont.truetype(str(FONT_DIR/("Arial Bold.ttf" if bold else "Arial.ttf")),size)


@dataclass
class Frame:
    time: float
    position: np.ndarray
    euler: np.ndarray
    sky: int
    agents: np.ndarray


def read_packet(folder):
    meta=json.loads((folder/"capture.json").read_text())
    with (folder/"frames.bin").open("rb") as stream:
        if stream.read(8)!=b"BOGONG01":
            raise ValueError(f"Unknown capture packet version: {folder}")
        count=struct.unpack("<I",stream.read(4))[0]
        if count!=meta["frame_count"]:
            raise ValueError(f"Conflicting frame counts for {folder}")
        for _ in range(count):
            values=struct.unpack("<d6fii",stream.read(40))
            t,*pose,sky,n=values
            data=np.frombuffer(stream.read(n*28),dtype="<f4").reshape(n,7)
            yield Frame(t,np.asarray(pose[:3]),np.asarray(pose[3:]),sky,data)
        if stream.read(1):
            raise ValueError(f"Extra bytes in {folder}")


def rotation(euler):
    # Unity applies Z, X, then Y.
    x,y,z=np.deg2rad(euler)
    a,b,c=np.cos([x,y,z])
    d,e,f=np.sin([x,y,z])
    roll=np.array([[c,-f,0],[f,c,0],[0,0,1]])
    pitch=np.array([[1,0,0],[0,a,-d],[0,d,a]])
    yaw=np.array([[b,0,e],[0,1,0],[-e,0,b]])
    return yaw@pitch@roll


@lru_cache(maxsize=24)
def rays(width,height,hfov):
    focal=width/2/np.tan(np.deg2rad(hfov/2))
    x=(np.arange(width,dtype=np.float32)+.5-width/2)/focal
    y=(height/2-np.arange(height,dtype=np.float32)-.5)/focal
    xx,yy=np.meshgrid(x,y)
    field=np.stack((xx,yy,np.ones_like(xx)),axis=-1)
    return field/np.linalg.norm(field,axis=-1,keepdims=True), focal


@lru_cache(maxsize=16)
def sky_image(path):
    if not path:
        return None
    with Image.open(path) as sky:
        return np.asarray(sky.convert("RGB"),dtype=np.uint8)


def background(path, basis, size, hfov, *, enhanced):
    width,height=size
    source=sky_image(path)
    if source is None:
        return Image.new("RGB",size,(22,26,30) if enhanced else (16,16,16))
    if source.shape[0]<=2:
        color=tuple(int(x) for x in source[0,0])
        return Image.new("RGB",size,color)
    field,_=rays(width,height,hfov)
    directions=field @ basis.T
    x,y,z=directions.transpose((2,0,1))
    u=(.5-np.arctan2(z,x)/(2*np.pi))%1
    v=.5-np.arcsin(np.clip(y,-1,1))/np.pi
    w0,h0=source.shape[1],source.shape[0]
    sx,sy=(u*w0-.5),(v*h0-.5)
    x0=np.floor(sx).astype(np.int32);y0=np.floor(sy).astype(np.int32)
    dx=(sx-x0)[...,None].astype(np.float32);dy=(sy-y0)[...,None].astype(np.float32)
    y1=np.clip(y0+1,0,h0-1);y0=np.clip(y0,0,h0-1)
    left=x0%w0; right=(x0+1)%w0
    hi=source[y0,left]*(1-dx)+source[y0,right]*dx
    lo=source[y1,left]*(1-dx)+source[y1,right]*dx
    rgb=hi*(1-dy)+lo*dy
    if enhanced:
        stretch=np.power(rgb/255,.66)
        rgb=255*np.clip(stretch*.9+np.array((.021,.038,.049)),0,1)
    return Image.fromarray(rgb.astype(np.uint8))


def projected(points,basis,position,size,focal):
    local=(points-position)@basis
    depths=local[...,2]
    plane=local[...,:2] / np.maximum(depths[...,None], .0001)*focal
    xy=plane*np.array([1,-1])+np.array(size)/2
    return xy,depths


def draw_agents(image,frame,basis,size,hfov,settings,*,enhanced):
    group=frame.agents
    if not len(group):
        return
    _,focal=rays(*size,hfov)
    obj=(settings.get("swarm") or settings).get("bogongVisual") or {}
    kind=obj.get("shape","Dot")
    xy,depths=projected(group[:,:3],basis,frame.position,size,focal)
    selection=(depths>.001)&(xy[:,0]>-120)&(xy[:,0]<size[0]+120)&(xy[:,1]>-120)&(xy[:,1]<size[1]+120)
    ids=np.flatnonzero(selection)
    if not len(ids):
        return
    ids=ids[np.argsort(depths[ids])[::-1]]
    img=ImageDraw.Draw(image,"RGBA")
    phases=group[ids,6]
    color=obj.get("color") or {"r":.012,"g":.012,"b":.012}
    fill=tuple(round(255*color[k]) for k in ("r","g","b"))
    if kind!="Moth":
        angular=obj.get("sizeMode","Angular")=="Angular"
        scale=np.tan(np.deg2rad(obj.get("angularSizeDegrees",2)/2)) if angular else None
        for i in ids:
            radius=(scale*focal if angular else obj.get("size",.5)*focal/(2*depths[i]))
            if enhanced:
                radius=max(1.7,radius*1.6)
            x,y=xy[i]
            img.ellipse((x-radius,y-radius,x+radius,y+radius),fill=(234,166,108,215) if enhanced else fill)
        return
    playback=(settings.get("swarm") or settings).get("trajectoryFile")
    if enhanced and playback:
        # An outlined position marker makes distant, subpixel tracked agents visible.
        for i in ids:
            x,y=xy[i]
            img.ellipse((x-3,y-3,x+3,y+3),outline=(255,210,155,230),width=1)
    width=obj.get("wingSpanMetres",.04)
    length=obj.get("bodyLengthMetres",.0254)
    diameter=obj.get("bodyDiameterMetres",.01)
    flap=obj.get("flapFrequencyHz",30)
    wing_angle=np.sin(2*np.pi*(flap*frame.time+phases))*1.05
    forward=group[ids,3:6].astype(float)
    cross=np.cross(np.broadcast_to(np.array([0,1,0]),forward.shape),forward)
    cross/=np.maximum(np.linalg.norm(cross,axis=1,keepdims=True),1e-10)
    lift=np.cross(forward,cross)
    base=group[ids,:3]
    scaling=1.65 if enhanced else 1.0
    to_wing=np.array([0,1,1,0])*.5*width*scaling
    along=np.array([-.35,-.25,.25,.35])*length*scaling
    for side in (-1,1):
        wing=(base[:,None,:]+forward[:,None,:]*along[None,:,None]+
              cross[:,None,:]*(np.cos(wing_angle)[:,None,None]*to_wing[None,:,None]*side)+
              lift[:,None,:]*(np.sin(wing_angle)[:,None,None]*to_wing[None,:,None]))
        vertices,zz=projected(wing,basis,frame.position,size,focal)
        for k,pos in enumerate(vertices):
            if (zz[k]>.001).all():
                opacity=int(255*obj.get("wingOpacity",.25))
                wing_fill=(240,169,102,min(234,opacity+36)) if enhanced else (*fill,opacity)
                img.polygon([tuple(pt) for pt in pos],fill=wing_fill)
    endpoints=base[:,None,:]+forward[:,None,:]*np.array([-.5,.5])[None,:,None]*length*scaling
    streaks,zz=projected(endpoints,basis,frame.position,size,focal)
    for k,i in enumerate(ids):
        stroke=max(1,round(focal*diameter*scaling/depths[i]))
        color_now=(250,219,168,250) if enhanced else (*fill,255)
        if (zz[k]>.001).all():
            img.line([tuple(a) for a in streaks[k]],fill=color_now,width=stroke)


def fpv(meta,frame,face,size,hfov,*,enhanced):
    pitch,yaw=FACINGS[face]
    basis=rotation(frame.euler)@rotation([pitch,yaw,0])
    path=meta["sky_files"][frame.sky]
    image=background(path,basis,size,hfov,enhanced=enhanced)
    draw_agents(image,frame,basis,size,hfov,meta["effective_settings"],enhanced=enhanced)
    return image


def arrow(draw,a,b,color,width=4):
    a,b=np.asarray(a),np.asarray(b)
    d=b-a
    mag=np.linalg.norm(d)
    if mag<1:
        return
    u=d/mag
    v=np.array([-u[1],u[0]])
    draw.line([tuple(a),tuple(b-u*5)],fill=color,width=width)
    draw.polygon([tuple(b),tuple(b-u*12+v*5),tuple(b-u*12-v*5)],fill=color)


def direction(degrees):
    v=np.deg2rad(degrees)
    return np.array([np.sin(v),-np.cos(v)])


def overhead(surface,box,pose,frame,meta):
    x,y,w,h=box
    draw=ImageDraw.Draw(surface)
    draw.rectangle((x,y,x+w,y+h),fill="#fff")
    mid=np.array([x+w*.5,y+h*.54])
    swarm=meta["effective_settings"].get("swarm") or meta["effective_settings"]
    side_span=max(swarm.get("boundaryLengthX") or 4,swarm.get("boundaryLengthZ") or 4)
    interval=1 if side_span<=10 else 20
    scale=min(w,h)/(9*interval)
    for line in range(-4,5):
        xp=mid[0]+line*scale*interval;yp=mid[1]+line*scale*interval
        draw.line((xp,y+24,xp,y+h-22),fill=GRID,width=1)
        draw.line((x+15,yp,x+w-15,yp),fill=GRID,width=1)
    recent=(pose.t<frame.time)&(pose.t>frame.time-.65)
    past=(pose.positions[recent][:,[0,2]]-frame.position[[0,2]])*np.array([scale,-scale])+mid
    visible=(past[:,0]>x+8)&(past[:,0]<x+w-8)&(past[:,1]>y+8)&(past[:,1]<y+h-8)
    if np.count_nonzero(visible)>1:
        draw.line([tuple(j) for j in past[visible][::2]]+[tuple(mid)],fill="#75a99e",width=4)
    for xx,zz in ((frame.agents[:,[0,2]]-frame.position[[0,2]])*np.array([scale,-scale])+mid):
        if x+9<xx<x+w-9 and y+11<zz<y+h-12:
            draw.ellipse((xx-2.6,zz-2.6,xx+2.6,zz+2.6),fill="#b2714e")
    for deg,color,length in [(meta["baseline"],SKY,1.52),(meta["target"],BROWN,1.85),(frame.euler[1],TEAL,1.26)]:
        if deg is not None:
            arrow(draw,mid,mid+length*interval*scale*direction(deg),color)
    draw.ellipse((*tuple(mid-4),*tuple(mid+4)),fill=INK)
    draw.text((x+12,y+7),"Arena north ↑",font=font(15),fill=MUTED)
    draw.line((x+w-71,y+h-22,x+w-71+interval*scale,y+h-22),fill=INK,width=2)
    draw.text((x+w-73,y+h-20),f"{interval} m",font=font(13),fill=MUTED)


def trace(surface,box,pose,frame,meta):
    x,y,w,h=box
    draw=ImageDraw.Draw(surface)
    draw.rectangle((x,y,x+w,y+h),fill="#fff")
    origin=min(0,pose.t[0]); end=pose.t[-1]
    ref=meta["baseline"] if meta["baseline"] is not None else 0
    offset=wrap_deg(pose.angles[:,1]-ref)
    xx=lambda sec:x+(sec-origin)/(end-origin)*w
    yy=lambda deg:y+19+(180-deg)/360*(h-33)
    for a in [-90,0,90]:
        draw.line((x,yy(a),x+w,yy(a)),fill=GRID,width=1)
    if meta["target"] is not None:
        row=yy(wrap_deg(meta["target"]-ref))
        for n in range(x,x+w,10):
            draw.line((n,row,min(n+5,x+w),row),fill=BROWN,width=1)
    stride=max(1,len(offset)//2100)
    indices=np.arange(0,len(offset),stride)
    coordinates=np.column_stack(([xx(t) for t in pose.t[indices]],[yy(a) for a in offset[indices]]))
    d=np.diff(offset[indices]); g=np.diff(pose.t[indices])
    starts=np.r_[0,np.flatnonzero((abs(d)>180)|(g>.4))+1,len(indices)]
    for a,b in zip(starts[:-1],starts[1:]):
        if b-a>1:
            draw.line([tuple(k) for k in coordinates[a:b]],fill=TEAL,width=2)
    pos=xx(frame.time); row=yy(wrap_deg(frame.euler[1]-ref))
    draw.line((pos,y+9,pos,y+h-7),fill=MUTED,width=2)
    draw.ellipse((pos-5,row-5,pos+5,row+5),fill=TEAL)
    draw.text((x+9,y+3),"Recorded virtual yaw  ·  0° = Milky Way reference" if meta["baseline"] is not None else
              "Recorded virtual yaw  ·  arena reference",font=font(14),fill=MUTED)
    draw.text((x+w-129,y+h-20),f"{frame.time:05.1f} / {end:.0f} s",font=font(14),fill=MUTED)


def composite(meta,pose,frame,title):
    im=Image.new("RGB",(1440,810),PAPER)
    d=ImageDraw.Draw(im)
    d.text((40,27),title,fill=INK,font=font(38,True))
    d.text((41,80),f"{meta['run']}  ·  {meta['rig']}  ·  {meta['speed']:g}× speed  ·  {meta['mode']}",fill=MUTED,font=font(18))
    offset=(meta["effective_settings"].get("swarm") or {}).get("spawnCenter") or {}
    view="U" if offset.get("y",0)>=10 else "F"
    front=fpv(meta,frame,view,(876,470),116,enhanced=True)
    im.paste(front,(40,142))
    overhead(im,(936,142,464,470),pose,frame,meta)
    d.text((40,112),f"{'Up-facing panel' if view=='U' else 'Animal heading'} / human-readable view",font=font(17,True),fill=INK)
    d.text((936,112),"Overhead / world coordinates",font=font(17,True),fill=INK)
    d.text((43,622),"Contrast lifted · wings enlarged for visibility",font=font(16),fill=MUTED)
    for i,(text,c) in enumerate([("Moth yaw",TEAL),("Milky Way",SKY),("Swarm target",BROWN)]):
        x=936+151*i;d.line((x,632,x+15,632),fill=c,width=3)
        d.text((x+22,622),text,font=font(15),fill=INK)
    trace(im,(40,652,1360,121),pose,frame,meta)
    return im


def render(folder,out,still,kind,title,max_frames=None,poster_at=None):
    meta=json.loads((folder/"capture.json").read_text())
    pose_path=Path(meta["pose"])
    # The full duration and wall onset are repeated in the packaged evidence for plotting.
    pose=read_pose(pose_path,meta["wall_start"],meta["presentation_duration"])
    writer=None
    temporary=folder/"video.encoding.mp4" if out else None
    first=None
    try:
        for index,frame in enumerate(read_packet(folder)):
            if max_frames is not None and index>=max_frames:
                break
            if not out and poster_at is not None and index!=poster_at:
                continue
            if kind=="compare":
                image=composite(meta,pose,frame,title)
            elif kind=="led":
                width,height=meta["panel_width"] or 64,meta["panel_height"] or 64
                order=meta["faces"] or "DFRBLU"
                image=Image.new("RGB",(width*len(order),height))
                for i,face in enumerate(order):image.paste(fpv(meta,frame,face,(width,height),90,enhanced=False),(i*width,0))
            else:
                raise ValueError(kind)
            if first is None:
                first=image.copy()
                if out:
                    ffmpeg=["ffmpeg","-v","error","-nostdin","-y","-f","rawvideo","-pix_fmt","rgb24",
                           "-s",f"{image.width}x{image.height}","-r",str(meta["fps"]),"-i","pipe:0","-an",
                           "-c:v","libx264","-preset","fast","-crf","20","-pix_fmt","yuv420p",
                           "-movflags","+faststart",str(temporary)]
                    writer=subprocess.Popen(ffmpeg,stdin=subprocess.PIPE)
            if still and index==(poster_at if poster_at is not None else 0):
                image.save(still)
                if not out:
                    break
            if writer:
                writer.stdin.write(image.tobytes())
    finally:
        if writer:
            writer.stdin.close()
            if writer.wait()!=0:
                raise RuntimeError(f"ffmpeg failed exporting {out}")
    if first is None:
        raise ValueError(f"No rendered frames from {folder}")
    if temporary is not None:
        temporary.replace(out)
    if still and not still.is_file():
        first.save(still)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--packet",required=True,type=Path)
    parser.add_argument("--out",type=Path)
    parser.add_argument("--still",type=Path)
    parser.add_argument("--poster-at",type=int)
    parser.add_argument("--kind",default="compare",choices=["compare","led"])
    parser.add_argument("--title",default="Bogong moth · recorded flight")
    parser.add_argument("--max-frames",type=int)
    a=parser.parse_args()
    if not a.out and not a.still:
        parser.error("Provide a video or a still output")
    render(a.packet,a.out,a.still,a.kind,a.title,a.max_frames,a.poster_at)


if __name__=="__main__":
    main()
