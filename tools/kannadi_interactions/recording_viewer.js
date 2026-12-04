"use strict";

const $ = id => document.getElementById(id);
const replayCatalog = JSON.parse($("catalog").textContent);
const {hz, importProgress} = replayCatalog;
let {blocks, examples, runs, atlas, index} = replayCatalog;
if (replayCatalog.offline) {
  $("offline-overview").hidden=false;
  $("offline-overview").href=index;
  document.querySelector('[data-dialog="import-recordings"]').hidden=true;
}
const blocksByRun = new Map();
function groupBlocks() {
  blocksByRun.clear();
  for (const item of blocks) {
    if (!blocksByRun.has(item.run)) blocksByRun.set(item.run,[]);
    blocksByRun.get(item.run).push(item);
  }
}
groupBlocks();
window.kannadiRecordings = {};
const pendingChunks=new Map();
const palette = {
  focal:"#00765f", peer:"#6546ab", copy:"#a64b12", ink:"#172635", muted:"#526371",
  grid:"#e4ebeb", swap:"#60798c", band:"#dce8ee"
};
const arenaColors = {focal:"#65efc5",peer:"#bbadff",copy:"#ffc472",grid:"#28424e",seam:"#9c869e",muted:"#b9cdd1"};
const finite = Number.isFinite;
const rigName = id => id ? "VR" + id : "No second cube";
const displayDate = val => new Date(+val.slice(0,4), +val.slice(4,6)-1, +val.slice(6,8))
  .toLocaleDateString("en-GB",{day:"numeric",month:"short",year:"numeric"});
const runClock = val => val.slice(9).match(/../g).join(":");
const shortBuild = value => value.replace(/^MATREX VR /,"").replace(/ Linux$/,"");
const fmt = (val, places=2) => finite(val) ? val.toFixed(places) : "—";
const copyName = id => id === 0 ? "Root copy" : "Copy " + id;
const elapsed = (seconds, decimals=1) => {
  const scale=10**decimals, rounded=Math.round(seconds*scale);
  const mins=Math.floor(rounded/(60*scale));
  const remainder=(rounded-mins*60*scale)/scale;
  return mins+":"+remainder.toFixed(decimals).padStart(decimals ? decimals+3 : 2,"0");
};
const middle = (delta,width) => delta - width*Math.round(delta/width);
function shortest(delta,width) {
  const scaled=delta/width, floor=Math.floor(scaled);
  const turn=scaled-floor===.5 && floor%2===0 ? floor : Math.round(scaled);
  return delta-width*turn;
}
const magnitude = v => Math.hypot(v[0],v[1]);
const omitted = [NaN,NaN];
let block, data, cursor=0, focus=0, peer=0, selectedCopy=-1, request=0, playTimer;
let wholeWindow=false, zoomed=false, centerTick=0, recording=[], observed=[], comparison, graph;
let cameraTick=0, arenaFrame;

function options(id, entries, value) {
  const select = $(id);
  select.replaceChildren(...entries.map(([key,label]) => new Option(label,key)));
  if (value != null && entries.some(([key]) => String(key) === String(value))) select.value = String(value);
}

function loadRecordingChunk(id) {
  if (!pendingChunks.has(id)) {
    pendingChunks.set(id,readRecordingChunk(id).finally(()=>pendingChunks.delete(id)));
  }
  return pendingChunks.get(id);
}

async function readRecordingChunk(id) {
  const encoded = await new Promise((resolve,reject)=>{
    const tag=document.createElement("script");
    tag.src="recording-data/"+id+".js";
    tag.onload=()=>{
      const payload=window.kannadiRecordings[id];
      delete window.kannadiRecordings[id];
      tag.remove();
      if (payload) resolve(payload);
      else reject(new Error("This block’s cached recording is empty."));
    };
    tag.onerror=()=>{
      tag.remove();
      reject(new Error("Keep the recording-data folder next to this HTML file."));
    };
    document.head.append(tag);
  });
  const bytes = Uint8Array.from(atob(encoded), c=>c.charCodeAt(0));
  const stream = new Blob([bytes]).stream().pipeThrough(new DecompressionStream("deflate"));
  return new Response(stream).arrayBuffer();
}

async function decode(item) {
  const shuffled = new Uint8Array(await loadRecordingChunk(item.dataId));
  const cut = item.n * 16 * 5;
  const count = cut + item.screenN*16*4;
  if (shuffled.length !== count*8) throw new Error("Recorded sample data is incomplete.");
  const restored = new Uint8Array(shuffled.length);
  for (let b=0;b<8;b++) {
    for (let i=0;i<count;i++) restored[i*8+b]=shuffled[b*count+i];
  }
  const values = new Float64Array(restored.buffer);
  return {raw:values.subarray(0,cut),screen:values.subarray(cut)};
}

function runOptions(day, run) {
  const onDay=runs.filter(row=>row.day===day);
  options("run",onDay.map(row=>[row.run,runClock(row.run)+" · "+shortBuild(row.build)+
    (row.cached ? "" : row.poses ? " · Not cached" : " · No pose CSV")]),run ??
      onDay.find(row=>row.cached)?.run);
}

function phaseLabel(phase) {
  return ({preStimulus:"Pre-stimulus",stimulus:"Stimulus",postStimulus:"Post-stimulus"})[phase] || phase || "Recorded phase";
}

function trialLabel(trial) {
  return trial>0 ? "Trial "+trial : "Unnumbered trial";
}

function stimulusLabel(item) {
  const count=item.generated;
  return item.condition.toLowerCase().includes("swarm") && count>0 ? item.condition+" · "+count : item.condition;
}

function blockOptions(run,key,trial) {
  const rows=blocksByRun.get(run) ?? [];
  const selected=rows.find(item=>item.key===key);
  const trials=[...new Set(rows.map(item=>item.trial))];
  options("browse-trial",[["","All trials"],...trials.map(value=>[value,trialLabel(value)])],
    trial ?? selected?.trial ?? "");
  const value=$("browse-trial").value;
  options("block",rows.filter(row=>value==="" || row.trial===+value).map(row=>[row.key,
    `${replayBlockLabel(row)} · ${stimulusLabel(row)} · ${phaseLabel(row.phase)} · ${elapsed(row.start,0)} into run`]),key);
  refreshBrowser();
}

