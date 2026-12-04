"use strict";

const replayPath=document.getElementById("replay-canvas");
const replayLegend=$("replay-legend");
const replayWorkspace=$("playback-workspace");
const replayTransport=$("replay-transport");
const replayBlockStrip=$("replay-blocks");
const replayBlockSlider=$("replay-block-slider");
const replayCopies=$("replay-copies");
replayCopies.checked=replayCopies.defaultChecked;
const replayColors=["#49d8be","#ffd166","#79aaff","#ef87bf","#be9afa","#a1df67","#ff8877","#45cae7",
  "#ffe9a1","#58ba88","#cc7bdf","#acd8ff","#faad86","#bdd565","#dad0ff","#95dfd1"];
const nominalLocustLength=4;
// The body runs from head to abdomen tip along one unit of length.
const locustBody=new Path2D("M 0 -.5 C .1 -.5 .15 -.42 .135 -.32 C .18 -.25 .16 -.16 .162 -.09 C .17 .08 .113 .34 0 .5 C -.113 .34 -.17 .08 -.162 -.09 C -.16 -.16 -.18 -.25 -.135 -.32 C -.15 -.42 -.1 -.5 0 -.5 Z");
const locustLegs=[-1,0,1].map(swing=>{
  const path=new Path2D();
  for (const side of [-1,1]) {
    const stride=.11*swing*side;
    path.moveTo(side*.064,-.454);path.quadraticCurveTo(side*.11,-.59,side*.204,-.67);
    path.moveTo(side*.103,-.31);path.lineTo(side*.229,-.344);path.lineTo(side*.31,-.42+stride);
    path.moveTo(side*.135,-.19);path.lineTo(side*.267,-.202);path.lineTo(side*.335,-.108-stride);
    path.moveTo(side*.092,.122);path.lineTo(side*.292,-.002+stride);path.lineTo(side*.36,.32+stride);
  }
  return path;
});
const replayButtons=replayColors.map((color,i)=>{
  const button=document.createElement("button"), dot=document.createElement("i");
  button.type="button";button.setAttribute("aria-pressed","false");
  dot.style.backgroundColor=color;button.append(dot,"VR"+(i+1));
  replayLegend.append(button);
  button.addEventListener("click",()=>focusReplayAnimal(i));
  return button;
});
const replayCoordinates=$("replay-coordinates");
const replayCoordinateKey="kannadi.replay.coordinates";
let replayCoordinatePreference=replayCoordinates.value;
try {
  const saved=localStorage.getItem(replayCoordinateKey);
  if ([...replayCoordinates.options].some(option=>option.value===saved)) replayCoordinatePreference=saved;
} catch { /* Replay can run without browser storage. */ }
let replayTracks, replayBodyLengths, replayCamera, replayProjection, replayHighlight=-1;
let replayFocusRun, replayFollowing=false, replayHits=[], replayLabels=[];
let replayAnimation=0, replaySession=0, replayPending, replayGesture;
let replayMarkerScope="", replayMarkerButtons=new Map(), replayCurrentMarker, replayShortestSegment=1;
let trialTrailCache, trialTrail, trialTrailRequest=0;
let replaySwarm;
let previewSwarm;
const noTrailShift=[0,0];

function updateReplayFocus() {
  const status=$("replay-focus-status");
  status.hidden=replayHighlight<0;
  status.textContent=replayHighlight<0 ? "" :
    `${rigName(replayHighlight+1)} · ${replayFollowing ? "Following" : "Highlighted"}`;
  replayButtons.forEach((button,i)=>button.setAttribute("aria-pressed",String(i===replayHighlight)));
}

function focusReplayAnimal(i) {
  if (!block) return;
  replayHighlight=i;
  replayFollowing=i>=0;
  if (replayFollowing) {
    $("replay-swarm").checked=true;
    if (replayCamera) replayCamera.manual=false;
  }
  updateReplayFocus();
  if ($("replay-swarm").checked && hasSwarmFrames(block)) loadReplaySwarm();
  drawGlobalReplay();
}

function stopFollowingReplayAnimal() {
  if (!replayFollowing) return;
  replayFollowing=false;
  updateReplayFocus();
}

function replayVisible() {
  return !$("global-replay").hidden;
}

function replayRun() {
  return blocksByRun.get(block.run);
}

function replayEntries() {
  switch ($("replay-span").value) {
    case "run": return replayRun();
    case "trial": return replayRun().filter(item=>item.trial===block.trial);
    default: return [block];
  }
}

function replayStart(item) {
  return Math.round(item.start*hz);
}

function replayZero(entries=replayEntries(),span=$("replay-span").value) {
  return span==="run" ? 0 : replayStart(entries[0]);
}

function replayTransportTick() {
  return replayStart(block)+cursor-replayZero();
}

function replayLastTick(entries=replayEntries(),zero=replayZero(entries)) {
  const last=entries.at(-1);
  return replayStart(last)+last.n-1-zero;
}

function updateReplayMarkerLayout() {
  const width=replayBlockStrip.clientWidth;
  const gaps=Math.max(0,replayMarkerButtons.size-1)*2;
  replayBlockStrip.toggleAttribute("data-crowded",(width-gaps)*replayShortestSegment<75);
}

function syncReplayMarkers(span,entries,zero,lastTick) {
  const scope=span+":"+entries[0].key+":"+entries.at(-1).key;
  if (scope!==replayMarkerScope) {
    replayMarkerScope=scope;
    replayMarkerButtons=new Map();
    replayCurrentMarker=null;
    replayShortestSegment=1;
    const ticks=[], buttons=[];
    for (const [i,item] of entries.entries()) {
      if (span==="block") break;
      const start=replayStart(item)-zero;
      const next=entries[i+1];
      const duration=Math.max(1,next ? replayStart(next)-replayStart(item) : lastTick+1-start);
      const tick=document.createElement("i");
      tick.style.left=100*start/Math.max(1,lastTick)+"%";
      ticks.push(tick);

      const button=document.createElement("button");
      button.type="button";
      button.textContent=replayBlockLabel(item);
      const stimulus=document.createElement("span");
      stimulus.textContent=stimulusLabel(item);
      button.title=[button.textContent,stimulus.textContent,"Step "+item.step,phaseLabel(item.phase),elapsed(start/hz)].join(" · ");
      button.append(stimulus);
      button.setAttribute("aria-label",button.title);
      button.style.setProperty("--block-length",duration);
      button.addEventListener("click",()=>{
        stop();
        seekReplayTick(start,item);
      });
      buttons.push(button);
      replayMarkerButtons.set(item.key,button);
      replayShortestSegment=Math.min(replayShortestSegment,duration/(lastTick+1));
    }
    // Keep an active keyboard anchor when the timeline scope is unchanged.
    replayBlockStrip.replaceChildren(...buttons);
    $("replay-boundaries").replaceChildren(...ticks);
    $("replay-markers").hidden=span==="block";
    updateReplayMarkerLayout();
  }
  const current=replayMarkerButtons.get(block.key);
  if (current!==replayCurrentMarker) {
    replayCurrentMarker?.removeAttribute("aria-current");
    current?.setAttribute("aria-current","true");
    replayCurrentMarker=current;
    if (current && replayBlockStrip.hasAttribute("data-crowded")) {
      const left=current.offsetLeft, right=left+current.offsetWidth;
      if (left<replayBlockStrip.scrollLeft) replayBlockStrip.scrollLeft=left;
      if (right>replayBlockStrip.scrollLeft+replayBlockStrip.clientWidth) {
        replayBlockStrip.scrollLeft=right-replayBlockStrip.clientWidth;
      }
    }
  }
}

