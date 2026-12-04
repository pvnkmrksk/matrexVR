"""Generate slide figures from recorded and published analysis tables."""

import argparse
import json
from pathlib import Path
import shutil

import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import FancyArrowPatch
import numpy as np
import pandas as pd
from PIL import Image, ImageDraw

from render_flight import font, read_packet

INK="#173631"; MUTED="#486b63"; GRID="#e4ede8"; FLAP="#167d71"; STATIC="#52658e"; WARM="#aa513c"
FOUR=[("PerpendicularSwarm_90","Right · 30 Hz",90,FLAP),
      ("PerpendicularSwarm_neg90","Left · 30 Hz",-90,FLAP),
      ("PerpendicularSwarm_90_noflap","Right · static",90,STATIC),
      ("PerpendicularSwarm_neg90_noflap","Left · static",-90,STATIC)]


def axes_style(ax):
    ax.spines[['top','right']].set_visible(False)
    ax.spines[['bottom','left']].set_color('#a7bcb5')
    ax.tick_params(colors=MUTED,labelsize=11,length=3)
    ax.grid(axis='y',color=GRID,lw=.8)
    ax.set_axisbelow(True)


def save(fig,out,name):
    fig.savefig(out/f'{name}.png',dpi=180,facecolor='white')
    fig.savefig(out/f'{name}.svg',facecolor='white')
    plt.close(fig)


def treatment_schematics(out):
    f,axes=plt.subplots(1,4,figsize=(11.6,3.8),layout='constrained')
    for ax,(_,title,side,c) in zip(axes,FOUR):
        ax.set(aspect='equal',xlim=(-1.5,1.5),ylim=(-1.52,1.48))
        ax.axis('off');ax.set_title(title,fontsize=15,weight='bold',color=INK,pad=2)
        ax.add_patch(plt.Circle((0,0),1.04,fc='#f5f9f7',ec='#d5e4de',lw=1))
        ax.plot([-1.04,1.04],[0,0],color='#c0d0cc',lw=.8,ls=':')
        ax.plot([0,0],[-1.04,1.04],color='#c0d0cc',lw=.8,ls=':')
        ax.add_patch(FancyArrowPatch((0,0),(0,1.18),arrowstyle='-|>',mutation_scale=12,color='#516587',lw=1.6))
        ax.add_patch(FancyArrowPatch((0,0),(side/90*1.25,0),arrowstyle='-|>',mutation_scale=15,color=c,lw=2.2))
        ax.text(0,1.28,'MW 0°',ha='center',color='#516587',fontsize=10)
        ax.text(side/90*.74,-.20,f'{side:+d}°',ha='center',color=c,fontsize=11,weight='bold')
        ax.scatter(0,0,s=30,color=INK,zorder=4)
        ax.text(0,-1.23,'150 agents',ha='center',color=MUTED,fontsize=11)
    save(f,out,'matched-treatment-schematics')


def distribution(study,out):
    d=study/'results/experiment-report'
    a=pd.read_csv(d/'four-panel-animal-headings.csv')
    stats=pd.read_csv(d/'four-panel-reproduction.csv').set_index('folder')
    f,ax=plt.subplots(figsize=(11.9,5.25),layout='constrained')
    quality=[]
    for j,(folder,title,side,c) in enumerate(FOUR):
        group=a[a.folder.eq(folder)].sort_values('angle_deg')
        angles=group.angle_deg.to_numpy()
        violin=ax.violinplot(angles,positions=[j],widths=.69,showmeans=False,showextrema=False,bw_method=.22,points=180)
        violin['bodies'][0].set(facecolor=c,alpha=.16,edgecolor=c,linewidth=1)
        # Stack observations at comparable heights without hiding repeated values.
        points=[]
        ystep=7.1
        for y in angles:
            used=[u for u,v in points if abs(v-y)<ystep]
            candidates=np.arange(-8,9)*.032
            candidates=candidates[np.argsort(abs(candidates),kind='stable')]
            x=next((v for v in candidates if all(abs(v-u)>.027 for u in used)),0)
            points.append((x,y))
        xs,ys=np.array(points).T
        ax.scatter(xs+j,ys,s=14,alpha=.77,color=c,edgecolor='white',linewidth=.17,zorder=2)
        avg=stats.loc[folder,'mean_deg']
        ax.plot(j+.28,avg,marker='D',ms=8,color=WARM,zorder=4)
        quality.append(f"{title}\n$n$ = {len(angles)}")
    ax.axhline(0,color='#455e81',ls='--',linewidth=1.15)
    for y in [-90,90]:ax.axhline(y,color=WARM,ls=':',linewidth=.9)
    ax.set_xticks(range(4),quality,color=INK)
    ax.set(xlim=(-.55,3.55),ylim=(-180,180),yticks=[-180,-90,0,90,180],ylabel='Bearing relative to own Milky Way (°)')
    axes_style(ax)
    f.text(.82,.975,'◆  Circular mean',color=WARM,fontsize=10,ha='center')
    save(f,out,'bearing-violin-and-swarm')


