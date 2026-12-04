import fs from 'node:fs';
import path from 'node:path';
import {chapters} from './story_narrative.mjs';

export const W=1280, H=720;
export const C={bg:'#10131a',paper:'#f4f0e7',ink:'#171a24',soft:'#b6bccb',muted:'#8f99ab',line:'#384051',faint:'#242b38',sky:'#adbfff',swarm:'#f6b56f',still:'#a0c9bf',darkSky:'#435b9c',darkGold:'#a0511d'};
export const serif='STIX Two Text',sans='Helvetica Neue';
const D=Math.PI/180;
const read=p=>JSON.parse(fs.readFileSync(p,'utf8'));
const fmt=(v,n=0)=>Math.abs(+v).toFixed(n);
const signed=(v,n=0)=>(+v<0?'−':+v>0?'+':'')+fmt(v,n);
const circ=v=>((v+540)%360)-180;
const range=n=>Array.from({length:n},(_,i)=>i);
const day=s=>Date.parse(s)/86400000;
function chapter(id,body,notes='',bg=C.bg){
  const c=chapters.find(x=>x[0]===id);
  return {id,title:c?.[1]??id,narration:c?.[2]??'',notes:(c?.[3]??'')+' '+notes,bg,items:[],...body};
}
function txt(s,v,x,y,w,z=24,opt={}){s.items.push({k:'text',v:String(v),x,y,w,z,font:opt.font??sans,color:opt.color??C.paper,align:opt.align??'left',bold:opt.bold??false,r:opt.r});}
function lines(s,arr,x,y,w,z=24,step=34,opt={}){arr.forEach((v,i)=>txt(s,v,x,y+i*step,w,z,opt));}
function rect(s,x,y,w,h,fill,r){s.items.push({k:'rect',x,y,w,h,fill,r});}
function circle(s,x,y,rad,fill,stroke='none',sw=0,r){s.items.push({k:'circle',x,y,rad,fill,stroke,sw,r});}
function shape(s,pts,stroke,sw=2,fill='none',r,close=false,name='Data curve'){
 if(pts.length>1)s.items.push({k:'path',pts,stroke,sw,fill,r,close,name});
}
function line(s,x,y,x2,y2,c=C.line,sw=1,r){shape(s,[[x,y],[x2,y2]],c,sw,'none',r);}
function arrow(s,x,y,x2,y2,c,w=3,r,head=13){
  const a=Math.atan2(y2-y,x2-x), p=(off)=>[x2-head*Math.cos(a+off),y2-head*Math.sin(a+off)];
  line(s,x,y,x2,y2,c,w,r);
  shape(s,[p(-.4),[x2,y2],p(.4)],c,w,'none',r?[r[1]-.12,r[1]]:undefined);
}
function im(s,file,x,y,w,h,alt){s.items.push({k:'image',file,x,y,w,h,alt});}
function heading(s,section,title){
 txt(s,section,64,43,1160,18,{color:C.soft});
 txt(s,title,61,83,1165,52,{font:serif});
}
function base(s,subtitle){txt(s,subtitle,64,660,1150,18,{color:C.soft});}
function arc(s,cx,cy,rad,a,b,col,width=2,r){
 shape(s,range(1+Math.ceil(Math.abs(b-a))).map((_,i,v)=>{const a0=(a+(b-a)*i/(v.length-1))*D;return [cx+rad*Math.sin(a0),cy-rad*Math.cos(a0)];}),col,width,'none',r);
}
function compass(s,cx,cy,rad,color=C.line){
 circle(s,cx,cy,rad,'none',color,1.3);
 for(let a=-180;a<180;a+=10){const d=a*D,inside=rad-(a%30===0?10:4);
  line(s,cx+inside*Math.sin(d),cy-inside*Math.cos(d),cx+rad*Math.sin(d),cy-rad*Math.cos(d),color,a%30===0?1.6:1);}
}
function movie(s,name,poster){s.video=name;im(s,poster,0,0,W,H,s.title);}
function recordedTrace(s,data,fx,fy,c,sw,delay,entry=3,wrap=true){
 let pts=[];const flush=()=>{if(pts.length>1)shape(s,pts,c,sw,'none',delay?[delay[0]+(delay[1]-delay[0])*(pts[0][0]-fx(0))/(fx(240)-fx(0)),delay[0]+(delay[1]-delay[0])*(pts.at(-1)[0]-fx(0))/(fx(240)-fx(0)),'draw']:undefined);pts=[];};
 let prev=null;for(const row of data){if(!row[5]||row[6]||(wrap&&prev!==null&&Math.abs(row[entry]-prev)>180))flush();
 if(row[5])pts.push([fx(row[0]),fy(row[entry])]);prev=row[entry];}flush();
}
function ticks(s,x,y,w,h,yranges,fx,fy,xbounds){
 for(const yy of yranges){line(s,x,fy(yy),x+w,fy(yy),yy===0?'#697183':C.faint,yy===0?1.4:1);txt(s,String(yy).replace('-','−')+'°',x-70,fy(yy)-12,54,18,{align:'right',color:C.soft});}
 for(const [t,l] of xbounds){line(s,fx(t),y+h,fx(t),y+h+7,C.muted);txt(s,l,fx(t)-35,y+h+13,70,17,{align:'center',color:C.soft});}
}
function collinear(s,points,color,w=2,r){shape(s,points,color,w,'none',r);}
function swarmCoordinates(v,px,py,rx,ry){
 // Fixed circular bandwidth gives consistent smoothing at both ends of a wrapped axis.
 const group=v.slice().sort((a,b)=>a-b),dens=range(121).map(i=>{let angle=-180+3*i;
 return [angle,group.reduce((sum,z)=>sum+Math.exp(-.5*(circ(angle-z)/17)**2),0)];});
 const max=Math.max(...dens.map(x=>x[1]));const side=dens.map(([a,d])=>[px+rx*d/max,py(a)]);
 const outline=[...side,...dens.slice().reverse().map(([a,d])=>[px-rx*d/max,py(a)])];
 const prev=[],dots=[];for(const val of group){const yr=py(val);let k=0;
 for(;k<60;k++){const a=k===0?0:Math.ceil(k/2)*(k%2?1:-1)*5.8;
  if(!prev.some(p=>Math.hypot(a-p[0],yr-p[1])<6)){prev.push([a,yr]);dots.push([px+a,yr]);break;}}}
 return [outline,dots];
}
export function scenes(visual){
 const cin=path.join(visual,'cinema'),work=path.join(cin,'work'),values=read(path.join(work,'figure-values.json')),study=read(path.join(cin,'study.json')),model=read(path.join(cin,'model.json'));
 const groups=values.groups,ex=study.example,cycle=ex.cycles[2],all=[];
 const add=(id,body={},notes='',bg)=>{let s=chapter(id,body,notes,bg);all.push(s);return s;};
 const cinFile=n=>path.join(cin,n),workFile=n=>path.join(work,n);
 let s=add('sky');movie(s,'cinema/sky-matched.mp4',cinFile('sky-matched.png'));
 txt(s,'Bogong moths',62,526,870,83,{font:serif});txt(s,'Under the Milky Way',68,632,800,31);
 s=add('species',{},'',C.paper);
 im(s,workFile('moth-crop.jpg'),695,0,585,720,'Bogong moth resting on bark, CSIRO Entomology');
 txt(s,'Agrotis infusa',63,65,620,26,{font:serif,color:C.darkGold});
 lines(s,['The spring','migration'],57,169,623,84,86,{font:serif,color:C.ink});
 lines(s,['Some Bogong moths fly up to 1,000 km','to reach the Australian Alps. The stars','can guide their seasonal bearing.'],64,419,610,27,42,{color:C.ink});
 txt(s,'Dreyer et al.  ·  Nature, 2025',64,647,565,17,{color:'#56575a'});txt(s,'Photo  CSIRO',1016,680,232,15,{align:'right',color:C.paper});
 s=add('conflict');txt(s,'The cue conflict',64,61,500,20,{color:C.soft});
 lines(s,['Would a passing','swarm bend','that bearing?'],60,162,678,65,73,{font:serif});
 lines(s,['The moth sets its own zero under the sky.', 'The swarm crosses at a right angle.'],64,475,575,24,36,{color:C.soft});
 const cx=939,cy=403,rr=196;compass(s,cx,cy,rr);
 arrow(s,cx,cy,cx,cy-rr-24,C.sky,4,[.6,2.1,'draw']);
 arrow(s,cx,cy,cx+rr+38,cy,C.swarm,4,[2.8,4.0,'draw']);
 arc(s,cx,cy,66,0,90,C.muted,2,[3.5,4.2,'draw']);circle(s,cx,cy,5,C.paper);
 txt(s,'Sky bearing  0°',815,134,250,23,{color:C.sky,align:'center'});
 txt(s,'Swarm  +90°',1026,433,205,23,{color:C.swarm,r:[3,3.8]});
 s=add('protocol');heading(s,'Experimental design','Four minutes under each condition');
 const stages=[['A','Milky Way'],['B','Sky + swarm'],['C','Swarm alone'],['D','Blank']];
 stages.forEach(([a,l],i)=>{const x=65+i*292;
 txt(s,a,x,205,246,86,{font:serif,color:i===0?C.sky:i===1?C.swarm:C.soft,r:[i*.45,i*.45+.5]});
 txt(s,l,x+1,331,266,29);txt(s,(4*i)+'–'+(4*i+4)+' min',x+2,386,245,21,{color:C.soft});
 line(s,x,456,x+275,456,C.line,1);
 if(i<2)rect(s,x,457,274,6,C.sky,[i*.5,i*.5+.5]);
 if(i===1||i===2)rect(s,x,470,274,6,C.swarm,[i*.5,i*.5+.5]);});
 txt(s,'The A bearing sets the direction of B.',65,546,1040,34,{font:serif});base(s,'Five cycles per moth in the matched 150-agent protocol');
 s=add('wings');movie(s,'cinema/wing-motion.mp4',cinFile('wing-motion.png'));
 s=add('swarm');movie(s,'cinema/flap-right.mp4',cinFile('flap-right.png'));
 txt(s,'Rightward swarm',61,534,890,69,{font:serif});txt(s,'ID261  ·  third exposure  ·  162–168 s  ·  quarter speed',65,636,1110,22);
 s=add('track');movie(s,'cinema/overhead-motion.mp4',cinFile('overhead-motion.png'));
 s=add('error');heading(s,'ID261  /  third exposure','This flight crossed the swarm bearing');
 const tx=t=>111+(t-162)*133,ty=v=>489-v*2.56;
 ticks(s,111,181,798,385,[-30,0,30,60,90,120],tx,ty,[[162,'162 s'],[164,'164'],[166,'166'],[168,'168']]);
 for(const [phase,col] of [['A',C.sky],['B',C.swarm]]){
 const pts=cycle.phases[phase].clip_trace.filter(o=>o[5]).map(o=>[tx(o[0]),ty(circ(o[3]-90))]);
 shape(s,pts,col,phase==='B'?3.5:2,'none',[.7,4.9,'draw']);}
 txt(s,'+97° → −17°',929,224,329,46,{font:serif,color:C.swarm,r:[4.2,5.1]});
 txt(s,'Swarm exposure',945,290,291,23,{color:C.swarm});
 txt(s,'+43° → +5°',929,394,329,46,{font:serif,color:C.sky,r:[2.7,3.8]});
 txt(s,'Matched sky only',945,459,300,23,{color:C.sky});
 base(s,'Signed heading error  ·  0° is the swarm direction in B and the same hypothetical direction in A');
 s=add('full');heading(s,'ID261  /  third exposure','The full sky and swarm records');
 const as=cycle.phases.A,bs=cycle.phases.B,fxA=t=>99+t*2.32,fxB=t=>fxA(t)+557,fy=v=>406-v*.79;
 rect(s,fxA(165),257,fxA(180)-fxA(165),297,'#272d42');
 rect(s,fxB(165),257,fxB(180)-fxB(165),297,'#433329');
 for(const y of [-180,-90,0,90,180]){
 line(s,98,fy(y),1212,fy(y),y===0?'#788096':C.faint);txt(s,signed(y)+'°',30,fy(y)-12,56,17,{color:C.soft,align:'right'});}
 txt(s,'Milky Way only',98,173,490,28,{color:C.sky});txt(s,'Milky Way + rightward swarm',657,173,550,28,{color:C.swarm});
 recordedTrace(s,as.trace,fxA,fy,C.sky,1.7,[.4,3.2]);recordedTrace(s,bs.trace,fxB,fy,C.swarm,1.7,[3.2,6]);
 line(s,655,232,655,568,C.muted,1);txt(s,'Swarm appears',571,606,167,18,{color:C.soft,align:'center'});
 for(const [x,l] of [[99,'0'],[376,'2'],[655,'4'],[934,'6'],[1211,'8 min']])txt(s,l,x-35,571,70,18,{align:'center',color:C.soft});
 txt(s,'Late turn',fxA(165)-15,221,104,17,{color:C.sky});txt(s,'Late turn',fxB(165)-15,221,104,17,{color:C.swarm});
 line(s,fxB(162),545,fxB(168),545,C.swarm,4);base(s,'Both highlighted windows met the late-turn rule (165–180 s) and each was followed by a 30 s hold.');
 s=add('repeats');heading(s,'ID261  /  one night','The same moth turned both ways');
 const reps=ex.cycles,xA=t=>125+t*1.79,xB=t=>xA(t)+432;
 txt(s,'Cycle',62,171,89,20,{color:C.soft});txt(s,'Milky Way only',131,168,380,23,{color:C.sky});txt(s,'Rightward swarm',563,168,365,23,{color:C.swarm});txt(s,'A → B shift',1024,169,195,21,{color:C.soft});
 reps.forEach((rep,i)=>{const y=249+77*i,fy=v=>y-v*.157;
  line(s,125,y,988,y,C.line,1);line(s,556,y-27,556,y+27,C.muted,1);
  txt(s,rep.cycle,67,y-19,50,27,{font:serif,color:i===2?C.swarm:C.paper});
  recordedTrace(s,rep.phases.A.trace,xA,fy,'#99aadf',1.25);
  recordedTrace(s,rep.phases.B.trace,xB,fy,C.swarm,1.45);
  txt(s,signed(rep.B_minus_A_deg)+'°',1033,y-25,170,34,{font:serif,color:rep.B_minus_A_deg>0?C.swarm:C.sky,r:[.4+i*.48,1+i*.48]});});
 base(s,'Each trace spans 4 min and ±180°. Numbers compare circular means. Positive angles point right.');
 s=add('calendar');heading(s,'Acquisition nights  /  2026','Flapping and static wings ran on different nights');
 const calendarNames=['Landmark and gain checks','Sky controls','Fixed-size dots · 64–100','Recorded field tracks','Aligned swarm · 150','Left, flapping · 150','Right, flapping · 150','Left, static · 150','Right, flapping · 75','Right, static · 150'];
 const startDay=day('2026-10-01'), histX=t=>445+(t-startDay)*15.5;
 for(const [date,label] of [['2026-10-01','1 Oct'],['2026-10-15','15 Oct'],['2026-11-01','1 Nov'],['2026-11-15','15 Nov']]){
 let x=histX(day(date));line(s,x,196,x,601,C.faint,1);txt(s,label,x-30,158,92,18,{color:C.soft});}
 values.calendar.forEach((q,i)=>{const y=210+i*40, x=histX(day(q.first_night)),end=histX(day(q.last_night));
 txt(s,calendarNames[i],65,y-13,365,21,{color:i<5?C.soft:C.paper});
 const co=i<5?C.sky:i===7||i===9?C.still:C.swarm; line(s,x,y,end+.1,y,co,4,[.15+i*.24,.65+i*.24,'draw']);circle(s,x,y,4.8,co);circle(s,end,y,4.8,co);});
 base(s,'Bars span first to last eligible night. The matched 150-agent wing treatments had no night in common.');
 s=add('skytest');heading(s,'Milky Way controls  /  23 recording nights','A weak common bearing under the sky');
 const st=values.broadSky.controls.find(r=>r.control==='Milky Way'),gx=352,gy=409,gr=159;
 compass(s,gx,gy,gr);
 const rings=[];
 for(const a of values.broadSky.points.slice().sort((a,b)=>a-b)){
   let x,y;for(let layer=0;layer<20;layer++){const rad=gr+layer*5.5;
    x=gx+rad*Math.sin(a*D);y=gy-rad*Math.cos(a*D);
    if(!rings.some(p=>Math.hypot(x-p[0],y-p[1])<5.4))break;}
   rings.push([x,y]);circle(s,x,y,2.4,C.sky);}
 const ang=Number(st.mean_deg)*D,len=Number(st.R)*gr;arrow(s,gx,gy,gx+len*Math.sin(ang),gy-len*Math.cos(ang),C.swarm,3,[.8,2.3,'draw'],7);
 txt(s,'North  0°',gx-80,181,160,20,{color:C.soft,align:'center'});
 txt(s,'102°',680,203,480,88,{font:serif,color:C.sky});txt(s,'mean in the configured sky coordinates',685,306,538,22);
 lines(s,['417 moths  ·  resultant length  0.10','Night-rotation test  p = 0.013'],685,385,527,24,39,{color:C.soft});
 lines(s,['Sky vs blank in the same 397 moths','Paired vector test  p = 0.47'],685,503,540,23,37,{color:C.paper});
 base(s,'Each dot is an identified moth with ≥2 qualifying sky-only trials. The short arrow is the mean vector.');
 s=add('means');heading(s,'150 agents  /  fixed density','Group bearings stayed closer to the Milky Way');
 for(let i=0;i<4;i++){const g=groups[i],x=195+i*294,y=381,r=107,co=g.wing==='Static'?C.still:C.swarm;
 txt(s,g.side+'ward swarm',x-137,176,274,23,{align:'center'});txt(s,g.wing+' wings',x-137,213,274,20,{align:'center',color:co});
 compass(s,x,y,r);line(s,x,y-r-15,x,y+r,C.line,1);line(s,x-r,y,x+r,y,C.faint,1);
 const side=g.side==='Right'?1:-1;circle(s,x+side*r,y,4.5,co);circle(s,x,y-r,4.5,C.sky);
 const rad=g.mean*D;arrow(s,x,y,x+Math.sin(rad)*r*.9,y-Math.cos(rad)*r*.9,co,4,[1+i*.45,2.1+i*.45,'draw']);
 txt(s,signed(g.mean,1)+'°',x-128,515,256,47,{font:serif,align:'center',color:co});txt(s,'n = '+g.n,x-128,577,256,17,{align:'center',color:C.soft});}
 base(s,'Arrows show mean direction only. Up is the sky reference. Wing treatments were recorded on separate nights.');
 s=add('distribution');heading(s,'One bearing per moth, per condition','Individuals spanned almost the full circle');
 const vy=v=>392-v*.91;
 for(const a of [-180,-90,0,90,180]){line(s,118,vy(a),1170,vy(a),a===0?'#7c8294':C.faint,1);txt(s,signed(a)+'°',38,vy(a)-12,62,18,{align:'right',color:C.soft});}
 groups.forEach((g,i)=>{const x=258+i*261,co=g.wing==='Static'?C.still:C.swarm;
 const [outline,dots]=swarmCoordinates(g.angles,x,vy,76,1);
 shape(s,outline,g.wing==='Static'?'#557471':'#805e40',1.2,g.wing==='Static'?'#243937':'#382e28',undefined,true,'Circular density envelope');
 dots.forEach(([xx,yy])=>circle(s,xx,yy,2.65,co));
 const ym=vy(g.mean);shape(s,[[x+85,ym],[x+94,ym-5],[x+94,ym+5]],'none',0,C.paper,[1.1+i*.4,1.5+i*.4],true,'Circular mean');
 txt(s,g.side+' · '+g.wing.toLowerCase(),x-125,589,250,21,{align:'center'});});
 base(s,'Angle to the moth’s own sky reference  ·  wedges mark circular means  ·  −180° and +180° meet');
 s=add('late');heading(s,'Late turns  /  matched individuals','Turns were also common under the sky alone');
 const names=['Right · flapping','Left · flapping','Right · static','Left · static'],exx=v=>520+v*595;
 for(const [j,g] of groups.entries()){const o=g.event,y=242+j*88,n=+o.matched_units, a=+o.sky_turned/n,b=+o.swarm_turned/n;
 txt(s,names[j],64,y-18,303,26);txt(s,'n = '+n,357,y-13,119,20,{color:C.soft});
 line(s,exx(0),y,exx(1),y,C.faint,1);line(s,exx(a),y-6,exx(b),y+6,'#747f90',1.5);
 circle(s,exx(a),y-6,6,C.sky); circle(s,exx(b),y+6,6,C.swarm);
 txt(s,o.sky_turned+' / '+n,exx(a)-92,y-33,87,18,{align:'right',color:C.sky});
 txt(s,o.swarm_turned+' / '+n,exx(b)+12,y+1,82,18,{color:C.swarm});}
 txt(s,'Sky only',61,595,156,22,{color:C.sky});txt(s,'Swarm present',205,595,232,22,{color:C.swarm});
 txt(s,'0%',506,573,72,17,{color:C.soft});txt(s,'50%',794,573,80,17,{color:C.soft});txt(s,'100%',1087,573,87,17,{color:C.soft});
 base(s,'At least one qualifying late turn across matched presentations. The sky-only target is hypothetical.');
 s=add('contrast');heading(s,'Flapping minus static  /  both crossing directions','Selecting a clearer sky bearing changed the sign');
 const est=values.contrasts.slice(0,3), cx2=v=>824+v*665;
 line(s,cx2(0),190,cx2(0),526,'#8894a8',1.2);const labs=['Whole-phase bearings','Baseline and drift adjusted','Clearer sky-only halves'];
 for(const [i,v] of est.entries()){const y=236+i*111,c=i===2?C.sky:C.swarm;
 txt(s,labs[i],64,y-16,465,25);line(s,cx2(+v.lo95),y,cx2(+v.hi95),y,c,3);
 line(s,cx2(+v.lo95),y-7,cx2(+v.lo95),y+7,c,2);line(s,cx2(+v.hi95),y-7,cx2(+v.hi95),y+7,c,2);
 circle(s,cx2(+v.estimate),y,7,c,'none',0,[.4+i*.8,.9+i*.8]);
 txt(s,signed(v.estimate,3),1039,y-22,176,35,{font:serif,color:c,align:'right'});}
 for(const a of [-.4,-.2,0,.2])txt(s,a===0?'0':signed(a,1),cx2(a)-28,535,56,17,{color:C.soft,align:'center'});
 txt(s,'Difference in projection towards the swarm',497,585,655,22,{color:C.soft,align:'center'});
 base(s,'Points and 95% resampled-night intervals  ·  the scale is unitless  ·  all 17 nights survive the stricter screen');
 s=add('matched',{},'',C.paper);
 txt(s,'Angles in degrees  /  flapping minus static',65,60,1120,19,{color:'#56575a'});
 txt(s,'How much extra steering?',60,108,1160,66,{font:serif,color:C.ink});
 const orig=study.population.flapping_contrasts.find(r=>r.comparison==='Both sides, equally weighted'&&Number(r.min_straightness)===0);
 const matched=values.contrasts.find(r=>r.units==='degrees'&&r.measure.includes('225'));
 const comparisons=[['Whole-phase bearings','Both swarm directions, equally weighted',orig.mean_angle_delta_deg,orig.angle_lo95_deg,orig.angle_hi95_deg],['Time-matched sky controls','Extra change in matched windows, 0–225 s',matched.estimate,matched.lo95,matched.hi95]];
 const degx=d=>690+d*11.4;
 line(s,degx(0),233,degx(0),525,'#ada79c',1.2);
 comparisons.forEach(([lab,desc,value,lo,hi],i)=>{
 const y=303+i*155,co=i?C.darkSky:C.darkGold;
 txt(s,lab,64,y-49,548,30,{color:C.ink});txt(s,desc,65,y-3,550,19,{color:'#56575a'});
 line(s,degx(lo),y,degx(hi),y,co,3);line(s,degx(lo),y-7,degx(lo),y+7,co,2);line(s,degx(hi),y-7,degx(hi),y+7,co,2);
 circle(s,degx(value),y,7,co,'none',0,[.4+i*2.4,1.2+i*2.4]);
 txt(s,signed(value,1)+'°',degx(value)-84,y-62,168,41,{font:serif,color:co,align:'center',r:[.4+i*2.4,1.2+i*2.4]});});
 for(const d of [-10,0,10,20,30,40]){const x=degx(d);txt(s,signed(d)+'°',x-31,551,62,18,{color:'#56575a',align:'center'});}
 txt(s,'Estimates and 95% resampled-night intervals in degrees towards the swarm.',64,647,1160,21,{color:C.ink});
 s=add('cyclepop');heading(s,'156 flapping and 104 static moths  /  paired across five cycles','No consistent buildup across exposures');
 const ux=i=>151+(i-1)*238,uy=v=>375-v*5.2;
 for(const n of [-30,-15,0,15,30]){line(s,112,uy(n),1171,uy(n),n===0?'#8a93a3':C.faint,1);txt(s,signed(n)+'°',36,uy(n)-12,60,18,{align:'right',color:C.soft});}
 const centers=[];for(const q of values.cycle){const x=ux(+q.cycle),cy=uy(+q.difference);centers.push([x,cy]);const hi=uy(+q.hi95),lo=uy(+q.lo95);line(s,x,hi,x,lo,'#9b9ba0',2);line(s,x-9,lo,x+9,lo,'#9b9ba0',2);line(s,x-9,hi,x+9,hi,'#9b9ba0',2);
 txt(s,'Cycle '+q.cycle,x-60,571,120,21,{align:'center'});}
 shape(s,centers,C.swarm,2.6,'none',[.7,3.4,'draw']);centers.forEach(([x,y],i)=>circle(s,x,y,6,C.swarm,'none',0,[.7+i*.6,1.2+i*.6]));
 base(s,'Flapping minus static in late-swarm gain relative to late sky  ·  95% resampled-night intervals');
 s=add('summary',{},'',C.paper);
 txt(s,'What can we infer about social steering?',60,84,1164,59,{font:serif,color:C.ink});
 const reads=[['+28.8°','Mean bearing with rightward flapping','The strongest whole-phase shift in the four groups.'],
 ['−0.8°','Flapping effect on time-matched turning','The 95% interval includes shifts in either direction.'],
 ['0','Nights with both wing treatments','The acquisition schedule leaves a night effect unresolved.']];
 reads.forEach(([num,label,detail],i)=>{const y=210+i*131;
 txt(s,num,63,y,251,62,{font:serif,color:i===0?C.darkGold:i===1?C.darkSky:C.ink});
 txt(s,label,354,y+1,840,28,{color:C.ink});txt(s,detail,355,y+48,855,21,{color:'#535861'});
 if(i<2)line(s,63,y+96,1209,y+96,'#d4cfc5',1);});
 txt(s,'The evidence supports a possible bias towards passing moths. Its role in migration remains open.',64,651,1164,21,{color:C.ink});
 s=add('vector');movie(s,'cinema/model-motion.mp4',cinFile('model-motion.png'));
 s=add('routes');heading(s,'Collective migration model  /  no compass','Neighbours can agree on the wrong course');
 const sim=values.noCompass,points=sim.paths.flat();
 const ext=Math.max(...points.map(([x,y])=>Math.max(Math.abs(x),Math.abs(y)))),scale=203/ext,gx2=369,gy2=424;
 line(s,gx2-239,gy2,gx2+239,gy2,C.faint,1);arrow(s,gx2,gy2+184,gx2,gy2-192,C.muted,1.3,undefined,10);
 txt(s,'Goal direction (hidden from agents)',gx2-184,177,368,18,{align:'center',color:C.soft});
 sim.paths.forEach((v,i)=>{const pts=v.map(([x,y])=>[gx2+x*scale,gy2-y*scale]);
  shape(s,pts,i%3===0?C.swarm:'#b58d68',1.8,'none',[.7,5.5,'draw']);const [x,y]=pts.at(-1);circle(s,x,y,2.6,C.swarm,'none',0,[5.2,5.6]);});
 circle(s,gx2,gy2,4.2,C.paper);
 txt(s,'0.11 → 0.52',685,202,545,65,{font:serif,color:C.swarm});txt(s,'alignment without and with copying',690,293,550,23);
 txt(s,'0.008',685,370,490,65,{font:serif,color:C.sky});txt(s,'goalward progress per unit travel',690,459,540,23);
 base(s,'First 24 simulated routes shown  ·  estimates use all 384 groups  ·  eight nights with strong coupling (0.70)');
 s=add('nights');heading(s,'Conditional migration model  /  64 agents','Shared compass errors persist across nights');
 const yrs=[0,5,10,15,20,25],mx=n=>127+(n-1)*124,my=v=>559-v*13;
 for(const n of yrs){line(s,127,my(n),1002,my(n),n===0?C.muted:C.faint);txt(s,n+'°',55,my(n)-12,54,17,{align:'right',color:C.soft});}
 for(let n=1;n<9;n++)txt(s,n,mx(n)-21,577,42,18,{align:'center',color:C.soft});
 for(const [j,scenario] of model.across_nights.cases.entries()){
 const color=j===0?C.sky:C.swarm, rows=scenario.nights, p=rows.map(q=>[mx(q.night),my(q.median_absolute_route_error_deg)]);
 shape(s,p,color,3,'none',[.6+j,3.9+j,'draw']);p.forEach(([x,y])=>circle(s,x,y,4,color));
 const without=values.nights.find(q=>q.scenario===scenario.scenario&&+q.social_weight===0&&+q.nights===8);
 const y=p.at(-1)[1];txt(s,j===0?'Independent':'Persistent',1019,y-42,235,20,{color});txt(s,fmt(rows.at(-1).median_absolute_route_error_deg,1)+'°',1017,y-15,215,36,{font:serif,color});txt(s,fmt(without.median_absolute_route_error_deg,1)+'° without coupling',1019,y+32,242,17,{color:C.soft});}
 txt(s,'Model night',508,611,170,19,{align:'center',color:C.soft});base(s,'Median absolute route error  ·  lines use social weight 0.25  ·  the night-8 difference persists at zero coupling');
 s=add('test',{},'',C.paper);im(s,workFile('aggregation-crop.jpg'),608,0,672,720,'Resting aggregation of Bogong moths photographed by CSIRO');
 txt(s,'A test of social steering',58,83,553,51,{font:serif,color:C.ink});
 lines(s,['Randomize the first exposure','within each recording night.'],62,205,526,27,42,{color:C.ink});
 lines(s,['Give each moth both wing','treatments in balanced order.','Reverse the crossing direction','and measure its sky-only drift.'],62,332,530,27,43,{color:C.ink});
 txt(s,'Proposed experiment',63,623,480,19,{color:C.darkGold});txt(s,'Resting Bogong moths  ·  CSIRO',737,676,495,16,{align:'right'});
 return all;
}
export {txt,lines,rect,circle,shape,line,arrow,im,heading,base,chapter};