function syncReplayTransport() {
  const span=$("replay-span").value;
  const entries=replayEntries();
  const zero=replayZero(entries,span), lastTick=replayLastTick(entries,zero), absolute=replayStart(block)+cursor;
  const slider=$("slider"), total=absolute-zero, label=replayBlockLabel(block)+" · "+block.condition;
  slider.max=lastTick;
  slider.value=total;
  slider.setAttribute("aria-label","Elapsed time from "+span+" start");
  slider.setAttribute("aria-valuetext",elapsed(total/hz)+" · "+label);
  $("play").disabled=lastTick<1;
  $("tick").textContent=elapsed(total/hz);
  $("duration").textContent=" / "+elapsed((lastTick+1)/hz,0)+(span==="block" ? "" : " "+span);
  const current=$("replay-current-block");
  current.hidden=false;
  if (current.textContent!==label) current.textContent=label;
  syncReplayMarkers(span,entries,zero,lastTick);

  const localTime=elapsed(cursor/hz);
  replayBlockSlider.max=block.n-1;
  replayBlockSlider.value=cursor;
  replayBlockSlider.disabled=block.n<2;
  replayBlockSlider.setAttribute("aria-valuetext",`${localTime} · ${label}`);
  $("replay-block-time").textContent=localTime+" / "+elapsed(block.n/hz,0);
  $("replay-block-scrubber").hidden=false;
}

function replayBlockLabel(item) {
  return "B"+String(item.block).padStart(2,"0");
}

function replayBlockAt(tick,entries=replayEntries(),zero=replayZero(entries)) {
  const time=tick+zero;
  return entries.findLast(item=>replayStart(item)<=time) ?? entries[0];
}

async function seekReplayTick(tick,target) {
  if (!block) return;
  const entries=replayEntries(), zero=replayZero(entries);
  const elapsedTick=Math.max(0,Math.min(replayLastTick(entries,zero),Math.round(tick)));
  const next=target ?? replayBlockAt(elapsedTick,entries,zero);
  return seekReplayBlock(next,elapsedTick+zero-replayStart(next));
}

async function seekReplayBlock(next,tick) {
  const local=Math.max(0,Math.min(next.n-1,tick));
  if (next.key===block.key) {
    if (replayPending) {
      ++request;
      replayPending=null;
      $("block").value=block.key;
      loading("");
    }
    setCursor(local);
    return;
  }
  if (replayPending?.key===next.key && replayPending.request===request) {
    replayPending.preset.second=local/hz;
    return replayPending.promise;
  }
  const pending={key:next.key,preset:{second:local/hz,keepCamera:true}};
  replayPending=pending;
  $("block").value=next.key;
  pending.promise=chooseBlock(next.key,pending.preset);
  pending.request=request;
  await pending.promise;
  if (replayPending===pending) replayPending=null;
}

function stopGlobalPlayback() {
  replaySession++;
  cancelAnimationFrame(replayAnimation);
  replayAnimation=0;
}

function playGlobalReplay() {
  if (replayAnimation) {stop();return;}
  if (!replayPending) startGlobalPlayback();
}

function startGlobalPlayback() {
  if (replayTransportTick()>=replayLastTick()) {
    seekReplayTick(0).then(()=>{
      if (replayVisible() && replayTransportTick()<replayLastTick()) startGlobalPlayback();
    });
    return;
  }
  const token=++replaySession;
  const start=replayTransportTick(), startTime=performance.now();
  const speed=+$("playback-speed").value;
  $("play").textContent="Pause";
  function frame(now) {
    if (token!==replaySession || !replayVisible()) return;
    const time=Math.min(replayLastTick(),start+Math.max(0,now-startTime)*hz*speed/1000);
    const item=replayBlockAt(Math.floor(time));
    if(item.key!==block.key) {
      // The load stops this animation. Resume only if the user has not
      // started another seek or paused while the next block was loading.
      const decoded=seekReplayTick(Math.floor(time)), after=replaySession;
      decoded.then(()=>{
        if (after===replaySession && replayVisible() && block.key===item.key) startGlobalPlayback();
      });
      return;
    }
    const local=time+replayZero()-replayStart(block);
    if(cursor!==Math.min(block.n-1,Math.floor(local))) setCursor(Math.floor(local));
    if(time>=replayLastTick()) {stop();return;}
    drawGlobalReplay(local);
    replayAnimation=requestAnimationFrame(frame);
  }
  replayAnimation=requestAnimationFrame(frame);
}

function buildReplayTracks(item,raw,live=false) {
  const bounds=item.boundary;
  return Array.from({length:16},(_,i)=>{
    let previous=null;
    return Array.from({length:item.n},(_,t)=>{
      const sample=recordedPose(item,raw,t,i+1);
      if(!sample || !sample.p.every(finite)) return null;
      const [x,z]=sample.p;
      const dx=previous ? x-previous.x : 0, dz=previous ? z-previous.z : 0;
      const u=bounds ? shortest(dx,bounds[0]) : dx, v=bounds ? shortest(dz,bounds[1]) : dz;
      const adjacent=previous?.t===t-1 && previous.fresh && sample.fresh;
      const step=Math.hypot(u,v), linked=adjacent && step<=100/hz;
      const walking=live && Boolean(movement(t,i+1,sample));
      const source={x,z,u:previous?previous.u+u:x,v:previous?previous.v+v:z,
        fresh:sample.fresh,t,time:sample.time,yaw:sample.logged[2], linked, walking,
        travel:(previous?.travel ?? 0)+(linked && walking ? step : 0),
        rawLinked:adjacent && Math.hypot(dx,dz)<=100/hz,
        eligible:live && (!item.walkingOnly || walking)};
      previous=source;
      return source;
    });
  });
}

function replayBodyLength(item,rig) {
  return [item.animalLengthsCm?.[rig],item.animalLengthCm].find(value=>finite(value) && value>0) ?? nominalLocustLength;
}

