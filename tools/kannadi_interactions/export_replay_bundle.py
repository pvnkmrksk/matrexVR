"""Package selected replay data and within-run statistics for direct offline viewing."""

import argparse
from collections import Counter
import csv
from datetime import datetime
from html import escape
import json
from pathlib import Path
import shutil
from tempfile import TemporaryDirectory
from urllib.parse import urlencode
from zipfile import ZipFile, ZIP_DEFLATED

import matplotlib

matplotlib.use("Agg")
import matplotlib.pyplot as plt
import numpy as np

from avatar_encounters import matched_stimulus_pairs
from interaction_validation_plot import COLORS, INK, MUTED
from portable_swarm import bake_dataset, write_replay_chunk
from replay_web import BLANK_PEER_CONTROLS_DATA, BLANK_PEER_CONTROLS_PLOT, CATALOG, publish_catalog, render_viewer
from virtual_kannadi_traces import plot_swarm, style


OVERVIEW_PLOT = "walking-agreement-across-runs.png"


def when(run):
    return datetime.strptime(run, "%Y%m%d_%H%M%S").strftime("%d %b %Y · %H:%M:%S")


def wrapped_direction(data):
    return data["metrics"]["direction"]["domains"]["wrapped"]


def contrasts(result):
    return {row["contrast"]: row for row in result["tests"]}


def plot_across_runs(path, analysis):
    if not analysis:
        return
    names = ("Live\nKannadi", "Mixed\nKannadi", "Blank\nsame Blank", "Blank\nmixed Blank", "Blank\nmixed Kannadi")
    values = [wrapped_direction(item)["mean_rates_pct"] for item in analysis.values()]
    fig,(left,right) = plt.subplots(1,2,figsize=(12,5.1),dpi=160,width_ratios=(1.35,1))
    fig.subplots_adjust(left=.085,right=.96,top=.77,bottom=.23,wspace=.40)
    fig.text(.084,.935,"Nearby walking agreement across matched runs",color=INK,fontsize=19,fontweight="bold")
    fig.text(.084,.88,"One-second movement directions agree within 45° when both animals are walking within 7 cm.",
             color=MUTED,fontsize=9.5)
    left.set_title("Five peer conditions",loc="left",color=INK,fontweight="bold",fontsize=11)
    left.set_xticks(range(5),names,fontsize=8)
    left.set_xlim(-.55,4.55)
    left.set_ylim(0,max(35,np.max(values)*1.17))
    left.set_ylabel("Agreement (% of eligible observations)",color=MUTED,fontsize=9)
    style(left)
    fig.canvas.draw()
    for slot,(series,color) in enumerate(zip(zip(*values),(*COLORS,"#ae774c"))):
        plot_swarm(left,slot,np.array(series),color,width=.56,clearance=8,max_steps=8,size=22)
    right.set_title("Kannadi excess after Blank correction",loc="left",color=INK,fontweight="bold",fontsize=11)
    ys=np.arange(len(analysis))
    right.set_yticks(ys,[when(run).replace(" 2026", "") for run in analysis],fontsize=8)
    right.invert_yaxis()
    effect=np.array([contrasts(wrapped_direction(item))["excess"]["effect_pp"] for item in analysis.values()])
    right.axvline(0,color="#90a1ac",linewidth=1,linestyle="--")
    right.hlines(ys,0,effect,color="#8dbdb3",linewidth=2)
    right.scatter(effect,ys,color=COLORS[0],s=35,zorder=3)
    for y,point in zip(ys,effect):
        right.annotate(f"{point:+.1f}",(point,y),xytext=(6,0),textcoords="offset points",va="center",fontsize=8,color=INK)
    lo,hi=min(0,effect.min()),max(0,effect.max())
    pad=max(2,(hi-lo)*.22)
    right.set_xlim(lo-pad,hi+pad)
    right.set_xlabel("Percentage points",color=MUTED,fontsize=9)
    style(right)
    fig.text(.084,.082,"Each dot is one run. Within each run, matched trials get equal weight. The panels summarize runs without a pooled p-value.",
             color=MUTED,fontsize=9)
    fig.savefig(path,facecolor="white")
    plt.close(fig)


def replay_link(block, stats=False):
    query="?stats=peer-controls" if stats else ""
    bookmark=urlencode({"run":block["run"],"block":block["block"],"span":"trial"})
    return escape(f"replay.html{query}#{bookmark}")


