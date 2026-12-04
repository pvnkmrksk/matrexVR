"use strict";

const RADII = [5, 10, 20, 40, Infinity];
const RINGS = [1, 2, 3, 4, Infinity];
const METRICS = ["polarization", "heading", "alignment", "velocity", "nearest", "spacing", "msd", "voronoi", "count", "nearestHeading"];
const DRAWS = 199;
const finite = Number.isFinite;
const size = RADII.length * METRICS.length;
const width = 16 * 6;
const wrap = (v, span) => v - span * Math.round(v / span);
const configuredHeadingMetrics = new Set(["swarmAlignment","towardSwarm","againstSwarm"]);

function rng(seed) {
  return () => {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return seed / 4294967296;
  };
}

function shuffled(values, random) {
  const order = values.slice();
  for (let i=order.length-1;i>0;i--) {
    const j=Math.floor(random()*(i+1));
    [order[i],order[j]]=[order[j],order[i]];
  }
  return order;
}

function heading(yaw) {
  const a=yaw*Math.PI/180;
  return [Math.sin(a),Math.cos(a)];
}

function relative(x,z,px,pz,walking,settings) {
  const {boundary,offsets,walkingOnly,seamless}=settings;
  let dx=x-px, dz=z-pz;
  if (!offsets || (walkingOnly && !walking)) {
    return boundary ? [wrap(dx,boundary[0]),wrap(dz,boundary[1])] : [dx,dz];
  }
  let best=Infinity, bx=dx, bz=dz;
  for (const [ox,oz] of offsets) {
    dx=x+ox; dz=z+oz;
    if (boundary) {
      dx=wrap(dx,boundary[0]); dz=wrap(dz,boundary[1]);
    }
    dx-=px; dz-=pz;
    if (boundary && seamless) {
      dx=wrap(dx,boundary[0]); dz=wrap(dz,boundary[1]);
    }
    const distance=dx*dx+dz*dz;
    if (distance<best) {best=distance;bx=dx;bz=dz;}
  }
  return [bx,bz];
}

function sharesVoronoiEdge(sites,a,b) {
  const origin=sites[a], p=sites[b];
  const x=p.x-origin.x,z=p.z-origin.z;
  if (x*x+z*z<1e-10) return false;
  // Intersect the other sites' constraints along the origin–peer bisector.
  let low=-Infinity, high=Infinity;
  for (let j=0;j<sites.length;j++) {
    if (j===a || j===b) continue;
    const q=sites[j], qx=q.x-origin.x, qz=q.z-origin.z;
    const slope=2*(-z*qx+x*qz), rhs=qx*qx+qz*qz-x*qx-z*qz;
    if (Math.abs(slope)<1e-8) {
      if (rhs < -1e-8) return false;
    } else if (slope>0) high=Math.min(high,rhs/slope);
    else low=Math.max(low,rhs/slope);
    if (high-low<=1e-8) return false;
  }
  return true;
}

function voronoiNeighbors(peers, rings) {
  // Only ring views need graph hops beyond the focal cell.
  if (!peers.length) return [];
  const sites=[{x:0,z:0},...peers];
  const first=[];
  const seen=new Set([0]);let frontier=[0];
  for (let hop=1;hop<=(rings?4:1) && frontier.length;hop++) {
    const next=[];
    for (const a of frontier) for(let j=1;j<sites.length;j++) {
      if (seen.has(j) || !sharesVoronoiEdge(sites,a,j)) continue;
      seen.add(j);next.push(j);sites[j].ring=hop;
      if (hop===1 && peers.length>=2) first.push(sites[j]);
    }
    frontier=next;
  }
  return first;
}

function track(block, rig) {
  return {data:block.data,base:(rig-1)*6,rig,motion:block.motion?.[rig],swarm:block.swarm?.[rig]};
}