function prepareGlobalReplay(keepCamera=false) {
  const bounds=block.boundary;
  trialTrail=null;
  replayTracks=buildReplayTracks(block,data.raw,true);
  replayBodyLengths=replayTracks.map((_,i)=>replayBodyLength(block,i+1));
  replayCoordinates.disabled=!bounds;
  replayCoordinates.value=bounds ? replayCoordinatePreference : "recorded";
  if (replayFocusRun!==block.run || !block.rigs.includes(replayHighlight+1)) {
    replayHighlight=-1;
    replayFollowing=false;
  }
  replayFocusRun=block.run;
  replayButtons.forEach((button,i)=>{button.disabled=!block.rigs.includes(i+1);});
  updateReplayFocus();
  replayCopies.disabled=!hasReplayAvatars(block) || !block.offsets?.some(([x,z])=>x!==0 || z!==0);
  updateSwarmHeading();
  prepareSwarmControls();
  $("replay-span").disabled=replayRun().length<2;
  if ($("replay-span").disabled) $("replay-span").value="block";
  if (!keepCamera || !replayCamera) replayCamera=replayFit(true);
  replayProjection=null;
  const note=[];
  note.push(bounds ? `${fmt(bounds[0],0)} × ${fmt(bounds[1],0)} cm periodic arena` : "Recorded X/Z coordinates");
  if (!replayCopies.disabled) note.push("Outlined locusts are reconstructed avatar copies");
  else if (!block.offsets && block.mode!=="Swarm") note.push("Avatar offsets unavailable");
  if (hasSwarmFrames(block)) note.push("Recorded swarm available");
  else if (block.generated>0 && block.swarmArchived) note.push(replayCatalog.offline ? "Archived swarm frames unavailable in this block" :
    "Archived swarm frames are missing from this local replay. Import the original run folder.");
  else if (block.mode==="Swarm" || block.generated>0) note.push("Recorded swarm positions unavailable");
  note.push("5 Hz pose samples");
  const length=fmt(replayBodyLength(block,0),1).replace(/\.0$/,"");
  note.push(block.animalLengthsCm ? `Measured lengths where available · ${length} cm fallback` :
    `${length} cm ${block.animalLengthCm>0 ? "configured" : "nominal"} body length`);
  $("replay-status").textContent=note.join(" · ");
  updateTrialTrails();
}

const swarmChannels=item=>item.swarmChannels ?? Object.keys(item.swarmStreams ?? {});
const hasSwarmFrames=item=>Boolean(item && (item.swarmId || swarmChannels(item).length));
const hasReplayAvatars=item=>!item.blank && ["Mixed","Mirror"].includes(item.mode);
const pendingSwarm=new Map();

function replaySwarmChannel(item=block) {
  const channels=swarmChannels(item), focal=rigName(replayHighlight+1);
  if (channels.includes(focal)) return focal;
  if (channels.includes("Shared")) return "Shared";
  if (replayHighlight>=0 && channels.some(channel=>/^VR\d+$/.test(channel))) return null;
  return channels[0] ?? "Recorded";
}

function fetchSwarmFrames(item,channel,every=1) {
  const id=item.swarmStreams?.[channel] ?? (!item.swarmStreams ? item.swarmId : null);
  const key=id ?? item.key+"/"+channel+"/"+every;
  if (!pendingSwarm.has(key)) {
    let request;
    if (item.swarmChannels?.includes(channel)) {
      const dataset=location.pathname.split("/")[2];
      request=fetch(`/api/swarm/${dataset}/${item.key}/${channel}/${every}`).then(async response=>{
        const data=await response.json();
        if (!response.ok) throw new Error(data.message);
        return data;
      });
    } else if (id) {
      request=loadRecordingChunk(id).then(bytes=>JSON.parse(new TextDecoder().decode(bytes)));
    } else {
      return Promise.resolve([]);
    }
    pendingSwarm.set(key,request.finally(()=>pendingSwarm.delete(key)));
  }
  return pendingSwarm.get(key);
}

function prepareSwarmControls() {
  const item=block, recorded=hasSwarmFrames(item);
  const showRecorded=recorded || item.generated>0;
  const showAvatars=hasReplayAvatars(item);
  replaySwarm=null;
  previewSwarm=null;
  $("replay-stimulus").hidden=!showRecorded && !showAvatars;
  $("replay-swarm-label").hidden=!showRecorded;
  $("replay-fit-swarm").hidden=!recorded && !item.swarmPreview;
  $("replay-copies-label").hidden=!showAvatars;
  $("replay-swarm").disabled=!recorded;
  $("replay-preview-label").hidden=!item.swarmPreview || recorded;
  $("replay-stimulus-note").textContent=recorded ? "Recorded frames" :
    item.generated>0 ? "Original swarm frames unavailable" : replayAvatarNote(item);
  if ($("replay-swarm").checked && recorded) loadReplaySwarm();
}

function replayAvatarNote(item) {
  if (!item.offsets) return "Kannadi positions unavailable.";
  if (replayCopies.disabled) return "Peer bodies overlap their recorded centers.";
  return replayCopies.checked ? "Outlined locusts are Kannadi avatars." : "Kannadi avatars hidden.";
}

function updateSwarmHeading() {
  const badge=$("swarm-heading"), checkbox=$("replay-swarm-heading"), flow=block?.swarmFlow;
  checkbox.disabled=!flow;
  badge.hidden=!flow || !checkbox.checked;
  if (!flow) return;
  badge.querySelector("i").style.transform=`rotate(${flow.mu}deg)`;
  $("swarm-heading-label").textContent=`Configured swarm · μ ${fmt(flow.mu,1).replace(/\.0$/,"")}° · ${fmt(flow.speed,2).replace(/\.?0+$/,"")} cm/s`;
}

async function loadReplaySwarm() {
  const item=block;
  if (!hasSwarmFrames(item)) return;
  const channel=replaySwarmChannel(item);
  const note=$("replay-stimulus-note");
  if (!channel) {
    replaySwarm=null;
    note.textContent=`No recorded swarm for ${rigName(replayHighlight+1)}.`;
    return;
  }
  const id=item.swarmStreams?.[channel] ?? item.swarmId ?? item.key+"/"+channel;
  if (replaySwarm?.id===id) return;
  const selected=replaySwarm={key:item.key,id,channel,frames:new Map()};
  note.textContent=`Loading recorded swarm${channel==="Recorded" ? "" : ` · ${channel}`}…`;
  try {
    const frames=await fetchSwarmFrames(item,channel);
    if (replaySwarm!==selected) return;
    selected.frames=new Map(frames);
    note.textContent=frames.length ? `Recorded frames${channel==="Recorded" ? "" : ` · ${channel}`}` :
      "No recorded swarm frames in this block and view.";
    drawGlobalReplay();
  } catch (error) {
    if (replaySwarm!==selected) return;
    replaySwarm=null;
    note.textContent=error.message;
  }
}

