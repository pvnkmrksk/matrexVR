"use strict";

const rigColors = ["#5de4cb","#f9bb70","#7fbbff","#feb4d4","#b5a4ff","#bde685","#f79788","#6ee2f2",
  "#ffe69a","#93edbb","#dca3f2","#a4d5fb","#f0b5a1","#dce484","#d2c0fe","#a4e0e9"];
const collectiveRadii = ["5 cm","10 cm","20 cm","40 cm","All distances"];
const collectiveRings = ["1 ring","2 rings","3 rings","4 rings","All peers"];
const collectiveMetrics = [
  ["Movement polarization","",0,1],["Body-heading polarization","",0,1],
  ["Orientation alignment","cosine",-1,1],["Movement alignment","cosine",-1,1],
  ["Nearest-neighbor distance","cm",0],["Mean neighbor distance","cm",0],
  ["5 s mean square displacement","cm²",0],["Voronoi neighbor distance","cm",0],
  ["Number of peers","",0,15],["Nearest-peer orientation alignment","cosine",-1,1]
];
const collectiveCache=new Map();
const grid=[] , radiusCanvases=[];
let egocentric, collectiveFocal=1, metricResult, metricWorker, metricRequest=0;
let enlargedFocal=null, overlayCurves=null, metricCenter=0, activeEvent=null;
const inspectPrompt="Point at a peer to see its cube, copy and distance.";

function makeGrid() {
  const legend=$("rig-key");
  for (let r=1;r<=16;r++) {
    const button=document.createElement("button"), header=document.createElement("header");
    const title=document.createElement("strong"), scale=document.createElement("span");
    const plot=document.createElement("canvas");
    button.className="rig-view";button.type="button";button.setAttribute("aria-label",`Focal VR${r}`);
    title.textContent=`VR${r} focal`; header.append(title,scale);button.append(header,plot);
    plot.id="focal-path-"+r;
    button.addEventListener("click",()=>{
      chooseCollectiveFocal(r);
      enlargeFocal(r);
    });
    plot.addEventListener("pointermove",e=>inspectPeer(e,r-1,plot));
    plot.addEventListener("pointerleave",()=>{$("grid-inspect").textContent=inspectPrompt;});
    $("focal-grid").append(button);
    grid.push({button,scale,plot,marks:[]});

    const key=document.createElement("span"), dot=document.createElement("i");
    dot.className="rig-dot";dot.style.background=rigColors[r-1];
    // Outline the light peer colors against the white legend surface.
    dot.style.border="1px solid #618089";
    key.append(dot,`VR${r}`);legend.append(key);
  }
  for (let r=0;r<collectiveRadii.length;r++) {
    const plot=document.createElement("canvas");
    plot.id="radius-"+r;plot.setAttribute("aria-label",collectiveRadii[r]+" time series");
    $("radius-plots").append(plot);radiusCanvases.push(plot);
    plot.addEventListener("pointerdown",e=>scrubMetric(e,plot,true));
  }
}

function inspectPeer(event,f,plot) {
  const rect=plot.getBoundingClientRect();
  const x=event.clientX-rect.left,y=event.clientY-rect.top;
  let closest, radius=14;
  for (const mark of grid[f].marks) {
    const d=Math.hypot(x-mark.x,y-mark.y);
    if (d<radius) {radius=d;closest=mark;}
  }
  $("grid-inspect").textContent=closest
    ? `VR${f+1} geometry · VR${closest.peer+1} · ${closest.copy<0 ? "recorded center" : "copy "+closest.copy} · ${fmt(closest.distance,1)} cm`
    : inspectPrompt;
}

function closestRepresentation(a,b,sourceWalking) {
  const bound=block.boundary;
  let dx=b[0]-a[0], dz=b[1]-a[1];
  if (!block.offsets || (block.walkingOnly && !sourceWalking)) {
    if (bound) {dx=shortest(dx,bound[0]);dz=shortest(dz,bound[1]);}
    return [dx,dz,-1];
  }
  let best=Infinity, x=dx, z=dz, copy=0;
  for (let j=0;j<block.offsets.length;j++) {
    const [ox,oz]=block.offsets[j];
    dx=b[0]+ox; dz=b[1]+oz;
    if (bound) {dx=middle(dx,bound[0]);dz=middle(dz,bound[1]);}
    dx-=a[0];dz-=a[1];
    if (bound && block.seamless) {dx=shortest(dx,bound[0]);dz=shortest(dz,bound[1]);}
    const d=dx*dx+dz*dz;
    if (d<best) {best=d;x=dx;z=dz;copy=j;}
  }
  return [x,z,copy];
}

