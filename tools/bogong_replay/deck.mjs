import fs from 'node:fs/promises';
import path from 'node:path';
import { Presentation, PresentationFile } from '@oai/artifact-tool';

const destination=path.resolve(process.argv[2]);
const study=path.dirname(destination);
const source=path.join(study,'results/research-report');
const figures=path.join(destination,'figures');
const author=path.join(destination,'work','deck');
const output=path.join(destination,'slides');
const movieSlides=[];
const corpus=JSON.parse(await fs.readFile(path.join(destination,'coverage-stills.json'),'utf8')).cases;
const data=new Map(corpus.map(item=>[item.key,item]));
const rest=JSON.parse(await fs.readFile(path.join(figures,'verified-configurations.json'),'utf8'));
await fs.mkdir(author,{recursive:true});
await fs.mkdir(output,{recursive:true});

const P=Presentation.create({slideSize:{width:1280,height:720}});
const C={ink:'#153630',muted:'#476961',rule:'#ccdcd5',teal:'#0c6d63',rust:'#9a4c38',blue:'#4e6287',sage:'#eff5f1',white:'#ffffff'};
const F='Arial';
const media=(key)=>path.join(figures,key);
const result=(...p)=>path.join(source,...p);
const slim={left:62,w:1156};

function text(s,label,left,top,width,height,o={}) {
  const shape=s.shapes.add({name:label.slice(0,40),geometry:'textbox',position:{left,top,width,height},
    fill:'none',line:{fill:'none',width:0}});
  shape.text=label;
  shape.text.style={typeface:F,fontSize:o.size??21,color:o.color??C.ink,bold:o.bold??false,
    alignment:o.align??'left',verticalAlignment:o.vertical??'top',insets:0,wrap:'wrap',autoFit:'none'};
  return shape;
}
function box(s,left,top,width,height,color) {
  return s.shapes.add({geometry:'rect',position:{left,top,width,height},fill:color,line:{fill:'none',width:0}});
}
async function fig(s,file,left,top,width,height,alt,fit='contain') {
  const png=await fs.readFile(file);
  return s.images.add({blob:new Uint8Array(png),contentType:file.endsWith('.jpg')?'image/jpeg':'image/png',fit,alt,
    position:{left,top,width,height}});
}
function slide(title,subtitle='') {
  const s=P.slides.add();s.background.fill=C.white;
  text(s,title,62,34,1156,59,{size:41,bold:true});
  if(subtitle)text(s,subtitle,63,97,1156,44,{size:20,color:C.muted});
  box(s,62,670,1156,1,C.rule);
  text(s,'Bogong flight reconstruction',63,684,690,22,{size:13,color:C.muted});
  text(s,String(P.slides.items.length).padStart(2,'0'),1157,684,60,22,{size:13,color:C.muted,align:'right'});
  return s;
}
function notes(s,value){s.speakerNotes.text=value;}
function caption(s,body,left=62,top=617,width=1156){text(s,body,left,top,width,47,{size:17,color:C.muted});}
function sample(key) {
  const m=data.get(key).metadata;
  return `Presentation ${m.id}: ${m.run} / ${m.rig}, step ${m.step}; played at ${m.speed}×. ${m.mode}. Configuration ${m.configuration_id}. Source pose ${path.basename(m.pose)}. ${m.population?'Population '+path.basename(m.population)+'.':''}`;
}
async function frameStrip(s,key,left,top,w,h) {
  await fig(s,media(key+'-fpv.png'),left,top,w,h,`${key} living-rig first-person view with visibility enhancement`,'cover');
}
async function turnSlide(key,title,quantity,qualifier) {
  const s=slide(title,`${data.get(key).metadata.run} · ${data.get(key).metadata.rig} · selected recorded episode`);
  text(s,'Animal heading · visibility enhanced',62,141,650,24,{size:17,bold:true});
  text(s,'World coordinates',790,141,425,24,{size:17,bold:true});
  await fig(s,media(key+'-fpv.png'),62,170,707,375,'Enhanced view along the logged forward axis');
  await fig(s,media(key+'-overhead.png'),790,170,428,375,'Overhead of the same time and reconstructed swarm positions');
  text(s,quantity,63,566,360,61,{size:41,bold:true,color:C.teal});
  caption(s,qualifier,432,574,785);
  notes(s,sample(key)+' The enlargement and colour in the human-readable projection are presentation aids. The representation is a reconstruction of virtual stimulus, not the animal’s visual percept.');
}