function modeledSwarm(time) {
  if (hasSwarmFrames(block) || !block.swarmPreview || !$("replay-preview").checked) return null;
  const config=block.swarmPreview;
  const track=replayTracks[replayHighlight>=0 ? replayHighlight : block.rigs[0]-1] ?? [];
  const center=track.find(point=>point?.fresh) ?? track.find(Boolean);
  if ((config.relative || config.follow) && !center) return null;
  if (!previewSwarm) {
    let seed=[...block.key].reduce((value,char)=>Math.imul(value^char.charCodeAt(0),16777619)>>>0,2166136261);
    const random=()=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return (seed+.5)/4294967296;};
    const mu=block.swarmFlow.mu*Math.PI/180;
    const a=1+Math.sqrt(1+4*config.kappa**2), b=(a-Math.sqrt(2*a))/(2*config.kappa);
    const r=(1+b*b)/(2*b);
    function bearing() {
      if (config.kappa<1e-4) return mu+random()*Math.PI*2;
      if (config.kappa>1e5) return mu;
      for (let attempt=0;attempt<64;attempt++) {
        const z=Math.cos(Math.PI*random()), f=(1+r*z)/(r+z);
        const c=config.kappa*(r-f), u=random();
        if (u<c*(2-c) || Math.log(c/u)+1>=c)
          return mu+(random()<.5?-1:1)*Math.acos(Math.max(-1,Math.min(1,f)));
      }
      return mu;
    }
    previewSwarm=Array.from({length:Math.min(config.count,500)},()=>{
      const angle=bearing(), speed=block.swarmFlow.speed;
      return [(random()-.5)*config.span,(random()-.5)*config.span,Math.sin(angle)*speed,Math.cos(angle)*speed];
    });
  }
  const live=config.follow ? replayPosition(track,time) ?? center : null;
  const boundsCenter=live ? [live.x,live.z] : config.relative ? [center.x,center.z] : config.center;
  const spawn=config.relative ? [center.x+config.center[0],center.z+config.center[1]] : config.center;
  return previewSwarm.flatMap(([x,z,vx,vz])=>[spawn[0]+x+vx*time/hz,spawn[1]+z+vz*time/hz]
    .map((value,axis)=>config.boundary ? boundsCenter[axis]+middle(value-boundsCenter[axis],config.boundary[axis]) : value));
}

function fitSwarmView() {
  if (!block) return;
  const points=($("replay-swarm").checked ? replaySwarm?.frames.get(cursor) : null) ?? modeledSwarm(cursor);
  if (!points?.length) {
    $("replay-stimulus-note").textContent="Enable a swarm layer with positions at this time.";
    return;
  }
  stopFollowingReplayAnimal();
  const [offsetX,offsetZ]=replaySwarmOffset(cursor);
  let left=Infinity, right=-Infinity, bottom=Infinity, top=-Infinity;
  for (let i=0;i<points.length;i+=2) {
    left=Math.min(left,points[i]);right=Math.max(right,points[i]);
    bottom=Math.min(bottom,points[i+1]);top=Math.max(top,points[i+1]);
  }
  replayCamera={x:(left+right)/2+offsetX,z:(bottom+top)/2+offsetZ,width:Math.max(25,(right-left)*1.24),
    height:Math.max(25,(top-bottom)*1.24),zoom:1,manual:true};
  drawGlobalReplay();
}

function replayTiled() {
  return !!block.boundary && replayCoordinates.value==="tiled";
}

function replayPlotPosition(point,i) {
  if (replayCoordinates.value==="recorded") return [point.x,point.z];
  const [x,z]=trialTrail?.shifts[i] ?? noTrailShift;
  return [point.u+x,point.v+z];
}

function replaySwarmOffset(time) {
  if (replayCoordinates.value!=="unwrapped" || replayHighlight<0) return noTrailShift;
  const point=replayTracks[replayHighlight][Math.floor(time)];
  if (!point) return noTrailShift;
  const [x,z]=replayPlotPosition(point,replayHighlight);
  return [x-point.x,z-point.z];
}

function followReplayPosition(time) {
  if (!replayFollowing) return;
  const point=replayPosition(replayTracks[replayHighlight],time);
  if (!point?.fresh) return;
  const [x,z]=replayPlotPosition(point,replayHighlight);
  replayCamera.x=replayTiled() ? middle(x,block.boundary[0]) : x;
  replayCamera.z=replayTiled() ? middle(z,block.boundary[1]) : z;
}

function replayFit(whole=false) {
  const bounds=block.boundary;
  if(replayTiled()) return {x:0,z:0,width:bounds[0]*1.30,height:bounds[1]*1.30,zoom:1};
  const history=$("replay-history").value;
  whole ||=history==="all" || history==="trial";
  const first=whole?0:Math.max(0,cursor-(+history || 12)*hz);
  const last=whole?block.n-1:Math.min(block.n-1,cursor+18*hz);
  let loX=Infinity,hiX=-Infinity,loZ=Infinity,hiZ=-Infinity;
  function include(x,z) {
    loX=Math.min(loX,x);hiX=Math.max(hiX,x);loZ=Math.min(loZ,z);hiZ=Math.max(hiZ,z);
  }
  for (const [i,track] of replayTracks.entries()) for(let t=first;t<=last;t++) {
    const p=track[t];
    if(!p?.fresh) continue;
    include(...replayPlotPosition(p,i));
  }
  if (!finite(loX)) for (const [i,track] of replayTracks.entries()) for (let t=first;t<=last;t++) {
    const p=track[t];
    if (p) include(...replayPlotPosition(p,i));
  }
  if (trialTrail?.bounds && finite(trialTrail.bounds[0])) {
    const [left,bottom,right,top]=trialTrail.bounds;
    include(left,bottom);include(right,top);
  }
  if(!finite(loX)) return {x:0,z:0,width:100,height:100,zoom:1};
  return {x:(loX+hiX)/2,z:(loZ+hiZ)/2,width:Math.max(25,(hiX-loX)*1.24),
    height:Math.max(25,(hiZ-loZ)*1.24),zoom:1};
}

function joinTrialTrack(previous,entry,i,raw) {
  const a=previous?.tracks[i].at(-1), b=entry.tracks[i][0];
  if (!a?.fresh || !b?.fresh) return null;
  const before=previous.item, after=entry.item;
  const dt=b.time-a.time;
  if (before.worldUnitsPerMetre!==after.worldUnitsPerMetre ||
      String(before.boundary)!==String(after.boundary) ||
      replayStart(before)+before.n!==replayStart(after) || dt<=0 || dt>1.5/hz) return null;
  const box=raw ? null : after.boundary;
  const dx=box ? shortest(b.x-a.x,box[0]) : b.x-a.x;
  const dz=box ? shortest(b.z-a.z,box[1]) : b.z-a.z;
  if (Math.hypot(dx,dz)>100/hz) return null;
  if (raw) return {x:a.x,z:a.z,dx,dz,shift:noTrailShift};
  const [offsetX,offsetZ]=previous.shifts[i];
  const x=a.u+offsetX, z=a.v+offsetZ;
  return {x,z,dx,dz,shift:[x+dx-b.u,z+dz-b.v]};
}

