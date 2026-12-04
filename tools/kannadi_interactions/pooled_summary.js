"use strict";

const summaryDialog=$("interaction-summary");
const directionMetrics=new Set(["swarmAlignment","towardSwarm","againstSwarm"]);
const polarizationMetrics=new Set(["order","headingOrder"]);
const swarmMetrics=new Set(["nearest","spacing","count","towardNearest"]);
const recordedReferences=new Set(["blank","comparison","recorded"]);
const summaryInputs=["metric","focal","scramble","window","target","blank","series-scope","neighborhood","radius",
  "moving","speed","active"];
let summaryWorker, summaryAbort, pooledResult, pooledGroups, summaryLoaded, customExtent=false;

const seriesScope=()=>$("summary-series-scope").value;
const blankReference=reference=>reference==="blank" || reference==="blankMix";
const stageReference=reference=>blankReference(reference) || reference==="comparison";
const stageKey=item=>item.phase+"/"+item.treatment;
const trialKey=item=>item.run+"/"+item.trial;
const inScope=(item,anchor,scope)=>scope==="dataset" || (scope==="day" ? item.day===anchor.day : item.run===anchor.run);
const average=values=>values.reduce((sum,value)=>sum+value,0)/values.length;
const median=values=>{
  if (!values.length) return NaN;
  const sorted=values.slice().sort((a,b)=>a-b);
  return (sorted[Math.floor((sorted.length-1)/2)]+sorted[Math.ceil((sorted.length-1)/2)])/2;
};
const sampleSD=values=>{
  const mean=average(values);
  return Math.sqrt(values.reduce((sum,value)=>sum+(value-mean)**2,0)/(values.length-1));
};

function targetFor(item,metric) {
  const preferred=$("summary-target").value;
  if (directionMetrics.has(metric)) return "centers";
  if (preferred!=="auto") return preferred==="swarm" && !swarmMetrics.has(metric) ? "centers" : preferred;
  if (item?.offsets?.length) return "avatars";
  return swarmMetrics.has(metric) && item && (hasSwarmFrames(item) || item.generated>0) ? "swarm" : "centers";
}

function targetNote(target,reference,metric) {
  if (directionMetrics.has(metric))
    return "Walking direction is measured against the selected stage’s configured heading. Blank trials use that same heading.";
  if (target==="swarm") return "Agent positions come from the focal VR’s recorded stream or the shared view.";
  if (target==="avatars")
    return blankReference(reference) ? "Kannadi uses reconstructed avatar neighborhoods. Blank uses recorded peer centers." :
      "Each peer contributes its nearest eligible Kannadi avatar.";
  return "Neighbors are the tracked animals’ recorded centers.";
}

function updateExtent(target,reset) {
  const choice=$("summary-neighborhood"), select=$("summary-radius"), previous=select.value;
  choice.querySelector('option[value="rings"]').disabled=target==="swarm";
  if (choice.value==="rings" && target==="swarm") choice.value="radius";
  const rings=choice.value==="rings";
  const extents=rings ? [1,2,3,4] : [5,10,20,40];
  const localDefault=polarizationMetrics.has($("summary-metric").value) ? (rings ? "1" : "20") : "all";
  options("summary-radius",[...extents.map(n=>[n,rings ? `${n} ${n===1?"ring":"rings"}` : `${n} cm`]),
    ["all",rings ? "All neighbors" : "All distances"]],!reset && [...extents.map(String),"all"].includes(previous) ? previous : localDefault);
}