function refreshBrowser() {
  const info=runs.find(row=>row.run===$("run").value);
  const item=blocks.find(row=>row.key===$("block").value);
  const entries=item ? Object.entries(item.sources) : [];
  const local=entries.filter(([,description])=>description.url);
  $("browse-trial").disabled=!item;
  $("block").disabled=!item;
  $("browse-open").disabled=!item;
  $("browse-open-trial").disabled=!item;
  $("browse-export").disabled=!item;
  $("browse-export-status").textContent="";
  $("recording-details").textContent=item ?
    `${trialLabel(item.trial)} · Step ${item.step} · ${stimulusLabel(item)} · ${phaseLabel(item.phase)} · ${item.duration.toFixed(1)} s · ${item.freshRigs} rigs with fresh tracking · ${item.coverage}` :
    info?.poses ? "The archive lists pose files for this run. Its replay cache is unavailable." :
      "The scanned run folder contains no per-rig pose CSVs.";
  $("browse-index").href=index;
  $("browse-index").hidden=!index;
  $("browse-atlas").hidden=!atlas;
  $("browse-atlas").href=atlas+(item ? "#page="+item.atlasPage : "");
  $("browse-atlas").textContent=item ? "PDF atlas · page "+item.atlasPage : "PDF atlas";
  $("source-summary").textContent=!item ? "No local pose data for this run." : local.length ?
    `${local.length} of ${entries.length} original per-rig CSVs available locally. The trial export uses the 5 Hz cache.` :
    "Original CSVs are outside the local cache. The complete cached trial can be exported at 5 Hz.";
  $("source-links").replaceChildren(...local.map(([rig,source])=>{
    const link=document.createElement("a");
    link.href=source.url;link.textContent=rigName(+rig)+" CSV";
    link.setAttribute("download","");
    return link;
  }));
}

function selectBrowserItem(item) {
  $("day").value=item.day;
  runOptions(item.day,item.run);
  blockOptions(item.run,item.key);
}

function openBrowserItem(item,span="block",second) {
  if (!item) return;
  selectBrowserItem(item);
  if (!replayVisible()) selectReplay();
  $("replay-span").value=span;
  $("recordings").close();
  return chooseBlock(item.key,second==null ? undefined : {second});
}

function openReplayBookmark() {
  const query=new URLSearchParams(location.hash.slice(1));
  const run=query.get("run"), number=query.get("block");
  if (!run || !number) return false;
  const item=blocks.find(row=>row.key===run+"/"+number);
  if (!item) return false;
  const time=Number(query.get("t"));
  if (openTurningBookmark(item,query)) return true;
  const span=query.get("span");
  const wholeTrail=query.get("trail")==="trial";
  if (wholeTrail) $("replay-history").value="trial";
  openBrowserItem(item,["block","trial","run"].includes(span) ? span : wholeTrail ? "trial" : "block",
    Number.isFinite(time) ? Math.max(0,time) : 0);
  return true;
}

async function exportTrial() {
  const item=blocks.find(row=>row.key===$("block").value);
  if (!item) return;
  const rows=blocksByRun.get(item.run).filter(row=>row.trial===item.trial);
  const button=$("browse-export"), out=$("browse-export-status");
  button.disabled=true;
  const parts=["run,trial,step,block,phase,rig,run_time_s,block_time_s,monotonic_time_s,x_unity,z_unity,yaw_deg,tracker_fresh\n"];
  try {
    for (const [part,row] of rows.entries()) {
      out.textContent=`Reading block ${part+1} of ${rows.length}…`;
      const {raw}=block?.key===row.key ? data : await decode(row);
      const lines=[];
      for (let t=0;t<row.n;t++) for (const rig of row.rigs) {
        const i=(t*16+rig-1)*5;
        if (!finite(raw[i+3])) continue;
        const label='"'+String(row.phase).replaceAll('"','""')+'"';
        const values=[row.run,row.trial,row.step,row.block,label,rig,
          (row.start+t/hz).toFixed(1),(t/hz).toFixed(1),raw[i+3],
          raw[i],raw[i+1],raw[i+2],raw[i+4]===1];
        lines.push(values.map(value=>typeof value==="number" && !finite(value) ? "" : value).join(",")+"\n");
      }
      parts.push(lines.join(""));
    }
    const link=document.createElement("a");
    link.href=URL.createObjectURL(new Blob(parts,{type:"text/csv;charset=utf-8"}));
    link.download=`${item.run}_trial-${item.trial}_5Hz.csv`;
    link.click();
    setTimeout(()=>URL.revokeObjectURL(link.href),3000);
    out.textContent="Trial export ready.";
  } catch (error) {
    out.textContent=error.message;
  } finally {button.disabled=!$("block").value;}
}

function openExample(example) {
  if (!example) return;
  const [, run, number, focalRig, peerRig, copy, second] = example;
  const key = run + "/" + number;
  $("day").value = run.slice(0,8);
  runOptions($("day").value,run);
  blockOptions(run,key);
  $("arena-mode").value = "focal";
  $("rings").checked = false;
  $("compare").value = "raw";
  $("measure").value = "gap";
  zoomed=false;
  $("zoom").textContent="Close-up";
  $("zoom").setAttribute("aria-pressed","false");
  chooseBlock(key,{focalRig,peerRig,copy,second});
}

function loading(message) {
  $("load-status").textContent = message;
  $("load-status").hidden = !message;
}

async function chooseBlock(key, preset) {
  const item = blocks.find(row=>row.key===key);
  if (!item) return;
  const next = ++request;
  stop();
  loading("Loading recorded samples…");
  try {
    const loaded = await decode(item);
    if (next !== request) return;
    const keepReplayCamera=preset?.keepCamera && block?.run===item.run &&
      String(block.boundary)===String(item.boundary);
    block = item;
    data = loaded;
    activeTurningExample=preset?.turningExample ?? null;
    selectBrowserItem(item);
    $("recording-title").textContent=displayDate(block.day);
    $("context").textContent = [`Block ${block.block}`,`Run ${runClock(block.run)}`,
      trialLabel(block.trial),stimulusLabel(block),phaseLabel(block.phase)].join(" · ");
    $("duration").textContent = " / " + elapsed(block.duration,0);
    const entries = block.rigs.map(r=>[r,rigName(r)]);
    options("focal",entries,preset?.focalRig);
    focus = +$("focal").value;
    updatePeerChoices(preset?.peerRig);
    options("copy", block.offsets ? [[-1,"Closest copy from this source"],
      ...block.offsets.map(([x,z],i)=>[i, i ? `Copy ${i} · ${fmt(x,1)}, ${fmt(z,1)} cm` : "Root copy · 0, 0 cm"])]
      : [[-1,"Unavailable"]],preset?.copy);
    $("copy").disabled = !block.offsets || !peer;
    $("compare").disabled = !block.offsets || !peer;
    if ($("compare").disabled) $("compare").value = "raw";
    $("slider").max = Math.max(0,block.n-1);
    $("play").disabled = block.n < 2;
    $("download").disabled = !focus;
    cursor = Math.min(block.n-1,Math.round((preset?.second ?? 0)*hz));
    if (!preset) {
      for (let i=0;i<block.n;i++) {
        if (pose(i,focus)?.fresh && (!peer || pose(i,peer)?.fresh)) {cursor=i;break;}
      }
    }
    wholeWindow = false;
    centerTick = Math.max(0,cursor);
    if (replayVisible()) prepareGlobalReplay(keepReplayCamera);
    const bookmark=new URLSearchParams({run:item.run,block:String(item.block)});
    if (replayVisible() && $("replay-span").value!=="block") bookmark.set("span",$("replay-span").value);
    if (replayVisible() && $("replay-history").value==="trial") bookmark.set("trail","trial");
    if (preset?.second!=null) bookmark.set("t",String(cursor/hz));
    if (activeTurningExample) bookmark.set(activeTurningExample.param,String(activeTurningExample.index));
    history.replaceState(null,"","#"+bookmark.toString());
    loading("");
    updatePair(false);
    openCollectiveRecording();
    document.dispatchEvent(new Event("recordingchange"));
  } catch (error) {
    if (next === request) loading(error.message);
  }
}