// Cover
{
  const s=P.slides.add();s.background.fill='#0c2d28';box(s,655,0,625,720,'#172e29');
  await fig(s,media('flap-right-fpv.png'),655,0,625,720,'Human-readable projection of the recorded virtual heading and reconstructed swarm','cover');
  text(s,'Bogong moths\nunder the Milky Way',61,167,595,189,{size:60,bold:true,color:C.white});
  box(s,63,376,85,4,'#a4d5c7');
  text(s,'Flight reconstruction and treatment results',62,407,515,98,{size:26,color:'#d6eae3'});
  text(s,'Recorded rig motion · rendered stimulus · overhead geometry',63,622,552,43,{size:16,color:'#b7d3c8'});
  notes(s,sample('flap-right')+' Cover image enlarges stimulus silhouettes for a human audience.');
}
{
  const s=slide('The apparatus view','Six 90° faces rendered at the archived LED raster size');
  await fig(s,media('native-six-faces.png'),58,184,1164,255,'Down, Front, Right, Back, Left and Up. Each is a native-size 64 by 64 render enlarged with nearest-neighbour scaling.');
  text(s,'384 × 64 px',62,481,386,72,{size:51,bold:true,color:C.teal});
  text(s,'Saved order D–F–R–B–L–U',455,493,750,36,{size:25,bold:true});
  caption(s,'Unity reconstruction uses the saved sky image, rig pose, Selwyn terrain and configured swarm geometry. Wing phases are illustrative.',62,581,1120);
  notes(s,sample('flap-right')+' Source rig system configuration has ledPanelWidth 64, ledPanelHeight 64, displayOrder DFRBLU and targetFrameRate 60. The archived Linux ABCD assets report Unity 6000.3.25f1. Captures used an isolated macOS Unity 6000.3.16f1 renderer on source revision b0272598. Original rendered frames and LED photometry are unavailable.');
}
{
  const s=slide('One ABCD cycle','Each phase lasted four minutes in the matched 150-agent protocol');
  const stages=[
    ['A','Milky Way only','Measure the moth’s baseline','sky-matched'],
    ['B','Milky Way + swarm','Present the conflict cue','flap-right'],
    ['C','Swarm only','Remove the Milky Way','swarm-only'],
    ['D','Blank','Remove the swarm as well','blank']
  ];
  for (let i=0;i<stages.length;i++){
    const [label,stage,summary,key]=stages[i],x=62+i*294;
    text(s,label,x,161,52,54,{size:42,bold:true,color:C.teal});
    text(s,stage,x,221,272,48,{size:24,bold:true});
    await frameStrip(s,key,x,279,270,169);
    text(s,summary,x,478,265,80,{size:21,color:C.muted});
  }
  caption(s,'The virtual heading reset at A. The recorded heading stayed continuous at the A-to-B transition.');
  notes(s,'Protocol source: exact effective archived configurations, study cycle-ledger.csv.gz. Images are treatment illustrations from the independent pose excerpts supplied in the analysis folder.');
}
{
  const s=slide('Matched 150-agent treatments','The measured Milky Way bearing sets 0° for each moth');
  await fig(s,media('matched-treatment-schematics.png'),56,154,1171,374,'Four compass schematics showing matched left and right swarms with flapping and static wings');
  text(s,'4 × 4 × 4 m swarm volume',64,547,610,44,{size:27,bold:true});
  text(s,'6.17 m/s nominal mean swarm speed',659,547,558,47,{size:26,bold:true,align:'right'});
  caption(s,'Within each direction, the saved stimulus configurations differ only in wingbeat rate.');
  notes(s,'Effective B-phase configurations 03a10a5913, ae0e3d5bd0, df5d2b3702, and 450fd39ccf. Archived renderer geometry preserved: body length 3 cm, body diameter 1 cm, wingspan 6 cm, nominal speed SD 1.24 m/s.');
}
await turnSlide('flap-right','A rightward turn with flapping','96° → 16°','Angular error to the swarm fell over this six-second excerpt. The recording supplies the moth’s heading.');
{
  const s=slide('The same moth under the Milky Way alone','Previous A phase and linked B phase · equal elapsed time within the phase');
  const examples=[['Sky only · A','sky-matched'],['Sky and right-flapping swarm · B','flap-right']];
  for(let i=0;i<examples.length;i++){
    const [title,key]=examples[i],x=62+i*590;
    text(s,title,x,154,564,35,{size:23,bold:true});
    await frameStrip(s,key,x,197,563,305);
    await fig(s,media(key+'-trace.png'),x,510,563,72,'Recorded yaw, horizontal axis is time within this phase');
  }
  caption(s,'The traces use the logged headings. A shows spontaneous motion under the sky before the linked swarm exposure.');
  notes(s,[sample('sky-matched'),sample('flap-right'),'A is from the same rig and cycle as B. The video timing is an illustrative selected window, no sham target is presented on the equirectangular image.'].join('\n'));
}
await turnSlide('flap-left','A leftward turn with flapping','42° → 2°','The selected moth approached the programmed swarm over five seconds. Leftward and rightward examples use the same coordinate convention.');
{
  const s=slide('Turns also occurred with static wings','Selected observed bouts with the two matched static stimuli');
  for(const [i,key,label] of [[0,'static-right','Right · 48° → 8°'],[1,'static-left','Left · 94° → 54°']]){
    const x=62+i*590;
    text(s,label,x,154,560,39,{size:27,bold:true,color:C.blue});
    await frameStrip(s,key,x,204,564,318);
    await fig(s,media(key+'-trace.png'),x,531,564,69,'Yaw trace with target reference and cursor');
  }
  caption(s,'Selected bouts show what the behaviour looks like. The group distributions estimate how common or consistent it was.');
  notes(s,[sample('static-right'),sample('static-left'),'Exemplar bouts were chosen for visually legible movement. They do not estimate the causal wing-motion contrast.'].join('\n'));
}
{
  const s=slide('Four bearing panels from the study','Original figure supplied by the experimenter');
  await fig(s,media('original-polar-figure.jpg'),62,130,795,529,'Original supplied four polar panels for left and right flapping and static swarms');
  text(s,'Reported circular means',888,162,315,38,{size:24,bold:true});
  const lines=[['Right · flapping','+29°'],['Left · flapping','−11°'],['Right · static','−7°'],['Left · static','+1°']];
  for(const [i,[k,v]] of lines.entries()){
    text(s,k,889,220+i*70,215,34,{size:22,color:C.muted});
    text(s,v,1089,214+i*70,111,44,{size:30,bold:true,align:'right',color:i<2?C.teal:C.blue});
  }
  caption(s,'Read horizontally around 0°. Positive angles point right.',887,530,320);
  notes(s,'Source: user-provided original four-panel reference image. Reported n values 46, 92, 38 and 46, in the order shown. The next slide uses the archived screening records and its own explicit eligibility rules.');
}
{
  const s=slide('Archive reconstruction of the bearing panels','Whole-phase headings using one circular direction per eligible moth');
  await fig(s,path.join(study,'results/experiment-report','recreated-four-panels.png'),60,130,862,526,'Recreated four-panel polar bearing figure using archived records');
  text(s,'Reconstructed means',946,161,245,35,{size:23,bold:true});
  for(const [i,line] of ['+28.8°  ·  n = 66','−8.9°  ·  n = 111','−4.1°  ·  n = 55','+1.6°  ·  n = 72'].entries())
    text(s,line,947,221+62*i,245,45,{size:23,bold:true,color:i<2?C.teal:C.blue});
  caption(s,'Sample counts follow the recovered screening data.',943,510,261);
  notes(s,'Source results/experiment-report/four-panel-reproduction.csv and four-panel-animal-headings.csv. The selection uses the archived 90% flying-time rule and requires two qualifying B presentations. Reported screenshot n varies from archived-screen n.');
}
{
  const s=slide('Individual bearings across the four treatments','One observation per eligible moth');
  await fig(s,media('bearing-violin-and-swarm.png'),59,145,1160,455,'Violin and swarm distributions, with individual signed bearing offsets and circular means');
  caption(s,'0° is the individual Milky Way reference. Dotted lines show the two programmed swarm bearings.');
  notes(s,'Data: four-panel-animal-headings.csv. The violin describes values plotted on the displayed −180° to +180° interval. Diamonds report the circular mean. The individual marks are jittered only along the categorical axis.');
}
{
  const s=slide('Raw angular error in the four featured bouts','Absolute distance from the programmed swarm direction, with the original time within B');
  await fig(s,media('selected-turns.png'),58,132,1164,463,'Raw error curves for selected right and left flapping and static episodes');
  caption(s,'Shading marks the 30° target sector. These are selected examples from the archive.');
  notes(s,'Selected-turns.csv stores the exact presentation IDs and start and end angular errors. The track is sampled from logged virtual rig yaw. Clicking the associated movie in the local render index shows the same time interval.');
}
{
  const s=slide('Aligned and reduced-density swarms','Both used 30 Hz wingbeats in the world-size protocol');
  for(const [i,key,label] of [[0,'aligned','Aligned · 150 agents'],[1,'reduced','90° right · 75 agents']]){
    const x=62+i*590;text(s,label,x,156,562,39,{size:25,bold:true});
    await frameStrip(s,key,x,206,565,320);
  }
  caption(s,'The archived 150-versus-75 comparison at the rightward offset had wide uncertainty. These examples show the different stimulus geometry.');
  notes(s,[sample('aligned'),sample('reduced'),'Same-side density contrast, whole-exposure alignment outcome with separate summary screen: +0.041 (95% interval −0.031, +0.112), 150 minus 75. See manuscript supplement paired comparisons.'].join('\n'));
}
{
  const s=slide('Uniform-sky swarm variants','Four matched swarms at 150 agents, with the Milky Way removed');
  for(const [i,key,label] of [[0,'swarm-only','Right · flapping'],[1,'swarm-only-left-flap','Left · flapping'],
                            [2,'swarm-only-right-static','Right · static'],[3,'swarm-only-left-static','Left · static']]){
    const x=62+i*294;
    text(s,label,x,161,271,31,{size:20,bold:true});
    await frameStrip(s,key,x,211,271,160);
    await fig(s,media(key+'-overhead.png'),x+23,390,225,182,'Reconstructed swarm geometry while the astronomical sky is absent');
  }
  caption(s,'These C phases followed B in the trial. Aligned and reduced-density C phases are available in the clip atlas.');
  notes(s,['swarm-only','swarm-only-left-flap','swarm-only-right-static','swarm-only-left-static'].map(sample).join('\n'));
}
{
  const s=slide('Early fixed-angular stimuli','Each dot held a constant 2° apparent diameter');
  for(const [i,key,title,detail] of [[0,'angular-100','Aligned · 100 dots','10 × 10 × 10 m volume'],[1,'angular-64','Leftward · 64 dots','120 × 40 × 120 m volume · centred overhead']]){
    const x=62+i*590;
    text(s,title,x,151,563,44,{size:25,bold:true});
    await frameStrip(s,key,x,200,565,298);
    text(s,detail,x,515,570,54,{size:19,color:C.muted});
  }
  caption(s,'The individual pose is recorded. The displayed dot positions illustrate the archived configurations.');
  notes(s,[sample('angular-100'),sample('angular-64'),'Both are configuration illustrations because the selected sessions lack linked population streams. The historical default of the selector was Dot when the explicit shape is missing.'].join('\n'));
}
{
  const s=slide('Landmark and panorama controls','Early apparatus and orienting-cue trials');
  await fig(s,media('early-control-schematics.png'),60,166,1160,373,'Schematic of two trees and the original bright and dark panoramas');
  caption(s,'The early sessions used isolated visual settings, including two tree cues at ±25° and bright or dark panoramas.');
  notes(s,'Archived configuration IDs 246cd31e9e, 1fe84d6913, ddcc8aac01. The panorama crops come from the archived DarkPano build StreamingAssets/Photosphere. The experiment ledger records their observed flight and straight-bearing counts.');
}
{
  const s=slide('Recorded field trajectory playback','Measured field tracks supplied the virtual stimulus');
  for(const [i,key,label,count] of [[0,'field-replay-mw','Milky Way present','38 of 64 blocks qualified'],
                                 [1,'recorded-replay','Uniform sky','7 of 28 blocks qualified']]){
    const x=62+i*590;
    text(s,label,x,159,563,36,{size:23,bold:true});
    await frameStrip(s,key,x,209,563,313);
    text(s,count,x,551,563,34,{size:23,bold:true,color:C.teal});
  }
  caption(s,'Sky-present positions use the archived field tracks and logged rig pose. The uniform-sky clip uses logged virtual agent positions.');
  notes(s,[sample('field-replay-mw'),sample('recorded-replay'),'The authored track asset was selwyn-oct7-unity.csv in the archived AutoTrim build. For the sky-present example this is the reconstructed opening playback, preserving field tracks and approximate anchoring with no rendered population capture. The archived quality screen is summarized in results/playback-build-verified/replay-summary.csv.'].join('\n'));
}
{
  const s=slide('Five cycles in the same moths','150-agent flapping and static groups before and during each swarm');
  await fig(s,result('cycles','cycle-by-cycle-sky-and-swarm.png'),59,145,1164,434,'A and B time courses by cycle, swarm side and wingbeat setting');
  caption(s,'The same cohort shows a difference already present in A in cycle 2, a later shift in cycle 3, and a reversal in cycle 4.');
  notes(s,'Source cycle analysis of 260 moths, 156 flapping and 104 static. In each cycle, 15 s bearings projected toward that cycle’s programmed swarm. Pointwise curves use available windows among those moths.');
}
{
  const s=slide('Within-cycle change and carryover','Matched late-sky, early-swarm and late-swarm windows');
  await fig(s,result('cycles','current-versus-previous-swarm.png'),55,150,1176,435,'Matched estimates and uncertainty by cycle and transition');
  caption(s,'Across the five cycles, the mean added late-swarm approach was about 0°. The old swarm direction did not consistently reappear after the reset.');
  notes(s,'Data: results/research-report/cycles/cycle-contrasts.csv and previous-cue-contrasts.csv. Across five cycles mean 0.0°, 95% resampled-night interval −6.3° to +5.8°. Across paired transitions mean −5.0° for flapping minus static toward old cue, interval −13.3° to +3.4°.');
}
{
  const s=slide('Evidence behind the rendered flight','Each example is tied to a logged virtual rig, a presentation and an effective configuration');
  const rows=[
    ['Rig path and sky','Raw position, yaw and pose clock. Sky image retrieved from the hash logged on each frame.'],
    ['Later generated swarms','Saved initial 3D positions, direction, speeds and wrapping geometry. Wing phase is illustrative.'],
    ['Earlier populations','Full logged frame positions where available. Fixed-angular examples show configuration illustrations.'],
    ['Build and source','ABCD archive is Linux x86-64, Unity 6000.3.25f1. Native frames use Unity 6000.3.16f1 on macOS with the same Selwyn scene asset.']
  ];
  for(const [i,[k,v]] of rows.entries()){
    const top=151+i*103;
    box(s,62,top,1155,1,C.rule);
    text(s,k,62,top+14,280,62,{size:23,bold:true});
    text(s,v,351,top+14,854,76,{size:22,color:C.muted});
  }
  caption(s,'The archived renderer tag identifies the tracking protocol. The exact acquisition commit and per-pixel LED frames remain unverified.');
  notes(s,'Archive: ELF ABCD.x86_64 build ID a5973bdaabd5a5f1100aea3af3f0cc8854e03a63 and GlobalGameManagers Unity string 6000.3.25f1. Merge ancestry and archived asset comparison: relevant early code on codex/bogong-night-sky at 78c7ee0e. The logged BogongAustralia/ef8a68b value is explicitly the tracking implementation label in DataLogger.cs, not full player identity. Capture source b02725981ca2d3cdcbc0389ad10780ab36ca2b0d.');
}
{
  const s=slide('Summary of the steering evidence');
  text(s,'The group bearing shifted toward flapping swarms.',62,146,1100,62,{size:37,bold:true,color:C.teal});
  text(s,'The rightward mean was larger. Individual trajectories show both short approaches and later course changes.',62,219,1092,95,{size:26,color:C.muted});
  box(s,62,352,1155,1,C.rule);
  text(s,'The response varied across cycles and nights.',62,376,1110,62,{size:37,bold:true});
  text(s,'Flapping and static were acquired on separate nights. The waveform and placement can be reconstructed, while the causal contrast remains dependent on the experimental schedule.',62,453,1085,125,{size:26,color:C.muted});
  notes(s,'Evidence: reconstructed four-panel headings, matched raw clips, cycle validation and calendar stress tests. See manuscript and review under the local report directory.');
}