function measures(focal, others, n, settings, rings=false) {
  const result=new Float32Array(size*n).fill(NaN);
  const put=(metric,r,t,value)=>{result[(metric*RADII.length+r)*n+t]=value;};
  for (let t=0;t<n;t++) {
    const k=t*width, f=k+focal.base, a=focal.data;
    const px=a[f], pz=a[f+1];
    if (!finite(px) || !finite(pz)) continue;
    const fx=a[f+2], fz=a[f+3], fy=a[f+4], focalMSD=a[f+5], [hx,hz]=heading(fy);
    const peers=[];
    for (const other of others) {
      const o=k+other.base, b=other.data;
      if (!finite(b[o]) || !finite(b[o+1])) continue;
      const vx=b[o+2],vz=b[o+3],yaw=b[o+4];
      const [x,z]=relative(b[o],b[o+1],px,pz,finite(vx),settings);
      const [ux,uz]=heading(yaw);
      peers.push({x,z,d:Math.hypot(x,z),vx,vz,ux,uz,msd:b[o+5]});
    }
    const voronoi=voronoiNeighbors(peers,rings);
    peers.sort((a,b)=>rings ? (a.ring ?? 99)-(b.ring ?? 99)||a.d-b.d : a.d-b.d);
    const cutoff = p => rings ? (p.ring ?? Infinity) : p.d;
    let point=0, headN=+finite(hx), walkN=+finite(fx);
    let headX=finite(hx)?hx:0, headZ=finite(hz)?hz:0, walkX=finite(fx)?fx:0, walkZ=finite(fz)?fz:0;
    let orient=0, orientN=0, velocity=0, velocityN=0, dist=0,nearest;
    let squares=finite(focalMSD)?focalMSD:0, squareN=+finite(focalMSD);
    for (let r=0;r<RADII.length;r++) {
      const radius=(rings ? RINGS : RADII)[r];
      while (point<peers.length && cutoff(peers[point])<=radius) {
        const p=peers[point++];
        if (!nearest || p.d<nearest.d) nearest=p;
        dist+=p.d;
        if (finite(p.ux)) {
          headX+=p.ux;headZ+=p.uz;headN++;
          if (finite(hx)) {orient+=hx*p.ux+hz*p.uz;orientN++;}
        }
        if (finite(p.vx)) {
          walkX+=p.vx;walkZ+=p.vz;walkN++;
          if (finite(fx)) {velocity+=fx*p.vx+fz*p.vz;velocityN++;}
        }
        if (finite(p.msd)) {squares+=p.msd;squareN++;}
      }
      put(0,r,t,walkN>=2 ? Math.min(1,Math.hypot(walkX,walkZ)/walkN) : NaN);
      put(1,r,t,headN>=2 ? Math.min(1,Math.hypot(headX,headZ)/headN) : NaN);
      put(2,r,t,orientN ? orient/orientN : NaN);
      put(3,r,t,velocityN ? velocity/velocityN : NaN);
      put(4,r,t,nearest?.d ?? NaN);
      put(5,r,t,point ? dist/point : NaN);
      put(6,r,t,squareN>=2 ? squares/squareN : NaN);
      let count=0,total=0;
      for (const p of voronoi) if (cutoff(p)<=radius) {count++;total+=p.d;}
      put(7,r,t,count ? total/count : NaN);
      put(8,r,t,point);
      put(9,r,t,nearest ? hx*nearest.ux+hz*nearest.uz : NaN);
    }
  }
  return result;
}

function smoothCurves(values,n,seconds) {
  if (seconds<=1) return values;
  const result=new Float32Array(values.length).fill(NaN);
  const left=Math.floor((seconds-1)/2), right=seconds-left;
  const min=Math.max(3,Math.ceil(seconds/3));
  for(let offset=0;offset<values.length;offset+=n) {
    let total=0,count=0;
    for(let i=0;i<n;i++) {
      const v=values[offset+i];
      if(finite(v)) {total+=v;count++;}
      if(i+1<seconds) continue;
      if(count>=min) result[offset+i-right+1]=total/count;
      const old=values[offset+i-seconds+1];
      if(finite(old)) {total-=old;count--;}
    }
  }
  return result;
}

function recordedCurves(block,focal,settings,rings,seconds) {
  return smoothCurves(measures(track(block,focal),block.rigs.filter(r=>r!==focal).map(r=>track(block,r)),
    block.n,settings,rings),block.n,seconds);
}

function assignTrials(focal, rigs, groups, random) {
  const choices=new Map(rigs.map(r=>[r,shuffled(groups.flatMap((blocks,i)=>
    blocks.some(b=>b.rigs.includes(r)) ? [i] : []),random)]));
  const assignments=new Map();
  function find(rig, visited) {
    for (const donor of choices.get(rig)) {
      if (visited.has(donor)) continue;
      visited.add(donor);
      if (!assignments.has(donor) || find(assignments.get(donor),visited)) {
        assignments.set(donor,rig);
        return true;
      }
    }
    return false;
  }
  if (focal!=null && !find(focal,new Set())) return new Map();
  for (const rig of shuffled(rigs.filter(r=>r!==focal),random)) find(rig,new Set());
  return new Map([...assignments].map(([i,rig])=>{
    const candidates=groups[i].filter(b=>b.rigs.includes(rig));
    const source=candidates[Math.floor(random()*candidates.length)];
    return [rig,{...track(source,rig),source:source.key}];
  }));
}

