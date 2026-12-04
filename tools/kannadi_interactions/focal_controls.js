const focalPermutationChunks=new Map();

function focalPercentile(values,percentile) {
  const sorted=values.slice().sort((a,b)=>a-b);
  const at=(sorted.length-1)*percentile/100, lo=Math.floor(at), hi=Math.ceil(at);
  return sorted[lo]+(sorted[hi]-sorted[lo])*(at-lo);
}

function focalRate(rows,rigs) {
  let successes=0, eligible=0;
  for (const i of rigs) {successes+=rows[i][0];eligible+=rows[i][1];}
  return eligible ? 100*successes/eligible : null;
}

function focalMean(values) {
  const usable=values.filter(Number.isFinite);
  return usable.length ? average(usable) : null;
}

function focalPairedRates(counts,rigs) {
  const byTrial=counts[0].map((_,i)=>counts.map(condition=>focalRate(condition[i],rigs)));
  const supported=byTrial.map(row=>row.every(Number.isFinite));
  const trialRates=counts.map((_,column)=>byTrial.map((row,i)=>supported[i] ? row[column] : null));
  return {supported,trialRates,means:trialRates.map(focalMean)};
}

function focalCorrected(rates) {
  return (rates[0]-rates[1])-(rates[2]-rates[3]);
}

function focalControlRun(run,key,arena,settings) {
  const {percentile,minimum,walkingOnly}=settings;
  const domain=arena==="wrapped" ? 0 : 1;
  const counts=run.metrics[key].counts[walkingOnly ? 1 : 0].map(condition=>condition[domain]);
  const distances=run.walking.filter(row=>row.screened_seconds).map(row=>Math.min(...row.distance_cm));
  const cutoff=distances.length ? focalPercentile(distances,percentile) : Infinity;
  const rigs=run.walking.flatMap((row,i)=>row.screened_seconds>0 && Math.min(...row.distance_cm)>=cutoff &&
    Math.min(...row.fraction)>=minimum/100 ? [i] : []);
  const population=focalPairedRates(counts,rigs);
  const individuals=run.rig_ids.map((_,i)=>focalPairedRates(counts,rigs.includes(i) ? [i] : []));
  const paired_trials=population.supported.filter(Boolean).length;
  return {rigs,domain,paired_trials,population,individuals,trial_rates_pct:population.trialRates,
    mean_rates_pct:population.means,individual_rates:counts.map((_,column)=>individuals.map(row=>row.trialRates[column]))};
}

function focalPairedEffects(result) {
  if (!result.paired_trials) return [];
  const {supported,trialRates}=result.population;
  const [live,mixed,sameBlank,mixedBlank,mixedKannadi]=trialRates;
  const effects=supported.flatMap((use,i)=>{
    if (!use) return [];
    const liveExcess=live[i]-mixed[i],blankExcess=sameBlank[i]-mixedBlank[i];
    return [[liveExcess,blankExcess,liveExcess-blankExcess,mixedBlank[i]-mixedKannadi[i]]];
  });
  return ["live","blank","excess","peer_pool"].map((contrast,i)=>({
    contrast,effect_pp:average(effects.map(row=>row[i])),
  }));
}

async function focalPermutationData(run) {
  const key=run.permutation_chunk;
  if (!focalPermutationChunks.has(key)) {
    const load=loadRecordingChunk(key).then(bytes=>{
      if (bytes.byteLength!==2*2*run.test_draws*run.trial_ids.length*run.rig_ids.length*2*Uint16Array.BYTES_PER_ELEMENT) {
        throw new Error("Recorded permutation counts are incomplete.");
      }
      return new Uint16Array(bytes);
    }).catch(error=>{focalPermutationChunks.delete(key);throw error;});
    focalPermutationChunks.set(key,load);
  }
  return focalPermutationChunks.get(key);
}

function focalSignP(actual,mixed,supported) {
  let positive=0,negative=0;
  for (const i of supported) {
    positive+=actual[i]>mixed[i];
    negative+=actual[i]<mixed[i];
  }
  const n=positive+negative;
  let combination=1,tail=1;
  for (let i=1;i<=Math.min(positive,negative);i++) {
    combination*= (n-i+1)/i;
    tail+=combination;
  }
  return Math.min(1,2*tail/2**n);
}

function focalPermutedEffect(data,run,result,draw,condition,trials,reference) {
  const rigCount=run.rig_ids.length, trialCount=run.trial_ids.length;
  const offset=((condition*run.test_draws+draw)*2+result.domain)*trialCount*rigCount*2;
  let total=0;
  for (const trial of trials) {
    let hits=0, opportunities=0;
    for (const rig of result.rigs) {
      const at=offset+(trial*rigCount+rig)*2;
      hits+=data[at];opportunities+=data[at+1];
    }
    if (!opportunities) return NaN;
    total+=100*hits/opportunities-reference[trial];
  }
  return total/trials.length;
}

function focalRegroupingTests(data,run,result) {
  const tests=focalPairedEffects(result);
  if (!tests.length) return tests;
  const trials=result.population.supported.flatMap((use,i)=>use ? [i] : []);
  const [,mixed,,mixedBlank,mixedKannadi]=result.population.trialRates;
  const bins=Array.from({length:3},()=>({below:0,above:0,total:0}));
  for (let draw=0;draw<run.test_draws;draw++) {
    const live=focalPermutedEffect(data,run,result,draw,0,trials,mixed);
    const blank=focalPermutedEffect(data,run,result,draw,1,trials,mixedBlank);
    const candidates=[live,blank,live-blank];
    for (const [i,value] of candidates.entries()) {
      if (!Number.isFinite(value)) continue;
      bins[i].total++;
      bins[i].below+=value<=tests[i].effect_pp;
      bins[i].above+=value>=tests[i].effect_pp;
    }
  }
  for (const [i,{below,above,total}] of bins.entries()) {
    tests[i].p=total ? Math.min(1,2*(1+Math.min(below,above))/(total+1)) : null;
  }
  tests[3].p=focalSignP(mixedBlank,mixedKannadi,trials);
  const ranked=tests.filter(row=>row.p!==null).sort((a,b)=>a.p-b.p);
  let adjusted=0;
  for (const [i,test] of ranked.entries()) {
    adjusted=Math.max(adjusted,Math.min(1,(ranked.length-i)*test.p));
    test.p_adjusted=adjusted;
  }
  return tests;
}