function syncSummaryControls(item,resetExtent) {
  const metric=$("summary-metric").value;
  const directional=directionMetrics.has(metric);
  const target=$("summary-target"), ref=$("summary-scramble"), single=seriesScope()==="block";
  const swarmOption=target.querySelector('option[value="swarm"]');
  swarmOption.disabled=!swarmMetrics.has(metric);
  if (target.selectedOptions[0].disabled) target.value="auto";
  const resolved=targetFor(item,metric);
  for (const option of ref.options) {
    const key=option.value;
    option.disabled=(!single && !["none","blank","comparison"].includes(key)) ||
      (resolved==="swarm" && blankReference(key)) || (key==="rotate" && !directional);
  }
  if (ref.selectedOptions[0].disabled) ref.value="none";
  const moving=$("summary-moving"), neighbors=moving.querySelector('option[value="neighbors"]');
  neighbors.disabled=resolved==="swarm" || directional;
  if (moving.selectedOptions[0].disabled) moving.value="focal";
  for (const id of ["summary-target-label","summary-neighborhood-label","summary-radius-label"]) $(id).hidden=directional;
  $("summary-overlay-label").hidden=single;
  const band=$("summary-band");
  band.querySelector('option[value="ci"]').disabled=single;
  band.querySelector('option[value="sd"]').disabled=single && +$("summary-focal").value>0;
  if (band.selectedOptions[0].disabled) band.value="none";
  const note=$("summary-target-note");
  note.textContent=targetNote(resolved,ref.value,metric);
  if (!single) note.textContent+=" Use a recorded reference stage for the trial test.";
  note.hidden=false;
  updateExtent(resolved,resetExtent);
  return resolved;
}

function analysisSettings(anchor,target) {
  const numeric=(id,fallback)=>{
    const input=$(id);
    const value=finite(input.valueAsNumber) ? Math.min(100,Math.max(0,input.valueAsNumber)) : fallback;
    input.value=String(value);
    return value;
  };
  return {anchor,settings:anchor,metric:$("summary-metric").value,target,focal:+$("summary-focal").value,
    scope:seriesScope(),reference:$("summary-scramble").value,seconds:+$("summary-window").value,
    rings:$("summary-neighborhood").value==="rings",
    radius:$("summary-radius").value==="all" ? Infinity : +$("summary-radius").value,
    filter:{sample:$("summary-moving").value,speed:numeric("summary-speed",.5),
      fraction:numeric("summary-active",0)/100}};
}

function updateReferenceStage(config) {
  const {anchor,reference,scope,target,metric}=config;
  $("summary-blank-label").hidden=!stageReference(reference);
  if (!stageReference(reference)) return;
  const stages=new Map();
  for (const item of blocks) {
    if (!inScope(item,anchor,scope) || stageKey(item)===stageKey(anchor)) continue;
    if (blankReference(reference) ? !item.blank :
      (target==="swarm" && !hasSwarmFrames(item)) ||
      (target==="avatars" && !item.offsets?.length && !item.blank) ||
      (directionMetrics.has(metric) && !item.swarmFlow && !item.blank)) continue;
    if (!stages.has(stageKey(item))) stages.set(stageKey(item),item);
  }
  const choices=[...stages].sort((a,b)=>Number(b[1].phase===anchor.phase)-Number(a[1].phase===anchor.phase))
    .map(([key,row])=>[key,`${stimulusLabel(row)} · ${phaseLabel(row.phase)} · ${row.settings}`]);
  options("summary-blank",choices.length ? choices : [["","No compatible recorded stages"]],$("summary-blank").value);
  config.referenceStage=$("summary-blank").value;
}

function trialGroups(items, key=trialKey) {
  const groups=new Map();
  for (const item of items) {
    const id=key(item);
    if (!groups.has(id)) groups.set(id,[]);
    groups.get(id).push(item);
  }
  return groups;
}

function donorGroupsFor(config) {
  const {anchor,reference,scope,referenceStage}=config;
  if (["none","shift","rotate"].includes(reference)) return new Map();
  const byStage=stageReference(reference);
  const donors=blocks.filter(item=>{
    if (item.key===anchor.key || !inScope(item,anchor,reference==="dataset" ? "dataset" : scope)) return false;
    if (byStage) return stageKey(item)===referenceStage && (!blankReference(reference) || item.blank);
    if (anchor.mode==="Unknown" || stageKey(item)!==stageKey(anchor)) return false;
    return reference==="blocks" || trialKey(item)!==trialKey(anchor);
  });
  const grouped=trialGroups(donors,reference==="blocks" ? item=>item.key : trialKey);
  for (const [key,items] of grouped) {
    if (scope!=="block") continue;
    const matches=items.filter(item=>item.step===anchor.step);
    if (matches.length && !byStage) grouped.set(key,matches);
    else if (!byStage && reference==="trials" && items.length>1) grouped.delete(key);
  }
  return grouped;
}

