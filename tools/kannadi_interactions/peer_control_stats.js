const peerControlSection=$("peer-control-stats");
const peerControlQuery=new URLSearchParams(location.search);
const adjustablePeerControls=Boolean(replayCatalog.focalControlsChunk);
const peerConditions=[
  ["Live Kannadi", "#08786c"], ["Mixed Kannadi", "#639c91"], ["Blank · same Blank", "#a45b21"],
  ["Blank · mixed Blank", "#d39969"], ["Blank · mixed Kannadi", "#ae774c"],
];
const peerContrastLabels={live:"Live Kannadi − mixed Kannadi", blank:"Same-trial Blank − mixed Blank",
  excess:"Kannadi excess − Blank excess", peer_pool:"Blank focal · mixed Blank − mixed Kannadi"};
let peerControlLoad, peerControlRuns, peerControlCharts=[], peerControlRevision=0;

function showInteractionView() {
  const peer=$("summary-view").value==="peer-controls";
  $("summary-traces").hidden=peer;
  peerControlSection.hidden=!peer;
  if (!peer) return loadPooledSummary();
  summaryAbort?.abort();
  summaryWorker?.terminate();
  loadPeerControlStats();
}

async function loadPeerControlStats() {
  const status=$("peer-control-status");
  const src=peerControlSection.dataset.src;
  const offlineChunk=replayCatalog.focalControlsChunk ?? replayCatalog.peerControlsChunk;
  if (!src && !offlineChunk) {
    status.textContent="This dataset has no published wrapped peer comparisons. See the operator guide to analyze eligible runs.";
    return;
  }
  if (peerControlRuns) return updatePeerControlStats();
  if (peerControlLoad) return;
  status.textContent="Loading paired trials…";
  peerControlLoad=true;
  try {
    if (offlineChunk) {
      const bytes=await loadRecordingChunk(offlineChunk);
      peerControlRuns=JSON.parse(new TextDecoder().decode(bytes));
    } else {
      const response=await fetch(src,{cache:"no-store"});
      if (!response.ok) throw new Error("Could not load the wrapped peer comparisons.");
      peerControlRuns=await response.json();
    }
    const runs=Object.keys(peerControlRuns).sort();
    const bookmarkRun=new URLSearchParams(location.hash.slice(1)).get("run");
    const choices=runs.map(run=>[run,peerControlRunLabel(run)]);
    if (runs.length>1) choices.unshift(["all","All matched runs"]);
    const across=peerControlQuery.get("comparison")==="all";
    options("peer-control-run",choices,across && runs.length>1 ? "all" : bookmarkRun ?? block?.run ?? runs[0]);
    status.textContent="";
    $("peer-control-content").hidden=false;
    $("peer-control-focal").hidden=!adjustablePeerControls;
    if (adjustablePeerControls && peerControlQuery.get("observations")==="animal") $("peer-control-aggregation").value="individual";
    updatePeerControlStats();
  } catch (error) {
    status.textContent=error.message;
  } finally {
    peerControlLoad=false;
  }
}

function peerControlRunLabel(run) {
  return `${displayDate(run.slice(0,8))} · ${runClock(run)}`;
}

function peerControlPanel(id, name, groups, unit, observations, conditions) {
  const section=document.createElement("section");
  const title=document.createElement("h3");
  const chart=document.createElement("canvas");
  chart.id=id;
  chart.setAttribute("role","img");
  chart.setAttribute("aria-label",`${name}, violin and swarm plot of ${observations} values in ${unit}`);
  title.textContent=name;
  if (!groups.some(group=>group.length)) {
    const empty=document.createElement("p");
    empty.textContent="No eligible observations.";
    section.append(title,empty);
    return section;
  }
  const legend=document.createElement("div");
  legend.className="peer-control-conditions";
  if (conditions.length===1) legend.style.gridTemplateColumns="1fr";
  for (const [i,[label,color]] of conditions.entries()) {
    const value=document.createElement("span");
    const mean=groups[i].length ? groups[i].reduce((sum,sample)=>sum+sample,0)/groups[i].length : null;
    value.style.color=color;
    value.append(label,document.createElement("br"),mean===null ? "No observations" : `${fmt(mean,1)} ${unit} · n=${groups[i].length}`);
    legend.append(value);
  }
  section.append(title,chart,legend);
  return section;
}

