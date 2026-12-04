"use strict";

const $ = id => document.getElementById(id);
const {trials, metrics, window: windowSeconds, draws} = JSON.parse($("data").textContent);
const avatarReview = JSON.parse($("avatar-data").textContent);
const reviewBlocks = avatarReview.blocks || {};
const closeCm = avatarReview.distanceCm || 5;
const trialKey = t => t.run + "/" + t.block;
const rigName = i => "VR" + (i + 1);
const copyName = i => i === 0 ? "root copy" : "copy " + i;
trials.sort((a, b) => a.run.localeCompare(b.run) || a.block - b.block);
const formatDate = d => new Date(+d.slice(0, 4), +d.slice(4, 6) - 1, +d.slice(6, 8))
  .toLocaleDateString("en-GB", {day: "numeric", month: "short", year: "numeric"});
const runClock = r => r.slice(9).match(/../g).join(":");
const shortBuild = name => name.replace(/^MATREX VR /, "").replace(/ Linux$/, "");
const configLabel = t => [
  t.generated_count == null ? "" : `${t.generated_count} generated`,
  `${t.extra_copies_per_peer} extra copies/peer`,
  t.walking_only == null ? "" : t.walking_only ? "Walking only" : "Always visible"
].filter(Boolean).join(" · ");
const simple = {responsive: true, displaylogo: false, modeBarButtonsToRemove: ["lasso2d", "select2d"]};
const font = {family: "system-ui, sans-serif", color: "#203342", size: 12};
const palette = ["#440154", "#46327e", "#365c8d", "#277f8e", "#1fa188", "#4ac16d", "#a0da39", "#fde725"];
const metricViews = {peer:[0,2,3,4,5,7],swarm:[7,8,0,1],avatar:[9,10,2,4,5]};
let trial, markerIndex, playback, viewedCopy, pinnedCopy, timeAnnotation = [];

function options(id, entries, value) {
  $(id).replaceChildren(...entries.map(([key, text]) => new Option(text, key)));
  if (value != null) $(id).value = String(value);
}

function seq(prefix, i) {
  return i === 0 ? prefix : prefix + String(i + 1);
}

function dayTrials() {
  return trials.filter(t => t.date === $("day").value);
}

function pickTrial(t) {
  if (!t) return;
  if ($("day").value !== t.date) selectDate(t.date, t.run, t.block);
  else if ($("run").value !== t.run) selectRun(t.run, t.block);
  else {
    $("trial").value = t.block;
    showTrial(t);
  }
}

function selectDate(day, run, block) {
  $("day").value = day;
  const runs = [...new Map(dayTrials().map(t => [t.run, t])).values()];
  options("run", runs.map(t => [t.run, `${runClock(t.run)} · ${shortBuild(t.build)}`]), run);
  selectRun($("run").value, block);
  renderSummary();
}

function selectRun(run, block) {
  $("run").value = run;
  const available = dayTrials().filter(t => t.run === run);
  options("trial", available.map(t => [t.block, `B${t.block} · ${configLabel(t)} · ${t.duration_s.toFixed(0)} s`]), block);
  showTrial(available.find(t => t.block === +$("trial").value));
}

function showTrial(t) {
  trial = t;
  if (!trial) return;
  const swarm = t.mu_deg == null ? "Generated swarm direction unavailable for this block."
    : t.swarm_present ? `Swarm μ ${t.mu_deg}°, κ ${t.kappa}, ${t.swarm_speed_cm_s} cm/s.`
    : `μ ${t.mu_deg}° is a reference direction. No generated swarm in this block.`;
  $("settings").textContent = `${formatDate(t.date)} · ${runClock(t.run)} · ${shortBuild(t.build)} · Trial ${t.trial}, step ${t.step} · ${configLabel(t)} · Block starts ${t.run_offset_s.toFixed(0)} s into run. ${swarm}`;
  $("coverage").textContent = `${t.seconds_fresh} s with fresh input · ${t.seconds_two_walkers} s with two or more walkers · ${t.rigs_seen_walking} rigs walked · ${t.swap_eligible ? draws + " swaps per reference" : "Insufficient simultaneous movement for a reference band"}`;
  $("elapsed").max = Math.max(0, t.position.length - 1);
  $("elapsed").value = Math.min(20, +$("elapsed").max);
  stopPlayback();
  pinnedCopy = null;
  $("episode-pair").value = "";
  $("episode-filter").value = "all";
  if (!avatarReview.geometry?.[trialKey(t)]) $("arena-view").value = "map";
  renderArena();
  renderTime();
  renderMatrix();
}