function renderDonors(groups,label) {
  $("summary-donor-details").hidden=!groups.size;
  $("summary-donor-title").textContent=`${label} (${groups.size})`;
  $("summary-example-draw").textContent="";
  $("summary-donors").textContent=[...groups.values()].map(group=>group.map(donor=>
    `${runClock(donor.run)} · ${trialLabel(donor.trial)} · ${replayBlockLabel(donor)} ${stimulusLabel(donor)}`
  ).join(" / ")).join("\n");
}

async function swarmMetricFrames(item,focal) {
  const channels=swarmChannels(item), views=new Map();
  for (const rig of item.rigs) {
    if (focal && rig!==focal) continue;
    const channel=channels.includes(rigName(rig)) ? rigName(rig) :
      channels.includes("Shared") ? "Shared" : !channels.length && item.swarmId ? "Recorded" : null;
    if (channel) {
      if (!views.has(channel)) views.set(channel,[]);
      views.get(channel).push(rig);
    }
  }
  const swarm={}, sources=[...views], failures=[];
  for (let i=0;i<sources.length;i+=4) {
    const batch=await Promise.allSettled(sources.slice(i,i+4).map(async ([channel,rigs])=>{
      const frames=await fetchSwarmFrames(item,channel,hz);
      const bySecond=new Map(frames.filter(([tick])=>tick%hz===0).map(([tick,points])=>[tick/hz,points]));
      for (const rig of rigs) swarm[rig]=bySecond;
    }));
    for (const result of batch) if (result.status==="rejected") failures.push(result.reason);
  }
  if (sources.length && failures.length===sources.length) throw failures[0];
  return {swarm,missingViews:failures.length};
}

async function requestAnalysisBlock(item,config,reference=false,keep=false) {
  const settings=reference && item.blank && directionMetrics.has(config.metric) ?
    {...item,swarmFlow:config.anchor.swarmFlow} : item;
  const target=reference && item.blank && config.target==="avatars" ? "centers" : config.target;
  const [pose,frames]=await Promise.all([getMetricBlock(item,keep),target==="swarm" ? swarmMetricFrames(item,config.focal) : null]);
  return {block:{...pose,key:item.key,settings,swarm:frames?.swarm},settings,target,missingViews:frames?.missingViews ?? 0};
}

function askSummary(worker,signal,payload,progress) {
  return new Promise((resolve,reject)=>{
    signal.throwIfAborted();
    const abort=()=>reject(signal.reason);
    signal.addEventListener("abort",abort,{once:true});
    const finish=(callback,value)=>{
      signal.removeEventListener("abort",abort);
      callback(value);
    };
    worker.onerror=()=>finish(reject,new Error("Interaction metric calculation failed."));
    worker.onmessage=({data})=>{
      if (data.type==="pooledProgress") progress?.(data.done);
      else if (data.type==="error") finish(reject,new Error(data.message));
      else finish(resolve,data);
    };
    worker.postMessage(payload);
  });
}

function updateSummaryResult(result) {
  pooledResult=result;
  const stats=(label,curve)=>{
    const values=Array.from(curve ?? []).filter(finite);
    return values.length ? `${label} median ${fmt(median(values),3)} · mean ${fmt(average(values),3)} · ${values.length} s` : "";
  };
  $("summary-trace-stats").textContent=[stats("Observed",result?.full),result?.matchedSubset ? stats("Size-matched",result.actual) : "",
    stats("Reference mean curve",result?.mean)].filter(Boolean).join("  |  ");
  drawPooledSummary();
}

function resetTrialSummary() {
  pooledGroups=null;
  $("summary-groups").hidden=true;
  $("summary-distribution-frame").hidden=true;
  $("summary-distribution-status").textContent="";
  $("summary-test").textContent="";
}

