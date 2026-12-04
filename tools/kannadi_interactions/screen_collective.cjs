"use strict";

// Screen archived blocks against matched cross-trial assemblies. Run on a built viewer.
const fs=require("node:fs");
const path=require("node:path");
const zlib=require("node:zlib");
const os=require("node:os");
const {Worker,isMainThread,parentPort,workerData}=require("node:worker_threads");
const {assignTrials,rng}=require("./collective_worker.js");

const STRIDE=3, WINDOW=30, DRAWS=119, FIT=40;
const finite=Number.isFinite, rigWidth=96;
const columns=["nearest_cm","movement_polarization","orientation_alignment"];
const cache=new Map();
const wrap=(v,p)=>v-p*Math.round(v/p);

function load(block,directory) {
  if (cache.has(block.key)) return cache.get(block.key);
  const chunk=fs.readFileSync(path.join(directory,"recording-data",block.metricsId+".js"),"utf8");
  const encoded=chunk.match(/="([A-Za-z0-9+/=]+)"/)?.[1];
  if (!encoded) throw new Error("Missing metric chunk for "+block.key);
  const bytes=zlib.inflateSync(Buffer.from(encoded,"base64"));
  const data=new Float32Array(bytes.buffer,bytes.byteOffset,bytes.byteLength/4);
  if (data.length!==block.screenN*rigWidth) throw new Error("Bad metric chunk for "+block.key);
  const rigs=block.rigs.filter(r=>{
    let count=0;
    for(let i=0;i<block.screenN;i++) if (finite(data[i*rigWidth+(r-1)*6])) count++;
    return count>=12;
  });
  const result={data,rigs};
  cache.set(block.key,result);
  return result;
}

function tree(points,axis=0) {
  if (!points.length) return null;
  const sorted=points.slice().sort((a,b)=>a[axis]-b[axis]), i=sorted.length>>1;
  return {point:sorted[i],axis,left:tree(sorted.slice(0,i),1-axis),right:tree(sorted.slice(i+1),1-axis)};
}
function closeSquared(x,z,node,best) {
  if (!node) return best;
  const dx=x-node.point[0],dz=z-node.point[1],d=dx*dx+dz*dz;
  best=Math.min(best,d);
  const axis=node.axis ? dz : dx;
  best=closeSquared(x,z,axis<0?node.left:node.right,best);
  return axis*axis<best ? closeSquared(x,z,axis<0?node.right:node.left,best) : best;
}

function geometry(block) {
  const box=block.boundary, offsets=block.offsets, walkingOnly=block.walkingOnly, seam=block.seamless;
  const lookup=!box && offsets?.length>2 ? tree(offsets) : null;
  return function distance(ax,az,bx,bz,moving) {
    const dx=bx-ax,dz=bz-az;
    if (!offsets || (walkingOnly && !moving)) {
      if (!box) return dx*dx+dz*dz;
      const x=wrap(dx,box[0]),z=wrap(dz,box[1]);
      return x*x+z*z;
    }
    if (lookup) return closeSquared(-dx,-dz,lookup,Infinity);
    let best=Infinity;
    for (let j=0;j<offsets.length;j++) {
      const o=offsets[j];
      let x=dx+o[0],z=dz+o[1];
      if (box) {
        if (seam) {x=wrap(x,box[0]);z=wrap(z,box[1]);}
        else {x=wrap(bx+o[0],box[0])-ax;z=wrap(bz+o[1],box[1])-az;}
      }
      const d=x*x+z*z;
      if (d<best) best=d;
    }
    return best;
  };
}

function groupSeries(channels,n,distance) {
  const windows=Math.floor(n/WINDOW);
  const sums=new Float64Array(windows*3), counts=new Uint16Array(sums.length);
  const focal=new Float64Array(windows*16*3), focalN=new Uint16Array(focal.length);
  const poses=[];
  for (let w=0;w<windows;w++) {
    for(let t=w*WINDOW;t<(w+1)*WINDOW;t+=STRIDE) {
      poses.length=0;
      for (const [rig,{data,base}] of channels) {
        const i=t*rigWidth+base;
        if (!finite(data[i]) || !finite(data[i+1])) continue;
        const yaw=data[i+4]*Math.PI/180;
        poses.push([rig,data[i],data[i+1],data[i+2],data[i+3],Math.sin(yaw),Math.cos(yaw)]);
      }
      if (poses.length<2) continue;
      for (const a of poses) {
        let near=Infinity, x=finite(a[3])?a[3]:0, z=finite(a[4])?a[4]:0, nw=+finite(a[3]);
        let orient=0,nhead=0;
        for (const b of poses) {
          if (a===b) continue;
          const d=distance(a[1],a[2],b[1],b[2],finite(b[3]));
          near=Math.min(near,d);
          if (d>400) continue;
          if (finite(b[3])) {x+=b[3];z+=b[4];nw++;}
          if (finite(a[5]) && finite(b[5])) {orient+=a[5]*b[5]+a[6]*b[6];nhead++;}
        }
        const values=[Math.sqrt(near),nw>=2?Math.min(1,Math.hypot(x,z)/nw):NaN,nhead?orient/nhead:NaN];
        for (let m=0;m<3;m++) if (finite(values[m])) {
          const index=w*3+m, at=(w*16+a[0]-1)*3+m;
          sums[index]+=values[m];counts[index]++;
          focal[at]+=values[m];focalN[at]++;
        }
      }
    }
  }
  return {
    values:Float64Array.from(sums,(x,i)=>counts[i]>=12?x/counts[i]:NaN),
    focal:Float64Array.from(focal,(x,i)=>focalN[i]>=3?x/focalN[i]:NaN)
  };
}