function updatePeerChoices(preferred) {
  const choices = block.rigs.filter(r=>r!==focus);
  options("peer",choices.length ? choices.map(r=>[r,rigName(r)]) : [[0,"No second cube"]],preferred);
  $("peer").disabled = !choices.length;
  peer = +$("peer").value;
}

function pose(t, rig, screened=false) {
  if (!rig || t<0 || t >= (screened ? block.screenN : block.n)) return null;
  if (!screened) return recordedPose(block,data.raw,t,rig);
  const d=data.screen, i=(t*16+rig-1)*4;
  if (!finite(d[i]) || !finite(d[i+1])) return null;
  return {p:[d[i],d[i+1]],fresh:true,move:finite(d[i+2]) ? [d[i+2],d[i+3]] : null};
}

function recordedPose(item,d,t,rig) {
  const i=(t*16+rig-1)*5;
  if (!finite(d[i+3])) return null;
  const scale=100/item.worldUnitsPerMetre;
  return {p:[d[i]*scale,d[i+1]*scale], logged:[d[i],d[i+1],d[i+2]],time:d[i+3],fresh:d[i+4]===1};
}

function movement(t, rig, at) {
  const before = pose(t-2,rig), after = pose(t+2,rig);
  if (!at?.fresh || !before?.fresh || !after?.fresh) return null;
  const dt = after.time-before.time;
  if (dt<.5 || dt>1.1) return null;
  const v = after.p.map((x,j)=>x-before.p[j]);
  if (block.boundary) v.forEach((x,j)=>v[j]=shortest(x,block.boundary[j]));
  const distance = magnitude(v), speed = distance/dt;
  return speed>=.5 && speed<=100 ? v.map(x=>x/distance) : null;
}

function target(a, b, copy) {
  const point = b.p.map((value,i)=>{
    const x = value + block.offsets[copy][i];
    return block.boundary ? middle(x,block.boundary[i]) : x;
  });
  const unshifted = point.map((x,i)=>x-a.p[i]);
  const delta = block.seamless && block.boundary ? unshifted.map((x,i)=>shortest(x,block.boundary[i])) : unshifted;
  return {copy,point,delta,gap:magnitude(delta),seam:delta.some((x,i)=>Math.abs(x-unshifted[i])>.01)};
}

function measure(a, b, choice, requireMoving) {
  const result = {target:null,gap:NaN,bearing:NaN,center:NaN};
  if (!a?.fresh || !b?.fresh || (requireMoving && !a.move)) return result;
  const center = b.p.map((x,i)=>x-a.p[i]);
  if (block.seamless && block.boundary) center.forEach((x,i)=>center[i]=shortest(x,block.boundary[i]));
  result.center = magnitude(center);
  if (!block.offsets || (block.walkingOnly && !b.move)) return result;
  let closest;
  if (choice >= 0) closest=target(a,b,choice);
  else for (let i=0;i<block.offsets.length;i++) {
    const trial = target(a,b,i);
    if (!closest || trial.gap<closest.gap) closest=trial;
  }
  result.target=closest;
  result.gap=closest.gap;
  if (a.move && closest.gap>1e-5) {
    const v=(closest.delta[0]*a.move[0]+closest.delta[1]*a.move[1])/closest.gap;
    result.bearing=Math.max(-1,Math.min(1,v));
  }
  return result;
}

function rawMeasure(t) {
  const a=pose(t,focus), b=pose(t,peer);
  if (a) a.move=movement(t,focus,a);
  if (b && block.walkingOnly) b.move=movement(t,peer,b);
  return {a,b,...measure(a,b,selectedCopy,false)};
}

function shifts(poses, width, random) {
  const indexes = Array.from({length:poses.length},(_,i)=>i);
  for (let start=0;start<poses.length;start+=width) {
    const moving=[], paused=[];
    for (let t=start;t<Math.min(start+width,poses.length);t++) {
      if (poses[t]) (poses[t].move ? moving : paused).push(t);
    }
    for (const list of [moving,paused]) {
      if (list.length<2) continue;
      const gap=Math.min(10,Math.max(1,Math.floor(list.length/4)));
      const lag=gap+Math.floor(random()*(list.length-2*gap+1));
      list.forEach((t,i)=>indexes[t]=list[(i+lag)%list.length]);
    }
  }
  return indexes;
}

function quantiles(samples) {
  if (!samples.length) return omitted;
  samples.sort((a,b)=>a-b);
  return [.025,.5,.975].map(p=>{
    const position=(samples.length-1)*p, lo=Math.floor(position), hi=Math.ceil(position);
    return samples[lo]+(position-lo)*(samples[hi]-samples[lo]);
  });
}

function swapReference(kind) {
  const n=block.screenN, a=Array.from({length:n},(_,i)=>pose(i,focus,true));
  const b=Array.from({length:n},(_,i)=>pose(i,peer,true));
  observed = a.map((value,i)=>measure(value,b[i],selectedCopy,true));
  if (observed.filter(row=>finite(row.gap)).length<20) return null;
  const gap = Array.from({length:n},()=>[]), bearing = Array.from({length:n},()=>[]);
  let rng=4318, sample=[], origin;
  const random=()=>{
    rng = (Math.imul(1664525,rng)+1013904223)>>>0;
    return rng/4294967296;
  };
  const span=kind==="whole" ? n : 60;
  for (let draw=0;draw<199;draw++) {
    const fromA=shifts(a,span,random), fromB=shifts(b,span,random);
    if (draw===0) origin=[fromA,fromB];
    for (let t=0;t<n;t++) {
      const value=measure(a[fromA[t]],b[fromB[t]],selectedCopy,true);
      if (finite(value.gap)) gap[t].push(value.gap);
      if (finite(value.bearing)) bearing[t].push(value.bearing);
      if (draw===0) sample.push(value);
    }
  }
  return {gap:gap.map(quantiles),bearing:bearing.map(quantiles),sample,origin};
}