function preparePaths() {
  const n=block.n;
  const x=new Float32Array(n*16*16).fill(NaN), z=x.slice();
  const copy=new Int16Array(x.length).fill(-2);
  const yaw=new Float32Array(n*16).fill(NaN);
  const minX=Array(16).fill(Infinity), maxX=Array(16).fill(-Infinity);
  const minZ=minX.slice(), maxZ=maxX.slice();
  const last=Array(16).fill(null), unfolded=Array.from({length:16},()=>[0,0]);
  const bound=block.boundary;
  for (let t=0;t<n;t++) {
    const raw=Array.from({length:16},(_,i)=>pose(t,i+1));
    const present=raw.map(p=>p?.fresh && p.p.every(finite));
    const walking=block.walkingOnly ? raw.map((p,i)=>!!movement(t,i+1,p)) : null;
    for (let f=0;f<16;f++) {
      if (!present[f]) continue;
      const a=raw[f].p;
      const prev=last[f];
      if (prev) for (let j=0;j<2;j++) {
        const step=a[j]-prev[j];
        unfolded[f][j] += bound ? shortest(step,bound[j]) : step;
      }
      last[f]=a;
      yaw[t*16+f]=raw[f].logged[2];
      const ix=(t*16+f)*16, [fx,fz]=unfolded[f];
      for (let p=0;p<16;p++) {
        if (!present[p]) continue;
        const [dx,dz,id]=p===f ? [0,0,-1] : closestRepresentation(a,raw[p].p,walking?.[p]);
        const xx=fx+dx, zz=fz+dz;
        x[ix+p]=xx;z[ix+p]=zz;copy[ix+p]=id;
        minX[f]=Math.min(minX[f],xx);minZ[f]=Math.min(minZ[f],zz);
        maxX[f]=Math.max(maxX[f],xx);maxZ[f]=Math.max(maxZ[f],zz);
      }
    }
  }
  return {x,z,copy,yaw,minX,maxX,minZ,maxZ,key:block.key};
}

function chooseCollectiveFocal(rig) {
  if (!block || collectiveFocal===rig) return;
  collectiveFocal=rig;
  $("collective-focal").value=String(rig);
  setActivePanel();
  if (enlargedFocal!=null) enlargeFocal(rig);
  if (activeEvent) loadCollectiveMetrics();
}

function enlargeFocal(rig) {
  enlargedFocal=rig;
  const section=$("focal-grid");
  if (rig==null) delete section.dataset.enlarged;
  else section.dataset.enlarged=String(rig);
  $("grid-back").hidden=rig==null;
  $("grid-zoom-control").hidden=rig==null;
  grid.forEach(({button},i)=>button.classList.toggle("enlarged",rig===i+1));
  drawCollectiveFrame();
}

function setActivePanel() {
  grid.forEach(({button},i)=>button.setAttribute("aria-pressed",String(i+1===collectiveFocal)));
  $("collective-title").textContent=`VR${collectiveFocal} neighborhood metrics`;
  $("focal-stats-open").textContent=`Interaction stats for VR${collectiveFocal}`;
}

function openCollectiveRecording() {
  if (egocentric?.key!==block.key) egocentric=null;
  collectiveFocal=focus || 1;
  $("collective-focal").value=String(collectiveFocal);
  $("finding-context").hidden=true;
  $("archived-neighborhood").hidden=true;
  activeEvent=null;
  metricCenter=cursor/hz;
  if (enlargedFocal!=null) enlargeFocal(null);
  setActivePanel();
  if (!$("all-focals").hidden) {
    drawCollectiveFrame();
  }
}