def build_overview(folder, catalog, inventory, analysis, pooled=None):
    by_run = {}
    for block in catalog["blocks"]:
        by_run.setdefault(block["run"], []).append(block)
    table, gallery = [], []
    for row in (item for item in inventory if item["included"]):
        run = row["run"]
        blocks = by_run[run]
        opener = next((block for block in blocks if block["condition"]=="Kannadi"),blocks[0])
        info = analysis.get(run)
        if info:
            result = (pooled or {}).get(run) or wrapped_direction(info)
            effect = contrasts(result)["excess"]
            p = effect.get("p_adjusted")
            estimate = f"{effect['effect_pp']:+.1f} pp" + (f" · adjusted p = {p:.3g}" if p is not None else "")
            status = f"{result['paired_trials']} paired trials · {estimate}"
            stats = f'<a href="{replay_link(opener,True)}">Interactive stats</a>'
            gallery.append(f'''<figure><img loading="lazy" src="analysis/{run}/{BLANK_PEER_CONTROLS_PLOT}" alt="Walking agreement by peer condition for {when(run)}"><figcaption>{when(run)} · <a href="analysis/{run}/blank-peer-control-trials.csv">Trial CSV</a></figcaption></figure>''')
        else:
            try:
                paired = len(matched_stimulus_pairs(catalog,run))
            except ValueError:
                eligible = [block for block in blocks if block["phase"]=="stimulus" and
                            block["duration"]>=110 and len(block["rigs"])==16]
                blank = Counter(b["trial"] for b in eligible if b["blank"])
                kannadi = Counter(b["trial"] for b in eligible if b["condition"]=="Kannadi")
                paired = sum(count==1 and blank[trial]==1 for trial,count in kannadi.items())
            status = (f"{paired} complete trial pairs · 16 required" if 0<paired<16 else
                      "No complete matched-run result")
            stats = ""
        table.append(f'''<tr><th scope="row">{when(run)}</th><td>{row['recorded_seconds']/60:.1f} min</td><td>{len(blocks)}</td><td>{status}</td><td><a href="{replay_link(opener)}">Replay</a> {stats}</td></tr>''')
    figures="".join(gallery)
    overview=(f'<img src="analysis/{OVERVIEW_PLOT}" alt="Five-condition walking agreement distributions and the Blank-corrected effect for each matched run">'
              if analysis else '<p>No run had enough matched trials for the walking agreement test.</p>')
    interactive=('<p><a href="replay.html?stats=peer-controls&amp;comparison=all">Compare matched runs interactively</a></p>' if analysis else "")
    if catalog.get("focalControlsChunk"):
        links="replay.html?stats=peer-controls&amp;comparison=all"
        interactive=f'<p><a href="{links}">Explore pooled populations</a> · <a href="{links}&amp;observations=animal">Explore pooled animals</a></p>'
    if pooled:
        overview=''.join(f'<img src="analysis/pooled/walking-agreement-pooled-by-{name}.png" alt="Walking agreement with one dot per {label}">'
                         for name,label in (("run","population run"),("animal","animal")))
    excluded = sum(row["included"] is False for row in inventory)
    dates=sorted({datetime.strptime(run[:8],"%Y%m%d").date() for run in by_run})
    start,end=(d.strftime("%d %b %Y") for d in (dates[0],dates[-1]))
    template = (Path(__file__).parent / "portable_overview.html").read_text()
    for name,value in {"summary":overview,"interactive":interactive,"rows":"".join(table),"figures":figures,"runs":str(len(by_run)),
                       "analyzed":str(len(analysis)),"excluded":str(excluded),"dates": start if start==end else f"{start} – {end}",
                       "gallery_title":"Original per-run plots · all focals" if pooled else "Per-run plots"}.items():
        template=template.replace("{{"+name+"}}",value)
    (folder/"index.html").write_text(template)


def copy_chunk(chunk_id, source, target):
    if not chunk_id or not chunk_id.isascii() or not chunk_id.replace("_", "").isalnum():
        raise ValueError(f"Invalid replay chunk name: {chunk_id!r}")
    name=f"{chunk_id}.js"
    if not (target/name).exists():
        shutil.copyfile(source/name,target/name)