function updatePair(pause=true) {
  if (!block) return;
  if(pause) stop();
  selectedCopy=+$("copy").value;
  recording=Array.from({length:block.n},(_,i)=>rawMeasure(i));
  const mode=$("compare").value;
  comparison=null;
  if (mode!=="raw") comparison=swapReference(mode);
  $("closest").disabled=!recording.some(row=>finite(row.gap));
  setLegends(mode);
  setSources();
  arenaFrame=null;
  setCursor(cursor,true);
}

function canvas(name) {
  const el=$(name);
  const {width:w,height:h}=el.getBoundingClientRect();
  const ratio=window.devicePixelRatio || 1;
  const width=Math.max(1,Math.round(w*ratio)), height=Math.max(1,Math.round(h*ratio));
  if (el.width!==width || el.height!==height) {el.width=width;el.height=height;}
  const ctx=el.getContext("2d");
  ctx.setTransform(ratio,0,0,ratio,0,0);
  ctx.clearRect(0,0,w,h);
  ctx.font="12px system-ui, sans-serif";
  return {ctx,w,h};
}

function line(ctx, a, b, color, width=1, dash=[]) {
  ctx.beginPath();
  ctx.moveTo(...a);ctx.lineTo(...b);
  ctx.strokeStyle=color;ctx.lineWidth=width;ctx.setLineDash(dash);ctx.stroke();ctx.setLineDash([]);
}

function text(ctx,label,x,y,color=palette.muted,align="left") {
  ctx.fillStyle=color;ctx.textAlign=align;ctx.fillText(label,x,y);
}

function point(ctx,p,color,radius=5,square=false) {
  ctx.beginPath();
  if (square) ctx.rect(p[0]-radius,p[1]-radius,2*radius,2*radius);
  else ctx.arc(p[0],p[1],radius,0,2*Math.PI);
  ctx.fillStyle=color;ctx.fill();ctx.strokeStyle="white";ctx.lineWidth=1.5;ctx.stroke();
}

function arrow(ctx,a,b,color) {
  line(ctx,a,b,color,2);
  const angle=Math.atan2(b[1]-a[1],b[0]-a[0]);
  for (const sign of [-1,1]) {
    const side=angle+sign*.55;
    line(ctx,b,[b[0]-7*Math.cos(side),b[1]-7*Math.sin(side)],color,2);
  }
}

function inFrame(row, origin, rel, fixedCopy) {
  const valid = pose => pose?.p.every(finite);
  if (!valid(row.a)) return {};
  const wrap = rel && block.seamless && block.boundary;
  const place = p => p.map((x,i)=>wrap ? shortest(x-origin[i],wrap[i]) : x-origin[i]);
  const focal = place(row.a.p);
  const fromFocal = p => wrap ? p.map((x,i)=>focal[i]+shortest(x-row.a.p[i],wrap[i])) : place(p);
  const source = valid(row.b) ? fromFocal(row.b.p) : null;
  let hit = row.target;
  if (fixedCopy != null && valid(row.b) && row.a.fresh && row.b.fresh &&
      (!block.walkingOnly || row.b.move)) hit = target(row.a, row.b, fixedCopy);
  const copy = hit ? (rel ? focal.map((x,i)=>x+hit.delta[i]) : hit.point) : null;
  return {focal,source,copy,fromFocal};
}

function camera() {
  if (arenaFrame) return arenaFrame;
  const rel=$("arena-mode").value==="focal";
  const first=Math.max(0,cameraTick-10*hz);
  const last=Math.min(recording.length-1,cameraTick+10*hz);
  const near=recording[cameraTick]?.a?.p;
  const anchor=near?.every(finite) ? near : recording.slice(first,last+1).find(r=>r.a?.p.every(finite))?.a.p;
  const origin=rel && anchor ? anchor : [0,0];
  const showCopies=$("rings").checked && !!block.offsets;
  if (!rel && block.boundary) {
    return arenaFrame={rel,origin,showCopies,center:[0,0],extent:block.boundary.map(n=>n*.53)};
  }
  if (rel && zoomed) return arenaFrame={rel,origin,showCopies,center:[0,0],extent:[12,12]};

  const positions=[];
  for (let t=first;t<=last;t++) {
    const row=recording[t];
    const scene=inFrame(row,origin,rel);
    positions.push(...[scene.focal,scene.source,scene.copy].filter(Boolean));
    if (showCopies && scene.source && t===cameraTick) {
      positions.push(...block.offsets.map((_,i)=>scene.fromFocal(target(row.a,row.b,i).point)));
    }
  }
  const span = i => positions.length
    ? [Math.min(...positions.map(p=>p[i])),Math.max(...positions.map(p=>p[i]))] : [-12,12];
  const edges = [span(0),span(1)];
  return arenaFrame={rel,origin,showCopies,center:edges.map(([a,b])=>(a+b)/2),
    extent:edges.map(([a,b])=>Math.max(9,(b-a)*.64+2))};
}

function stageMarker(ctx,p,color,shape,active) {
  const r=shape==="focal" ? 7 : 6;
  ctx.beginPath();
  if (shape==="source") ctx.rect(p[0]-r,p[1]-r,2*r,2*r);
  else if (shape==="copy") {
    ctx.moveTo(p[0],p[1]-r-1);ctx.lineTo(p[0]+r+1,p[1]);
    ctx.lineTo(p[0],p[1]+r+1);ctx.lineTo(p[0]-r-1,p[1]);ctx.closePath();
  } else ctx.arc(p[0],p[1],r,0,2*Math.PI);
  ctx.strokeStyle=color;ctx.lineWidth=2;
  ctx.fillStyle=active && shape==="focal" ? color : "#102430";
  ctx.globalAlpha=active ? 1 : .53;
  ctx.fill();ctx.stroke();ctx.globalAlpha=1;
}