async function loadBlockSummary(config,worker,signal) {
  const {anchor,reference}=config, status=$("summary-status");
  const groups=donorGroupsFor(config);
  const source=await requestAnalysisBlock(anchor,config,false,true);
  const common={...config,...source,stage:"pooled"};
  const observed=await askSummary(worker,signal,{...common,reference:"none",groups:[],individuals:true});
  updateSummaryResult(observed);
  const count=observed.full.filter(finite).length;
  status.textContent=count ? `${count} supported seconds` : "No supported samples for this metric, target and movement filter.";
  if (source.missingViews) status.textContent+=` · ${source.missingViews} swarm views could not be read`;
  if (reference==="none") return;
  $("summary-distribution-status").textContent="Choose a same-stage time series and a recorded comparison stage for a trial-level test.";
  const payloads=[], eligible=new Map();
  for (const [key,items] of groups) {
    signal.throwIfAborted();
    status.textContent=`Reading donor recordings · ${payloads.length}/${groups.size}`;
    const samples=await Promise.allSettled(items.map(item=>requestAnalysisBlock(item,config,true)));
    const donors=samples.flatMap(result=>result.status==="fulfilled" ? [result.value.block] : []);
    if (donors.some(donor=>donor.usable.length)) {
      payloads.push(donors);
      eligible.set(key,items.filter(item=>donors.some(donor=>donor.key===item.key && donor.usable.length)));
    }
  }
  const result=await askSummary(worker,signal,{...common,reference,groups:payloads},
    done=>{status.textContent=`Calculating reference draws · ${done}/99`;});
  renderDonors(eligible,"Donor recordings");
  if (result.exampleDraws?.length) {
    const rows=new Map([...eligible.values()].flat().map(item=>[item.key,item]));
    $("summary-example-draw").textContent=result.exampleDraws.map(draw=>draw.map(([rig,key])=>{
      const item=rows.get(key);
      return `${rigName(rig)} · ${item ? `${trialLabel(item.trial)} ${replayBlockLabel(item)}` : key}`;
    }).join(", ")).join("\n");
  }
  updateSummaryResult({...result,spread:observed.spread});
  status.textContent=result.draws ?
    `${count} supported observed seconds · ${result.draws} ${recordedReferences.has(reference) ? "intact reference trials" : "reference draws"} · up to ${result.k} matched VR${result.k===1 ? "" : "s"}` :
    `${count} supported observed seconds · Insufficient data for the selected reference.`;
}

function averageTrialBlocks(curves) {
  const n=curves.reduce((length,curve)=>Math.max(length,curve.length),0);
  return Float32Array.from({length:n},(_,t)=>{
    const values=curves.map(curve=>curve[t]).filter(finite);
    return values.length ? average(values) : NaN;
  });
}

function tCritical95(df) {
  const critical=[12.706,4.303,3.182,2.776,2.571,2.447,2.365,2.306,2.262,2.228,
    2.201,2.179,2.160,2.145,2.131,2.120,2.110,2.101,2.093,2.086,
    2.080,2.074,2.069,2.064,2.060,2.056,2.052,2.048,2.045,2.042];
  return critical[df-1] ?? 1.96+2.373/df+2.823/(df*df);
}

function trialStatistics(traces) {
  const full=averageTrialBlocks(traces);
  const spread=new Float32Array(full.length).fill(NaN), ci=spread.slice(), counts=new Uint32Array(full.length);
  for (let t=0;t<full.length;t++) {
    const values=traces.map(trace=>trace[t]).filter(finite);
    counts[t]=values.length;
    if (values.length<2) continue;
    spread[t]=sampleSD(values);
    ci[t]=tCritical95(values.length-1)*spread[t]/Math.sqrt(values.length);
  }
  return {full,spread,ci,counts,traces};
}