function setPeerControlPlots(plots,metric,observations) {
  const boards=plots.map((plot,i)=>({...plot,id:`peer-control-plot-${i}`,groups:plot.values.map(rows=>rows.filter(Number.isFinite)),
    conditions:plot.conditions ?? peerConditions,unit:plot.unit ?? metric.unit}));
  const peak=Math.max(0,...boards.filter(plot=>!plot.signed).flatMap(plot=>plot.groups.flat()));
  const step=metric.unit==="%" ? 10 : 2;
  const maximum=Math.max(step,Math.ceil(1.05*peak/step)*step);
  const high=metric.unit==="%" ? Math.min(100,maximum) : maximum;
  peerControlCharts=boards.filter(plot=>plot.groups.some(group=>group.length)).map(plot=>{
    if (!plot.signed) return {...plot,low:0,high};
    const lo=Math.min(0,...plot.groups.flat()),hi=Math.max(0,...plot.groups.flat());
    const pad=Math.max(1,(hi-lo)*.12);
    return {...plot,low:lo-pad,high:hi+pad};
  });
  const container=$("peer-control-charts");
  container.classList.toggle("pooled-contrast",boards.some(plot=>plot.signed));
  container.replaceChildren(...boards.map(plot=>peerControlPanel(plot.id,plot.name,plot.groups,plot.unit,observations,plot.conditions)));
  drawPeerControlCharts();
}

function peerControlEffect(row,unit) {
  const label=document.createElement("p");
  const effect=(row.effect_pp>=0 ? "+" : "")+fmt(row.effect_pp,2);
  const p=Number.isFinite(row.p_adjusted) ? ` · adjusted p=${fmt(row.p_adjusted,4)}` : "";
  label.textContent=`${row.label} · ${effect} ${unit==="%" ? "pp" : unit}${p}`;
  return label;
}

function updatePeerControlStats() {
  if (!peerControlRuns) return;
  const selection=$("peer-control-run").value, across=selection==="all";
  const run=across ? Object.values(peerControlRuns)[0] : peerControlRuns[selection];
  if (!run) return;
  const selected=$("peer-control-metric").value || "direction";
  options("peer-control-metric",Object.entries(run.metrics).map(([key,{label,unit}])=>[key,`${label} (${unit})`]),selected);
  const key=$("peer-control-metric").value;
  const metric=run.metrics[key], domain=$("peer-control-domain").value;
  if (adjustablePeerControls) return updateAdjustablePeerControls(selection,run,metric,key,domain);
  const result=metric.domains[domain];
  const aggregation=$("peer-control-aggregation"), individual=aggregation.value==="individual";
  aggregation.disabled=across;
  aggregation.closest("label").hidden=across;
  const eligibility=key==="direction" ? `Within ${2*run.body_length_cm} cm, both walking, one-second directions within 45°` : metric.eligibility;
  const title=`${metric.label} (${metric.unit})`;
  if (across) {
    const runs=Object.entries(peerControlRuns).map(([id,entry])=>[id,entry.metrics[key]?.domains[domain]])
      .filter(([,item])=>item?.paired_trials);
    const groups=peerConditions.map((_,column)=>runs.map(([,item])=>item.mean_rates_pct[column]));
    $("peer-control-context").textContent=`${eligibility} · ${runs.length} matched runs · one point per run`;
    $("peer-control-tests").replaceChildren(...runs.flatMap(([id,item])=>{
      const effect=item.tests.find(row=>row.contrast==="excess");
      return effect ? [peerControlEffect({...effect,label:`${peerControlRunLabel(id)} · Blank-corrected excess`},metric.unit)] : [];
    }));
    setPeerControlPlots([{name:title,values:groups}],metric,"matched run");
    return;
  }
  const plots=individual ? run.rig_ids.map((rig,i)=>({name:rigName(rig),values:result.individual_rates.map(group=>group[i])})) :
    [{name:title,values:result.trial_rates_pct}];
  const trials=individual ? `${run.trial_ids.length} trials` : `${result.paired_trials} of ${run.trial_ids.length} paired trials`;
  $("peer-control-context").textContent=[eligibility,`${run.rig_ids.length} animals`,trials,`${run.window_s.join("–")} s`].join(" · ");
  $("peer-control-tests").replaceChildren(...(individual ? [] : result.tests.map(row=>
    peerControlEffect({...row,label:peerContrastLabels[row.contrast]},metric.unit))));
  setPeerControlPlots(plots,metric,"trial");
}