def cases_plot(visual,out):
    keys=['flap-right','flap-left','static-right','static-left']
    f,axes=plt.subplots(2,2,figsize=(11.9,6.1),sharey=True,layout='constrained')
    receipt=[]
    for ax,key in zip(axes.flat,keys):
        work=visual/'work'/key
        meta=json.loads((work/'capture.json').read_text())
        frames=list(read_packet(work))
        t=np.array([x.time for x in frames]); bearing=np.array([x.euler[1] for x in frames])
        err=abs((bearing-meta["target"]+180)%360-180)
        color=STATIC if "static" in key else FLAP
        ax.fill_between(t,0,30,color='#e7f2ef',zorder=0)
        ax.plot(t,err,linewidth=2,color=color)
        ax.scatter(t[[0,-1]],err[[0,-1]],color=color,s=32,zorder=3)
        ax.set_ylim(0,112); ax.set_yticks([0,30,60,90])
        side='Right' if key.endswith("right") else 'Left'
        style='static wings' if key.startswith("static") else '30 Hz flapping'
        ax.set_title(f'{side} · {style}',loc='left',fontsize=13.5,color=INK,weight='bold')
        ax.text(.98,.95,f'{err[0]:.0f}° → {err[-1]:.0f}°',transform=ax.transAxes,
                ha='right',va='top',color=color,fontsize=11.5,weight='bold')
        ax.set_xlabel('Seconds after swarm onset',fontsize=10)
        axes_style(ax)
        receipt.append(dict(key=key,presentation=meta["id"],start=t[0],end=t[-1],
                            error_start=float(err[0]),error_end=float(err[-1]),error_min=float(err.min())))
    f.supylabel('Absolute error to swarm bearing (°)',color=MUTED,fontsize=12)
    save(f,out,'selected-turns')
    pd.DataFrame(receipt).to_csv(out/'selected-turns.csv',index=False)


def treatments_coverage(study,out):
    scope=pd.read_csv(study/'results/experiment-report/configuration-summary.csv')
    keep=scope[scope.plausible_presentations.gt(0)].copy()
    keep=keep[['configuration_id','label','phase','block','rig_recordings','plausible_presentations',
               'flight_evaluable','flew','flight_pass','straight','stable_pair','changed','has_known_cue','toward']]
    keep.to_csv(out/'verified-configurations.csv',index=False)
    keep.to_json(out/'verified-configurations.json',orient='records',indent=2)


def device_strip(visual,out):
    source=visual/'work/native/flap-right'
    frames=sorted(source.glob('frame-*.png'))
    if len(frames)!=576:
        raise ValueError(f'Native reference strip is incomplete: {len(frames)} frames')
    im=Image.open(frames[210]).convert('RGB')
    w,h=im.size
    if (w,h)!=(384,64):
        raise ValueError(f"Incorrect saved six-face dimensions: {(w,h)}")
    names=['Down','Front','Right','Back','Left','Up']
    page=Image.new('RGB',(1260,271),'white')
    canvas=ImageDraw.Draw(page)
    for j,name in enumerate(names):
        x=j*210
        face=im.crop((j*64,0,(j+1)*64,64)).resize((192,192),Image.Resampling.NEAREST)
        page.paste(face,(x+9,43))
        canvas.text((x+10,9),name,font=font(22,True),fill=INK)
        canvas.text((x+10,242),'64 × 64 px',font=font(16),fill=MUTED)
    page.save(out/'native-six-faces.png')


def early_controls(study,out):
    arc=study/'Raw recordings'
    panoramas=arc/'PartitionData/DarkPano/DarkPano_Data/StreamingAssets/Photosphere'
    canvas=Image.new("RGB",(1304,378),'white')
    d=ImageDraw.Draw(canvas)
    for i,(label,file) in enumerate([("Two tree cues",None),("Bright panorama","pano.jpg"),("Dark panorama","pano_dark.jpg")]):
        x=i*438
        d.text((x+1,3),label,font=font(23,True),fill=INK)
        if file:
            with Image.open(panoramas/file) as im:
                w,h=im.size
                canvas.paste(im.crop((w*.1,h*.285,w*.9,h*.725)).resize((428,279),Image.Resampling.LANCZOS),(x,45))
        else:
            d.rectangle((x,45,x+428,324),fill='#e8f1ec')
            d.arc((x+75,75,x+353,353),203,338,fill='#a8bbb3',width=2)
            for loc,direction in [(130,'−25°'),(298,'+25°')]:
                a=x+loc
                d.line((x+214,270,a,132),fill='#6f9c90',width=2)
                d.polygon([(a,92),(a+22,142),(a+10,140),(a+31,169),(a+5,168),(a+5,186),
                           (a-5,186),(a-5,168),(a-31,169),(a-10,140),(a-22,142)],fill='#254d43')
                d.text((a-21,196),direction,font=font(16,True),fill=INK)
            d.ellipse((x+207,263,x+221,277),fill=INK)
            d.text((x+187,290),'Focal rig',font=font(15),fill=MUTED)
        detail='Angles from the archived object settings' if file is None else 'Crop of the archived equirectangular image'
        d.text((x,335),detail,font=font(16),fill=MUTED)
    canvas.save(out/'early-control-schematics.png')


def crops(visual,out):
    catalog=json.loads((visual/'coverage-stills.json').read_text())['cases']
    for case in catalog:
        key=case['key']
        source=visual/'stills'/f'{key}.png'
        with Image.open(source) as im:
            for name,box in [('fpv',(40,142,916,612)),('overhead',(936,142,1400,612)),
                             ('trace',(40,652,1400,773))]:
                im.crop(box).save(out/f'{key}-{name}.png')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--study",required=True,type=Path)
    parser.add_argument("--visual",required=True,type=Path)
    parser.add_argument("--reference",required=True,type=Path)
    a=parser.parse_args()
    out=a.visual/'figures';out.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(a.reference,out/'original-polar-figure.jpg')
    treatment_schematics(out)
    distribution(a.study,out)
    cases_plot(a.visual,out)
    treatments_coverage(a.study,out)
    device_strip(a.visual,out)
    early_controls(a.study,out)
    crops(a.visual,out)


if __name__=="__main__":
    main()