function drawCollectiveFrame() {
  if (!block || $("all-focals").hidden) return;
  if (!egocentric || egocentric.key!==block.key) egocentric=preparePaths();
  const {x,z,copy,yaw,minX,maxX,minZ,maxZ}=egocentric;
  const whole=$("grid-trail").value==="all";
  const first=whole ? 0 : Math.max(0,cursor-Math.round(+$("grid-trail").value*hz));
  const last=whole ? block.n-1 : cursor;
  const headingUp=$("grid-axes").value==="heading";
  for (let f=0;f<16;f++) {
    if (enlargedFocal!=null && enlargedFocal!==f+1) continue;
    const {ctx,w,h}=canvas(grid[f].plot.id);
    grid[f].marks=[];
    const root=(cursor*16+f)*16;
    let anchor=root+f;
    const valid=finite(x[anchor]), count=valid ? Array.from({length:16},(_,i)=>i)
      .filter(i=>i!==f && finite(x[root+i])).length : 0;
    grid[f].scale.textContent=valid ? `${count} peer${count===1?"":"s"}` : "No fresh pose";
    if (!valid) {
      // Keep available history visible during a recording gap.
      let t=cursor;
      while(t>first && !finite(x[(t*16+f)*16+f])) t--;
      anchor=(t*16+f)*16+f;
      if (!finite(x[anchor])) {
        t=cursor;
        while(t<last && !finite(x[(t*16+f)*16+f])) t++;
        anchor=(t*16+f)*16+f;
      }
    }
    if (!finite(x[anchor])) {
      text(ctx,"No samples in this interval",w/2,h/2,"#a5bac1","center");
      continue;
    }
    const hasYaw=finite(yaw[cursor*16+f]);
    const a=headingUp && hasYaw ? yaw[cursor*16+f]*Math.PI/180 : 0;
    const c=Math.cos(a), s=Math.sin(a);
    const ox=x[anchor], oz=z[anchor];
    let radius=8;
    if (whole) radius=Math.max(radius,Math.hypot(Math.max(Math.abs(minX[f]-ox),Math.abs(maxX[f]-ox)),
      Math.max(Math.abs(minZ[f]-oz),Math.abs(maxZ[f]-oz))));
    else for (let t=first;t<=last;t++) {
      const row=(t*16+f)*16;
      for(let p=0;p<16;p++) if (finite(x[row+p])) radius=Math.max(radius,Math.hypot(x[row+p]-ox,z[row+p]-oz));
    }
    if (enlargedFocal!=null && $("grid-zoom").value!=="auto") radius=+$("grid-zoom").value;
    const scale=Math.max(.001,(Math.min(w,h)*.45)/radius);
    const px=k=>{const dx=x[k]-ox,dz=z[k]-oz;return w/2+scale*(dx*c-dz*s);};
    const py=k=>{const dx=x[k]-ox,dz=z[k]-oz;return h/2-scale*(dx*s+dz*c);};
    line(ctx,[w/2,0],[w/2,h],"#304b57");
    line(ctx,[0,h/2],[w,h/2],"#304b57");
    const unit=[1,2,5,10,20,50,100,200,500,1000,2000].find(v=>v*scale>=20) ?? 5000;
    ctx.font="11px system-ui, sans-serif";
    if (unit*scale<w*.47) {
      line(ctx,[7,h-8],[7+unit*scale,h-8],"#b9cdd1");
      text(ctx,unit+" cm",7,h-12,"#b9cdd1");
    }
    if (headingUp) text(ctx,hasYaw ? "Forward" : "Yaw unavailable",w-8,12,"#b9cdd1","right");

    for (const p of [...Array.from({length:16},(_,i)=>i).filter(i=>i!==f),f]) {
      const color=p===f ? "#f8ffff" : rigColors[p];
      function path(lo,hi,alpha) {
        ctx.beginPath();
        let prev=-1;
        for(let t=lo;t<=hi;t++) {
          const k=(t*16+f)*16+p;
          if (!finite(x[k])) {prev=-1;continue;}
          const maxStep=p===f ? 20 : 40;
          const link=prev>=0 && copy[k]===copy[prev] &&
            Math.abs(x[k]-x[prev])<=Math.min(maxStep,block.boundary?.[0]/2 || maxStep) &&
            Math.abs(z[k]-z[prev])<=Math.min(maxStep,block.boundary?.[1]/2 || maxStep);
          if (link) ctx.lineTo(px(k),py(k)); else ctx.moveTo(px(k),py(k));
          prev=k;
        }
        ctx.globalAlpha=alpha;ctx.strokeStyle=color;ctx.lineWidth=p===f?1.9:1;
        ctx.stroke();ctx.globalAlpha=1;
      }
      if (whole && cursor<last) path(cursor,last,p===f?.35:.20);
      path(first,cursor,p===f?.95:.64);
      const k=root+p;
      if (valid && finite(x[k])) {
        const [xx,yy]=[px(k),py(k)];
        point(ctx,[xx,yy],color,p===f?4.7:2.8,p!==f && copy[k]===-1);
        if (p!==f) grid[f].marks.push({x:xx,y:yy,peer:p,copy:copy[k],distance:Math.hypot(x[k]-ox,z[k]-oz)});
      }
    }
  }
}