for(const [key,title,desc] of [
  ['flap-right','Film · rightward flapping turn','Six recorded seconds shown at quarter speed.'],
  ['flap-left','Film · leftward flapping turn','Five recorded seconds shown at quarter speed.'],
  ['static-right','Film · rightward static-wing turn','A selected static-wing example shown at quarter speed.'],
  ['flap-right-led','Film · six apparatus panels','Six 64-pixel faces in D–F–R–B–L–U order, enlarged for playback.'],
]){
  const s=slide(title,desc);
  const native=key.endsWith('-led');
  const images=path.join(destination,'stills',key+'.png');
  await fig(s,images,native?63:215,native?238:140,native?1154:850,native?192:478,'Video poster');
  caption(s,'Click the frame in presentation mode to play.',63,620,1130);
  movieSlides.push({slide:P.slides.items.length,file:'clips/'+key+'.mp4'});
  notes(s,sample(native?'flap-right':key)+' A linked MP4 copy is provided in the flight atlas.');
}

function trimLabel(label){
  return label.replace('Generated Moth, world size, ','Moth · ').replace('Generated Bogong, angular size, ','Dots · ')
    .replace(', 2° fixed angular size',' · 2°').replaceAll(', ',' · ').replace('Recorded Moth · world size · 30 Hz · trajectory replay','Recorded trajectory · 30 Hz');
}
const order={'sky baseline':0,'sky only':0,'swarm + sky':1,'swarm only':2,'no swarm':3};
rest.sort((a,b)=>(order[a.block]??4)-(order[b.block]??4)||a.label.localeCompare(b.label));
for(let start=0;start<rest.length;start+=10) {
  const s=slide('Archived configuration results',`Eligible configurations ${start+1}–${Math.min(start+10,rest.length)} of ${rest.length}`);
  const headers=[['Condition',63,482],['Phase',547,138],['Rigs',688,49],['Bouts',741,60],['Flew',805,53],
                 ['Straight',862,75],['Changed',945,112],['Toward cue',1070,141]];
  box(s,61,147,1157,36,C.sage);
  for(const [label,x,w] of headers)text(s,label,x,155,w,24,{size:16,bold:true});
  for(const [i,row] of rest.slice(start,start+10).entries()){
    const y=188+i*40;
    text(s,trimLabel(row.label),63,y,482,35,{size:16});
    text(s,row.block,547,y,138,35,{size:15,color:C.muted});
    const fraction=(n,d)=>d?`${n} / ${d}`:'—';
    for(const [value,x,w] of [[row.rig_recordings,688,49],[row.plausible_presentations,741,60],[row.flew,805,53],
       [row.straight,862,75],[fraction(row.changed,row.stable_pair),945,112],
       [fraction(row.toward,row.has_known_cue),1070,141]])
      text(s,String(value),x,y,w,35,{size:16});
    box(s,62,y+34,1156,1,C.rule);
  }
  caption(s,'Changed reports stable pairs and Toward cue reports steerable pairs. Straight requires ≥90% flying time and R ≥ 0.50.',62,599,1156);
  notes(s,'The full configuration table, with flight-evaluable units, flight pass, paired stable heading counts, changing heading counts and movement toward the known stimulus, is figures/verified-configurations.csv. Bouts are counts for this configuration and phase; counts are not additive across variants or archived copies.');
}

await (await PresentationFile.exportPptx(P)).save(path.join(author,'candidate.pptx'));
for(const [i,slide] of P.slides.items.entries()){
  const png=await P.export({slide,format:'png',scale:1});
  await fs.writeFile(path.join(output,`slide-${String(i+1).padStart(2,'0')}.png`),new Uint8Array(await png.arrayBuffer()));
}
await fs.writeFile(path.join(author,'deck-receipt.json'),JSON.stringify({slide_count:P.slides.items.length,font:'Arial',candidate:'candidate.pptx'},null,2));
await fs.writeFile(path.join(author,'movie-slides.json'),JSON.stringify(movieSlides,null,2));
console.log(`Rendered ${P.slides.items.length} slides`);