function buildTrialTrail(entries,mode) {
  const groups=new Map();
  const raw=mode==="recorded";
  const bounds=[Infinity,Infinity,-Infinity,-Infinity];
  function extendBounds(x,z,dx,dz) {
    bounds[0]=Math.min(bounds[0],x,x+dx);bounds[1]=Math.min(bounds[1],z,z+dz);
    bounds[2]=Math.max(bounds[2],x,x+dx);bounds[3]=Math.max(bounds[3],z,z+dz);
  }
  function addSegment(path,box,x,z,dx,dz) {
    if (!box) {
      path.moveTo(x,z);path.lineTo(x+dx,z+dz);
      extendBounds(x,z,dx,dz);
      return;
    }
    const [w,h]=box;
    x=middle(x,w);z=middle(z,h);
    for (const dxTile of [-w,0,w]) for (const dzTile of [-h,0,h]) {
      const xx=x+dxTile, zz=z+dzTile;
      if (Math.min(xx,xx+dx)>.67*w || Math.max(xx,xx+dx)<-.67*w ||
          Math.min(zz,zz+dz)>.67*h || Math.max(zz,zz+dz)<-.67*h) continue;
      path.moveTo(xx,zz);path.lineTo(xx+dx,zz+dz);
      extendBounds(xx,zz,dx,dz);
    }
  }
  let previous;
  for (const [index,entry] of entries.entries()) {
    if (!entry) {previous=null;continue;}
    const box=mode==="tiled" ? entry.item.boundary : null;
    const key=String(box), current=index===entries.length-1;
    if (!groups.has(key)) groups.set(key,{box,paths:Array.from({length:16},()=>new Path2D())});
    const paths=groups.get(key).paths;
    const shifts=entry.tracks.map((track,i)=>{
      const path=paths[i], join=joinTrialTrack(previous,entry,i,raw);
      if (join) addSegment(path,box,join.x,join.z,join.dx,join.dz);
      const shift=join?.shift ?? noTrailShift;
      if (!current) for (let t=1;t<track.length;t++) {
        const b=track[t];
        const a=track[t-1];
        if (raw && b?.rawLinked) addSegment(path,null,a.x,a.z,b.x-a.x,b.z-a.z);
        if (!raw && b?.linked) addSegment(path,box,a.u+shift[0],a.v+shift[1],b.u-a.u,b.v-a.v);
      }
      return shift;
    });
    previous={...entry,shifts};
  }
  return {groups:[...groups.values()],bounds,shifts:previous.shifts};
}

async function updateTrialTrails() {
  const revision=++trialTrailRequest;
  trialTrail=null;
  const status=$("replay-history-status");
  status.hidden=true;
  if (!block || $("replay-history").value!=="trial") return;
  const active=block, mode=replayCoordinates.value;
  const key=active.run+"/"+active.trial;
  if (trialTrailCache?.key!==key) trialTrailCache={key,entries:new Map()};
  const cache=trialTrailCache.entries, current={item:active,tracks:replayTracks};
  cache.set(active.key,current);
  const entries=replayRun().filter(item=>item.trial===active.trial);
  const earlier=entries.slice(0,entries.indexOf(active));
  const history=[];
  status.hidden=false;
  status.textContent="Loading earlier blocks…";
  let missing=0;
  for (const item of earlier) {
    if (!cache.has(item.key)) {
      cache.set(item.key,decode(item).then(({raw})=>({item,tracks:buildReplayTracks(item,raw)}))
        .then(entry=>{cache.set(item.key,entry);return entry;})
        .catch(()=>{cache.delete(item.key);return null;}));
    }
    const stored=cache.get(item.key);
    const entry=stored instanceof Promise ? await stored : stored;
    if (revision!==trialTrailRequest) return;
    if (!entry) missing++;
    history.push(entry);
  }
  trialTrail=buildTrialTrail([...history,current],mode);
  status.textContent=missing ?
    `Trails unavailable for ${missing} earlier ${missing===1 ? "block" : "blocks"}.` :
    "Earlier tracks are faded. Avatar copies show the current block.";
  if (mode!=="tiled" && earlier.length && replayCamera?.zoom===1 && !replayCamera.manual) replayCamera=null;
  drawGlobalReplay();
}

function replayPosition(track,time) {
  const t=Math.floor(time), point=track[t], next=track[t+1];
  if (!point) return null;
  if ((!next?.linked && !next?.rawLinked) || time===t) return point;
  const mix=time-t;
  return {...point,
    u:next.linked ? point.u+(next.u-point.u)*mix : point.u,
    v:next.linked ? point.v+(next.v-point.v)*mix : point.v,
    x:next.rawLinked ? point.x+(next.x-point.x)*mix : point.x,
    z:next.rawLinked ? point.z+(next.z-point.z)*mix : point.z,
    yaw:next.linked && finite(point.yaw) && finite(next.yaw) ? point.yaw+shortest(next.yaw-point.yaw,360)*mix : point.yaw,
    travel:next.linked ? point.travel+(next.travel-point.travel)*mix : point.travel};
}