function formatClock(seconds) {
  const mins = Math.floor(seconds/60);
  return mins + ":" + String(Math.floor(seconds%60)).padStart(2, "0");
}

function renderEpisodes() {
  const brief = reviewBlocks[trialKey(trial)];
  $("review-block").value = brief ? trialKey(trial) : "";
  const pairKey = row => row.focal_rig + "/" + row.peer_rig;
  const rankedPairs = brief?.pairs || [];
  options("episode-pair",[["","All pairs"],...rankedPairs.map(p=>[pairKey(p), `VR${p.focal_rig} → VR${p.peer_rig}`])],$("episode-pair").value || "");
  $("episode-pair").disabled = !rankedPairs.length;
  $("episode-filter").disabled = !brief;
  const selectedPair = rankedPairs.find(row=>pairKey(row) === $("episode-pair").value);
  const filter = $("episode-filter").value;
  const limited = filter === "focal" && $("rig").value !== "all";
  const windows = brief?.jumps.filter(row => (!selectedPair || pairKey(row) === pairKey(selectedPair)) &&
    (!limited || row.focal_rig === +$("rig").value) && (filter !== "seam" || episodeAcrossSeam(row))) || [];
  $("review-score").textContent = brief
    ? `B${trial.block} · ${configLabel(trial)} · Observed mean ${brief.observed_cm.toFixed(2)} cm · Lower swap limits ${brief.whole_low_cm.toFixed(2)} cm whole / ${brief.local_low_cm.toFixed(2)} cm local.`
    : "Select a block to inspect its strongest close encounters.";
  $("episode-table").hidden = !windows.length;
  $("pair-score").hidden = !selectedPair;
  if (selectedPair) {
    const p = selectedPair;
    const percentage = value => value == null ? "—" : Math.round(100*value) + "%";
    $("pair-score").textContent =
      `Over the whole block, VR${p.focal_rig} → VR${p.peer_rig} stayed close for ${p.observed_close_s} sampled seconds. Swap means ${p.whole_expected_close_s.toFixed(1)} s whole / ${p.local_expected_close_s.toFixed(1)} s local. Of those close seconds, ${p.observed_toward_s} pointed toward the avatar and ${p.observed_away_s} pointed away (within 45°). Swap toward fractions ${percentage(p.whole_toward_fraction)} whole / ${percentage(p.local_toward_fraction)} local.`;
  }
  $("review-note").textContent = brief
    ? `Close means ≤ ${closeCm} cm to the nearest eligible avatar. Times are from block start. Windows show at least 3 observed close seconds and are ranked by excess over both swap means.${windows.length ? "" : " No windows match this selection."}`
    : "";
  $("episodes").replaceChildren(...windows.map(episode => {
    const row = document.createElement("tr");
    const jump = document.createElement("button");
    jump.type = "button";
    jump.textContent = formatClock(episode.start_s) + "–" + formatClock(episode.end_s);
    jump.addEventListener("click", () => jumpToEpisode(episode));
    row.insertCell().append(jump);
    row.insertCell().textContent = `VR${episode.focal_rig} → VR${episode.peer_rig}`;
    row.insertCell().textContent = episode.observed_close_s + " s";
    row.insertCell().textContent = `${episode.whole_expected_close_s.toFixed(1)} / ${episode.local_expected_close_s.toFixed(1)} s`;
    row.insertCell().textContent = `${episode.closest_cm.toFixed(2)} cm · ${copyName(episode.copy_id)}${episodeAcrossSeam(episode) ? " · across seam" : ""}`;
    return row;
  }));
}

function jumpToEpisode(episode) {
  stopPlayback();
  pinnedCopy = null;
  $("arena-view").value = "focal";
  if (episode) {
    $("rig").value = episode.focal_rig;
    $("elapsed").value = episode.seek_s;
  }
  renderArena();
}

