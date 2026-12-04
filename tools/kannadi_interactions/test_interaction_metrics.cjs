"use strict";

const assert=require("node:assert/strict");
const {pooled,trialDistributionTest}=require("./collective_worker.js");

function measure({peerSpeed=1,...options}={}) {
  const n=8,data=new Float32Array(n*16*6).fill(NaN);
  for (let t=0;t<n;t++) {
    data.set([t,0,1,0,90,25],t*16*6);
    data.set([10+t*peerSpeed,0,1,0,90,25],t*16*6+6);
  }
  const refs=new Map(Array.from({length:n},(_,t)=>[t,[t+3,0,t+8,0]]));
  const block={data,n,rigs:[1,2],usable:[1,2],swarm:{1:refs}};
  return pooled({block,settings:{block:1,offsets:[[0,0],[-8,0]]},stage:"pooledSeries",
    focal:1,metric:"nearest",target:"avatars",seconds:1,reference:"none",groups:[],
    filter:{sample:"all",speed:.5,fraction:0},radius:Infinity,...options}).full;
}

assert.equal(measure()[0],2);
assert.equal(measure({target:"centers"})[0],10);
assert.equal(measure({target:"swarm"})[0],3);
assert.equal(measure({target:"swarm",metric:"towardNearest"})[0],1);
assert.equal(measure({metric:"order"})[0],1);
assert.ok(Number.isNaN(measure({metric:"order",radius:1})[0]));
assert.ok(measure({seconds:10,filter:{sample:"focal",speed:2,fraction:0}}).every(Number.isNaN));
assert.ok(measure({filter:{sample:"all",speed:2,fraction:.25}}).every(Number.isNaN));
assert.equal(measure({peerSpeed:0,filter:{sample:"focal",speed:.5,fraction:0}})[0],2);
assert.ok(measure({peerSpeed:0,filter:{sample:"neighbors",speed:.5,fraction:0}}).every(Number.isNaN));

const group=values=>new Map(values.map((value,i)=>[String(i),value]));
const test=trialDistributionTest(group([0,1,2]),group([10,11,12]));
assert.deepEqual(test,{paired:true,n:[3,3],distance:1,draws:8,exact:true,p:.25});
assert.equal(trialDistributionTest(group([1,1,2]),group([1,1,2])).p,1);
assert.equal(trialDistributionTest(group([1,2]),group([3,4])).p,undefined);
const independent=trialDistributionTest(group([0,1,2]),new Map([["a",10],["b",11],["c",12]]));
assert.equal(independent.paired,false);
assert.equal(independent.distance,1);
assert.ok(independent.p>.07 && independent.p<.13);
console.log("Passed focal, neighborhood, movement filter, swarm and trial permutation checks.");