function getMetricBlock(item,keep=true) {
  if (!keep && !collectiveCache.has(item.key)) return readMetricBlock(item);
  if (!collectiveCache.has(item.key)) {
    const request=readMetricBlock(item);
    collectiveCache.set(item.key,request);
    request.catch(()=>collectiveCache.delete(item.key));
  }
  return collectiveCache.get(item.key);
}

function readMetricBlock(item) {
  return loadRecordingChunk(item.metricsId).then(bytes=>{
      const samples=new Float32Array(bytes);
      if (samples.length!==item.screenN*16*6) throw new Error("Incomplete neighborhood data for "+item.key);
      const usable=item.rigs.filter(r=>{
        let count=0;
        for(let t=0;t<item.screenN;t++) if (finite(samples[(t*16+r-1)*6])) count++;
        return count>=5;
      });
      return {data:samples,n:item.screenN,rigs:item.rigs,usable};
  });
}

function donorGroups(reference) {
  const groups=new Map();
  if (reference==="none") return [];
  for (const item of blocks) {
    if (item.treatment!==block.treatment ||
        (item.run===block.run && item.trial===block.trial) ||
        (reference==="days" && item.day===block.day)) continue;
    const key=item.run+"/"+item.trial;
    if (!groups.has(key)) groups.set(key,[]);
    groups.get(key).push(item);
  }
  return [...groups.values()];
}

async function loadCollectiveMetrics() {
  metricWorker?.terminate();
  const token=++metricRequest, item=block, focal=collectiveFocal;
  metricResult=null;
  overlayCurves=null;
  metricLegend();
  drawCollectiveMetrics();
  $("collective-status").textContent="Loading neighborhood samples…";
  const reference=$("collective-reference").value;
  const rings=$("collective-neighborhood").value==="rings";
  const seconds=+$("collective-smooth").value;
  const groups=donorGroups(reference);
  const dates=new Map();
  for (const group of groups) dates.set(group[0].day,(dates.get(group[0].day) ?? 0)+1);
  $("collective-donors").textContent=dates.size ? "Matching trials by recording date before tracking checks · "+
    [...dates].map(([day,n])=>displayDate(day)+": "+n).join(" · ") : "";
  try {
    const source=await getMetricBlock(item);
    if (token!==metricRequest) return;
    if (!source.rigs.includes(focal)) {
      $("collective-status").textContent=`No recorded poses for VR${focal} in this block.`;
      return;
    }
    const url=URL.createObjectURL(new Blob([$("collective-worker").textContent],{type:"text/javascript"}));
    metricWorker=new Worker(url);
    URL.revokeObjectURL(url);
    const current=metricWorker;
    current.onerror=()=>{if(token===metricRequest) $("collective-status").textContent="Neighborhood calculation failed.";};
    current.onmessage=({data})=>{
      if (token!==metricRequest) return;
      if (data.type==="progress") {
        $("collective-status").textContent=`Calculated ${data.done} of 199 reference draws…`;
      } else if (data.type==="overlay") {
        overlayCurves=data.curves;
        metricLegend();
        drawCollectiveMetrics();
      } else if (data.type==="complete") {
        metricResult=data;
        if (data.stage==="observed" && reference!=="none" && groups.length>=2) {
          $("collective-status").textContent="Observed values ready. Preparing matched-trial bands…";
        } else renderMetricStatus(reference,{...data,donorCount:data.stage==="observed" ? groups.length : data.donorCount});
        metricLegend();
        drawCollectiveMetrics();
      } else if (data.type==="error") $("collective-status").textContent=data.message;
    };
    // First display the full observed curves without waiting for donor files.
    const common={settings:item,block:source,focal,rings,seconds};
    current.postMessage({...common,stage:"observed",groups:[],wantBands:false});
    if ($("collective-overlay").value==="all") current.postMessage({...common,stage:"overlay"});
    if (reference==="none" || groups.length<2) return;
    const donorData=[];
    for (let i=0;i<groups.length;i+=8) {
      const batch=await Promise.all(groups.slice(i,i+8).map(group=>Promise.all(group.map(getMetricBlock))));
      if (token!==metricRequest) return;
      for (const group of batch) {
        const usable=group.filter(b=>b.usable.length).map(b=>({...b,rigs:b.usable}));
        if (usable.length) donorData.push(usable);
      }
    }
    if (token===metricRequest) current.postMessage({...common,
      stage:"reference",groups:donorData,wantBands:true});
  } catch (error) {
    if (token===metricRequest) $("collective-status").textContent=error.message;
  }
}