function stageLabel(ctx,w,h,placed,p,label,color,preferBelow=false) {
  ctx.font="600 13px system-ui, sans-serif";
  const width=ctx.measureText(label).width+16, height=25;
  const high=p[1]-height-12, low=p[1]+12;
  const candidates=[[p[0]+11,high],[p[0]-width-11,high],[p[0]+11,low],[p[0]-width-11,low]];
  if (preferBelow) candidates.push(...candidates.splice(0,2));
  const inside = (x,r,span) => Math.max(8,Math.min(span-r-8,x));
  const boxes = candidates.map(([x,y])=>[inside(x,width,w),inside(y,height,h),width,height]);
  const clear = ([x,y,a,b]) => placed.every(([px,py,pw,ph])=>
    x+a+4<px || px+pw+4<x || y+b+4<py || py+ph+4<y);
  const [x,y,a,b]=boxes.find(clear) ?? boxes[0];
  placed.push([x,y,a,b]);
  line(ctx,p,[Math.max(x,Math.min(x+a,p[0])),Math.max(y,Math.min(y+b,p[1]))],color,1);
  ctx.fillStyle="#132f3d";ctx.fillRect(x,y,a,b);
  text(ctx,label,x+8,y+17,color);
  ctx.font="12px system-ui, sans-serif";
}

function drawArena() {
  const {ctx,w,h}=canvas("arena");
  const row=recording[cursor];
  const frame=camera();
  const scene=inFrame(row,frame.origin,frame.rel);
  if (!scene.focal) {
    text(ctx,`No ${rigName(focus)} position at this time`,w/2,h/2,arenaColors.muted,"center");
    return;
  }
  const bounds=block.boundary;
  const scale=Math.max(.1,Math.min((w-75)/(2*frame.extent[0]),(h-66)/(2*frame.extent[1])));
  const toPx=([x,z])=>[w/2+(x-frame.center[0])*scale,h/2-(z-frame.center[1])*scale];
  const edge=[w/(2*scale),h/(2*scale)];
  const limits=frame.center.map((x,i)=>[x-edge[i],x+edge[i]]);
  const step = [1,2,5,10,20,50,100,200,500,1000].find(x=>x*scale>=30) ?? 2000;
  for (let axis=0;axis<2;axis++) {
    const [lo,hi]=limits[axis];
    const spanning = (x,color,dash) => {
      const other=limits[1-axis];
      line(ctx,toPx(axis===0 ? [x,other[0]] : [other[0],x]),
        toPx(axis===0 ? [x,other[1]] : [other[1],x]),color,1,dash);
    };
    for (let x=Math.ceil(lo/step)*step;x<hi;x+=step) spanning(x,arenaColors.grid);
    if (bounds) {
      const seam=bounds[axis]/2-frame.origin[axis];
      if (frame.rel && block.seamless) {
        for(let x=seam+Math.ceil((lo-seam)/bounds[axis])*bounds[axis];x<hi;x+=bounds[axis]) {
          spanning(x,arenaColors.seam,[5,6]);
        }
      } else {
        spanning(seam,arenaColors.seam,[5,6]);
        spanning(seam-bounds[axis],arenaColors.seam,[5,6]);
      }
    }
  }

  if (frame.showCopies && scene.source) {
    for (let i=0;i<block.offsets.length;i++) {
      const p=scene.fromFocal(target(row.a,row.b,i).point);
      const xy=toPx(p);
      ctx.beginPath();ctx.arc(...xy,2.7,0,Math.PI*2);ctx.fillStyle="#758f99";ctx.fill();
    }
  }
  function trail(role,color) {
    let last=null;
    for (let t=Math.max(0,cursor-8*hz);t<=cursor;t++) {
      const entry=recording[t];
      const p=inFrame(entry,frame.origin,frame.rel,row.target?.copy)[role];
      const valid=role==="focal" ? entry.a?.fresh : entry.b?.fresh;
      if (valid && p && last && magnitude(p.map((x,i)=>x-last[i])) < 20) {
        ctx.globalAlpha=.22+.7*(1-(cursor-t)/(8*hz));
        line(ctx,toPx(last),toPx(p),color,2.5);
        ctx.globalAlpha=1;
      }
      last=valid ? p : null;
    }
  }
  trail("focal",arenaColors.focal);
  trail("source",arenaColors.peer);
  if (scene.copy) trail("copy",arenaColors.copy);

  const focal=toPx(scene.focal);
  const source=scene.source && toPx(scene.source);
  const copy=scene.copy && toPx(scene.copy);
  const overlap=source && copy && magnitude(source.map((x,i)=>x-copy[i]))<11;
  if (source && copy && !overlap && (frame.rel || !row.target.seam)) {
    ctx.globalAlpha=.59;
    line(ctx,source,copy,arenaColors.peer,1.3,[2,6]);
    ctx.globalAlpha=1;
  }
  if (copy && (frame.rel || !row.target.seam)) line(ctx,focal,copy,arenaColors.copy,2.3);
  const turn=turningPair();
  if (turn?.param==="encounter") {
    const entry=turn.bearing*Math.PI/180;
    line(ctx,focal,[focal[0]+61*Math.sin(entry),focal[1]-61*Math.cos(entry)],"#ffe1a6",1.4,[4,4]);
  }
  const heading=turn && row.a?.fresh ? row.a.logged[2]*Math.PI/180 : NaN;
  if (finite(heading)) {
    arrow(ctx,focal,[focal[0]+37*Math.sin(heading),focal[1]-37*Math.cos(heading)],arenaColors.focal);
  } else if (!turn && row.a.move) {
    const length=[row.a.move[0]*34,-row.a.move[1]*34];
    arrow(ctx,focal,focal.map((x,i)=>x+length[i]),arenaColors.focal);
  }
  if (source && !overlap) stageMarker(ctx,source,arenaColors.peer,"source",row.b.fresh);
  if (copy) stageMarker(ctx,copy,arenaColors.copy,"copy",true);
  stageMarker(ctx,focal,arenaColors.focal,"focal",row.a.fresh);
  const placed=[];
  function label(p,name,color,below) {
    const [x,y]=p;
    const visible=x>=0 && x<=w && y>=0 && y<=h;
    if (visible) stageLabel(ctx,w,h,placed,p,name,color,below);
  }
  label(focal,rigName(focus)+" · focal",arenaColors.focal);
  if (copy) label(copy,rigName(peer)+(row.target.copy===0 ? " · root copy" : " · copy "+row.target.copy),arenaColors.copy,true);
  if (source && !overlap) label(source,rigName(peer)+" · source",arenaColors.peer);
  if (source && (source[0]<0 || source[0]>w || source[1]<0 || source[1]>h)) {
    text(ctx,rigName(peer)+" source outside view",w-13,19,arenaColors.peer,"right");
  }

  const scaleLength=step*scale;
  ctx.fillStyle="#102430";ctx.fillRect(7,h-36,scaleLength+12,30);
  line(ctx,[13,h-11],[13+scaleLength,h-11],arenaColors.muted,1.6);
  text(ctx,step+" cm",13,h-16,arenaColors.muted);
  line(ctx,[w-40,h-14],[w-19,h-14],arenaColors.muted);
  line(ctx,[w-40,h-14],[w-40,h-36],arenaColors.muted);
  text(ctx,"X",w-11,h-10,arenaColors.muted,"right");
  text(ctx,"Z",w-44,h-30,arenaColors.muted,"right");
}