function calculate(settings, block, focal, groups, wantBands, rings=false, seconds=30) {
  const n=block.n;
  const rigs=[...new Set(block.rigs)];
  const target=track(block,focal);
  const smooth = values => smoothCurves(values,n,seconds);
  const full=recordedCurves(block,focal,settings,rings,seconds);
  const base={n,full,observedCount:rigs.length,donorCount:groups.length};
  if (!wantBands || groups.length<2 || !rigs.includes(focal)) return {...base,k:0};
  const random=rng(4318+focal+settings.block);
  const available=assignTrials(focal,rigs,groups,random).size;
  if (available<2) return {...base,k:0};
  const accum=new Float64Array(size*n), counts=new Uint16Array(size*n);
  const refs=[];
  for (let i=0;i<DRAWS;i++) {
    const donors=assignTrials(focal,rigs,groups,random);
    if (donors.size!==available) continue;
    const subset=[...donors.keys()].filter(r=>r!==focal);
    refs.push(smooth(measures(donors.get(focal),subset.map(r=>donors.get(r)),n,settings,rings)));
    if (available<rigs.length) {
      const matched=smooth(measures(target,subset.map(r=>track(block,r)),n,settings,rings));
      for (let j=0;j<matched.length;j++) if (finite(matched[j])) {accum[j]+=matched[j];counts[j]++;}
    }
    if ((i+1)%50===0) postMessage({type:"progress",done:i+1});
  }
  const low=new Float32Array(full.length).fill(NaN), high=low.slice(), mean=low.slice();
  const meanLow=low.slice(), meanHigh=low.slice();
  const actual=available===rigs.length ? full : Float32Array.from(accum,(sum,j)=>counts[j]>=20 ? sum/counts[j] : NaN);
  const q=(values,p)=>{
    const at=(values.length-1)*p, j=Math.floor(at), k=Math.ceil(at);
    return values[j]+(values[k]-values[j])*(at-j);
  };
  for (let j=0;j<full.length;j++) {
    const values=[];
    for (const ref of refs) if (finite(ref[j])) values.push(ref[j]);
    if (values.length<Math.max(20,Math.ceil(refs.length*.5))) continue;
    values.sort((a,b)=>a-b);
    low[j]=q(values,.025); high[j]=q(values,.975);
    const center=values.reduce((sum,v)=>sum+v,0)/values.length;
    const se=Math.sqrt(values.reduce((sum,v)=>sum+(v-center)**2,0)/(values.length*(values.length-1)));
    mean[j]=center;
    meanLow[j]=Math.max(values[0],center-1.96*se);
    meanHigh[j]=Math.min(values.at(-1),center+1.96*se);
  }
  return {...base,k:available,actual,low,high,mean,meanLow,meanHigh,draws:refs.length};
}

function prepareTracks(block, settings, filter) {
  block.settings = settings;
  block.motion = {};
  const {boundary} = settings;
  block.rigs = block.rigs.filter(rig => {
    const {base,data} = track(block,rig);
    const motion = new Float32Array(block.n*3).fill(NaN);
    let known=0, moving=0;
    for (let t=0;t+1<block.n;t++) {
      const i=t*width+base, j=i+width;
      let dx=data[j]-data[i], dz=data[j+1]-data[i+1];
      if (boundary) {dx=wrap(dx,boundary[0]);dz=wrap(dz,boundary[1]);}
      const speed=Math.hypot(dx,dz);
      if (!finite(speed) || speed>100) continue;
      motion[t*3]=speed;
      known++;
      if (speed>0 && speed>=filter.speed) {
        motion[t*3+1]=dx/speed;
        motion[t*3+2]=dz/speed;
        moving++;
      }
    }
    block.motion[rig]=motion;
    return !filter.fraction || (known>0 && moving/known>=filter.fraction);
  });
  block.usable=block.usable.filter(rig=>block.rigs.includes(rig));
}

