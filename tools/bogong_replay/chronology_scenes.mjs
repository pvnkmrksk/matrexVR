import fs from 'node:fs';
import path from 'node:path';
import {scenes, C, serif, txt, lines, rect, circle, shape, line, arrow, im, base} from './story_layout.mjs';

const read=file=>JSON.parse(fs.readFileSync(file,'utf8'));
const fmt=(x,n=1)=>(x<0?'−':x>0?'+':'')+Math.abs(x).toFixed(n)+'°';
const plain=(s,title)=>txt(s,title,59,80,1170,53,{font:serif});
const date=(s,t)=>txt(s,t,64,39,1140,19,{color:C.soft});
const footage=(s,movie,poster)=>{s.video=movie;im(s,poster,0,0,1280,720,s.title);};
const legend=['A','B','C','D'];
const dataNotes='See trajectory-study/assets/chronology.json and results/research-report/archive/configuration-chronology.csv. Counts of rig recordings include repeated presentations.';

export function trajectoryScenes(visual){
 const out=path.join(visual,'trajectory-study/assets');
 const asset=f=>path.join(out,f);
 const chrono=read(asset('chronology.json')), stages=Object.fromEntries(chrono.items.map(r=>[r.id,r]));
 const paths=read(asset('historical-paths.json')),focus=read(asset('id261-evidence.json'));
 const legacy=new Map(scenes(visual).map(s=>[s.id,s]));
 const all=[];
 function add(id,title,narration,notes='',bg=C.bg){
   const s={id,title,narration,notes,bg,items:[]};all.push(s);return s;
 }
 function reuse(id){const s=legacy.get(id);all.push(s);return s;}
 function historical(id,key,stamp,title,subtitle,conclusion,detail,narration){
   const v=paths[key],s=add(id,title,narration,dataNotes+' Recorded X/Z source: '+v.source+'. The first position is the origin. Log gaps above 250 ms split the polyline. Coordinates are sampled for display at 1 Hz with segment endpoints included. Positive X is right and positive Z up. Virtual displacement includes programmed translation. Stimulus image: '+v.caseMode+'.');
   date(s,stamp); plain(s,title);
   im(s,asset(key+'-view.png'),64,205,565,303,subtitle);
   txt(s,subtitle,64,521,572,17,{color:C.soft});
   txt(s,'Recorded virtual path',681,173,520,20,{color:C.paper});
   const points=v.segments.flat(), xs=points.map(p=>p[1]),zs=points.map(p=>p[2]);
   const minX=Math.min(...xs), maxX=Math.max(...xs),minZ=Math.min(...zs),maxZ=Math.max(...zs);
   const scale=Math.min(445/Math.max(1,maxX-minX),250/Math.max(1,maxZ-minZ));
   const px=x=>932+(x-(maxX+minX)/2)*scale,py=z=>350-(z-(maxZ+minZ)/2)*scale;
   line(s,673,py(0),1191,py(0),C.faint,1);line(s,px(0),208,px(0),494,C.faint,1);
   const duration=v.duration;
   for(const seg of v.segments)shape(s,seg.map(p=>[px(p[1]),py(p[2])]),C.sky,2.4,'none',[.35+2.7*seg[0][0]/duration,.35+2.7*seg.at(-1)[0]/duration,'draw'],false,'Recorded virtual X/Z');
   circle(s,px(0),py(0),4.3,C.bg,C.paper,1.3);
   const end=points.at(-1);circle(s,px(end[1]),py(end[2]),4.1,C.sky,'none',0,[3,3.3]);
   const bar=[1,2,5,10,20,50,100,200,500,1000,2000].filter(v=>v*scale<=98).at(-1)??1;
   line(s,1190-bar*scale,504,1190,504,C.soft,1.6);txt(s,bar+' scene units',1000,515,192,15,{align:'right',color:C.soft});
   txt(s,'○  Start     ●  End      '+Math.round(duration/60)+' min, virtual X/Z',681,521,300,17,{color:C.soft});
   line(s,63,574,1207,574,C.line);txt(s,conclusion,62,588,1147,31,{font:serif});
   txt(s,detail,64,651,1160,19,{color:C.soft});
 }
 let s=add('sky','A passing swarm','This is a reconstruction of the view from a tethered Bogong moth. The animal could steer beneath the Milky Way. If a swarm crossed that bearing, would the moth keep its course, or turn towards the other moths?','ID261, A7072. Corrected acquisition intensity 0.1. Front view reconstructed from the archived rig and sky settings. Native image capture evidence in cinema/cinema-media.json.');
 footage(s,'cinema/sky-matched.mp4',path.join(visual,'cinema/sky-matched.png'));
 txt(s,'A passing swarm',61,485,1150,80,{font:serif});
 txt(s,'Bogong flight under the Milky Way',65,608,1110,30);
 s=add('recording-nights','Seven weeks of flight experiments','The first nights tested visual landmarks, gain and the projected sky. Then came dots, recorded field trajectories, and moth-shaped agents. Late in October the virtual moths began to cross the animal’s sky bearing. Static wings and reduced density came in November. At the matched density, the wing treatments ran on different nights.',dataNotes+' Dots are actual acquisition nights. Night dates follow the archive and can extend into the following morning.');
 date(s,'1 October – 18 November 2026');plain(s,'Seven weeks of flight experiments');
 const rows=[
  ['Landmarks and gain',['apparatus'],C.soft],['Sky controls and blanks',['early-sky','early-blank','extra-sky','abcd-sky','abcd-blank'],C.sky],
  ['Fixed-angle dots',['dots64','dots100'],C.soft],['Field trajectory replay',['field-replay'],C.soft],['Aligned swarm',['aligned'],C.swarm],
  ['Left crossing, flapping',['left-flap'],C.swarm],['Right crossing, flapping',['right-flap'],C.swarm],
  ['Left crossing, still wings',['left-static'],C.still],['Right crossing, 75 flapping',['right-reduced'],C.swarm],['Right crossing, still wings',['right-static'],C.still]];
 const origin=Date.parse('2026-10-01'), toX=d=>415+(Date.parse(d)-origin)/86400000*16;
 for(const [d,label] of [['2026-10-01','1 Oct'],['2026-10-15','15 Oct'],['2026-11-01','1 Nov'],['2026-11-15','15 Nov']]){
   const x=toX(d);line(s,x,183,x,602,C.line);txt(s,label,x-30,157,72,17,{align:'center',color:C.soft});
 }
 rows.forEach(([label,ids,color],i)=>{const y=211+i*42;txt(s,label,63,y-13,342,22,{color});
   for(const day of new Set(ids.flatMap(id=>stages[id].nights)))circle(s,toX(day),y,4.2,color,'none',0,[i*.13,.5+i*.13]);});
 base(s,'Each dot marks a recording night with eligible data. Sky and blank controls continued through the crossing tests.');
 s=reuse('skytest');
 s.title='The sky-only reference';
 s.narration='The early sky-only series asked whether the moths shared a compass bearing. In one early sky geometry, twelve qualifying recording units showed little clustering over three nights. The larger season-wide view is plotted here. Four hundred and seventeen identified moths clustered weakly in the configured sky coordinates. Among those with both controls, the sky and blank comparison remained inconclusive. The crossing test therefore used each moth’s own sky bearing.';
 s.notes+=' Early rendered sky geometry 1: twelve qualifying recording units, three nights, R = 0.172, night-rotation p = 0.609. The depicted 417-moth population and paired 397-moth analysis use multiple nights across the whole season.';
 s.items.find(e=>e.k==='text'&&e.v.startsWith('Milky Way controls')).v='Season-wide sky controls   /   23 recording nights';
 historical('fixed-dots','angular-64','7–10 October 2026','The dots held a fixed angular size','64-dot configuration reconstructed from the saved settings',
 'Little replication across nights','64 leftward dots, −5.95° vs sky on one night. 100 aligned dots, +7.88° vs sky over two nights.',
 'The first virtual neighbours kept an apparent diameter of two degrees. A representative four-minute path is on the right. With sixty-four leftward dots, the moths approached the target less than during sky-only controls. With a hundred aligned dots, they drifted away less than during sky-only controls. With just one or two nights per comparison, the direction was unresolved.');
 historical('recorded-tracks','field-replay-mw','Recording night of 11 October 2026','A replay of a field swarm','Archived field tracks reconstructed under the Milky Way',
 'Twelve rig recordings, no matched steering estimate','Ten rigs showed flight. The archive lacks an eligible pairing of sky baseline and directional target.',
 'Next the apparatus played back actual swarm trajectories, with and without the projected sky. The path shown here is a recorded response during replay. Ten of twelve rigs recorded flight. We can see how this animal steered, but the archive does not give us the paired directional comparison needed to estimate attraction.');
 historical('aligned-cues','aligned','13–21 October 2026','The swarm followed the sky bearing','World-sized agents reconstructed from recorded positions',
 'Heading error grew 4.58° less than under the sky alone','95% interval +0.66° to +9.30° across seven nights. The later 60–225 s interval includes zero.',
 'One hundred and fifty moth-shaped agents then moved along the animal’s own sky bearing. Their apparent size increased as they approached. Over the matched time window, headings drifted away from the target in both phases. Angular error grew about four and a half degrees less when the aligned swarm was present. When both cues point the same way, the path cannot tell us which cue set the course.');
 s=add('crossing-design','A crossing direction separates the cues','A right or left crossing puts the two predictions ninety degrees apart. Up means the moth holds its own sky bearing. A full turn to the side would bring it onto the swarm bearing. The question is whether adding wing motion changes how far the moth moves between them.',dataNotes+' The ±90° settings use the online A-derived reference. Recomputed archived A means can differ slightly.');
 date(s,'22 October – 18 November 2026');plain(s,'A crossing direction separates the cues');
 const mid=[409,413];line(s,164,413,668,413,C.faint,1.2);line(s,409,215,409,558,C.faint,1.2);
 arrow(s,...mid,409,230,C.sky,3,[.3,1.4,'draw']);arrow(s,...mid,188,413,C.swarm,3,[1.5,2.6,'draw']);arrow(s,...mid,637,413,C.swarm,3,[2.6,3.7,'draw']);
 circle(s,...mid,5,C.paper);txt(s,'Sky-only bearing',270,179,280,26,{color:C.sky,align:'center'});txt(s,'−90°',138,447,126,31,{font:serif,color:C.swarm});txt(s,'+90°',584,447,134,31,{font:serif,color:C.swarm});
 lines(s,['150 moving moths','at the same density'],758,242,449,35,48,{font:serif});
 lines(s,['Wings flapped at 30 Hz or held a fixed','angle at 0 Hz. Both swarms moved.'],758,369,470,22,32,{color:C.soft});
 base(s,'Left and right crossing treatments were recorded in separate blocks. A 75-agent rightward treatment followed.');
 reuse('wings');
 s=add('a-night','One moth, five crossings','On the October thirtieth recording night, moth two sixty one went through two six-minute setup bouts and then five cycles. Each cycle began with four minutes under the stars, followed by four minutes of stars and a rightward swarm. The swarm alone and a blank followed. We will follow this one animal before looking at the others.','ID261, night label 2026-10-30, run '+focus.run+', '+focus.rig+'. All 22 logger rows are in id261-phase-summary.csv. Selected because both the swarm and control contain a matched late turn.');
 date(s,'ID261   /   recording night of 30 October');plain(s,'One moth, five crossings');
 const phases=focus.phases.filter(p=>p.cycle===3);
 const durations=phases.map(p=>Math.round(p.duration_s/60));
 const labels=['Milky Way','Milky Way + swarm','Swarm alone','Blank'],colors=[C.sky,C.swarm,C.still,C.soft];
 let x=65;const widths=durations.map(n=>n*71.5);
 phases.forEach((v,i)=>{const w=widths[i];txt(s,legend[i],x,213,w,64,{font:serif,color:colors[i]});line(s,x,320,x+w-8,320,colors[i],3,[.35+i*.4,.65+i*.4,'draw']);txt(s,labels[i],x,344,w+12,21);txt(s,durations[i]+' min',x,393,w,23,{color:C.soft});x+=w;});
 line(s,63,478,1206,478,C.line);
 txt(s,'2 setup bouts',63,515,332,36,{font:serif});txt(s,'5 repeats of A–D',405,515,430,36,{font:serif});txt(s,'22 recorded phases',844,515,370,36,{font:serif});
 base(s,'The third crossing is the filmed example. This moth showed a late turn in both the swarm and the sky-only comparison.');
 s=add('whole-night','Ninety-two minutes with ID261','The grey paths are the two six-minute setup bouts. Now the first cycle begins beneath the stars. A new colour marks each change of stimulus. The third cycle, roughly halfway through this recording, is the one we will see from the moth’s point of view. The rig sometimes resets between phases, so each path begins at its logged position. Here is the fifth and final crossing. The moth steered the heading throughout, and the simulator supplied forward motion.','Source: id261-evidence.json. All 22 phases including setups, in recorded X/Z at their real origins. No line connects phase boundaries or missing data. At one Unity unit per virtual metre, the coordinates are virtual room positions.');
 s.sentenceOffsets=[0,5.8,13.2,21.4,29.9,38.0,43.5];
 footage(s,'trajectory-study/assets/id261-whole-night.mp4',asset('id261-whole-night.png'));
 s=add('two-windows','The same six seconds in two flights','These are the same six seconds of elapsed time in two separate trials, played at quarter speed. Each camera is synchronized to the path below it. On the right, the animal swings across the moving swarm’s direction. On the left, its bearing also approaches that same direction under the sky alone. The target on the left is hypothetical.','A7072 and B7073 from cycle 3, 162–168 s after onset of each phase. Camera reprojection at 0.1 directional light. The overhead starts at the clip onset. Signed error is apparatus yaw minus the B target, wrapped to ±180°. The slight discrepancy to exact A rotation is corrected for the map.');
 footage(s,'trajectory-study/assets/pov-and-path.mp4',asset('pov-and-path.png'));
 s=add('rotate-path','Aligning a recorded flight path','The blue line follows the moth for four minutes under the stars. The orange line starts where the swarm phase began. Slide that path back to the start of the blue one. Now rotate both until the moth’s mean sky bearing points up. The shapes and their relative angle are preserved. Repeat this for each cycle. The mean heading shifted right three times and left twice.',focus.transform+' '+focus.reference_note+' See id261-evidence.json and id261-phase-summary.csv. Forward motion was programmed.');
 s.sentenceOffsets=[0,4.0,9.1,13.2,17.4,21.5,26.8];
 footage(s,'trajectory-study/assets/id261-frame-alignment.mp4',asset('id261-frame-alignment.png'));
 s=add('whole-animal','Every phase of the five-cycle recording','Each column is one cycle, in order. The top two rows are the sky and crossing paths. In the third row the sky is removed. In the fourth, the swarm is removed as well. Following a single column follows one complete experiment. Reading across a row shows how differently the same animal behaved on repetition.',focus.transform+' Twenty experimental phases shown. The preceding two setup bouts are listed separately in the phase ledger. All path panels use the same spatial scale.');
 im(s,asset('id261-all-phases.png'),0,0,1280,720,s.title);
 reuse('repeats');
 s=add('cohort-paths','The trajectories of many moths','These thirty-two pairs include the flight we just followed. Each pair starts in the same room axes. Rotate each pair by its own sky-only bearing. Now follow the averages across all three hundred and eleven moths. Repeats average within a moth first, so each animal has equal weight. The sky path tends upward partly because its own heading defines up.','The population movie defines its sampling, matching, orientation and weights on screen. See population-trajectories.json and population-trajectories-cohort.csv for inclusion details. The recorded room axes are not geographic north and east.');
 s.sentenceOffsets=[0,4.8,9.2,15.2,21.2,27.3];
 footage(s,'trajectory-study/assets/population-trajectories.mp4',asset('population-trajectories.png'));
 s=add('lateral-distance','How far sideways did the paths move?','At two hundred and twenty-five seconds, compare the sideways displacement in a swarm phase with the matched sky phase. That swarm-minus-sky displacement was about thirty virtual metres larger with flapping than with still wings, averaging the two crossing sides. Forward motion was programmed at seven metres per second. The shift is small compared with the spread among animals, and wing motion still varies with recording night.','Sources: population-trajectories.json and population-moth-endpoints.csv. Nominal cross-track direction, positive towards each assigned crossing side. Endpoint is B minus A at 225 s. Repeats average within a moth; sides equally weighted for flapping minus static. Unadjusted descriptive 95% resampled-night interval. No independent physical-distance calibration for tethered migration.');
 const pop=read(asset('population-trajectories.json'));
 const individuals=read(asset('population-moth-endpoints.json'));
 date(s,'Virtual position at 225 s   /   one endpoint per moth and treatment');plain(s,'How far sideways did the paths move?');
 if(individuals.length){
  if(individuals.length!==pop.moths)throw new Error('Population endpoint table and path cohort disagree');
  const max=Math.ceil(Math.max(...individuals.map(v=>Math.abs(v.toward_m)))/250)*250;
  const sy=v=>376-v*168/max;
  for(const a of [-max,-max/2,0,max/2,max]){line(s,114,sy(a),802,sy(a),a===0?'#687386':C.faint);txt(s,String(a).replace('-','−'),19,sy(a)-10,83,17,{align:'right',color:C.soft});}
  pop.cohorts.forEach((g,i)=>{
   const x=202+167*i, color=g.cohort.includes('flap')?C.swarm:C.still;
   const vs=individuals.filter(q=>q.cohort===g.cohort).map(q=>q.toward_m).sort((a,b)=>a-b);
   if(vs.length!==g.moths)throw new Error('Incorrect endpoint count for '+g.cohort);
   const levels=Array.from({length:101},(_,j)=>-max+2*max*j/100);
   const density=levels.map(y=>vs.reduce((sum,z)=>sum+Math.exp(-.5*((z-y)/80)**2),0));
   const peak=Math.max(...density), half=j=>48*density[j]/peak;
   const hull=levels.map((v,j)=>[x+half(j),sy(v)]).concat(levels.map((v,j)=>[x-half(j),sy(v)]).reverse());
   shape(s,hull,color,1,'#202834',undefined,true,'Density of paired endpoints');
   const used=[];for(const v of vs){const y=sy(v);let k=0,dx;
    do {dx=k===0?0:Math.ceil(k/2)*(k%2?1:-1)*4.8;k++;}while(used.some(p=>Math.hypot(dx-p[0],y-p[1])<4.8));
    used.push([dx,y]);circle(s,x+dx,y,2.1,color);
   }
   txt(s,g.cohort.replace('flap','flapping').replace('static','still'),x-83,566,166,19,{align:'center'});
   txt(s,'n = '+g.moths,x-77,596,154,16,{align:'center',color:C.soft});
  });
 }
 const contrast=pop.flapping_contrasts;
 txt(s,fmt(contrast.equal_side_flap_minus_static_m).replace('°',' m'),845,247,375,60,{font:serif,color:C.swarm});
 lines(s,['Flapping minus still wings','across both directions'],850,333,371,22,32);
 const bounds=contrast.equal_side_night_bootstrap_95_m.map(v=>v.toFixed(1));
 lines(s,['95% interval','+'+bounds[0]+' to +'+bounds[1]+' virtual m'],850,431,382,22,34,{color:C.soft});
 base(s,'Positive is toward the assigned side. At the programmed 7 m/s, 225 s corresponds to 1,575 virtual m.');
 reuse('distribution');reuse('means');
 s=add('first-minute','A brief shift in the first minute','The clearest short-window result was in the rightward flapping treatment. In the first minute, moths approached the target about five degrees more than during matched sky-only windows. The interval included zero for the leftward flapping treatment. The leftward group showed a brief estimate of about four degrees in the second minute. Over the longer, later window, both intervals included zero. These timing comparisons were exploratory.',dataNotes+' Source: experiment-report/whole-trial/time-band-comparisons.csv. Positive values mean more reduction in target error than at matched sky-only times. Windows use each phase’s anchor. Sky controls start with a 15-second anchor and receive the same initial angular error as the swarm episode. In the first minute the right-flapping estimate includes 63 rig recordings over four nights. 95% intervals resample recording nights. These exploratory intervals are unadjusted for the number of comparisons.');
 date(s,'Additional approach vs matched sky   /   degrees and 95% night-resampled intervals');plain(s,'A brief shift in the first minute');
 const cells=[['Right, flapping','right-flap'],['Left, flapping','left-flap'],['Right, still wings','right-static'],['Left, still wings','left-static']];
 const xs=[348,790];const grid=v=>v*16.8;
 xs.forEach((x,i)=>{txt(s,['First 60 seconds','60–225 seconds'][i],x+15,171,345,28,{font:serif});const o=x+127;line(s,o,221,o,519,'#697487');for(const n of [-5,0,5])txt(s,n+'°',o+grid(n)-21,542,42,18,{align:'center',color:C.soft});});
 cells.forEach(([label,id],i)=>{const y=266+i*74;txt(s,label,65,y-15,260,25,{color:i<2?C.swarm:C.still});
   const conf=stages[id].configurations.find(c=>c.block==='swarm + sky');const wins=conf.selectedTimeWindows;
   for(const [col,win] of [[0,wins.find(q=>q.seconds[0]===0&&q.seconds[1]===60)],[1,wins.find(q=>q.seconds[0]===60&&q.seconds[1]===225)]]){
    const o=xs[col]+127;const [lo,hi]=win.interval95,est=win.estimate,c=i===0&&col===0?C.swarm:(i<2?'#cf9e70':'#91b6af');
    line(s,o+grid(lo),y,o+grid(hi),y,c,2.5);line(s,o+grid(lo),y-6,o+grid(lo),y+6,c,2);line(s,o+grid(hi),y-6,o+grid(hi),y+6,c,2);circle(s,o+grid(est),y,5.7,c,'none',0,[.4+i*.35,1.2+i*.35]);
    txt(s,fmt(est),xs[col]+284,y-14,126,23,{color:c});
   }
 });
 base(s,'Left flapping also showed +4.35° (95% interval +0.57° to +7.57°) in the exploratory 60–120 s window.');
 reuse('late');reuse('matched');
 historical('reduced-density','reduced','13–18 November 2026','The reduced-density follow-up','75 moving agents in the same configured volume',
 'Halving the density left the estimate uncertain','+2.65° vs matched sky, 95% interval −6.13° to +18.34°. The 75- and 150-agent flapping nights differed.',
 'The reduced-density follow-up began before the last static-wing block finished. The seventy-five-agent rightward stimulus gave an estimated two and a half degrees of extra approach. The uncertainty spanned shifts in either direction. A comparison against the full-density flapping cohort also changes the recording nights.');
 s=add('inference','What the crossing trials support','A passing flapping swarm was associated with a modest change in average bearing. A brief rightward response is plausible. Similar turns under the sky alone, and separate nights for the wing treatments, leave its cause open. The decisive comparison would switch wing motion and crossing direction within the same moth and night. Whether social steering helps Bogongs migrate remains an open question.','Original whole-phase and matched-window estimates are distinct endpoints. See experiment-report/flapping-check/flapping-contrasts.csv and research-report/model/assay-calibration.csv. A stricter pre-exposure sky-heading filter reversed the sign of the projection estimate. Rerandomized within-night tests are proposed.',C.paper);
 txt(s,'A modest bias toward the passing swarm',59,92,1165,55,{font:serif,color:C.ink});
 const ending=[['+19.9°','Difference in whole-phase bearing with flapping','Both crossing directions, equally weighted.'],['−0.8°','Extra turning relative to matched sky-only drift','95% interval −3.5° to +2.1°.'],['0 nights','Flapping and still wings tested together at 150 agents','Night effects remain a competing explanation.']];
 ending.forEach(([value,label,detail],i)=>{const y=224+i*119;txt(s,value,64,y-9,270,55,{font:serif,color:[C.darkGold,C.darkSky,C.ink][i]});txt(s,label,365,y,820,26,{color:C.ink});txt(s,detail,366,y+42,818,20,{color:'#55585e'});if(i<2)line(s,64,y+87,1203,y+87,'#d7d1c5');});
 txt(s,'The next test is a within-night reversal of wing motion and crossing direction in the same moth.',64,647,1170,22,{color:C.ink});
 return all;
}