function setLegends(mode) {
  const bearing=$("measure").value==="bearing";
  $("timeline-title").textContent=bearing ? "Movement direction over time" : "Distance over time";
  const labels=bearing ? [[palette.focal,rigName(focus)+" movement direction"]] :
    [[palette.copy,"Distance to copy"],[palette.peer,"Distance to "+rigName(peer)+" source"]];
  if (mode!=="raw") labels.push([palette.band,"95% swap range"],[palette.swap,"One swap draw",true]);
  $("timeline-legend").replaceChildren(...labels.map(([color,label,dashed])=>{
    const span=document.createElement("span"), marker=document.createElement("i");
    marker.style.setProperty("--legend",color);
    if (dashed) marker.className="dashed";
    span.append(marker,label);
    return span;
  }));
}

function timeWindow() {
  if (wholeWindow || block.n <= 20*hz) return [0,Math.max(1,block.n-1)/hz];
  const start=Math.max(0,Math.min(centerTick-10*hz,block.n-1-20*hz));
  return [start/hz,(start+20*hz)/hz];
}

function drawTimeline() {
  const {ctx,w,h}=canvas("timeline");
  const [start,end]=timeWindow();
  const raw=$("compare").value==="raw", rows=raw ? recording : observed;
  const rate=raw ? hz : 1;
  const key=$("measure").value, bearing=key==="bearing";
  const from=Math.max(0,Math.floor(start*rate)), to=Math.min(rows.length-1,Math.ceil(end*rate));
  const xL=bearing ? 59 : 43, xR=w-15, top=13, bottom=h-29;
  const px=t=>xL+(t-start)/(end-start)*(xR-xL);
  const values=rows.slice(from,to+1).flatMap(d=>[d.gap,d.center]).filter(finite);
  if (comparison) values.push(...comparison.gap.slice(from,to+1).map(d=>d[2]).filter(finite));
  const gapMax=Math.max(5,...values);
  const order=10**Math.floor(Math.log10(gapMax/4));
  const step = ([1,2,2.5,5,10].find(v=>v*order>=gapMax/4) ?? 10)*order;
  const max=bearing ? 1 : Math.ceil(gapMax/step)*step, min=bearing ? -1 : 0;
  const py=v=>bottom-(v-min)/(max-min)*(bottom-top);
  graph={xL,xR,start,end};
  const ticks=bearing ? [[1,"Toward"],[0,"Across"],[-1,"Away"]] :
    Array.from({length:1+Math.round(max/step)},(_,i)=>[i*step,String(i*step)+(i*step===max?" cm":"")]);
  for (const [value,name] of ticks) {
    const y=py(value);
    line(ctx,[xL,y],[xR,y],value===0 ? "#bacdcf":palette.grid);
    text(ctx,name,xL-8,y+4,palette.muted,"right");
  }
  ctx.save();
  ctx.beginPath();ctx.rect(xL,top-5,xR-xL,bottom-top+10);ctx.clip();
  if (comparison) {
    const band=comparison[key];
    let first=from;
    while (first<=to) {
      if (!finite(band[first]?.[2])) {first++;continue;}
      let last=first;
      while (last<to && finite(band[last+1]?.[2])) last++;
      if (last===first) {
        ctx.fillStyle=palette.band;
        ctx.fillRect(px(first)-1,py(band[first][2]),3,py(band[first][0])-py(band[first][2]));
      } else {
        ctx.beginPath();ctx.moveTo(px(first),py(band[first][2]));
        for(let t=first+1;t<=last;t++) ctx.lineTo(px(t),py(band[t][2]));
        for(let t=last;t>=first;t--) ctx.lineTo(px(t),py(band[t][0]));
        ctx.closePath();ctx.fillStyle=palette.band;ctx.fill();
      }
      first=last+1;
    }
    trace(comparison.sample,key,palette.swap,[5,4]);
  }
  if (!bearing) trace(rows,"center",palette.peer);
  const color=bearing ? palette.focal : palette.copy;
  trace(rows,key,color);
  const sample=rows[Math.round(cursor*rate/hz)];
  const x=px(cursor/hz);
  line(ctx,[x,top-4],[x,bottom+4],palette.ink,1.3);
  if (finite(sample?.[key])) point(ctx,[x,py(sample[key])],color,5);
  if (!bearing && finite(sample?.center)) point(ctx,[x,py(sample.center)],palette.peer,4);
  ctx.restore();

  function trace(list,field,color,dash=[]) {
    let last=null;
    for (let t=from;t<=to;t++) {
      const value=list[t]?.[field];
      if (!finite(value)) {last=null;continue;}
      const p=[px(t/rate),py(value)];
      if (last) line(ctx,last,p,color,2,dash);
      else point(ctx,p,color,2.4);
      last=p;
    }
  }

  const intervals=Math.max(1,Math.min(w<400?3:6,Math.round(end-start)));
  for (let i=0;i<=intervals;i++) {
    const time=start+(end-start)*i/intervals;
    text(ctx,elapsed(time,end-start<8 ? 1 : 0),px(time),h-9,palette.muted,
      i===intervals ? "right" : i===0 ? "left" : "center");
  }
}

function trackerStatus(row) {
  return row ? (row.fresh ? "Fresh" : "Held") : "Missing";
}