function packNeighbors(focal, points, settings, options) {
  const {target,rings,radius,filter}=options;
  if (target==="swarm") {
    const frame=focal.swarm;
    if (!frame?.length) return null;
    const neighbors=[];
    for (let i=0;i<frame.length;i+=2) {
      const x=frame[i]-focal.x, z=frame[i+1]-focal.z, d=Math.hypot(x,z);
      if (d<=radius) neighbors.push({x,z,d});
    }
    return neighbors;
  }
  if (target==="avatars" && !settings.offsets) return null;
  const geometry=target==="avatars" ? settings : {...settings,offsets:null};
  const neighbors=[];
  for (const peer of points) {
    if (peer===focal || (filter.sample==="neighbors" && !finite(peer.vx)) ||
        (target==="avatars" && settings.walkingOnly && !peer.visibleWalking)) continue;
    const [x,z]=relative(peer.x,peer.z,focal.x,focal.z,peer.visibleWalking,geometry);
    const d=Math.hypot(x,z);
    if (rings || d<=radius) neighbors.push({...peer,x,z,d});
  }
  if (!rings || radius===Infinity) return neighbors;
  voronoiNeighbors(neighbors,true);
  return neighbors.filter(peer=>peer.ring<=radius);
}

function focalValue(focal, points, settings, options) {
  const {metric}=options;
  if (configuredHeadingMetrics.has(metric)) {
    if (!settings.swarmFlow || !finite(focal.vx)) return NaN;
    const [x,z]=heading(settings.swarmFlow.mu);
    const cosine=focal.vx*x+focal.vz*z;
    if (metric==="towardSwarm") return Number(cosine>=Math.SQRT1_2);
    if (metric==="againstSwarm") return Number(cosine<=-Math.SQRT1_2);
    return Math.max(-1,Math.min(1,cosine));
  }
  const peers=packNeighbors(focal,points,settings,options);
  if (!peers) return NaN;
  if (metric==="count") return peers.length;
  if (metric==="order" || metric==="headingOrder" || metric==="msd") {
    const [x,z]=metric==="order" ? ["vx","vz"] : metric==="headingOrder" ? ["hx","hz"] : ["msd",null];
    let a=0,b=0,count=0;
    for (const p of [focal,...peers]) if (finite(p[x])) {
      a+=p[x];b+=z ? p[z] : 0;count++;
    }
    if (metric==="msd") return count ? a/count : NaN;
    return count>=2 ? Math.min(1,Math.hypot(a,b)/count) : NaN;
  }
  if (!peers.length) return NaN;
  if (metric==="spacing") return peers.reduce((sum,p)=>sum+p.d,0)/peers.length;
  const nearest=peers.reduce((a,b)=>a.d<=b.d ? a : b);
  if (metric==="nearest") return nearest.d;
  if (metric==="alignment") return focal.hx*nearest.hx+focal.hz*nearest.hz;
  if (metric==="velocity") return focal.vx*nearest.vx+focal.vz*nearest.vz;
  return metric==="towardNearest" && nearest.d>0 ? (focal.vx*nearest.x+focal.vz*nearest.z)/nearest.d : NaN;
}

function pooledValues(tracks,n,settings,options,individuals) {
  const result=new Float32Array(n).fill(NaN);
  const {focal,filter}=options;
  for (let t=0;t<n;t++) {
    const points=[];
    for (const sample of tracks) {
      const {data,base,shift,rotation,motion,rig,swarm}=sample;
      const second=shift===undefined ? t : (t+shift)%(data.length/width);
      const i=second*width+base;
      if (!finite(data[i]) || !finite(data[i+1])) continue;
      const [hx,hz]=heading(data[i+4]);
      let vx=motion[second*3+1], vz=motion[second*3+2];
      if (rotation) {
        const [sin,cos]=rotation;
        [vx,vz]=[vx*cos+vz*sin,vz*cos-vx*sin];
      }
      points.push({x:data[i],z:data[i+1],vx,vz,hx,hz,msd:data[i+5],rig,
        visibleWalking:finite(data[i+2]),swarm:swarm?.get(t)});
    }
    let sum=0,count=0;
    for (const p of points) {
      if ((focal && p.rig!==focal) || (filter.sample!=="all" && !finite(p.vx))) continue;
      const value=focalValue(p,points,settings,options);
      if (finite(value)) {
        const curve=individuals?.get(p.rig);
        if (curve) curve[t]=value;
        sum+=value;count++;
      }
    }
    if (count) result[t]=sum/count;
  }
  return result;
}