function renderMetricStatus(reference,{k,donorCount,observedCount,draws}) {
  const observed=`Recorded group: ${observedCount} cubes`;
  $("collective-status").textContent=reference==="none" ? observed :
    k>=2 ? `${observed} · Matched comparison: ${k} cubes per draw · ${donorCount} donor trials · ${draws} draws` :
      `${observed} · ${donorCount} eligible donor trial${donorCount===1?"":"s"} · A reference needs two compatible trials.`;
}

function metricLegend() {
  const entries=[];
  if (metricResult) entries.push(["#245340", "Full recorded group",metricResult.k>=2 &&
    metricResult.k<metricResult.observedCount]);
  if (metricResult?.k>=2 && metricResult.k<metricResult.observedCount) {
    entries.push(["#00765f","Size-matched recorded group",false]);
  }
  if (overlayCurves?.length) entries.push(["#7f8e93","Other recorded focal cubes",false]);
  if (metricResult?.mean) entries.push(
    ["#345e76","Reference mean",false],
    ["#8aaebd","95% random-draw precision of the mean",false],
    ["#cddde2","Middle 95% of reference draws",false]);
  $("collective-legend").replaceChildren(...entries.map(([color,name,dash])=>{
    const row=document.createElement("span"), marker=document.createElement("i");
    marker.style.setProperty("--legend",color);
    if (dash) marker.className="dashed";
    row.append(marker,name);
    return row;
  }));
}

function metricSeries(array,m,r,n) {
  return array?.subarray((m*collectiveRadii.length+r)*n,(m*collectiveRadii.length+r+1)*n);
}

function niceMax(value) {
  if (value<=0) return 1;
  const unit=10**Math.floor(Math.log10(value));
  return ([1,2,2.5,5,10].find(v=>v>=value/unit) ?? 10)*unit;
}

function metricBounds(data) {
  const end=Math.max(1,(data?.n ?? 1)-1), width=+$("collective-time").value;
  if (!width || end<=width) return [0,end];
  if (Math.abs(cursor/hz-metricCenter)>width/2) metricCenter=cursor/hz;
  const start=Math.max(0,Math.min(end-width,metricCenter-width/2));
  return [start,start+width];
}