async function readTrialCurves(groups,config,worker,signal,reference) {
  const curves=new Map(), supported=new Map();
  let attempted=0,readFailures=0;
  const entries=[...groups];
  const batchSize=config.target==="swarm" ? 1 : 6;
  for (let i=0;i<entries.length;i+=batchSize) {
    signal.throwIfAborted();
    const batches=await Promise.all(entries.slice(i,i+batchSize).map(async ([key,items])=>
      [key,items,await Promise.allSettled(items.map(item=>requestAnalysisBlock(item,config,reference)))]));
    for (const [key,items,samples] of batches) {
      signal.throwIfAborted();
      $("summary-status").textContent=`Reading ${reference ? "reference" : "observed"} trials · ${++attempted}/${entries.length}`;
      const valid=[], retained=[];
      for (const [index,sample] of samples.entries()) {
        if (sample.status==="rejected") {readFailures++;continue;}
        readFailures+=sample.value.missingViews;
        const outcome=await askSummary(worker,signal,{...config,...sample.value,stage:"pooledSeries",reference:"none",groups:[]});
        if (outcome.full.some(finite)) {
          valid.push(outcome.full);
          retained.push(items[index]);
        }
      }
      if (valid.length) {
        curves.set(key,averageTrialBlocks(valid));
        supported.set(key,retained);
      }
    }
  }
  return {curves,supported,readFailures};
}

function trialMedians(curves,horizon) {
  return new Map([...curves].flatMap(([key,curve])=>{
    const values=Array.from(curve.subarray(0,horizon)).filter(finite);
    return values.length>=5 ? [[key,median(values)]] : [];
  }));
}

async function loadCohortSummary(config,worker,signal) {
  const {anchor,scope,reference}=config;
  const observedGroups=trialGroups(blocks.filter(item=>inScope(item,anchor,scope) && stageKey(item)===stageKey(anchor)));
  const observed=await readTrialCurves(observedGroups,config,worker,signal,false);
  const result=trialStatistics([...observed.curves.values()]);
  updateSummaryResult(result);
  const donorGroups=donorGroupsFor(config);
  const comparison=await readTrialCurves(donorGroups,config,worker,signal,true);
  signal.throwIfAborted();
  const horizon=result.full.length;
  if (comparison.curves.size) {
    const band=await askSummary(worker,signal,{stage:"referenceBand",curves:[...comparison.curves.values()],n:horizon});
    Object.assign(result,{mean:band.mean,low:band.low,high:band.high});
  }
  updateSummaryResult(result);
  renderDonors(reference==="none" ? observed.supported : comparison.supported,
    reference==="none" ? "Recorded trials" : "Reference recordings");
  const failed=observed.readFailures+comparison.readFailures;
  $("summary-status").textContent=`${observed.curves.size} of ${observedGroups.size} observed trials with supported data`+
    (reference!=="none" ? ` · ${comparison.curves.size} of ${donorGroups.size} supported reference trials` : "")+
    (failed ? ` · ${failed} sources or views could not be read` : "");
  const a=trialMedians(observed.curves,horizon), b=trialMedians(comparison.curves,horizon);
  pooledGroups=[{label:stimulusLabel(anchor),values:[...a.values()]}];
  if (reference!=="none" && b.size) {
    const donor=[...comparison.supported.values()][0][0];
    pooledGroups.push({label:stimulusLabel(donor)+" reference",values:[...b.values()]});
  }
  pooledGroups=pooledGroups.filter(group=>group.values.length);
  $("summary-distribution-status").textContent=pooledGroups.length ?
    "Each dot is the median of a recorded trial curve with at least five supported seconds." : "No trial curves have five supported seconds.";
  drawDistributions();
  if (reference==="none") return;
  const test=await askSummary(worker,signal,{stage:"trialTest",observed:a,comparison:b});
  const units=test.paired ? `${test.n[0]} matched trials` : `${test.n[0]} observed and ${test.n[1]} reference trials`;
  $("summary-test").textContent=finite(test.p) ?
    `Trial permutation test · KS D=${fmt(test.distance,3)} · p=${fmt(test.p,4)} · ${units} · ${test.exact ? "all label assignments" : `${test.draws} permutations`}` :
    `Trial permutation test needs at least three matched trials or three independent trials per group. Available: ${units}.`;
}