function average(rows,size,required=Math.ceil(rows.length/2)) {
  const sums=new Float64Array(size), n=new Uint16Array(size);
  for (const row of rows) for(let j=0;j<size;j++) if(finite(row[j])) {sums[j]+=row[j];n[j]++;}
  return Float64Array.from(sums,(x,i)=>n[i]>=Math.max(1,required)?x/n[i]:NaN);
}
function stats(rows,size,required=Math.ceil(rows.length*.6)) {
  return Array.from({length:size},(_,i)=>{
    const x=rows.map(row=>row[i]).filter(finite);
    if(x.length<required) return null;
    const mean=x.reduce((s,v)=>s+v,0)/x.length;
    const sd=Math.sqrt(x.reduce((s,v)=>s+(v-mean)**2,0)/Math.max(1,x.length-1));
    x.sort((a,b)=>a-b);
    return {mean,sd,low:x[Math.floor(.025*(x.length-1))],high:x[Math.ceil(.975*(x.length-1))]};
  });
}
function score(row,fitted,w,direction,single) {
  const z = m => {
    const v=fitted[w*3+m];
    return v && v.sd>(m===0?.025:.005) && finite(row[w*3+m]) ? (row[w*3+m]-v.mean)/v.sd : -Infinity;
  };
  const reverse=direction==="separation";
  const values=[z(0),z(1),z(2)].map(v=>finite(v)?v*(reverse?-1:1):-Infinity);
  if (finite(values[0])) values[0]*=-1;
  const alignment=Math.max(values[1],values[2]);
  return single ? Math.max(...values) : Math.min(values[0],alignment);
}

function screen(block,catalog,directory) {
  const result={key:block.key,day:block.day,duration:block.duration,generated:block.generated,events:[]};
  const source=load(block,directory);
  if (block.screenN<WINDOW || source.rigs.length<2) return {...result,status:"Insufficient tracking or duration"};
  const groups=new Map();
  for(const other of catalog) {
    if (other.treatment!==block.treatment || (other.run===block.run && other.trial===block.trial) || other.screenN<WINDOW) continue;
    const donor=load(other,directory);
    if (!donor.rigs.length) continue;
    const key=other.run+"/"+other.trial;
    if (!groups.has(key)) groups.set(key,[]);
    groups.get(key).push(donor);
  }
  if(groups.size<2) return {...result,status:"Fewer than two matching donor trials",donors:groups.size};
  // This screen has no designated focal. The matching routine returns the
  // maximum set of independently sampled, channel-matched donor trajectories.
  const draws=[], observed=[], memo=new Map(), baseline=[...groups.values()];
  const random=rng(4318+block.block);
  const distance=geometry(block);
  const full=new Map(source.rigs.map(r=>[r,{data:source.data,base:(r-1)*6}]));
  let k=0;
  for(let i=0;i<DRAWS;i++) {
    const assembly=assignTrials(null,source.rigs,baseline,random);
    if (assembly.size<2) break;
    k=assembly.size;
    const key=[...assembly.keys()].sort((a,b)=>a-b).join(",");
    if (!memo.has(key)) {
      const sub=new Map([...assembly.keys()].map(r=>[r,full.get(r)]));
      memo.set(key,groupSeries(sub,block.screenN,distance));
    }
    observed.push(memo.get(key));
    draws.push(groupSeries(assembly,block.screenN,distance));
  }
  if(draws.length!==DRAWS) return {...result,status:"Fewer than two compatible cube channels",donors:groups.size};
  const windows=Math.floor(block.screenN/WINDOW), dim=windows*3;
  const values=average(observed.map(x=>x.values),dim);
  const fitted=stats(draws.slice(0,FIT).map(x=>x.values),dim);
  const all=stats(draws.map(x=>x.values),dim);
  const nc=windows*16*3;
  const focalObserved=average(observed.map(x=>x.focal),nc,6);
  const focalNull=stats(draws.map(x=>x.focal),nc,6);
  if(!fitted.some(Boolean) || !values.some(finite)) {
    return {...result,status:"Insufficient matched window coverage",donors:groups.size,k};
  }

  for (const single of [false,true]) {
    const maxima=draws.slice(FIT).map(draw=>{
      let max=-Infinity;
      for(let w=0;w<windows;w++) for(const direction of ["cohesion","separation"]) {
        max=Math.max(max,score(draw.values,fitted,w,direction,single));
      }
      return max;
    }).filter(finite);
    if(maxima.length<40) continue;
    for(let w=0;w<windows;w++) for(const direction of ["cohesion","separation"]) {
      if (single && result.events.some(e=>e.start===w*WINDOW && e.direction===direction)) continue;
      const strength=score(values,fitted,w,direction,single);
      const p=(1+maxima.filter(x=>x>=strength).length)/(1+maxima.length);
      if (!(strength>0) || p>.05) continue;
      const reverse=direction==="separation";
      const effectSign=reverse ? [1,-1,-1] : [-1,1,1];
      const signed=columns.map((_,m)=>all[w*3+m] && finite(values[w*3+m])
        ? (values[w*3+m]-all[w*3+m].mean)*effectSign[m]/Math.max(.00001,all[w*3+m].sd) : -Infinity);
      const metric=(single ? signed.indexOf(Math.max(...signed)) : signed[1]>=signed[2] ? 1 : 2);
      let focus=source.rigs[0], best=-Infinity;
      for(const r of source.rigs) {
        const i=(w*16+r-1)*3+metric;
        const ref=focalNull[i];
        if (!ref || !finite(focalObserved[i])) continue;
        const value=(focalObserved[i]-ref.mean)*effectSign[metric];
        if(value>best) {best=value;focus=r;}
      }
      result.events.push({
        start:w*WINDOW,end:(w+1)*WINDOW,direction,single,p,strength,focus,metric,
        metrics:columns.map((id,m)=>({id,observed:values[w*3+m],...all[w*3+m]}))
      });
    }
  }
  return {...result,status:"Screened",donors:groups.size,k,windows};
}