function drawCollectiveMetrics() {
  if ($("all-focals").hidden) return;
  const m=+$("collective-metric").value, selected=+$("collective-radius").value;
  const data=metricResult, [label,unit,min,fixed]=collectiveMetrics[m];
  const second=Math.min((data?.n ?? 1)-1,Math.round(cursor/hz));
  const extents=$("collective-neighborhood").value==="rings" ? collectiveRings : collectiveRadii;
  const observed=metricSeries(data?.full,m,selected,data?.n)?.[second];
  const actual=metricSeries(data?.actual,m,selected,data?.n)?.[second];
  const baseline=metricSeries(data?.mean,m,selected,data?.n)?.[second];
  const ciLow=metricSeries(data?.meanLow,m,selected,data?.n)?.[second];
  const ciHigh=metricSeries(data?.meanHigh,m,selected,data?.n)?.[second];
  $("collective-value").textContent=data ? [
    elapsed(cursor/hz),
    `Recorded ${fmt(observed)}${unit && finite(observed) ? " "+unit : ""}`,
    ...(data.k>=2 && data.k<data.observedCount ? [`Size-matched ${fmt(actual)}`] : []),
    ...(finite(baseline) ? [`Reference mean ${fmt(baseline)} · precision ${fmt(ciLow)}–${fmt(ciHigh)}`] : [])
  ].join(" · ") : "";
  let max=fixed;
  if (data && max==null) {
    let high=0;
    for (const field of [data.full,data.actual,data.high,...(overlayCurves ?? []).map(pair=>pair[1])]) {
      if (!field) continue;
      for (let r=0;r<collectiveRadii.length;r++) for (const v of metricSeries(field,m,r,data.n)) {
        if (finite(v)) high=Math.max(high,v);
      }
    }
    max=niceMax(high);
  }
  max??=1;
  plot("collective-chart",selected,false);
  radiusCanvases.forEach((canvas,r)=>plot(canvas.id,r,true));

  function plot(id,r,small) {
    const {ctx,w,h}=canvas(id);
    const x0=small ? 30 : 52, x1=w-10, y0=small?25:22, y1=h-23;
    const [start,end]=metricBounds(data), span=end-start;
    const px=t=>x0+(t-start)*(x1-x0)/span, py=v=>y1-(v-min)*(y1-y0)/(max-min);
    const title=small ? extents[r] : `${label} · ${extents[r]}`;
    ctx.font=small ? "600 11px system-ui" : "650 13px system-ui";
    text(ctx,title,x0,y0-7,palette.ink);
    ctx.font="11px system-ui";
    for(let i=0;i<=2;i++) {
      const val=min+(max-min)*i/2, y=py(val);
      line(ctx,[x0,y],[x1,y],palette.grid);
      text(ctx,fmt(val,Number.isInteger(val)?0:1)+(i===2 && !small && unit?" "+unit:""),x0-6,y+3,palette.muted,"right");
    }
    if (!data) return;
    const observed=metricSeries(data.full,m,r,data.n);
    const matched=metricSeries(data.actual,m,r,data.n);
    const low=metricSeries(data.low,m,r,data.n), high=metricSeries(data.high,m,r,data.n);
    const mean=metricSeries(data.mean,m,r,data.n);
    const bandLow=metricSeries(data.meanLow,m,r,data.n), bandHigh=metricSeries(data.meanHigh,m,r,data.n);
    const first=Math.max(0,Math.floor(start)), last=Math.min(data.n-1,Math.ceil(end));
    ctx.save();ctx.beginPath();ctx.rect(x0,y0-1,x1-x0,y1-y0+2);ctx.clip();
    if (activeEvent) {
      ctx.fillStyle="#fbefcf";
      ctx.fillRect(px(activeEvent.start),y0,px(activeEvent.end)-px(activeEvent.start),y1-y0);
    }
    function band(lo,hi,color) {
      if (!lo) return;
      let i=first;
      while(i<=last) {
        if (!finite(lo[i])) {i++;continue;}
        let j=i;
        while(j<last && finite(lo[j+1])) j++;
        ctx.fillStyle=color;
        if (i===j) ctx.fillRect(px(i)-1,py(hi[i]),2,Math.max(1,py(lo[i])-py(hi[i])));
        else {
          ctx.beginPath();ctx.moveTo(px(i),py(hi[i]));
          for(let t=i+1;t<=j;t++) ctx.lineTo(px(t),py(hi[t]));
          for(let t=j;t>=i;t--) ctx.lineTo(px(t),py(lo[t]));
          ctx.closePath();ctx.fill();
        }
        i=j+1;
      }
    }
    band(low,high,"#e3ecef");
    band(bandLow,bandHigh,"#abc5d1");
    trace(mean,"#345e76",[]);
    if (overlayCurves?.length) for (const [rig,curve] of overlayCurves) if (rig!==collectiveFocal) {
      ctx.globalAlpha=.48;
      trace(metricSeries(curve,m,r,data.n),rigColors[rig-1].replace(/\w\w/g,x=>
        Math.round(parseInt(x,16)*.51).toString(16).padStart(2,"0")),[]);
      ctx.globalAlpha=1;
    }
    const matchSmaller=data.k>=2 && data.k<data.observedCount;
    trace(observed,matchSmaller?"#245340":"#00765f",matchSmaller?[4,3]:[]);
    if (matchSmaller) trace(matched,"#00765f",[]);
    const time=Math.min(data.n-1,cursor/hz);
    line(ctx,[px(time),y0],[px(time),y1],"#263945",1);
    ctx.restore();
    const ticks=small?2:6;
    for(let i=0;i<=ticks;i++) text(ctx,elapsed(start+span*i/ticks,0),px(start+span*i/ticks),h-7,palette.muted,
      i===0 ? "left" : i===ticks ? "right" : "center");
    if (!observed?.some(finite)) {
      text(ctx,"Too few tracked neighbors",w/2,(y0+y1)/2,palette.muted,"center");
    } else if (low && !low.some(finite) && !small) {
      text(ctx,"The matched reference has insufficient coverage at this radius",w/2,y0+16,palette.muted,"center");
    }
    function trace(series,color,dash) {
      if (!series) return;
      ctx.beginPath();ctx.strokeStyle=color;ctx.lineWidth=small?1.15:1.75;ctx.setLineDash(dash);
      let valid=false;
      for(let t=first;t<=last;t++) {
        if (finite(series[t])) {if(valid)ctx.lineTo(px(t),py(series[t]));else ctx.moveTo(px(t),py(series[t]));valid=true;}
        else valid=false;
      }
      ctx.stroke();ctx.setLineDash([]);
    }
  }
}