function pooled(data) {
  const {block,settings,seconds,reference,groups,target,focal,filter}=data;
  const blank=reference==="blank" || reference==="blankMix";
  const intact=reference==="blank" || reference==="comparison" || reference==="recorded";
  const n=block.n;
  prepareTracks(block,settings,filter);
  const independentFocals=target==="swarm" || configuredHeadingMetrics.has(data.metric);
  const included=rig=>!focal || !independentFocals || rig===focal;
  const observedRigs=block.rigs.filter(included), rigs=block.usable.filter(included);
  const tracks=observedRigs.map(r=>track(block,r));
  const individuals=data.individuals && !focal ? new Map(block.rigs.map(r=>[r,new Float32Array(n).fill(NaN)])) : null;
  const calculate=(tracks,referenceSettings=settings,referenceTarget=target)=>
    pooledValues(tracks,n,referenceSettings,{...data,target:referenceTarget});
  const raw=pooledValues(tracks,n,settings,data,individuals);
  const smooth=values=>{
    const smoothed=smoothPooled(values,seconds);
    if ((target==="swarm" || filter.sample!=="all") && smoothed!==values) {
      for (let t=0;t<n;t++) if (!finite(values[t])) smoothed[t]=NaN;
    }
    return smoothed;
  };
  const full=smooth(raw), base={full,k:0,draws:0};
  if (data.stage==="pooledSeries") return base;
  if (individuals) {
    const curves=[...individuals.values()].map(smooth);
    base.spread=Float32Array.from(full,(_,t)=>{
      const values=curves.map(curve=>curve[t]).filter(finite);
      if (values.length<2) return NaN;
      const mean=values.reduce((sum,value)=>sum+value,0)/values.length;
      return Math.sqrt(values.reduce((sum,value)=>sum+(value-mean)**2,0)/(values.length-1));
    });
  }
  const shift=reference==="shift", rotate=reference==="rotate";
  if (reference==="none" || (shift || rotate ? (shift && n<10) || rigs.length<1 : groups.length<2)) return base;
  for (const group of groups) for (const donor of group) {
    prepareTracks(donor,donor.settings ?? settings,filter);
    donor.rigs=donor.usable;
  }
  const random=rng(7319+settings.block);
  const refs=[], matched=new Float64Array(n), support=new Uint16Array(n);
  const observedSubsets=new Map([[observedRigs.slice().sort((a,b)=>a-b).join(","),full]]);
  const exampleDraws=[];
  let k=0, matchedSubset=false;
  for (let draw=0;draw<(intact ? groups.length : 99);draw++) {
    const donor= intact ? groups[draw].reduce((best,item)=>item.n>best.n ? item : best) : null;
    const donors=shift || rotate ? new Map(rigs.map(r=>[r,{
      ...track(block,r),
      ...(rotate ? {rotation:heading(random()*360)} : {shift:Math.floor(n/5+random()*n*.6)}),
    }])) : intact ? new Map(donor.rigs.filter(rig=>rigs.includes(rig))
      .map(rig=>[rig,{...track(donor,rig),source:donor.key}])) : assignTrials(focal || null,rigs,groups,random);
    if (donors.size<(independentFocals || data.metric==="msd" ? 1 : 2) ||
        (focal && !donors.has(focal))) continue;
    const referenceSettings=donor?.settings ?? (blank ? {...settings,boundary:groups[0][0].settings.boundary} : settings);
    const referenceTarget=(blank || donor?.settings.blank) && target==="avatars" ? "centers" : target;
    const curve=smooth(calculate([...donors.values()],referenceSettings,referenceTarget));
    if (!curve.some(finite)) continue;
    k=Math.max(k,donors.size);
    matchedSubset ||= donors.size<observedRigs.length;
    refs.push(curve);
    if (exampleDraws.length<3 && !shift && !rotate) {
      exampleDraws.push([...donors].map(([rig,{source}])=>[rig,source]));
    }
    const subset=[...donors.keys()].sort((a,b)=>a-b);
    const key=subset.join(",");
    if (!observedSubsets.has(key)) observedSubsets.set(key,smooth(calculate(subset.map(r=>track(block,r)))));
    const observed=observedSubsets.get(key);
    for (let t=0;t<n;t++) if (finite(observed[t])) {matched[t]+=observed[t];support[t]++;}
    if ((draw+1)%25===0 && !intact) postMessage({type:"pooledProgress",done:draw+1});
  }
  if (!refs.length) return base;
  const {low,high,mean}=referenceBand(refs,n);
  const actual=Float32Array.from(matched,(sum,i)=>support[i]>=Math.ceil(refs.length*.5) ? sum/support[i] : NaN);
  return {...base,actual,low,high,mean,k,draws:refs.length,groups:groups.length,exampleDraws,matchedSubset};
}