function renderArena() {
  const geometry = avatarReview.geometry?.[trialKey(trial)];
  $("arena-view").options[1].disabled = !geometry;
  const focalView = $("arena-view").value === "focal";
  $("rig").options[0].disabled = focalView;
  if (focalView && $("rig").value === "all") {
    const episode = reviewBlocks[trialKey(trial)]?.jumps[0];
    const second = +$("elapsed").value;
    const movingRig = trial.moving[second].findIndex(Boolean);
    $("rig").value = episode?.focal_rig || Math.max(1, movingRig + 1);
  }
  $("copy-control").hidden = !focalView;
  $("encounter").hidden = !focalView;
  $("pin-copy").hidden = !focalView;
  $("fullscreen-note").textContent = focalView
    ? "Orange marks the nearest or pinned avatar. The square marks its source cube. The teal arrow shows movement direction. The orange trail follows this copy over the last 12 s. Dashed purple lines mark arena seams."
    : "Color shows elapsed time. The ring marks the selected time. The arrow shows the configured swarm marching direction.";
  renderEpisodes();
  renderGap();
  if (!focalView) renderPaths();
  updateCursor();
}

const periodic = (d, span) => d - span * Math.round(d/span);

function relativePosition(focal, source, offset, geometry) {
  let dx = source[0] + offset[0], dz = source[1] + offset[1];
  const bounds = trial.boundary_cm;
  if (bounds) {
    dx = periodic(dx, bounds[0]);
    dz = periodic(dz, bounds[1]);
  }
  dx -= focal[0];
  dz -= focal[1];
  if (!bounds || !geometry.seamless) return [dx, dz, false];
  const x = periodic(dx, bounds[0]), z = periodic(dz, bounds[1]);
  return [x, z, Math.abs(x-dx) > .01 || Math.abs(z-dz) > .01];
}

function episodeAcrossSeam(episode) {
  const geometry = avatarReview.geometry[trialKey(trial)];
  const pose = trial.position[episode.seek_s];
  return relativePosition(pose[episode.focal_rig-1],pose[episode.peer_rig-1],geometry.offsets[episode.copy_id],geometry)[2];
}