function drawGlobalReplay(time=cursor) {
  if (!block || !replayVisible() || !replayTracks) return;
  const {ctx,w,h}=canvas("replay-canvas");
  const visibleHeight=h-(replayTransport.offsetHeight ? replayTransport.offsetHeight+12 : 0);
  if (w<50 || visibleHeight<50) return;
  time=Math.max(0,Math.min(block.n-1,time));
  replayCamera ??=replayFit();
  followReplayPosition(time);
  const camera=replayCamera, box=block.boundary, tiled=replayTiled();
  const raw=replayCoordinates.value==="recorded";
  const scale=Math.min((w-36)/camera.width,(visibleHeight-30)/camera.height)*camera.zoom;
  const cx=w/2, cy=visibleHeight/2;
  const px=x=>cx+(x-camera.x)*scale, py=z=>cy-(z-camera.z)*scale;
  const minX=camera.x-w/(2*scale), maxX=camera.x+w/(2*scale);
  const minZ=camera.z-(h-cy)/scale, maxZ=camera.z+cy/scale;
  replayProjection={cx,cy,scale};
  replayHits=[];
  replayLabels=[];
  const step=[1,2,5,10,20,50,100,200,500,1000,2000,5000].find(x=>x*scale>=40) ?? 10000;
  for(let x=Math.ceil(minX/step)*step;x<maxX;x+=step) line(ctx,[px(x),0],[px(x),h],"#1b303b");
  for(let z=Math.ceil(minZ/step)*step;z<maxZ;z+=step) line(ctx,[0,py(z)],[w,py(z)],"#1b303b");
  if(box) {
    for(let x=(Math.ceil(minX/box[0]-.5)+.5)*box[0];x<maxX;x+=box[0]) line(ctx,[px(x),0],[px(x),h],"#526676",1,[4,5]);
    for(let z=(Math.ceil(minZ/box[1]-.5)+.5)*box[1];z<maxZ;z+=box[1]) line(ctx,[0,py(z)],[w,py(z)],"#526676",1,[4,5]);
  }
  const t=Math.floor(time), history=$("replay-history").value;
  const modeled=modeledSwarm(time);
  const swarm=($("replay-swarm").checked ? replaySwarm?.frames.get(t) : null) ?? modeled;
  if (!hasSwarmFrames(block) && block.generated>0) {
    const note=modeled ? "Config preview · simulated positions" : "Original swarm frames unavailable";
    if ($("replay-stimulus-note").textContent!==note) $("replay-stimulus-note").textContent=note;
  }
  if (swarm) {
    const [offsetX,offsetZ]=replaySwarmOffset(time);
    ctx.save();
    ctx.globalAlpha=.55;
    ctx.fillStyle=modeled ? "#e8c67d" : "#c8d6dd";
    ctx.beginPath();
    function agent(x,z) {
      const y=py(z);
      x=px(x);
      if (x<0 || x>w || y<0 || y>visibleHeight) return;
      ctx.moveTo(x+3,y);ctx.arc(x,y,3,0,Math.PI*2);
    }
    for (let i=0;i<swarm.length;i+=2) {
      if (tiled && replayHighlight>=0) eachImage(swarm[i],swarm[i+1],0,0,agent);
      else agent(swarm[i]+offsetX,swarm[i+1]+offsetZ);
    }
    ctx.fill();ctx.restore();
  }
  const first=history==="all" || history==="trial" ? 0 : Math.max(0,t-hz*Number(history));
  const cloneStart=Math.max(first,t-hz*4);
  const drawCopies=replayCopies.checked && !replayCopies.disabled;
  const copies=drawCopies ? block.offsets.filter(([x,z])=>x!==0 || z!==0) : [];
  const labels=[];
  const order=replayTracks.map((_,i)=>i).filter(i=>i!==replayHighlight);
  if (replayHighlight>=0) order.push(replayHighlight);

  function eachImage(x,z,dx,dz,draw,padding=0) {
    if (!tiled) {
      if (Math.max(x,x+dx)+padding<minX || Math.min(x,x+dx)-padding>maxX ||
          Math.max(z,z+dz)+padding<minZ || Math.min(z,z+dz)-padding>maxZ) return;
      draw(x,z,true);
      return;
    }
    x=middle(x,box[0]);z=middle(z,box[1]);
    // Repeat across just the adjacent bands of the recorded arena. Clip
    // individual layers below so the same crossing continues on both sides.
    for(let i=-1;i<=1;i++) for(let j=-1;j<=1;j++) {
      const xx=x+i*box[0],zz=z+j*box[1];
      if (Math.max(xx,xx+dx)+padding<Math.max(minX,-box[0]*.67) ||
          Math.min(xx,xx+dx)-padding>Math.min(maxX,box[0]*.67) ||
          Math.max(zz,zz+dz)+padding<Math.max(minZ,-box[1]*.67) ||
          Math.min(zz,zz+dz)-padding>Math.min(maxZ,box[1]*.67)) continue;
      draw(xx,zz,i===0 && j===0);
    }
  }

  function traces(track,offset,start,clone) {
    let a=track[start];
    for(let s=start+1;s<=t;s++) {
      const b=track[s];
      if(a && (raw ? b?.rawLinked : b?.linked) && (!clone || (a.eligible && b.eligible))) {
        const x=raw ? a.x : a.u, z=raw ? a.z : a.v;
        const dx=(raw ? b.x : b.u)-x, dz=(raw ? b.z : b.v)-z;
        eachImage(x+offset[0],z+offset[1],dx,dz,(x,z)=>{
          ctx.moveTo(px(x),py(z));ctx.lineTo(px(x+dx),py(z+dz));
        });
      }
      a=b;
    }
    const live=replayPosition(track,time);
    if (time>t && a && live?.fresh && (!clone || live.eligible)) {
      const x=raw ? a.x : a.u, z=raw ? a.z : a.v;
      const dx=(raw ? live.x : live.u)-x, dz=(raw ? live.z : live.v)-z;
      eachImage(x+offset[0],z+offset[1],dx,dz,(x,z)=>{
        ctx.moveTo(px(x),py(z));ctx.lineTo(px(x+dx),py(z+dz));
      });
    }
  }

  function marker(p,offset,hollow,i,edge) {
    const bodyCm=replayBodyLengths[i], length=bodyCm*scale;
    const yaw=finite(p.yaw) ? p.yaw*Math.PI/180 : 0;
    const sin=Math.sin(yaw), cos=Math.cos(yaw);
    const stride=p.walking ? Math.sin(2*Math.PI*p.travel/(.6*bodyCm)) : 0;
    const legs=locustLegs[stride<-.35 ? 0 : stride>.35 ? 2 : 1];
    eachImage((raw?p.x:p.u)+offset[0],(raw?p.z:p.v)+offset[1],0,0,(x,z,primary)=>{
      const screenX=px(x), screenY=py(z);
      ctx.save();
      ctx.transform(cos*length,sin*length,-sin*length,cos*length,screenX,screenY);
      ctx.lineWidth=hollow ? .035 : .055;
      ctx.lineCap="round";ctx.lineJoin="round";
      ctx.stroke(legs);
      if (hollow) ctx.stroke(locustBody); else ctx.fill(locustBody);
      ctx.restore();
      if (hollow || screenX<0 || screenX>w || screenY<0 || screenY>visibleHeight || (tiled && edge===primary)) return;
      replayHits.push({x:screenX,y:screenY,i,length,sin,cos});
      if (!edge && (replayHighlight===i || w>620)) labels.push({x:screenX,y:screenY,i,length,color:ctx.fillStyle});
    },bodyCm*.72);
  }

  if (trialTrail) {
    ctx.save();
    ctx.translate(px(0),py(0));ctx.scale(scale,-scale);
    for (const {box:historyBox,paths} of trialTrail.groups) {
      function strokeHistory(opacity) {
        for (const [i,path] of paths.entries()) {
          ctx.strokeStyle=replayColors[i];
          ctx.lineWidth=(replayHighlight===i ? 2.5 : 1.5)/scale;
          ctx.globalAlpha=opacity*(replayHighlight<0 ? .32 : replayHighlight===i ? .59 : .25);
          ctx.stroke(path);
        }
      }
      if (!historyBox) {strokeHistory(1);continue;}
      const [bx,bz]=historyBox;
      ctx.save();
      ctx.beginPath();ctx.rect(-bx*.67,-bz*.67,bx*1.34,bz*1.34);
      ctx.rect(-bx/2,-bz/2,bx,bz);ctx.clip("evenodd");
      strokeHistory(.38);
      ctx.restore();
      ctx.save();
      ctx.beginPath();ctx.rect(-bx/2,-bz/2,bx,bz);ctx.clip();
      strokeHistory(1);
      ctx.restore();
    }
    ctx.restore();
  }

  function addLayer(opacity,edge) {
    ctx.save();
    if(tiled) {
      const [bx,bz]=box, margin=edge?.67:.5;
      ctx.beginPath();ctx.rect(px(-bx*margin),py(bz*margin),2*bx*margin*scale,2*bz*margin*scale);
      if(edge) ctx.rect(px(-bx*.5),py(bz*.5),bx*scale,bz*scale);
      ctx.clip("evenodd");
    }
    // Draw the copies below the recorded animals, retaining source color.
    for (const isCopy of [true,false]) for(const i of order) {
      if(isCopy && !copies.length) continue;
      const color=replayColors[i], track=replayTracks[i], point=replayPosition(track,time);
      const focused=replayHighlight===i;
      const emphasis=replayHighlight<0 || focused ? 1 : .78;
      ctx.strokeStyle=color;ctx.fillStyle=color;
      const offsets=isCopy ? copies : [noTrailShift];
      const [shiftX,shiftZ]=raw ? noTrailShift : trialTrail?.shifts[i] ?? noTrailShift;
      ctx.lineWidth=isCopy ? 1.2 : focused ? 3.5 : 2;
      ctx.globalAlpha=opacity*emphasis*(isCopy ? (focused ? .05 : .28) : focused ? .97 : .78);
      ctx.beginPath();
      for(const [x,z] of offsets) traces(track,[x+shiftX,z+shiftZ],isCopy?cloneStart:first,isCopy);
      ctx.stroke();
      if(point && (!isCopy || point.eligible)) {
        const copyAlpha=focused ? .13 : .88;
        ctx.globalAlpha=opacity*emphasis*(isCopy ? copyAlpha*(point.fresh ? 1 : .25) : point.fresh ? 1 : .24);
        for(const [x,z] of offsets) marker(point,[x+shiftX,z+shiftZ],isCopy,i,edge);
      }
    }
    ctx.restore();
  }

  if(tiled) addLayer(.38,true);
  addLayer(1,false);
  const occupied=[];
  ctx.font="600 12px system-ui, sans-serif";
  for(const label of labels.sort((a,b)=>Number(b.i===replayHighlight)-Number(a.i===replayHighlight))) {
    const name=rigName(label.i+1), width=ctx.measureText(name).width;
    const gap=Math.min(24,Math.max(7,label.length*.38));
    const positions=[[gap,-gap],[gap,gap+9],[-width-gap,-gap],[-width-gap,gap+9],[0,-gap-12],[0,gap+21],
      [gap+11,-gap-9],[gap+11,gap+19],[-width-gap-11,-gap-9],[-width-gap-11,gap+19]];
    const box=positions.map(([dx,dy])=>({x:label.x+dx,y:label.y+dy,w:width}))
      .find(a=>a.x>4 && a.x+a.w<w-4 && a.y>12 && a.y<visibleHeight-6 &&
        occupied.every(b=>a.x+a.w+4<b.x || a.x>b.x+b.w+4 || Math.abs(a.y-b.y)>14));
    if(!box) continue;
    occupied.push(box);
    replayLabels.push({...box,i:label.i});
    const emphasis=replayHighlight<0 || replayHighlight===label.i ? 1 : .78;
    if(Math.hypot(box.x-label.x,box.y-label.y)>19) {
      ctx.globalAlpha=.48*emphasis;
      line(ctx,[label.x,label.y],[Math.max(box.x,Math.min(box.x+box.w,label.x)),box.y-4],label.color);
    }
    ctx.globalAlpha=emphasis;
    ctx.strokeStyle="#0b1c27";ctx.lineWidth=2.8;ctx.textAlign="left";
    ctx.strokeText(name,box.x,box.y);
    text(ctx,name,box.x,box.y,label.color);
  }
  ctx.globalAlpha=1;
  ctx.font="12px system-ui, sans-serif";
  ctx.fillStyle="#0b1c27";
  ctx.fillRect(10,visibleHeight-34,step*scale+16,27);
  line(ctx,[15,visibleHeight-12],[15+step*scale,visibleHeight-12],"#b8cbd1",1.5);
  text(ctx,step+" cm",15,visibleHeight-18,"#b8cbd1");
  text(ctx,"X →   Z ↑",w-15,visibleHeight-12,"#b8cbd1","right");
}