async function loadPooledSummary(resetExtent=false) {
  summaryAbort?.abort();
  summaryWorker?.terminate();
  const controller=summaryAbort=new AbortController(), {signal}=controller;
  summaryLoaded=block?.key;
  updateSummaryResult(null);
  resetTrialSummary();
  renderDonors(new Map(),"Donor recordings");
  if (!block) {
    $("summary-status").textContent="Open a recording to see interaction metrics.";
    return;
  }
  const config=analysisSettings(block,syncSummaryControls(block,resetExtent));
  updateReferenceStage(config);
  $("summary-block").textContent=`${displayDate(block.day)} · ${runClock(block.run)} · ${stimulusLabel(block)} · ${phaseLabel(block.phase)}`+
    (config.scope==="block" ? ` · ${replayBlockLabel(block)}` : "");
  $("summary-reference-legend").textContent=recordedReferences.has(config.reference) ? "Recorded reference mean and middle 95%" :
    "Resampled reference mean and middle 95%";
  $("summary-status").textContent="Loading tracked samples…";
  const url=URL.createObjectURL(new Blob([$("collective-worker").textContent],{type:"text/javascript"}));
  const worker=summaryWorker=new Worker(url);
  URL.revokeObjectURL(url);
  try {
    if (config.scope==="block") await loadBlockSummary(config,worker,signal);
    else await loadCohortSummary(config,worker,signal);
  } catch (error) {
    if (!signal.aborted) $("summary-status").textContent=error.message;
  } finally {
    worker.terminate();
  }
}

function summaryExtent(series) {
  const metric=$("summary-metric").value;
  const bounded=polarizationMetrics.has(metric) || directionMetrics.has(metric) || ["alignment","velocity","towardNearest"].includes(metric);
  let low=["alignment","velocity","towardNearest","swarmAlignment"].includes(metric) ? -1 : 0, high=bounded ? 1 : 0;
  for (const values of series) for (const value of values ?? []) if (finite(value)) {
    low=Math.min(low,value);high=Math.max(high,value);
  }
  return [low,bounded ? high : high*1.08 || 1];
}

function distributionAxes(id,lo,hi,label=value=>fmt(value,value<2?2:1)) {
  const {ctx,w,h}=canvas(id), margin=48;
  const y=value=>h-32-(value-lo)/(hi-lo)*(h-49);
  for (let i=0;i<5;i++) {
    const value=lo+(hi-lo)*i/4, yy=y(value);
    line(ctx,[margin,yy],[w-15,yy],"#dce7e5");
    text(ctx,label(value),margin-6,yy+4,palette.muted,"right");
  }
  return {ctx,w,h,lo,hi,y,margin};
}

function summaryAxes(id,series) {
  return distributionAxes(id,...summaryExtent(series));
}