function refreshReadout() {
  const row=recording[cursor];
  if (!row) return;
  const hit=row.target;
  const name=hit ? (hit.copy===0 ? "root copy" : "copy "+hit.copy) :
    (selectedCopy>=0 ? copyName(selectedCopy).toLowerCase() : "avatar copy");
  const focal=rigName(focus), source=rigName(peer);
  $("pair-title").textContent=peer ? focal+" and "+source+"’s "+name : focal+" · single cube";
  $("copy-gap").textContent=finite(row.gap) ? fmt(row.gap,row.gap<10?2:1)+" cm" : "—";
  $("copy-detail").textContent=hit ? "Distance to the reconstructed copy" :
    !block.offsets ? "Copy geometry unavailable" :
      block.walkingOnly && row.b?.fresh && !row.b.move ? "This copy appears only while its source walks" :
        "Fresh tracked pair unavailable";
  $("source-gap").textContent=finite(row.center) ? fmt(row.center,1)+" cm" : "—";
  $("source-detail").textContent=peer ? "to "+source+"’s recorded center" : "second cube unavailable";
  $("peer-readout").hidden=hit?.copy===0;

  const toward=Math.SQRT1_2;
  const direction=finite(row.bearing) && row.bearing>=toward ? "toward" :
    finite(row.bearing) && row.bearing<=-toward ? "away" : "neutral";
  $("motion").dataset.direction=direction;
  $("motion").textContent=direction==="toward" ? focal+" moving toward the copy" :
    direction==="away" ? focal+" moving away from the copy" : finite(row.bearing) ?
      focal+" moving across the copy’s bearing" : "Movement direction unavailable";
  const previous=recording[cursor-hz];
  const change=hit && previous?.target?.copy===hit.copy ? row.gap-previous.gap : NaN;
  $("gap-change").textContent=!finite(change) ? "" : Math.abs(change)<.05 ?
    "Gap steady over the previous second" : `Gap ${change<0?"shrank":"grew"} by ${fmt(Math.abs(change),1)} cm over the previous second`;
  $("arena-note").textContent=[
    hit?.seam ? "Copy is across the periodic seam." : "",
    "Trails show the previous 8 s.",
    turningPair()?.param==="encounter" ? "Mint arrow shows heading. Dashed amber line shows the avatar’s bearing when the encounter started." :
      turningPair() ? "The mint arrow shows recorded heading." : row.a?.move ? "The teal arrow shows movement." : "",
    hit && hit.copy!==0 && ($("arena-mode").value==="focal" || !hit.seam) && !zoomed ?
      "The dotted link connects the copy and its source." : ""
  ].filter(Boolean).join(" ");
  const t = Math.round(cursor/hz);
  $("chart-note").textContent = $("compare").value==="raw"
    ? ($("measure").value==="bearing" ? "Direction is measured relative to the selected avatar copy." : "")
    : comparison ? `199 shifts. The dashed draw uses ${focal} at ${elapsed(comparison.origin[0][t] ?? t)} and ${source} at ${elapsed(comparison.origin[1][t] ?? t)}.`
      : "This pair has fewer than 20 usable 1 Hz positions for a swap band.";
  $("chart-note").hidden=!$("chart-note").textContent;
}

function rawFields(p) {
  return p ? [...p.logged,p.time,p.fresh?"fresh":"held"] : [null,null,null,null,"missing"];
}

const fields = r => ["GameObjectPosX","GameObjectPosZ","GameObjectRotY","monotonicTime","tracker_status"]
  .map(k=>r+"_"+k);
function csvHeader() {
  return ["block_elapsed_s",...fields(rigName(focus)),...fields(peer ? rigName(peer) : "source"),
    "reconstructed_copy_id","reconstructed_dx_cm","reconstructed_dz_cm","copy_gap_cm","source_center_gap_cm",
    "steering_cosine","across_seam"];
}

function csvRow(i) {
  const {a,b,target,gap,center,bearing}=recording[i];
  return [i/hz,...rawFields(a),...rawFields(b),target?.copy,...(target?.delta ?? omitted),
    gap,center,bearing,target?.seam];
}

function refreshTable() {
  const titles = ["Block time",`${rigName(focus)} X`,`${rigName(focus)} Z`,"Yaw °","Tracker",
    `${peer ? rigName(peer) : "Source"} X`,"Z","Yaw °","Tracker","Copy","Gap cm","Movement cosine"];
  const head=document.createElement("tr");
  for (const title of titles) {
    const cell=document.createElement("th");
    cell.scope="col";cell.textContent=title;head.append(cell);
  }
  $("sample-head").replaceChildren(head);
  const rows=[];
  for (let i=Math.max(0,cursor-3);i<=Math.min(block.n-1,cursor+3);i++) {
    const record=recording[i];
    const tr=document.createElement("tr");
    if (i===cursor) tr.className="current";
    const time=document.createElement("button");
    time.type="button";time.textContent=elapsed(i/hz);
    time.addEventListener("click",()=>setCursor(i));
    tr.insertCell().append(time);
    const sample = row => [fmt(row?.logged[0],3),fmt(row?.logged[1],3),
      fmt(row?.logged[2],2),trackerStatus(row)];
    for (const val of [...sample(record.a),...sample(record.b),fmt(record.target?.copy,0),
      fmt(record.gap),fmt(record.bearing)]) tr.insertCell().textContent=val;
    rows.push(tr);
  }
  $("sample-rows").replaceChildren(...rows);
}

function setSources() {
  $("originals").replaceChildren();
  for (const rig of [focus,peer].filter(Boolean)) {
    const source=block.sources[rig];
    if (!source) continue;
    const part=document.createElement("span");
    if (source.url && location.protocol==="file:") {
      const link=document.createElement("a");
      link.href=source.url;link.target="_blank";link.rel="noopener noreferrer";
      link.textContent=rigName(rig)+" original CSV ("+source.rows.toLocaleString()+" rows)";
      part.append(link);
    } else {
      part.append(`${source.filename}${source.url ? " (original available from the local HTML)" : " (sample cache available)"} `);
    }
    $("originals").append(part);
  }
}

function downloadPair() {
  const cell = v => typeof v==="number" ? finite(v) ? String(v) : "" : v ?? "";
  const csv=[csvHeader().join(","),...recording.map((_,i)=>csvRow(i).map(cell).join(","))].join("\n")+"\n";
  const href=URL.createObjectURL(new Blob([csv],{type:"text/csv;charset=utf-8"}));
  const link=document.createElement("a");
  link.href=href;
  link.download=`${block.run}_B${block.block}_${rigName(focus)}-${peer?rigName(peer):"single"}_5Hz.csv`;
  link.click();
  setTimeout(()=>URL.revokeObjectURL(href),3000);
}

function setCursor(next, center=false) {
  if (!block) return;
  cursor=Math.max(0,Math.min(block.n-1,Math.round(next)));
  const [start,end]=timeWindow();
  if (center || cursor/hz<start || cursor/hz>end) centerTick=cursor;
  if (center || Math.abs(cursor-cameraTick)>10*hz) {
    cameraTick=cursor;
    arenaFrame=null;
  }
  $("slider").value=cursor;
  $("slider").setAttribute("aria-valuetext",elapsed(cursor/hz));
  $("tick").textContent=elapsed(cursor/hz);
  $("range").textContent=wholeWindow ? "20 s around cursor" : "Whole block";
  if (replayVisible()) {
    syncReplayTransport();
    drawGlobalReplay();
  } else if ($("all-focals").hidden) {
    $("play").disabled=block.n<2;
    $("slider").max=Math.max(0,block.n-1);
    $("slider").value=cursor;
    $("slider").setAttribute("aria-label","Elapsed time from block start");
    $("duration").textContent=" / " + elapsed(block.duration,0);
    drawArena();
    drawTimeline();
    refreshReadout();
    updateTurningReadout();
    if ($("tracker-rows").open) refreshTable();
  } else {
    $("play").disabled=block.n<2;
    $("slider").max=Math.max(0,block.n-1);
    $("slider").value=cursor;
    $("slider").setAttribute("aria-label","Elapsed time from block start");
    $("duration").textContent=" / " + elapsed(block.duration,0);
    drawCollectiveFrame();
    drawCollectiveMetrics();
  }
}