function zoomReplay(factor,point) {
  if (!replayCamera || !replayProjection) return;
  stopFollowingReplayAnimal();
  replayCamera.manual=true;
  const zoom=Math.max(.2,Math.min(16,replayCamera.zoom*factor));
  const applied=zoom/replayCamera.zoom;
  if(point) {
    const p=replayProjection, dx=(point[0]-p.cx)/p.scale, dz=(p.cy-point[1])/p.scale;
    replayCamera.x+=dx*(1-1/applied);replayCamera.z+=dz*(1-1/applied);
  }
  replayCamera.zoom=zoom;
  drawGlobalReplay();
}

function selectReplay() {
  stop();
  $("global-replay").hidden=false;
  $("replay-tab").setAttribute("aria-pressed","true");
  $("grid-tab").setAttribute("aria-pressed","false");
  $("pair-tab").setAttribute("aria-pressed","false");
  $("playback-speed").hidden=false;
  $("all-focals").hidden=true;
  $("pair-view").hidden=true;
  if(block) {prepareGlobalReplay();setCursor(cursor,true);}
}

function toggleReplayControls() {
  const hidden=replayWorkspace.classList.toggle("replay-controls-hidden");
  const settings=$("replay-settings"), button=$("replay-visibility");
  if (hidden) settings.open=false;
  settings.hidden=hidden;
  button.textContent=hidden ? "Show controls" : "Hide controls";
  button.setAttribute("aria-expanded",String(!hidden));
  drawGlobalReplay();
}

function syncReplayFullscreen() {
  const active=document.fullscreenElement===replayWorkspace || replayWorkspace.classList.contains("replay-expanded");
  const button=$("replay-fullscreen");
  button.textContent=active ? "Exit full screen" : "Full screen";
  button.setAttribute("aria-pressed",String(active));
}

async function toggleReplayFullscreen() {
  if (document.fullscreenElement===replayWorkspace) {
    await document.exitFullscreen();
  } else if (!replayWorkspace.classList.contains("replay-expanded")) {
    try {
      await replayWorkspace.requestFullscreen();
    } catch {
      replayWorkspace.classList.add("replay-expanded");
    }
  } else {
    replayWorkspace.classList.remove("replay-expanded");
  }
  syncReplayFullscreen();
}