def build_bundle(source, analysis_folder, swarm, output, *, focal_analysis=None, pooled_plots=None):
    catalog=json.loads((source/CATALOG).read_text())
    if catalog.get("importProgress",{}).get("state") != "ready":
        raise ValueError("Finish the filtered replay import before packaging it.")
    inventory=json.loads((source/"selection.json").read_text())
    run_ids={row["run"] for row in inventory if row["included"]}
    if {block["run"] for block in catalog["blocks"]} != run_ids:
        raise ValueError("The replay catalog and filtered run inventory differ.")
    data_path=analysis_folder/BLANK_PEER_CONTROLS_DATA
    data=json.loads(data_path.read_text()) if data_path.is_file() else {}
    if set(data)-run_ids:
        raise ValueError("Analysis includes runs outside the filtered catalog.")
    data={run:item for run,item in sorted(data.items()) if wrapped_direction(item)["paired_trials"]}
    focal=json.loads((focal_analysis/"focal-controls.json").read_text()) if focal_analysis else {}
    if set(focal)-run_ids:
        raise ValueError("Focal controls include runs outside the filtered catalog.")
    pooled={}
    if pooled_plots:
        pooled={row["run"]:row for row in json.loads((pooled_plots/"pooled-walking-agreement.json").read_text())["runs"]}
        if set(pooled)!=set(focal):
            raise ValueError("Pooled plots and interactive focal controls cover different runs.")
    catalog.update(offline=True,index="index.html",atlas="",examples=[])
    catalog.pop("importProgress",None)
    catalog["runs"]=[{**row,"folder":row["run"]} for row in catalog["runs"] if row["run"] in run_ids]
    output.parent.mkdir(parents=True,exist_ok=True)
    with TemporaryDirectory(dir=output.parent) as scratch:
        folder=Path(scratch)/"MATREX replay"
        chunks=folder/"recording-data"
        chunks.mkdir(parents=True)
        overlays={}
        for run in sorted(run_ids):
            overlays.update(json.loads((swarm/f"{run}.json").read_text()))
        overlay_count=0
        for block in catalog["blocks"]:
            block["config"]=Path((block.get("config") or "").replace("\\", "/")).name
            for raw in block.get("sources",{}).values():
                raw["url"]=None
            for key in ("dataId","metricsId"):
                copy_chunk(block[key],source/"recording-data",chunks)
            block.pop("swarmChannels",None)
            streams=overlays.get(block["key"],block.get("swarmStreams",{}))
            if streams:
                root=swarm if block["key"] in overlays else source
                for name in streams.values():
                    copy_chunk(name,root/"recording-data",chunks)
                block["swarmStreams"]=streams
                block["swarmId"]=next(iter(streams.values()))
                overlay_count+=len(streams)
            elif block.get("swarmId"):
                copy_chunk(block["swarmId"],source/"recording-data",chunks)
                overlay_count+=1
        if data:
            catalog["peerControlsChunk"]=write_replay_chunk(chunks,"peer_controls",data)
        if focal:
            catalog["focalControlsChunk"]=write_replay_chunk(chunks,"focal_controls",focal)
            for run in focal.values():
                copy_chunk(run["permutation_chunk"],focal_analysis/"recording-data",chunks)
        (folder/"replay.html").write_text(render_viewer(catalog))
        publish_catalog(folder,catalog)
        reports=folder/"analysis"
        reports.mkdir()
        for run in data:
            shutil.copytree(analysis_folder/run,reports/run)
        if data:
            shutil.copyfile(data_path,reports/BLANK_PEER_CONTROLS_DATA)
            plot_across_runs(reports/OVERVIEW_PLOT,data)
        if pooled_plots:
            shutil.copytree(pooled_plots,reports/"pooled")
        with (folder/"run-inventory.csv").open("w",newline="") as stream:
            writer=csv.DictWriter(stream,fieldnames=list(inventory[0]))
            writer.writeheader()
            writer.writerows(inventory)
        build_overview(folder,catalog,inventory,data,pooled)
        (folder/"START HERE.txt").write_text("Extract the whole ZIP, then open index.html in a current browser.\nThe dashboard uses only the files in this folder.\n")
        archive=Path(scratch)/"bundle.zip"
        with ZipFile(archive,"w",compression=ZIP_DEFLATED,compresslevel=3) as target:
            for file in sorted(folder.rglob("*")):
                if file.is_file():
                    target.write(file,file.relative_to(folder.parent).as_posix())
        archive.replace(output)
    print(f"Packed {len(run_ids)} runs, {len(catalog['blocks'])} blocks, {overlay_count} swarm streams and {len(data)} paired analyses.")


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source",type=Path,required=True,help="Completed date- and duration-filtered import.")
    parser.add_argument("--analysis",type=Path,required=True,help="Output of interaction_validation.py --all-runs --blank-peers.")
    parser.add_argument("--swarm-stage",type=Path,required=True,help="Working directory for the portable swarm chunks.")
    parser.add_argument("--focal-analysis",type=Path,help="Output of focal_control_export.py for adjustable controls.")
    parser.add_argument("--pooled-plots",type=Path,help="Output of pooled_walking_agreement.py for the overview.")
    parser.add_argument("--output",type=Path,required=True,help="Destination ZIP path.")
    args=parser.parse_args()
    bake_dataset(args.source,args.swarm_stage)
    build_bundle(args.source,args.analysis,args.swarm_stage,args.output,
                 focal_analysis=args.focal_analysis,pooled_plots=args.pooled_plots)


if __name__=="__main__":
    main()