function renderFocal(second) {
  const key = trialKey(trial);
  const geometry = avatarReview.geometry[key];
  const rig = +$("rig").value - 1;
  const pose = trial.position[second];
  const focal = pose[rig];
  const moving = trial.moving[second];
  const active = focal[0] != null && moving[rig];
  const traces = [];
  const point = (x, y, label, symbol, color, size) => ({
    x:[x],y:[y],text:[label],type:"scatter",mode:"markers",showlegend:false,
    marker:{symbol,color,size,line:{width:2}},hovertemplate:"%{text}<extra></extra>"
  });
  let nearest;
  const candidates = [];
  if (focal[0] != null) {
    traces.push(point(0, 0, rigName(rig) + " focal cube", "circle", "#087e8b", 12));
    for (const [copy, offset] of geometry.offsets.entries()) {
      for (const [peer, source] of pose.entries()) {
        if (peer === rig || source[0] == null || (geometry.walkingOnly && !moving[peer])) continue;
        const [x,z,seam] = relativePosition(focal, source, offset, geometry);
        const dist = Math.hypot(x,z);
        const candidate = {x,z,seam,peer,copy,dist};
        candidates.push(candidate);
        if (active && (!nearest || dist < nearest.dist)) nearest = candidate;
      }
    }
  }
  const recorded = reviewBlocks[key]?.encounters[second]?.[rig];
  if (recorded?.[0] != null) {
    const [peer, copy, x, z, dist] = recorded;
    const placement = candidates.find(c => c.peer === peer-1 && c.copy === copy);
    nearest = {peer:peer-1,copy,x,z,dist,seam:placement?.seam};
  }
  const target = pinnedCopy ? candidates.find(c => c.peer === pinnedCopy.peer && c.copy === pinnedCopy.copy) : nearest;
  viewedCopy = target;
  $("pin-copy").disabled = !pinnedCopy && !viewedCopy;
  $("pin-copy").textContent = pinnedCopy ? "Unpin copy" : "Pin this copy";
  const sourceShown = pinnedCopy?.peer ?? target?.peer;
  const shown = $("copy-filter").value === "all" ? candidates : candidates.filter(c => c.peer === sourceShown);
  traces.push({
    x:shown.map(c=>c.x),y:shown.map(c=>c.z),text:shown.map(c=>`${rigName(c.peer)} · ${copyName(c.copy)}${c.seam ? " · across seam" : ""}`),
    type:"scatter",mode:"markers",marker:{size:6,color:"#91a3ad",opacity:.65},showlegend:false,
    hovertemplate:"%{text}<extra></extra>"
  });
  const annotations = [];
  if (active) {
    const next = trial.position[second + 1]?.[rig];
    if (next?.[0] != null) {
      let [dx,dz] = next.map((v,k) => v-focal[k]);
      if (trial.boundary_cm) [dx,dz] = [dx,dz].map((v,k) => periodic(v,trial.boundary_cm[k]));
      const speed = Math.hypot(dx,dz);
      if (speed > 0) annotations.push({x:8*dx/speed,y:8*dz/speed,ax:0,ay:0,
        xref:"x",yref:"y",axref:"x",ayref:"y",text:"",showarrow:true,arrowhead:3,arrowcolor:"#087e8b",arrowwidth:2});
    }
  }
  if (target) {
    const {x,z,peer,copy,dist,seam} = target;
    const [rootX, rootZ] = relativePosition(focal, pose[peer], geometry.offsets[0], geometry);
    const trail = [[],[]];
    let last;
    for (let t = Math.max(0, second - 12); t <= second; t++) {
      const f = trial.position[t][rig], p = trial.position[t][peer];
      if (f[0] == null || p[0] == null || (geometry.walkingOnly && !trial.moving[t][peer])) {
        trail[0].push(null); trail[1].push(null); last = null; continue;
      }
      const coord = relativePosition(f,p,geometry.offsets[copy],geometry);
      if (last && trial.boundary_cm?.some((span,i)=>Math.abs(coord[i]-last[i]) > span/2)) {
        trail[0].push(null); trail[1].push(null);
      }
      trail[0].push(coord[0]); trail[1].push(coord[1]); last = coord;
    }
    traces.push({x:trail[0],y:trail[1],type:"scatter",mode:"lines",showlegend:false,
      line:{color:"#e5a377",width:2},hoverinfo:"skip"});
    traces.push({x:[0,x],y:[0,z],type:"scatter",mode:"lines",showlegend:false,
      line:{color:"#bd5a25",width:2},hoverinfo:"skip"});
    traces.push(point(rootX,rootZ,rigName(peer)+" tracked source center","square-open","#65488a",14));
    traces.push(point(x,z,`${rigName(peer)} · ${copyName(copy)} · ${dist.toFixed(2)} cm`,"circle","#bd5a25",10));
    const nearestNote = nearest && (peer !== nearest.peer || copy !== nearest.copy)
      ? ` · nearest is ${rigName(nearest.peer)} ${copyName(nearest.copy)} at ${nearest.dist.toFixed(2)} cm` : "";
    $("encounter").textContent =
      `${rigName(rig)} → ${rigName(peer)} ${copyName(copy)} · ${dist.toFixed(2)} cm${pinnedCopy ? " · pinned" : ""}${dist <= closeCm ? " · close" : ""}${seam ? " · across periodic seam" : ""} · source center ${Math.hypot(rootX,rootZ).toFixed(1)} cm away${nearestNote}`;
  } else {
    $("encounter").textContent = pinnedCopy ? `${rigName(pinnedCopy.peer)} ${copyName(pinnedCopy.copy)} · pinned copy unavailable at this second`
      : focal[0] == null ? `${rigName(rig)} · no fresh position at this second`
      : active ? `${rigName(rig)} · no eligible peer avatar at this second`
      : `${rigName(rig)} · no walking encounter scored at this second`;
  }
  const bounds = trial.boundary_cm || [100,100];
  const extent = Math.max(...bounds) * (geometry.seamless ? .55 : 1.05);
  const axis = {range:[-extent,extent],constrain:"domain",zeroline:true,zerolinecolor:"#d4e0e6"};
  const threshold = {type:"circle",xref:"x",yref:"y",x0:-closeCm,x1:closeCm,y0:-closeCm,y1:closeCm,
    line:{color:"#c57847",dash:"dot",width:1}};
  const shapes = [threshold];
  if (geometry.seamless && trial.boundary_cm && focal[0] != null) {
    const seam = bounds.map((span,i)=>periodic(span/2-focal[i],span));
    const line = {color:"#9079a4",dash:"dash",width:1};
    shapes.push({type:"line",xref:"x",yref:"paper",x0:seam[0],x1:seam[0],y0:0,y1:1,line,layer:"below"},
      {type:"line",xref:"paper",yref:"y",x0:0,x1:1,y0:seam[1],y1:seam[1],line,layer:"below"});
  }
  Plotly.react("xy", traces, {font,margin:{l:50,r:10,t:12,b:43},hovermode:"closest",uirevision:key+"focal"+rig,
    annotations,shapes,xaxis:{...axis,title:"X relative to focal (cm)"},
    yaxis:{...axis,title:"Z relative to focal (cm)",scaleanchor:"x",scaleratio:1}},simple);
}