$("replay-tab").addEventListener("click",selectReplay);
$("replay-visibility").addEventListener("click",toggleReplayControls);
$("replay-fullscreen").addEventListener("click",toggleReplayFullscreen);
document.addEventListener("fullscreenchange",syncReplayFullscreen);
document.addEventListener("keydown",event=>{
  if (event.key==="Escape" && replayWorkspace.classList.contains("replay-expanded")) {
    replayWorkspace.classList.remove("replay-expanded");
    syncReplayFullscreen();
  }
});
$("replay-span").addEventListener("change",()=>{stop();if(block)syncReplayTransport();});
replayBlockSlider.addEventListener("input",()=>{
  if (!block || !replayVisible()) return;
  stop();
  seekReplayBlock(block,+replayBlockSlider.value);
});
$("playback-speed").addEventListener("change",()=>{if(replayAnimation){stop();startGlobalPlayback();}});
for(const id of ["replay-history","replay-coordinates"]) $(id).addEventListener("change",()=>{
  if (id==="replay-coordinates" && !replayCoordinates.disabled) {
    replayCoordinatePreference=replayCoordinates.value;
    try { localStorage.setItem(replayCoordinateKey,replayCoordinatePreference); }
    catch { /* The current session still remembers the selection. */ }
  }
  if ($("replay-history").value==="trial" && $("replay-span").value==="block" && !$("replay-span").disabled) {
    $("replay-span").value="trial";
    if (block) syncReplayTransport();
  }
  replayCamera=null;
  updateTrialTrails();
  if (block && id==="replay-history") {
    const bookmark=new URLSearchParams(location.hash.slice(1));
    if ($("replay-history").value==="trial") bookmark.set("trail","trial");
    else bookmark.delete("trail");
    if ($("replay-span").value!=="block") bookmark.set("span",$("replay-span").value);
    history.replaceState(null,"","#"+bookmark.toString());
  }
  drawGlobalReplay();
});
$("replay-fit").addEventListener("click",()=>{stopFollowingReplayAnimal();replayCamera=null;drawGlobalReplay();});
replayCopies.addEventListener("change",()=>{
  if (block && hasReplayAvatars(block) && !hasSwarmFrames(block) && !(block.generated>0)) {
    $("replay-stimulus-note").textContent=replayAvatarNote(block);
  }
  drawGlobalReplay();
});
$("replay-preview").addEventListener("change",()=>drawGlobalReplay());
$("replay-fit-swarm").addEventListener("click",fitSwarmView);
$("replay-swarm-heading").addEventListener("change",updateSwarmHeading);
$("replay-swarm").addEventListener("change",()=>{
  if ($("replay-swarm").checked) loadReplaySwarm();
  drawGlobalReplay();
});
$("replay-in").addEventListener("click",()=>zoomReplay(1.3));
$("replay-out").addEventListener("click",()=>zoomReplay(1/1.3));

function replayPointerPosition(event) {
  const rect=replayPath.getBoundingClientRect();
  return [event.clientX-rect.left,event.clientY-rect.top];
}

function replayAnimalAt(event) {
  const [x,y]=replayPointerPosition(event), radius=event.pointerType==="touch" ? 16 : 10;
  let winner=-1, distance=Infinity;
  for (const hit of replayHits) {
    const dx=x-hit.x, dy=y-hit.y;
    const along=Math.max(-.5*hit.length,Math.min(.65*hit.length,dx*hit.sin-dy*hit.cos));
    const gap=(dx-along*hit.sin)**2+(dy+along*hit.cos)**2;
    if (gap<=Math.max(radius,.36*hit.length)**2 && gap<=distance) {distance=gap;winner=hit.i;}
  }
  if (winner>=0) return winner;
  return replayLabels.find(hit=>x>=hit.x-3 && x<=hit.x+hit.w+3 && y>=hit.y-12 && y<=hit.y+3)?.i ?? -1;
}

replayPath.addEventListener("wheel",event=>{
  if(!replayProjection) return;
  event.preventDefault();
  zoomReplay(Math.exp(-event.deltaY/500),replayPointerPosition(event));
},{passive:false});
replayPath.addEventListener("pointerdown",event=>{
  if (!replayProjection || event.button!==0 || !event.isPrimary) return;
  replayPath.setPointerCapture(event.pointerId);
  replayGesture={id:event.pointerId,x:event.clientX,y:event.clientY,dragged:false};
});
replayPath.addEventListener("pointermove",event=>{
  const gesture=replayGesture;
  if (!gesture) {
    replayPath.toggleAttribute("data-animal-hover",replayAnimalAt(event)>=0);
    return;
  }
  if (gesture.id!==event.pointerId || !replayProjection) return;
  const dx=event.clientX-gesture.x,dy=event.clientY-gesture.y;
  if (!gesture.dragged && Math.hypot(dx,dy)<5) return;
  gesture.dragged=true;
  stopFollowingReplayAnimal();
  replayCamera.manual=true;
  replayCamera.x-=dx/replayProjection.scale;
  replayCamera.z+=dy/replayProjection.scale;
  gesture.x=event.clientX;gesture.y=event.clientY;
  drawGlobalReplay();
});
replayPath.addEventListener("pointerup",event=>{
  const gesture=replayGesture;
  if (gesture?.id!==event.pointerId) return;
  replayGesture=null;
  if (!gesture.dragged && Math.hypot(event.clientX-gesture.x,event.clientY-gesture.y)<5) {
    focusReplayAnimal(replayAnimalAt(event));
  }
  replayPath.toggleAttribute("data-animal-hover",replayAnimalAt(event)>=0);
});
for (const name of ["pointercancel","lostpointercapture"]) replayPath.addEventListener(name,event=>{
  if (replayGesture?.id===event.pointerId) replayGesture=null;
});
replayPath.addEventListener("keydown",event=>{
  if (!block) return;
  if(event.key==="Escape" && replayHighlight>=0) focusReplayAnimal(-1);
  if(event.key===" "){event.preventDefault();playGlobalReplay();}
  if(event.key==="ArrowLeft" || event.key==="ArrowRight") {
    event.preventDefault();
    stop();
    seekReplayTick(replayTransportTick()+(event.key==="ArrowLeft"?-1:1)*(event.shiftKey?hz:1));
  }
});
const replayResize=new ResizeObserver(()=>drawGlobalReplay());
replayResize.observe(replayPath);
new ResizeObserver(()=>{
  replayWorkspace.style.setProperty("--transport-height",`${replayTransport.offsetHeight}px`);
  drawGlobalReplay();
}).observe(replayTransport);
new ResizeObserver(updateReplayMarkerLayout).observe(replayBlockStrip);