function catalogAt(file) {
  const html=fs.readFileSync(file,"utf8");
  const json=html.match(/<script type="application\/json" id="catalog">([^<]+)<\/script>/)?.[1];
  if(!json) throw new Error("Expected an existing built Kannadi viewer");
  return JSON.parse(json).blocks.filter(block=>block.mode!=="Swarm");
}

function csvCell(value) {
  return value==null ? "" : `"${String(value).replaceAll('"','""')}"`;
}

async function main() {
  const [file,out,workerLimit]=process.argv.slice(2);
  if(!file || !out) throw new Error("Usage: node screen_collective.cjs <viewer.html> <output-directory> [workers]");
  const catalog=catalogAt(file), directory=path.dirname(file);
  const count=Math.max(1,Math.min(Number(workerLimit)||8,os.availableParallelism(),catalog.length));
  const jobs=Array.from({length:count},()=>[]);
  catalog.forEach((b,i)=>jobs[i%count].push(b));
  let done=0;
  const groups=await Promise.all(jobs.map(items=>new Promise((resolve,reject)=>{
    const worker=new Worker(__filename,{workerData:{items,catalog,directory}});
    worker.on("message",m=>{
      if(m.results) resolve(m.results);
      else if(++done%20===0) console.log(`Scanned ${done} / ${catalog.length}`);
    });
    worker.on("error",reject);
    worker.on("exit",code=>{if(code!==0) reject(new Error("Worker stopped with status "+code));});
  })));
  const coverage=groups.flat().sort((a,b)=>a.key.localeCompare(b.key));
  const events=coverage.flatMap(({key,day,k,donors,generated,events})=>events.map(e=>({key,day,k,donors,generated,...e})));
  events.sort((a,b)=>Number(a.single)-Number(b.single)||a.p-b.p||b.strength-a.strength);
  fs.mkdirSync(out,{recursive:true});
  fs.writeFileSync(path.join(out,"collective_events.json"),JSON.stringify({
    window:WINDOW,stride:STRIDE,draws:DRAWS,fit:FIT,events,coverage
  }));
  function writeCsv(name,keys,rows) {
    fs.writeFileSync(path.join(out,name),keys.join(",")+"\n"+rows.map(row=>row.map(csvCell).join(",")).join("\n")+"\n");
  }
  writeCsv("collective_screen_coverage.csv",["block","date","generated","status","matched_cubes","donor_trials","windows","flagged_windows"],
    coverage.map(r=>[r.key,r.day,r.generated,r.status,r.k,r.donors,r.windows,r.events.length]));
  writeCsv("collective_events.csv",["block","date","generated","start_s","end_s","direction","single_metric","within_block_p",
    "focal","matched_cubes","donor_trials","metric","recorded","null_mean","null_low","null_high"],
    events.flatMap(e=>e.metrics.map(m=>[e.key,e.day,e.generated,e.start,e.end,e.direction,e.single,e.p,e.focus,e.k,e.donors,m.id,m.observed,m.mean,m.low,m.high])));
  console.log(`Scanned ${coverage.length} blocks. ${events.length} flagged windows in ${new Set(events.map(e=>e.key)).size} blocks.`);
}

if(isMainThread) main().catch(error=>{console.error(error);process.exitCode=1;});
else {
  const {items,catalog,directory}=workerData;
  const results=items.map(b=>{const r=screen(b,catalog,directory);parentPort.postMessage({done:true});return r;});
  parentPort.postMessage({results});
}