function renderGap() {
  const brief = reviewBlocks[trialKey(trial)];
  const rig = +$("rig").value - 1;
  $("gap-panel").hidden = !brief || rig < 0 || !Number.isInteger(rig);
  if ($("gap-panel").hidden) return;
  const rows = brief.encounters.map(values => values[rig]);
  const x = rows.map((_,i)=>i);
  const traces = [["Observed",4,"#126393"],["Whole-trial median",5,"#7f909c"],["60 s local median",6,"#a37346"]]
    .map(([name,value,color])=>({name,x,y:rows.map(row=>row[value]),type:"scatter",mode:"lines",line:{color,width:2,dash:value===4?"solid":"dot"},
      text:rows.map(row=>value===4 && row[0]!=null ? `VR${row[0]} · ${copyName(row[1])}` : ""),
      hovertemplate:"%{x} s · %{y:.2f} cm<br>%{text}<extra>%{fullData.name}</extra>"}));
  traces.push({x,y:rows.map(row=>row[4]!=null && row[4]<=closeCm ? row[4] : null),type:"scatter",mode:"markers",
    marker:{color:"#bd5a25",size:5},name:"Close encounter",hoverinfo:"skip"});
  if (pinnedCopy) {
    const {peer,copy} = pinnedCopy;
    const geometry = avatarReview.geometry[trialKey(trial)];
    const y = trial.position.map((pose,i) => {
      if (pose[rig][0] == null || pose[peer][0] == null || (geometry.walkingOnly && !trial.moving[i][peer])) return null;
      const [dx,dz] = relativePosition(pose[rig],pose[peer],geometry.offsets[copy],geometry);
      return Math.hypot(dx,dz);
    });
    traces.push({x,y,type:"scatter",mode:"lines",name:`Pinned VR${peer+1} ${copyName(copy)}`,line:{color:"#65488a",width:2},
      hovertemplate:"%{x} s · %{y:.2f} cm<extra>%{fullData.name}</extra>"});
  }
  const second = +$("elapsed").value;
  Plotly.react("gap",traces,{font,margin:{l:53,r:12,t:13,b:43},xaxis:{title:"Seconds from block start"},
    yaxis:{title:"Gap (cm)",rangemode:"tozero"},legend:{orientation:"h"},
    shapes:[{type:"line",xref:"x",yref:"paper",x0:second,x1:second,y0:0,y1:1,line:{color:"#ad503b",width:1}},
      {type:"line",xref:"paper",yref:"y",x0:0,x1:1,y0:closeCm,y1:closeCm,line:{color:"#c57847",width:1,dash:"dot"}}]},simple)
    .then(() => {
      $("gap").removeAllListeners("plotly_click");
      $("gap").on("plotly_click", event => {
        $("elapsed").value = event.points[0].x;
        updateCursor();
      });
    });
}