function referenceBand(refs,n) {
  const low=new Float32Array(n).fill(NaN), high=low.slice(), mean=low.slice();
  for (let t=0;t<n;t++) {
    const values=refs.map(curve=>curve[t]).filter(finite).sort((a,b)=>a-b);
    if (values.length<Math.ceil(refs.length*.5)) continue;
    const last=values.length-1;
    const at=p=>{
      const x=p*last, i=Math.floor(x);
      return values[i]+(values[Math.ceil(x)]-values[i])*(x-i);
    };
    if (values.length>=2) {low[t]=at(.025);high[t]=at(.975);}
    mean[t]=values.reduce((sum,value)=>sum+value,0)/values.length;
  }
  return {low,high,mean};
}

function empiricalDistance(left,right) {
  const a=left.slice().sort((x,y)=>x-y), b=right.slice().sort((x,y)=>x-y);
  let i=0,j=0,distance=0;
  while (i<a.length || j<b.length) {
    const at=Math.min(a[i] ?? Infinity,b[j] ?? Infinity);
    while (i<a.length && a[i]===at) i++;
    while (j<b.length && b[j]===at) j++;
    distance=Math.max(distance,Math.abs(i/a.length-j/b.length));
  }
  return distance;
}

function trialDistributionTest(observed,comparison) {
  const pairs=[...observed].filter(([key])=>comparison.has(key))
    .map(([key,value])=>[value,comparison.get(key)]);
  const paired=pairs.length>0;
  const a=paired ? pairs.map(pair=>pair[0]) : [...observed.values()];
  const b=paired ? pairs.map(pair=>pair[1]) : [...comparison.values()];
  if (Math.min(a.length,b.length)<3) return {paired,n:[a.length,b.length]};
  const distance=empiricalDistance(a,b), random=rng(92123);
  const exact=paired && a.length<=10;
  const draws=exact ? 2**a.length : 1999;
  const pool=[...a,...b];
  let extreme=0;
  for (let draw=0;draw<draws;draw++) {
    let left,right;
    if (paired) {
      left=[];right=[];
      for (const [i,[x,y]] of pairs.entries()) {
        const swap=exact ? (draw>>i)&1 : random()<.5;
        left.push(swap ? y : x);right.push(swap ? x : y);
      }
    } else {
      const sample=shuffled(pool,random);
      left=sample.slice(0,a.length);right=sample.slice(a.length);
    }
    if (empiricalDistance(left,right)>=distance-1e-12) extreme++;
  }
  return {paired,n:[a.length,b.length],distance,draws,exact,p:exact ? extreme/draws : (extreme+1)/(draws+1)};
}

function smoothPooled(values,seconds) {
  if (seconds<=1) return values;
  const sums=new Float64Array(values.length+1), counts=new Uint32Array(sums.length);
  for (const [i,value] of values.entries()) {
    sums[i+1]=sums[i]+(finite(value)?value:0);
    counts[i+1]=counts[i]+Number(finite(value));
  }
  const left=Math.floor((seconds-1)/2), right=seconds-left;
  return Float32Array.from(values,(_,i)=>{
    const lo=Math.max(0,i-left), hi=Math.min(values.length,i+right);
    const count=counts[hi]-counts[lo];
    return count>=Math.min(3,hi-lo) && count>=(hi-lo)/3 ? (sums[hi]-sums[lo])/count : NaN;
  });
}

if (typeof self!=="undefined") self.onmessage = ({data})=>{
  try {
    if (["pooled","pooledSeries"].includes(data.stage)) {
      postMessage({type:data.stage,id:data.id,...pooled(data)});
      return;
    }
    if (data.stage==="trialTest") {
      postMessage({type:"trialTest",...trialDistributionTest(data.observed,data.comparison)});
      return;
    }
    if (data.stage==="referenceBand") {
      postMessage({type:data.stage,...referenceBand(data.curves,data.n)});
      return;
    }
    if (data.stage==="overlay") {
      const curves=data.block.rigs.map(r=>[r,recordedCurves(data.block,r,data.settings,data.rings,data.seconds)]);
      postMessage({type:"overlay",curves});
      return;
    }
    postMessage({type:"complete",stage:data.stage,
      ...calculate(data.settings,data.block,data.focal,data.groups,data.wantBands,data.rings,data.seconds)});
  } catch (error) {
    postMessage({type:"error",message:error.message});
  }
};
if (typeof module!=="undefined") module.exports={assignTrials,rng,pooled,referenceBand,trialDistributionTest};