function drawPooledSummary() {
  if (!summaryDialog.open) return;
  const {full=[],actual,low,high,mean,counts,traces}=pooledResult ?? {};
  $("summary-legend").querySelector("[data-reference]").hidden=!mean?.some(finite);
  $("summary-matched").hidden=!(actual && pooledResult.matchedSubset);
  const band=$("summary-band").value;
  const spread=band==="sd" ? pooledResult?.spread : band==="ci" ? pooledResult?.ci : null;
  const lower=spread ? full.map((value,i)=>value-spread[i]) : null;
  const upper=spread ? full.map((value,i)=>value+spread[i]) : null;
  const legend=$("summary-band-legend");
  legend.hidden=!lower?.some(finite);
  legend.lastElementChild.textContent=band==="ci" ? "95% CI of the trial mean" :
    traces ? "±1 SD across trials" : "±1 SD across VRs";
  $("summary-observed-legend").textContent=traces ? "Mean of recorded trials" : "Recorded";
  const overlays=$("summary-overlay").checked ? traces ?? [] : [];
  const {ctx,w,h,y,margin}=summaryAxes("summary-time",[full,actual,low,high,lower,upper,...overlays]);
  const x=i=>margin+i/Math.max(full.length-1,1)*(w-margin-15);
  updateSummaryReadout(Math.min(full.length-1,Math.floor(cursor/hz)));
  if (!full.length) return;
  function ribbon(bottom,top,color) {
    if (!bottom) return;
    for (let t=0;t<bottom.length;) {
      if (!finite(bottom[t])) {t++;continue;}
      const first=t;
      while (t<bottom.length && finite(bottom[t])) t++;
      if (t===first+1) {
        line(ctx,[x(first),y(bottom[first])],[x(first),y(top[first])],color,2);
        continue;
      }
      ctx.beginPath();
      ctx.moveTo(x(first),y(bottom[first]));
      for (let i=first+1;i<t;i++) ctx.lineTo(x(i),y(bottom[i]));
      for (let i=t-1;i>=first;i--) ctx.lineTo(x(i),y(top[i]));
      ctx.closePath();ctx.fillStyle=color;ctx.fill();
    }
  }
  ribbon(low,high,"#dbe5ed");
  ribbon(lower,upper,"#9ccbbc88");
  for (const trace of overlays) curve(trace,"#08765f38",1);
  function curve(values,color,strokeWidth) {
    if (!values) return;
    ctx.beginPath();
    let active=false;
    for (const [i,value] of values.entries()) {
      if (!finite(value)) {active=false;continue;}
      if (active) ctx.lineTo(x(i),y(value));
      else ctx.moveTo(x(i),y(value));
      active=true;
    }
    ctx.strokeStyle=color;ctx.lineWidth=strokeWidth;ctx.stroke();
  }
  curve(mean,"#617990",1.3);
  if (!$("summary-matched").hidden) curve(actual,"#a14b1d",1.6);
  curve(full,"#08765f",2);
  for (let i=0;i<=4;i++) {
    const at=Math.round((full.length-1)*i/4);
    text(ctx,elapsed(at,0),x(at),h-10,palette.muted,i===0?"left":i===4?"right":"center");
  }
  if (!counts || cursor/hz<full.length) {
    const at=x(Math.min(full.length-1,cursor/hz));
    line(ctx,[at,15],[at,h-32],"#294653",1,[3,4]);
  }
}

function updateSummaryReadout(at) {
  const {full,counts,spread,ci}=pooledResult ?? {};
  const value=full?.[at], band=$("summary-band").value;
  const width=band==="sd" ? spread?.[at] : band==="ci" ? ci?.[at] : null;
  $("summary-value").textContent=at>=0 && full?.length ? [
    elapsed(at,0), finite(value) ? fmt(value,3) : "No samples",
    counts ? `${counts[at]} contributing trials` : "",
    finite(value) && finite(width) ? band==="sd" ? `SD ${fmt(width,3)}` :
      `95% CI ${fmt(value-width,3)} to ${fmt(value+width,3)}` : "",
  ].filter(Boolean).join(" · ") : "";
}

function drawViolin({ctx,y,lo,hi}, x, values, step, color) {
  if (!values.length) return;
  const center=median(values);
  if (values.length>=3) {
    const mean=values.reduce((sum,value)=>sum+value,0)/values.length;
    const sd=Math.sqrt(values.reduce((sum,value)=>sum+(value-mean)**2,0)/values.length);
    const bandwidth=Math.max((hi-lo)/180,1.06*sd*values.length**(-.2));
    const first=Math.max(lo,Math.min(...values)-bandwidth), last=Math.min(hi,Math.max(...values)+bandwidth);
    const density=Array.from({length:65},(_,j)=>{
      const sample=first+(last-first)*j/64;
      return [y(sample),values.reduce((sum,value)=>sum+Math.exp(-.5*((sample-value)/bandwidth)**2),0)];
    });
    const scale=Math.min(44,step*.37)/Math.max(...density.map(row=>row[1]));
    ctx.beginPath();
    ctx.moveTo(x+density[0][1]*scale,density[0][0]);
    for (const [yy,d] of density) ctx.lineTo(x+d*scale,yy);
    for (const [yy,d] of density.slice().reverse()) ctx.lineTo(x-d*scale,yy);
    ctx.closePath();ctx.fillStyle=color+"66";ctx.fill();
  }
  line(ctx,[x-Math.min(26,step*.28),y(center)],[x+Math.min(26,step*.28),y(center)],color,2);
  const dots=[], spacing=5, width=Math.max(0,Math.floor(step*.41/spacing));
  for (const value of values.slice().sort((a,b)=>a-b)) {
    const yy=y(value);
    let offset=0;
    for (let j=0;j<=2*width;j++) {
      offset=Math.ceil(j/2)*spacing*(j%2 ? 1 : -1);
      if (dots.every(([xx,other])=>(offset-xx)**2+(yy-other)**2>=spacing**2)) break;
    }
    dots.push([offset,yy]);
    point(ctx,[x+offset,yy],color,2.2);
  }
}