function scrubMetric(event,plot,small) {
  if (!metricResult) return;
  const rect=plot.getBoundingClientRect(), left=small?30:52;
  const fraction=Math.max(0,Math.min(1,(event.clientX-rect.left-left)/(rect.width-left-10)));
  const [start,end]=metricBounds(metricResult);
  stop();
  setCursor((start+fraction*(end-start))*hz,true);
}

function selectViewer(showAll,redraw=true) {
  stop();
  $("global-replay").hidden=true;
  $("replay-tab").setAttribute("aria-pressed","false");
  $("playback-speed").hidden=true;
  $("all-focals").hidden=!showAll;
  $("pair-view").hidden=showAll;
  $("grid-tab").setAttribute("aria-pressed",String(showAll));
  $("pair-tab").setAttribute("aria-pressed",String(!showAll));
  if (!block || !redraw) return;
  if (showAll) {
    setActivePanel();
    if (activeEvent && !metricResult) loadCollectiveMetrics();
  }
  setCursor(cursor,true);
}

makeGrid();
options("collective-focal",Array.from({length:16},(_,i)=>[i+1,`VR${i+1}`]));
options("collective-metric",collectiveMetrics.map(([name],i)=>[i,name]));
options("collective-radius",collectiveRadii.map((name,i)=>[i,name]),2);
$("collective-focal").addEventListener("change",()=>chooseCollectiveFocal(+$("collective-focal").value));
$("collective-metric").addEventListener("change",drawCollectiveMetrics);
$("collective-radius").addEventListener("change",drawCollectiveMetrics);
$("collective-reference").addEventListener("change",()=>{if(block)loadCollectiveMetrics();});
function setNeighborhood() {
  const selected=+$("collective-radius").value;
  const extents=$("collective-neighborhood").value==="rings" ? collectiveRings : collectiveRadii;
  options("collective-radius",extents.map((name,i)=>[i,name]),selected);
}
$("collective-neighborhood").addEventListener("change",()=>{setNeighborhood();if(block)loadCollectiveMetrics();});
for(const id of ["collective-smooth","collective-overlay"]) $(id).addEventListener("change",()=>{if(block)loadCollectiveMetrics();});
$("collective-time").addEventListener("change",()=>{metricCenter=cursor/hz;drawCollectiveMetrics();});
for (const id of ["grid-trail","grid-axes","grid-zoom"]) $(id).addEventListener("change",drawCollectiveFrame);
$("grid-back").addEventListener("click",()=>enlargeFocal(null));
$("grid-tab").addEventListener("click",()=>selectViewer(true));
$("pair-tab").addEventListener("click",()=>selectViewer(false));
$("collective-chart").addEventListener("pointerdown",e=>scrubMetric(e,$("collective-chart"),false));
new ResizeObserver(()=>{drawCollectiveFrame();drawCollectiveMetrics();}).observe($("all-focals"));

const archiveScreen=JSON.parse($("events-data").textContent);
const screenMetricNames=["Nearest gap","Movement polarization","Orientation alignment"];
const screenPlotMetrics=[4,0,2];
const screenMetricUnits=[" cm","",""];

function eventLabel(event) {
  if (event.single) {
    const labels=event.direction==="cohesion" ? ["Closer","Higher polarization","Higher alignment"] :
      ["Farther","Lower polarization","Lower alignment"];
    return labels[event.metric];
  }
  return event.direction==="cohesion" ? "Closer and more ordered" : "Farther and less ordered";
}