function stop() {
  stopGlobalPlayback();
  clearInterval(playTimer);
  playTimer=null;
  $("play").textContent="Play";
}

function play() {
  if (replayVisible()) {playGlobalReplay();return;}
  if (playTimer) {stop();return;}
  if (cursor>=block.n-1) setCursor(0,true);
  $("play").textContent="Pause";
  playTimer=setInterval(()=>{
    setCursor(cursor+1);
    if (cursor>=block.n-1) stop();
  },1000/hz);
}

function scrub(event) {
  if (!graph) return;
  const x=event.clientX-$("timeline").getBoundingClientRect().left;
  const fraction=Math.min(1,Math.max(0,(x-graph.xL)/(graph.xR-graph.xL)));
  setCursor((graph.start+fraction*(graph.end-graph.start))*hz);
}

function catalogOptions() {
  $("count").textContent=`${blocks.length} replayable blocks · ${blocksByRun.size} runs with a pose cache · ${runs.length} indexed folders`;
  options("example",[["","Browse by date"],...examples.map((value,i)=>[i,value[0]])]);
  options("day",[...new Set(runs.map(row=>row.day))].map(day=>[day,displayDate(day)]),$("day").value);
}

function updateReplayCatalog(next) {
  const run=$("run").value, trial=$("browse-trial").value, key=$("block").value;
  ({blocks,examples,runs,atlas,index}=next);
  groupBlocks();
  catalogOptions();
  runOptions($("day").value,run);
  blockOptions($("run").value,key,trial);
  document.dispatchEvent(new Event("replaycatalogchange"));
}

catalogOptions();
for (const button of document.querySelectorAll("[data-dialog]")) {
  button.addEventListener("click",()=>{
    stop();
    if (button.dataset.dialog==="recordings") {
      $("example").value="";
      if (block) selectBrowserItem(block);
    }
    $(button.dataset.dialog).showModal();
  });
}
$("example").addEventListener("change",()=>{
  if ($("example").value==="") return;
  openExample(examples[+$("example").value]);
  $("recordings").close();
});
$("day").addEventListener("change",()=>{
  $("example").value="";
  runOptions($("day").value);
  blockOptions($("run").value);
});
$("run").addEventListener("change",()=>{
  $("example").value="";
  blockOptions($("run").value);
});
$("browse-trial").addEventListener("change",()=>blockOptions($("run").value,undefined,$("browse-trial").value));
$("block").addEventListener("change",()=>{
  $("example").value="";
  refreshBrowser();
});
$("browse-open").addEventListener("click",()=>openBrowserItem(blocks.find(row=>row.key===$("block").value)));
$("browse-open-trial").addEventListener("click",()=>{
  const selected=blocks.find(row=>row.key===$("block").value);
  if (!selected) return;
  openBrowserItem(blocksByRun.get(selected.run).find(row=>row.trial===selected.trial),"trial",0);
});
$("browse-export").addEventListener("click",exportTrial);
$("focal").addEventListener("change",()=>{
  const previous=focus;
  focus=+$("focal").value;
  updatePeerChoices(focus===peer ? previous : peer);
  updatePair();
});
$("peer").addEventListener("change",()=>{peer=+$("peer").value;updatePair();});
for (const id of ["copy","compare"]) $(id).addEventListener("change",updatePair);
$("measure").addEventListener("change",()=>{
  if (!block) return;
  setLegends($("compare").value);
  drawTimeline();
  refreshReadout();
});
for (const id of ["arena-mode","rings"]) $(id).addEventListener("change",()=>{
  if (!block) return;
  arenaFrame=null;
  drawArena();
  refreshReadout();
});
$("zoom").addEventListener("click",()=>{
  if (!block) return;
  zoomed=!zoomed;
  if (zoomed) $("arena-mode").value="focal";
  $("zoom").textContent=zoomed ? "Fit both cubes" : "Close-up";
  $("zoom").setAttribute("aria-pressed",String(zoomed));
  cameraTick=cursor;
  arenaFrame=null;
  drawArena();
  refreshReadout();
});
$("range").addEventListener("click",()=>{wholeWindow=!wholeWindow;setCursor(cursor,true);});
$("closest").addEventListener("click",()=>{
  let best=Infinity, tick=0;
  recording.forEach(({gap},i)=>{if (gap<best) {best=gap;tick=i;}});
  setCursor(tick,true);
  $("pair-options").close();
});
$("play").addEventListener("click",()=>{if (block) play();});
$("back").addEventListener("click",()=>{
  if (replayVisible()) {stop();seekReplayTick(replayTransportTick()-hz);}
  else setCursor(cursor-hz);
});
$("forward").addEventListener("click",()=>{
  if (replayVisible()) {stop();seekReplayTick(replayTransportTick()+hz);}
  else setCursor(cursor+hz);
});
$("slider").addEventListener("input",()=>{
  if (replayVisible()) {stop();seekReplayTick(+$("slider").value);}
  else setCursor(+$("slider").value);
});
$("download").addEventListener("click",downloadPair);
$("tracker-rows").addEventListener("toggle",()=>{
  if (block && $("tracker-rows").open) refreshTable();
});
$("timeline").addEventListener("pointerdown",event=>{
  stop();
  $("timeline").setPointerCapture(event.pointerId);
  scrub(event);
});
$("timeline").addEventListener("pointermove",event=>{
  if ($("timeline").hasPointerCapture(event.pointerId)) scrub(event);
});
$("timeline").addEventListener("keydown",event=>{
  if (event.key!=="ArrowLeft" && event.key!=="ArrowRight") return;
  event.preventDefault();
  stop();
  setCursor(cursor+(event.key==="ArrowLeft" ? -1 : 1)*(event.shiftKey ? hz : 1));
});
new ResizeObserver(()=>{if(block) {drawArena();drawTimeline();}}).observe($("arena").parentNode);
new ResizeObserver(()=>{if(block) drawTimeline();}).observe($("timeline").parentNode);

document.addEventListener("DOMContentLoaded",()=>{
  if (openReplayBookmark()) return;
  if (examples.length) {
    $("example").value="0";
    openExample(examples[0]);
  } else if (blocks.length) {
    runOptions(blocks[0].day,blocks[0].run);
    blockOptions(blocks[0].run,blocks[0].key);
    chooseBlock(blocks[0].key);
  } else loading("Drop a MATREX run folder here or choose Import folder.");
});
window.addEventListener("hashchange",openReplayBookmark);