function renderPaths() {
  const traces = [];
  const n = Math.max(trial.position.length - 1, 1);
  const rigs = $("rig").value === "all" ? Array.from({length: 16}, (_, i) => i) : [+$("rig").value - 1];
  for (const [k, color] of palette.entries()) {
    const x = [], z = [], hover = [];
    for (const rig of rigs) {
      for (let t = 0; t < n; t++) {
        const bin = Math.min(palette.length - 1, Math.floor(t * palette.length / n));
        if (bin !== k || t + 1 >= trial.position.length) continue;
        const a = trial.position[t][rig], b = trial.position[t + 1][rig];
        if (a[0] == null || b[0] == null) continue;
        if (trial.boundary_cm && (Math.abs(b[0] - a[0]) > trial.boundary_cm[0] / 2 || Math.abs(b[1] - a[1]) > trial.boundary_cm[1] / 2)) continue;
        x.push(a[0], b[0], null); z.push(a[1], b[1], null);
        hover.push(`VR${rig + 1} · ${t} s`, `VR${rig + 1} · ${t + 1} s`, null);
      }
    }
    traces.push({x, y: z, text: hover, mode: "lines", type: "scattergl", showlegend: false,
      hovertemplate: "%{text}<extra></extra>", line: {color, width: 1.6}});
  }
  traces.push({
    x: [null, null], y: [null, null], type: "scatter", mode: "markers", showlegend: false,
    marker: {color: [0,n], colorscale: palette.map((c,i) => [i/(palette.length-1),c]),
      showscale: true, cmin: 0, cmax: n, colorbar: {title: {text: "Elapsed s"}, thickness: 13}},
    hoverinfo:"skip"
  });
  markerIndex = traces.length;
  traces.push({x: [], y: [], text: [], type: "scatter", mode: "markers", showlegend: false,
    marker: {symbol: "circle-open", color: "#1d384b", size: 10, line: {width: 2}}, hovertemplate: "%{text}<extra></extra>"});
  const span = trial.boundary_cm || [100, 100];
  const annotations = [];
  if (trial.mu_deg != null) {
    const direction = trial.mu_deg * Math.PI / 180;
    annotations.push({x:-span[0]*.37 + 13*Math.sin(direction), y:-span[1]*.37 + 13*Math.cos(direction),
      ax:-span[0]*.37, ay:-span[1]*.37, xref:"x", yref:"y", axref:"x", ayref:"y",
      text:trial.swarm_present ? "μ" : "μ reference", showarrow:true, arrowhead:3, arrowcolor:"#0c5261"});
  }
  Plotly.react("xy", traces, {font, margin:{l:47,r:48,t:8,b:37}, showlegend:false,
    xaxis:{title:"X (cm)",range:[-span[0]/2-3,span[0]/2+3],constrain:"domain",zeroline:false},
    yaxis:{title:"Z (cm)",range:[-span[1]/2-3,span[1]/2+3],scaleanchor:"x", scaleratio:1, constrain:"domain",zeroline:false},
    annotations}, simple).then(updateCursor);
}

function renderTime() {
  const reg = metricViews[$("metric-view").value];
  const selected = $("baseline").value;
  const ref = trial[selected];
  const traces = [], annotations = [];
  const axes = {};
  const time = trial.metrics.map((_, i) => (i * windowSeconds + Math.min((i + 1) * windowSeconds, trial.duration_s)) / 2);
  for (const [i, metricIndex] of reg.entries()) {
    const [key, label, unit, range] = metrics[metricIndex];
    const xaxis = seq("x", i), yaxis = seq("y", i);
    const row = reg.length - i - 1;
    axes[seq("xaxis", i)] = {anchor:yaxis, matches:i ? "x" : undefined, domain:[0,1], showticklabels:!row,
      range:[0,Math.max(1,trial.duration_s)], title:row ? undefined : "Seconds from block start", zeroline:false};
    axes[seq("yaxis", i)] = {anchor:xaxis,domain:[row/reg.length + .01, (row+1)/reg.length - .035],
      range:range || undefined, nticks:4, zeroline:false, tickformat:unit==="fraction"?".0%":undefined};
    annotations.push({xref:"paper", yref:"paper", x:0, y:(row+1)/reg.length - .01,
      xanchor:"left",yanchor:"bottom",text:label + (unit === "cm" ? " (cm)" : ""), showarrow:false,font:{size:11}});
    const byReference = j => ref[j].map(row => row[metricIndex]);
    const trace = (y, more) => ({x:time,y,mode:"lines",type:"scatter",xaxis,yaxis,showlegend:false,...more});
    traces.push(trace(byReference(0),{line:{width:0},hoverinfo:"skip"}));
    traces.push(trace(byReference(2),{line:{width:0},fill:"tonexty",fillcolor:"rgba(107,123,136,.20)",hoverinfo:"skip"}));
    traces.push(trace(byReference(1),{line:{color:"#8598a3",width:1,dash:"dash"},name:"Swap median"}));
    if (key === "toward_swarm" || key === "opposite_swarm") {
      if (trial.mu_deg != null) traces.push(trace(time.map(() => .25),{line:{color:"#a6824b",dash:"dot",width:1},name:"Uniform heading"}));
    }
    traces.push(trace(trial.metrics.map(row=>row[metricIndex]),{line:{color:"#126393",width:1.8},name:"Observed"}));
  }
  timeAnnotation = Array.from({length:reg.length}, (_,i) => ({
    type:"line",xref:seq("x",i),yref:seq("y",i)+" domain",y0:0,y1:1,
    x0:+$("elapsed").value,x1:+$("elapsed").value,line:{color:"#ad503b",width:1}
  }));
  Plotly.react("traces",traces,{...axes,annotations,shapes:timeAnnotation,font,
    margin:{l:44,r:9,t:20,b:42},hovermode:"closest",plot_bgcolor:"white"},simple).then(() => {
    $("traces").removeAllListeners("plotly_click");
    $("traces").on("plotly_click", event => {
      $("elapsed").value = Math.round(event.points[0].x);
      updateCursor();
    });
  });
}