function updateAdjustablePeerControls(selection,run,metric,key,arena) {
  const revision=++peerControlRevision;
  const across=selection==="all";
  const aggregation=$("peer-control-aggregation");
  options(aggregation.id,across ? [["population","Pooled · one dot per run"],["individual","Pooled · one dot per animal"]] :
    [["population","Population · one dot per trial"],["individual","Individual animals · per VR"]],aggregation.value);
  const individual=aggregation.value==="individual";
  const settings={percentile:Math.min(99,Math.max(0,+$("peer-control-percentile").value)),
    minimum:Math.min(100,Math.max(0,+$("peer-control-minimum").value)),walkingOnly:$("peer-control-walking-only").checked};
  const selectedRuns=across ? Object.entries(peerControlRuns) : [[selection,run]];
  const results=selectedRuns.map(([id,entry])=>({id,entry,result:focalControlRun(entry,key,arena,settings)}));
  const eligible=results.reduce((sum,{result})=>sum+result.rigs.length,0);
  const tracked=results.reduce((sum,{entry})=>sum+entry.rig_ids.length,0);
  const title=`${metric.label} (${metric.unit})`;
  const eligibility=key==="direction" ? `Within ${2*run.body_length_cm} cm, both walking, directions within 45° over one second` : metric.eligibility;
  const context=[eligibility,`${eligible} of ${tracked} eligible focals`,settings.walkingOnly ? "Walking seconds only" : "All screened seconds"];
  if (across) {
    const resultsWithData=results.filter(({result})=>result.paired_trials);
    const rows=resultsWithData.flatMap(({result})=>individual ?
      result.individuals.filter(row=>row.supported.some(Boolean)).map(row=>row.means) : [result.mean_rates_pct]);
    const groups=peerConditions.map((_,column)=>rows.map(row=>row[column]));
    const unit=metric.unit==="%" ? "pp" : metric.unit;
    context.push(`${rows.length} ${individual ? "animal" : "run"} points`);
    setPeerControlPlots([{name:title,values:groups},{name:`Blank-corrected effect (${unit})`,values:[rows.map(focalCorrected)],
      signed:true,unit,conditions:[["Blank-corrected excess",peerConditions[0][1]]]}],metric,individual ? "animal" : "run");
  } else {
    const {result}=results[0];
    context.push(`${result.paired_trials} of ${run.trial_ids.length} paired trials`);
    const plots=individual ? result.rigs.map(i=>({name:rigName(run.rig_ids[i]),values:result.individual_rates.map(group=>group[i])})) :
      [{name:title,values:result.trial_rates_pct}];
    setPeerControlPlots(plots.length ? plots : [{name:title,values:peerConditions.map(()=>[])}],metric,"trial");
  }
  $("peer-control-context").textContent=context.join(" · ");
  const testArea=$("peer-control-tests"), status=$("peer-control-status");
  status.textContent="";
  const renderTests=rows=>{
    if (revision!==peerControlRevision) return;
    testArea.replaceChildren(...rows.flatMap(({id,tests})=>{
      if (across) tests=tests.filter(row=>row.contrast==="excess");
      return tests.map(row=>peerControlEffect({...row,label:across ? `${peerControlRunLabel(id)} · Blank-corrected excess` :
        peerContrastLabels[row.contrast]},metric.unit));
    }));
  };
  if (individual && !across) {testArea.replaceChildren();return;}
  const paired=results.filter(({result})=>result.paired_trials);
  renderTests(paired.map(({id,result})=>({id,tests:focalPairedEffects(result)})));
  if (key!=="direction" || !paired.length) return;
  status.textContent="Calculating paired permutation tests…";
  Promise.all(paired.map(async({id,entry,result})=>({id,tests:focalRegroupingTests(await focalPermutationData(entry),entry,result)})))
    .then(rows=>{if (revision===peerControlRevision) {renderTests(rows);status.textContent="";}})
    .catch(error=>{if (revision===peerControlRevision) status.textContent=error.message;});
}

function drawPeerControlCharts() {
  if (!summaryDialog.open || peerControlSection.hidden) return;
  for (const {id,groups,low,high,unit,conditions,signed} of peerControlCharts) {
    const axes=distributionAxes(id,low,high,value=>`${fmt(value,high-low<12 ? 1 : 0)}${unit==="%" ? "%" : ""}`);
    const step=(axes.w-axes.margin-15)/groups.length;
    if (step<=0) continue;
    if (signed) line(axes.ctx,[axes.margin,axes.y(0)],[axes.w-15,axes.y(0)],"#8299a1",1,[4,3]);
    for (const [i,group] of groups.entries()) {
      drawViolin(axes,axes.margin+(i+.5)*step,group,step,conditions[i][1]);
    }
  }
}

$("summary-view").addEventListener("change",showInteractionView);
for (const suffix of ["run","metric","aggregation","domain"]) $("peer-control-"+suffix).addEventListener("change",updatePeerControlStats);
for (const suffix of ["percentile","minimum","walking-only"]) $("peer-control-"+suffix).addEventListener("change",updatePeerControlStats);
if (new URLSearchParams(location.search).get("stats")==="peer-controls") {
  document.addEventListener("DOMContentLoaded",()=>{
    $("summary-view").value="peer-controls";
    $("summary-open").click();
  });
}
