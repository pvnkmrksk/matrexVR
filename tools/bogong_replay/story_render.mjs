import fs from 'node:fs/promises';
import {existsSync, readFileSync} from 'node:fs';
import path from 'node:path';
import {createRequire} from 'node:module';
import {pathToFileURL} from 'node:url';
import {scenes, W,H, C, sans, serif} from './story_layout.mjs';

const trajectoryEdition=process.argv.includes('--trajectory-study');
const args=process.argv.slice(2).filter(arg=>arg!=='--trajectory-study');
const visual=path.resolve(args[0]);
const mode=args[1]??'all', selection=args[2]??'';
const cin=path.join(visual,trajectoryEdition?'trajectory-study':'cinema'),work=path.join(cin,'work'),out=path.join(cin,'slides');
await fs.mkdir(out,{recursive:true});
const runtime=process.env.RUNTIME_NODE_MODULES;
if(!runtime)throw new Error('Set RUNTIME_NODE_MODULES to the bundled node_modules.');
const req=createRequire(path.join(runtime,'../package.json')), sharp=req('sharp');
const {Presentation,PresentationFile}=await import(pathToFileURL(req.resolve('@oai/artifact-tool')).href);
const all=trajectoryEdition?(await import('./chronology_scenes.mjs')).trajectoryScenes(visual):scenes(visual);
if(!trajectoryEdition&&mode!=='motion'&&mode!=='headers'&&existsSync(new URL('./story_appendix.mjs',import.meta.url))){
 const {appendix}=await import('./story_appendix.mjs');all.push(...appendix(visual));
}
const signature=s=>({id:s.id,title:s.title,video:s.video,narration:s.narration,notes:s.notes,sentenceOffsets:s.sentenceOffsets});
const escape=s=>String(s).replaceAll('&','&amp;').replaceAll('<','&lt;').replaceAll('>','&gt;').replaceAll('"','&quot;');
const assets=new Map;
function uri(file){if(!assets.has(file))assets.set(file,'data:image/'+(/\.jpe?g$/i.test(file)?'jpeg':'png')+';base64,'+readFileSync(file).toString('base64'));return assets.get(file);}
function progress(item,t){let [a,b]=item.r??[-2,-1];return Math.min(1,Math.max(0,(t-a)/Math.max(.001,b-a)));}
function parts(s){
 const items=[];for(const o of s.items){
 if(o.k!=='table'){items.push(o);continue;}
 const rows=o.rows,cols=o.widths,fh=o.h/rows.length;
 rows.forEach((row,i)=>{const y=o.y+i*fh;let x=o.x;
 if(i===1||i===0)items.push({k:'rect',x,y:y-2,w:o.w,h:1,fill:C.line});
 row.forEach((v,j)=>{items.push({k:'text',x:x+2,y:y+4,w:cols[j]-6,z:i===0?(o.headerSize??16):(o.fontSize??18),font:sans,color:i===0?C.soft:C.paper,v:v+'',align:'left',bold:i===0});x+=cols[j];});});}return items;
}
function drawPath(pts,p){
 if(p>=1)return pts;
 const last=(pts.length-1)*p,n=Math.floor(last),out=pts.slice(0,n+1);
 if(n<pts.length-1){const a=pts[n],b=pts[n+1],f=last-n;out.push([a[0]+(b[0]-a[0])*f,a[1]+(b[1]-a[1])*f]);}return out;
}
function xml(s,t,{overlay=false}={}){
 const children=[];
 if(!overlay)children.push('<rect width="1280" height="720" fill="'+s.bg+'"/>');
 for(const e of parts(s)){const p=progress(e,t),a=(p<1&&e.r?.[2]!=='draw')?' opacity="'+p.toFixed(3)+'"':'';
  if(!p||overlay&&e.k==='image')continue;
  if(e.k==='text'){const align=e.align??'left',x=e.x+({center:e.w/2,right:e.w}[align]??0);
   children.push('<text x="'+x+'" y="'+(e.y+e.z*.87)+'" font-family="'+e.font+'" font-size="'+e.z+'" font-weight="'+(e.bold?'bold':'normal')+'" fill="'+e.color+'" text-anchor="'+({center:'middle',right:'end'}[align]??'start')+'"'+a+'>'+escape(e.v)+'</text>');}
  else if(e.k==='rect')children.push('<rect x="'+e.x+'" y="'+e.y+'" width="'+e.w+'" height="'+e.h+'" fill="'+e.fill+'"'+a+'/>');
  else if(e.k==='circle')children.push('<circle cx="'+e.x+'" cy="'+e.y+'" r="'+e.rad+'" fill="'+e.fill+'" stroke="'+e.stroke+'" stroke-width="'+e.sw+'"'+a+'/>');
  else if(e.k==='path'){const pts=e.r?.[2]==='draw'?drawPath(e.pts,p):e.pts,d=pts.map((v,i)=>(i?'L':'M')+v.map(k=>k.toFixed(2)).join(' ')).join(' ')+(e.close?'Z':'');
   children.push('<path d="'+d+'" stroke="'+e.stroke+'" fill="'+e.fill+'" stroke-width="'+e.sw+'" stroke-linecap="round" stroke-linejoin="round"'+a+'/>');}
  else if(e.k==='image'){children.push('<image x="'+e.x+'" y="'+e.y+'" width="'+e.w+'" height="'+e.h+'" preserveAspectRatio="xMidYMid meet" href="'+uri(e.file)+'"/>');}
  else throw new Error('Unknown figure item '+e.k);
 }return '<svg xmlns="http://www.w3.org/2000/svg" width="1280" height="720" viewBox="0 0 1280 720">'+children.join('')+'</svg>';
}
async function render(s,t,dest,opts={}){
 const density=opts.hd?108:72;
 await sharp(Buffer.from(xml(s,t,opts)),{density}).png().toFile(dest);
}
const flat=()=>all.map(signature);
if(mode==='headers'){
 await fs.writeFile(path.join(work,'story-narration.json'),JSON.stringify(flat(),null,2));process.exit(0);
}
if(mode==='motion'){
 // Changed diagram frames precede a still hold, so the finished film has no reconstructed duplicate-time motion.
 const s=all.find(s=>s.id===selection);if(!s)throw new Error('Unknown scene '+selection);
 const output=path.join(work,'motion',s.id);await fs.mkdir(output,{recursive:true});
 const stop=Math.max(0,...s.items.map(e=>e.r?.[1]??0));
 const frames=Math.max(1,Math.ceil(stop*24)+1);
 for(let i=0;i<frames;i++)await render(s,i/24,path.join(output,'f-'+String(i).padStart(4,'0')+'.png'),{hd:true});
 await fs.writeFile(path.join(output,'timing.json'),JSON.stringify({frames,fps:24}));process.exit(0);
}
if(mode==='preview'||mode==='all'){
 for(const [i,s] of all.entries()){if(selection&&selection!==s.id)continue;
 if(s.items.some(e=>e.k==='image'&&!existsSync(e.file))&&mode==='preview')continue;
 await render(s,100,path.join(out,'slide-'+String(i+1).padStart(2,'0')+'.png'));
 if(['sky','swarm'].includes(s.id))await render(s,100,path.join(work,s.id+'-overlay.png'),{overlay:true,hd:true});
 }
 await fs.writeFile(path.join(work,'film-scenes.json'),JSON.stringify(flat().filter(q=>q.narration),null,2));
 if(mode==='preview')process.exit(0);
}
const p=Presentation.create({slideSize:{width:W,height:H}});
const movieSlides=[];
const styleLine=(col,w)=>({fill:col??'none',width:w??0,style:'solid'});
function addTable(slide,e){
 const t=slide.tables.add({rows:e.rows.length,columns:e.widths.length,left:e.x,top:e.y,width:e.w,height:e.h,values:e.rows,columnWidths:e.widths,styleOptions:{headerRow:false,bandedRows:false}});
 for(let i=0;i<e.rows.length;i++){t.rows[i].height=e.h/e.rows.length;for(let j=0;j<e.widths.length;j++){
  const c=t.getCell(i,j);c.fill=C.bg;c.text.style={typeface:sans,fontSize:i===0?(e.headerSize??16):(e.fontSize??18),color:i===0?C.soft:C.paper,bold:i===0,alignment:'left',verticalAlignment:'middle'};
  c.margins={left:2,right:3,top:0,bottom:0};
  c.borders={top:{fill:C.line,width:i<2?.5:0},bottom:{fill:C.bg,width:0},left:{fill:C.bg,width:0},right:{fill:C.bg,width:0}};
 }}return t;
}
for(const [i,s] of all.entries()){
 const slide=p.slides.add();slide.background.fill=s.bg;slide.speakerNotes.text=(s.narration||s.title)+'\n\n'+s.notes;
 for(const e of s.items){
  if(e.k==='text'){const size=e.z;const shape=slide.shapes.add({name:e.v.slice(0,75),geometry:'textbox',position:{left:e.x,top:e.y-1,width:e.w,height:Math.min(H-e.y+1,size*1.35)},fill:'none',line:styleLine()});shape.text=e.v;
  shape.text.style={typeface:e.font,fontSize:size,bold:e.bold,color:e.color,alignment:e.align,verticalAlignment:'top',insets:0,wrap:'none',autoFit:'none'};}
  else if(e.k==='rect'||e.k==='circle'){const is=e.k==='circle';slide.shapes.add({name:is?'Observation':'Reference',geometry:is?'ellipse':'rect',position:is?{left:e.x-e.rad,top:e.y-e.rad,width:2*e.rad,height:2*e.rad}:{left:e.x,top:e.y,width:e.w,height:e.h},fill:e.fill,line:styleLine(e.stroke,e.sw)});}
  else if(e.k==='path'){const xs=e.pts.map(q=>q[0]),ys=e.pts.map(q=>q[1]),x0=Math.min(...xs),y0=Math.min(...ys),width=Math.max(.02,Math.max(...xs)-x0),height=Math.max(.02,Math.max(...ys)-y0);
   const commands=e.pts.map(([x,y],j)=>({[j?'lineTo':'moveTo']:{x:x-x0,y:y-y0}}));if(e.close)commands.push({close:{}});
   slide.shapes.add({name:e.name,geometry:'custom',position:{left:x0,top:y0,width,height},fill:e.fill,line:styleLine(e.stroke,e.sw),customPaths:[{width,height,commands}]});}
  else if(e.k==='image'){const blob=await fs.readFile(e.file);slide.images.add({blob:new Uint8Array(blob),contentType:/\.jpe?g$/i.test(e.file)?'image/jpeg':'image/png',fit:'contain',alt:e.alt,position:{left:e.x,top:e.y,width:e.w,height:e.h}});}
  else if(e.k==='table')addTable(slide,e);else throw new Error(e.k);
 }
 if(s.video)movieSlides.push({slide:i+1,file:s.video,autoplay:true});
}
await (await PresentationFile.exportPptx(p)).save(path.join(work,'story-draft.pptx'));
const proof=path.join(work,'native-slides');await fs.mkdir(proof,{recursive:true});
for(let i=0;i<p.slides.items.length;i++){const blob=await p.export({slide:p.slides.items[i],format:'png',scale:1});await fs.writeFile(path.join(proof,'slide-'+String(i+1).padStart(2,'0')+'.png'),new Uint8Array(await blob.arrayBuffer()));}
await fs.writeFile(path.join(work,'movie-slides.json'),JSON.stringify(movieSlides,null,2));
await fs.writeFile(path.join(work,'story-receipt.json'),JSON.stringify({slide_count:all.length,scenes:flat(),media:movieSlides},null,2));
console.log(all.length+' slides, '+movieSlides.length+' movie slides');