function drawDistributions() {
  if (!summaryDialog.open || !pooledGroups) return;
  $("summary-distribution-frame").hidden=!pooledGroups.length;
  if (!pooledGroups.length) return;
  $("summary-violin").style.minWidth=pooledGroups.length>9 ? pooledGroups.length*90+"px" : "";
  const axes=summaryAxes("summary-violin",pooledGroups.map(group=>group.values));
  const {ctx,w,h,margin}=axes;
  const step=(w-margin-16)/Math.max(pooledGroups.length,1);
  const table=$("summary-groups");
  table.hidden=!pooledGroups.length;
  table.querySelector("tbody").replaceChildren(...pooledGroups.map(({label,values},i)=>{
    const x=margin+(i+.5)*step, center=median(values);
    const color=replayColors[i%replayColors.length];
    drawViolin(axes,x,values,step,color);
    const caption=`${i+1} · ${label}`;
    let short=caption;
    while (short.length>1 && ctx.measureText(short===caption ? short : short+"…").width>step-10) short=short.slice(0,-1);
    text(ctx,short===caption ? short : short+"…",x,h-10,palette.muted,"center");
    const row=document.createElement("tr");
    for (const value of [`${i+1} · ${label}`,String(values.length),fmt(center),values.length>1 ? fmt(sampleSD(values)) : "—"]) {
      row.insertCell().textContent=value;
    }
    return row;
  }));
}

function summarySecond(event) {
  const rect=event.currentTarget.getBoundingClientRect();
  const fraction=Math.min(1,Math.max(0,(event.clientX-rect.left-48)/(rect.width-63)));
  return Math.round(fraction*(pooledResult.full.length-1));
}
$("summary-time").addEventListener("pointermove",event=>{
  if (pooledResult?.full.length) updateSummaryReadout(summarySecond(event));
});
$("summary-time").addEventListener("pointerleave",()=>{
  if (pooledResult?.full.length) updateSummaryReadout(Math.min(pooledResult.full.length-1,Math.floor(cursor/hz)));
});
$("summary-time").addEventListener("click",event=>{
  if (!pooledResult?.full.length || summaryLoaded!==block?.key) return;
  const at=summarySecond(event);
  if (at*hz>=block.n) return;
  setCursor(at*hz,true);
  drawPooledSummary();
});

options("summary-focal",[[0,"All eligible VRs"],...Array.from({length:16},(_,i)=>[i+1,rigName(i+1)])],0);
updateExtent("centers",true);
$("summary-open").addEventListener("click",()=>showInteractionView());
$("focal-stats-open").addEventListener("click",()=>{
  stop();
  $("summary-focal").value=String(collectiveFocal);
  $("summary-view").value="traces";
  summaryDialog.showModal();
  showInteractionView();
});
document.addEventListener("recordingchange",()=>{
  if (!summaryDialog.open) return;
  if ($("summary-view").value==="peer-controls" || summaryLoaded!==block?.key) showInteractionView();
});
for (const name of summaryInputs) $("summary-"+name).addEventListener("change",()=>{
  if (name==="radius") customExtent=true;
  if (name==="neighborhood") customExtent=false;
  loadPooledSummary(name==="neighborhood" || (name==="metric" && !customExtent));
});
for (const id of ["summary-band","summary-overlay"]) $(id).addEventListener("change",drawPooledSummary);
summaryDialog.addEventListener("close",()=>{
  summaryAbort?.abort();
  summaryWorker?.terminate();
});
const summaryResize=new ResizeObserver(()=>{
  if ($("summary-view").value==="peer-controls") drawPeerControlCharts();
  else {drawPooledSummary();drawDistributions();}
});
summaryResize.observe(summaryDialog);