function eventEvidence(event) {
  const display=value=>fmt(Math.abs(value)<.005 ? 0 : value);
  return event.metrics.flatMap((m,i)=>{
    if (!finite(m.observed) || !finite(m.mean)) return [];
    return [`${screenMetricNames[i]} ${display(m.observed)} vs ${display(m.mean)}${screenMetricUnits[i]}`];
  }).join(" · ");
}

async function goToFinding(item,event) {
  $("findings").close();
  selectViewer(true,false);
  $("day").value=item.day;
  runOptions(item.day,item.run);
  blockOptions(item.run,item.key);
  $("example").value="";
  if (event) {
    $("collective-neighborhood").value="radius";
    setNeighborhood();
    $("collective-radius").value=event.metric===0 ? "4" : "2";
    $("collective-reference").value="trials";
    $("collective-metric").value=String(screenPlotMetrics[event.metric]);
    $("collective-smooth").value="30";
    $("collective-time").value="90";
    $("grid-trail").value="12";
    $("grid-zoom").value="auto";
  }
  const second=event ? (event.start+event.end)/2 : 0;
  await chooseBlock(item.key,event ? {focalRig:event.focus,second} : undefined);
  if (!event || block?.key!==item.key) return;
  const note=$("finding-context");
  activeEvent=event;
  $("archived-neighborhood").hidden=false;
  loadCollectiveMetrics();
  note.textContent=`${elapsed(event.start,0)}–${elapsed(event.end,0)} · ${eventLabel(event)} · ${event.k} matched cubes. `+
    `Screening window means across focal cubes, recorded vs reference. ${eventEvidence(event)}.`;
  note.hidden=false;
  enlargeFocal(collectiveFocal);
  setCursor(second*hz,true);
  $("finding-context").scrollIntoView({block:"nearest"});
}

function renderFindings() {
  const events=archiveScreen.events ?? [], coverage=archiveScreen.coverage ?? [];
  const day=$("finding-day").value, filter=$("finding-kind").value;
  const screened=coverage.filter(row=>row.status==="Screened").length;
  const windows=rows=>new Set(rows.map(e=>e.key+"/"+e.start)).size;
  $("findings-summary").textContent=coverage.length
    ? `${screened} of ${coverage.length} blocks screened · ${windows(events.filter(e=>!e.single))} windows with spacing and ordering signals · ${windows(events.filter(e=>e.single))} windows with single-signal flags. Flags use 30 s windows and a within-block reference threshold.`
    : "Build the archive screen to populate findings.";
  const list=$("findings-list");
  const source=filter==="coverage" ? coverage : events.filter(e=>
    filter==="all" || (!e.single && (filter==="joint" || e.direction===filter)));
  const selected=source.filter(row=>!day || row.day===day);
  list.replaceChildren(...selected.map(row=>{
    const item=blocks.find(b=>b.key===row.key);
    if (!item) return document.createElement("span");
    const button=document.createElement("button"), heading=document.createElement("strong"), body=document.createElement("span");
    button.type="button";button.className="finding";
    const timing=`${displayDate(item.day)} · ${runClock(item.run)} · B${item.block}`;
    const condition=item.generated==null ? item.condition : item.generated+" generated";
    if (filter==="coverage") {
      heading.textContent=timing+" · "+row.status;
      body.textContent=[condition,row.donors==null ? "" : `${row.donors} matching donor trials`,
        row.k ? `${row.k} matched cubes` : "",row.events.length ? `${row.events.length} flagged windows` : ""].filter(Boolean).join(" · ");
    } else {
      heading.textContent=`${timing} · ${elapsed(row.start,0)}–${elapsed(row.end,0)} · ${eventLabel(row)}`;
      body.textContent=`${condition} · ${row.k} matched cubes · Open VR${row.focus} · ${eventEvidence(row)}`;
    }
    button.append(heading,body);
    button.addEventListener("click",()=>goToFinding(item,filter==="coverage" ? null : row));
    return button;
  }));
  if (!selected.length) list.textContent="No windows match this selection.";
}

options("finding-day",[["","All dates"],...[...new Set(blocks.map(b=>b.day))].map(d=>[d,displayDate(d)])]);
for(const id of ["finding-day","finding-kind"]) $(id).addEventListener("change",renderFindings);
$("findings-open").addEventListener("click",renderFindings);