function renderMatrix() {
  const local = $("baseline").value === "localBands";
  const z = trial.pairExcess?.[local ? 1 : 0];
  if (!z) return;
  const names = Array.from({length:16},(_,i)=>`VR${i+1}`);
  Plotly.react("matrix", [{type:"heatmap",z,x:names,y:names,zmin:-.25,zmax:.25,
    colorscale:[[0,"#a64434"],[.5,"#f1f3f5"],[1,"#135e92"]],colorbar:{title:{text:"Excess cosine"}},
    hovertemplate:"%{x} / %{y}<br>Excess cosine %{z:.3f}<extra></extra>"}], {
      font,margin:{l:53,r:12,t:10,b:35},yaxis:{autorange:"reversed"},
      annotations:z.flat().every(v=>v==null) ? [{text:"Insufficient paired movement",xref:"paper",yref:"paper",x:.5,y:.5,showarrow:false}] : []
    }, simple);
}

function updateCursor() {
  if (!trial) return;
  const t = +$("elapsed").value;
  $("time-label").textContent = `${formatClock(t)} / ${formatClock(trial.duration_s)} (${t} s)`;
  if ($("arena-view").value === "focal") renderFocal(t);
  else if ($("xy").data && markerIndex < $("xy").data.length) {
    const x = [], y = [], text = [];
    const rigs = $("rig").value === "all" ? Array.from({length:16},(_,i)=>i) : [+$("rig").value-1];
    for (const r of rigs) {
      const p = trial.position[t]?.[r];
      if (!p || p[0] == null) continue;
      x.push(p[0]);y.push(p[1]);text.push(`VR${r+1} · ${t} s`);
    }
    Plotly.restyle("xy",{x:[x],y:[y],text:[text]},[markerIndex]);
  }
  if ($("traces").layout && timeAnnotation.length) {
    Plotly.relayout("traces", {shapes: timeAnnotation.map(s=>({...s,x0:t,x1:t}))});
  }
  if (!$("gap-panel").hidden && $("gap").layout?.shapes?.length) {
    Plotly.relayout("gap", {"shapes[0].x0":t, "shapes[0].x1":t});
  }
}

function stopPlayback() {
  clearInterval(playback);
  playback = null;
  $("play").textContent = "Play";
  $("play").setAttribute("aria-label", "Play elapsed time");
}

function togglePlayback() {
  if (playback) return stopPlayback();
  const slider = $("elapsed");
  if (+slider.value >= +slider.max) slider.value = 0;
  $("play").textContent = "Pause";
  $("play").setAttribute("aria-label", "Pause elapsed time");
  playback = setInterval(() => {
    if (+slider.value >= +slider.max) return stopPlayback();
    slider.value = +slider.value + 1;
    updateCursor();
  }, 1000);
}

