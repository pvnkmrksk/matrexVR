#!/usr/bin/env python3
"""Plot matched one- and sixteen-rig native cadence for a Vincent presentation."""

import argparse
import csv
import json
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
import numpy as np


def observations(run, case='GI-BA'):
    with (run/'system_config.json').open() as source:
        count=len(json.load(source)['configs'])
    sample, = run.glob('*_Choice_VR1_*.csv')
    with sample.open(encoding='utf-8-sig',newline='') as source:
        times=np.array([float(r['monotonicTime']) for r in csv.DictReader(source)
                        if r.get('sequenceTitle')==case and r.get('VR')])
    if len(times)<3 or not np.all(np.diff(times)>0):
        raise ValueError(f'{case} frame times are missing or out of order in {run}')
    times-=times[0]
    complete=int(times[-1])
    # Exclude an incomplete final second. The whole-trial mean below includes its elapsed time.
    rates, _ = np.histogram(times[times<complete],np.arange(complete+1))
    return dict(rigs=count,frames=len(times),seconds=float(times[-1]),
                fullMeanHz=(len(times)-1)/times[-1],medianIntervalMs=float(np.median(np.diff(times))*1000),
                perCompleteSecondFrameCounts=rates.tolist())


def plot(data,out,case='GI-BA'):
    fig,ax=plt.subplots(figsize=(6.3,4),layout='constrained')
    fig.patch.set_facecolor('#f8f6f0');ax.set_facecolor('#f8f6f0')
    colors=('#277783','#a76b3d')
    for i,(r,color) in enumerate(zip(data,colors)):
        y=np.array(r['perCompleteSecondFrameCounts']);x=i+1
        if len(set(y))>1:
            violin=ax.violinplot(y,positions=[x],widths=.52,showextrema=False)['bodies'][0]
            violin.set(facecolor=color,edgecolor=color,alpha=.16)
        seen={}
        for value in sorted(y):
            value=int(value);n=seen.get(value,0);seen[value]=n+1
            offset=(n-(np.count_nonzero(y==value)-1)/2)*.031
            ax.scatter(x+offset,value,color=color,s=16,zorder=3)
        rate=r['fullMeanHz']; ax.plot([x-.20,x+.20],[rate,rate],color='#263f40',lw=2)
        ax.annotate(f'{rate:.1f} Hz',(x+.22,rate),color='#263f40',va='center',fontsize=9)
    ax.axhline(60,color='#8d9996',ls='--',lw=1,zorder=0)
    ax.set_xticks([1,2],['1 rig','16 rigs']);ax.set_xlim(.55,2.52);ax.set_ylim(-2,64)
    ax.set_ylabel('Rendered frames per second');ax.spines[['right','top']].set_visible(False)
    fig.suptitle('Native cadence during '+case.replace('-', ' versus '),fontsize=16,fontweight='bold',x=.08,ha='left')
    ax.set_title('Each point is a complete second. Bars show the full-trial mean, including startup.',fontsize=9,loc='left',pad=10)
    fig.savefig(out,dpi=180);plt.close(fig)


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('runs',type=Path,nargs=2);parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--case',default='GI-BA',help='Presentation title in the matched native recordings')
    args=parser.parse_args();data=sorted((observations(p,args.case) for p in args.runs),key=lambda r:r['rigs'])
    if [r['rigs'] for r in data]!=[1,16]:parser.error('Supply one 1-rig and one 16-rig run')
    plot(data,args.out,args.case);args.out.with_suffix('.json').write_text(json.dumps(data,indent=2)+'\n')


if __name__=='__main__':
    main()