function renderSummary() {
  const data = dayTrials();
  const i = +$("aggregate-metric").value;
  const local = $("baseline").value === "localBands";
  const first = local ? 4 : 1;
  const clock = $("summary-time").value === "clock";
  const x = data.map((t,i)=>{
    if (!clock) return i+1;
    const [h,m,s] = runClock(t.run).split(":").map(Number);
    return h + m/60 + (s+t.run_offset_s)/3600;
  });
  const med = data.map(t=>t.summary[first+1][i]);
  const diff = (a,b) => a == null || b == null ? null : a-b;
  const texts = data.map(t=>`${runClock(t.run)} + ${t.run_offset_s.toFixed(0)} s · B${t.block} · ${configLabel(t)}`);
  const traces = [
    {x,y:med,type:"scatter",mode:"markers",name:"Swap reference",text:texts,
      marker:{color:"#8398a4",size:5},error_y:{type:"data",symmetric:false,color:"#9daeb7",thickness:1,
        array:data.map((t,j)=>diff(t.summary[first+2][i],med[j])),arrayminus:data.map((t,j)=>diff(med[j],t.summary[first][i]))}},
    {x,y:data.map(t=>t.summary[0][i]),type:"scatter",mode:"markers",name:"Observed",text:texts,
      marker:{color:data.map(t=>t.walking_only ? "#d46836" : "#126393"),size:8},
      hovertemplate:"%{text}<br>%{y:.3g}<extra></extra>"}
  ];
  const breaks = x.filter((_,idx)=>idx>0 && data[idx].run!==data[idx-1].run);
  const xaxis = {title:clock ? "Local run clock (hours)" : "Block order within this day",
    dtick:clock ? undefined : (data.length<20?1:undefined)};
  Plotly.react("summary",traces,{font,margin:{l:53,r:12,t:13,b:45},xaxis,
    yaxis:{title:metrics[i][2]||"Value",tickformat:metrics[i][2]==="fraction"?".0%":undefined},
    legend:{orientation:"h"},shapes:breaks.map(j=>({type:"line",xref:"x",yref:"paper",x0:clock?j:j-.5,x1:clock?j:j-.5,y0:0,y1:1,line:{color:"#e6edf0",width:1}}))},simple).then(()=>{
      $("summary").removeAllListeners("plotly_click");
      $("summary").on("plotly_click", event=>pickTrial(data[event.points[0].pointNumber]));
    });
}

const days = [...new Set(trials.map(t=>t.date))];
options("day",days.map(d=>[d,formatDate(d)]));
options("aggregate-metric",metrics.map((m,i)=>[i,m[1]]));
for (let i=1;i<=16;i++) $("rig").add(new Option(`VR ${i}`,i));
$("day").addEventListener("change",()=>selectDate($("day").value));
$("run").addEventListener("change",()=>selectRun($("run").value));
$("trial").addEventListener("change",()=>showTrial(dayTrials().find(t=>t.run===$("run").value && t.block===+$("trial").value)));
$("baseline").addEventListener("change",()=>{renderTime();renderSummary();renderMatrix();});
$("metric-view").addEventListener("change",renderTime);
$("aggregate-metric").addEventListener("change",renderSummary);
$("summary-time").addEventListener("change",renderSummary);
$("rig").addEventListener("change",()=>{pinnedCopy=null;renderArena();});
$("arena-view").addEventListener("change",renderArena);
$("episode-filter").addEventListener("change",renderEpisodes);
$("episode-pair").addEventListener("change",renderEpisodes);
$("copy-filter").addEventListener("change",updateCursor);
$("pin-copy").addEventListener("click",()=>{pinnedCopy=pinnedCopy ? null : viewedCopy;renderGap();updateCursor();});
$("play").addEventListener("click",togglePlayback);
$("elapsed").addEventListener("input",updateCursor);
const reviewed = trials.filter(t=>reviewBlocks[trialKey(t)]);
$("review").hidden = !reviewed.length;
options("review-block",[["","Choose a block"],...reviewed.map(t=>[trialKey(t),`${formatDate(t.date)} · B${t.block} · ${t.generated_count} generated`])]);
$("review-block").addEventListener("change",() => {
  const selected = reviewed.find(t=>trialKey(t)===$("review-block").value);
  if (!selected) return;
  $("metric-view").value = "avatar";
  pickTrial(selected);
  jumpToEpisode(reviewBlocks[trialKey(selected)].jumps[0]);
});
const latest=trials.filter(t=>t.date===days.at(-1)).reduce((a,b)=>a.seconds_two_walkers>b.seconds_two_walkers?a:b);
selectDate(latest.date,latest.run,latest.block);
