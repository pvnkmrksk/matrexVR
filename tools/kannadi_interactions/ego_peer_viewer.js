const egoRig=$("ego-peer-rig");
const egoEvent=$("ego-peer-event");
const egoLag=$("ego-peer-lag");
const egoInBounds=$("ego-peer-in-bounds");
const egoDifference=$("ego-peer-difference");
let egoPeerData, egoPeerRequest;

function loadEgoPeerReport(url) {
  if (!egoPeerRequest) {
    $("ego-peer-context").textContent="Loading egocentric maps…";
    egoPeerRequest=fetch(url).then(response=>{
      if (!response.ok) throw new Error("The heatmaps could not be loaded.");
      return response.json();
    }).then(data=>{
      const bytes=Uint8Array.from(atob(data.rates),value=>value.charCodeAt(0));
      egoPeerData={...data, rates:new DataView(bytes.buffer)};
      const query=new URLSearchParams(location.search);
      options(egoRig.id,[["all","All tracked animals"],...data.rigs.map(rig=>[rig,rigName(rig)])],query.get("rig"));
      options(egoLag.id,[-2,-1,0,1,2].map(value=>[value,value===0 ? "At transition" : `${value>0 ? "+" : "−"}${Math.abs(value)} s`]),query.get("lag") ?? 0);
      if (["all","start","stop"].includes(query.get("event"))) egoEvent.value=query.get("event");
      egoInBounds.checked=query.get("inbounds")==="1";
      egoDifference.checked=query.get("difference")==="1";
      $("ego-peer-method").textContent=
        `Forward is up. Starts require two seconds below ${data.stopped} cm/s followed by two seconds at or above ${data.moving} cm/s. Stops reverse that pattern. Blank uses reconstructed Kannadi avatars.`;
    }).catch(error=>{
      $("ego-peer-context").textContent=error.message;
      egoPeerRequest=null;
    });
  }
  egoPeerRequest.then(()=>requestAnimationFrame(drawEgoPeerReport));
}

function egoRgb(color) {
  return `rgb(${color.join(",")})`;
}

function egoColor(value, high, difference) {
  if (!difference) return egoRgb(egoPeerData.colors[Math.round(255*Math.max(0,Math.min(1,value/high)))]);
  const amount=Math.max(0,Math.min(1,Math.abs(value)/high));
  const color=value<0 ? [47,106,166] : [182,39,55];
  return egoRgb(color.map(channel=>Math.round(247+(channel-247)*amount)));
}

function egoMapData(domain, condition, rig, window, group) {
  const {rigs,windows,edges,rates,scale}=egoPeerData;
  const cells=(edges.length-1)**2;
  const offset=(((((domain*2+condition)*(rigs.length+1)+rig)*windows.length+window)*2+group)*cells)*2;
  return Array.from({length:cells},(_,index)=>rates.getUint16(offset+index*2,true)/scale);
}

function drawEgoMap(id, values, supported, high, difference) {
  const {ctx,w,h}=canvas(id);
  const bins=egoPeerData.edges.length-1;
  const side=Math.min(w-38,h-29);
  if (side<=0) return;
  const ox=(w-side)/2, oy=6, cell=side/bins;
  for (let z=0;z<bins;z++) for (let x=0;x<bins;x++) {
    ctx.fillStyle=egoColor(values[z*bins+x],high,difference);
    ctx.fillRect(ox+x*cell,oy+(bins-1-z)*cell,cell+.25,cell+.25);
  }
  const center=ox+side/2, middle=oy+side/2;
  const guide=difference ? "#596c80" : "#b7c8d0";
  line(ctx,[center,oy],[center,oy+side],guide+"66",.8);
  line(ctx,[ox,middle],[ox+side,middle],guide+"66",.8);
  arrow(ctx,[center,middle+5],[center,middle-15],difference ? "#273b50" : "#d3ebef");
  const extent=Math.abs(egoPeerData.edges.at(-1));
  text(ctx,`−${extent}`,ox,oy+side+16,"#526371","left");
  text(ctx,`+${extent} cm`,ox+side,oy+side+16,"#526371","right");
  text(ctx,"left  ·  right",center,oy+side+16,"#526371","center");
  if (!supported) {
    ctx.fillStyle="#102430c9";
    ctx.fillRect(ox,middle-14,side,28);
    text(ctx,"No eligible samples",center,middle+4,"white","center");
  }
}

function updateEgoExamples(domain) {
  const panel=$("ego-peer-examples");
  panel.hidden=true;
  if (egoEvent.value==="all") return;
  for (const [condition,id] of [["Kannadi","ego-example-kannadi"],["Blank","ego-example-blank"]]) {
    const example=egoPeerData.examples.find(row=>row.condition===condition && row.event===egoEvent.value &&
      (!domain || row.blank_in_bounds_window) && (egoRig.value==="all" || row.rig===Number(egoRig.value)));
    const link=$(id);
    link.hidden=!example;
    if (example) {
      panel.hidden=false;
      const hash=new URLSearchParams({run:egoPeerData.run,block:String(example.block),t:String(example.second)});
      link.href=location.pathname+"#"+hash.toString();
      link.textContent=`${condition} · ${rigName(example.rig)} at ${elapsed(example.second,0)}`;
    }
  }
}

function drawEgoPeerReport() {
  if (!egoPeerData || $("ego-peer-report").hidden || !$("virtual-kannadi").open) return;
  const domain=Number(egoInBounds.checked), difference=egoDifference.checked;
  const rig=egoRig.value==="all" ? 0 : egoPeerData.rigs.indexOf(Number(egoRig.value))+1;
  const event=egoEvent.value, lag=event==="all" ? 0 : Number(egoLag.value);
  const window=egoPeerData.windows.findIndex(([name,offset])=>name===event && offset===lag);
  $("ego-peer-lag-label").hidden=event==="all";
  const counts=[0,1].map(f=>egoPeerData.counts[domain][f][rig][window]);
  const maps=[0,1].flatMap(f=>[0,1].map(group=>egoMapData(domain,f,rig,window,group)));
  if (difference) for (const i of [0,2]) maps[i]=maps[i].map((value,cell)=>value-maps[i+1][cell]);
  const high=Math.max(.001,...maps.flatMap((values,i)=>difference && i%2 ? [] : values.map(Math.abs)));
  const titles=["Kannadi · same-trial peers","Kannadi · mixed peers","Blank focal · same-trial peers","Blank focal · mixed peers"];
  for (const [i,values] of maps.entries()) {
    const pane=$("ego-pane-"+i);
    pane.hidden=difference && Boolean(i%2);
    if (pane.hidden) continue;
    const label=difference ? `${i===0 ? "Kannadi" : "Blank focal"} · same trial minus mixed` : titles[i];
    $("ego-title-"+i).textContent=label;
    $("ego-map-"+i).setAttribute("aria-label",`${label} for ${egoRig.selectedOptions[0].textContent}. Forward is up.`);
    drawEgoMap("ego-map-"+i,values,counts[Math.floor(i/2)],high,difference);
  }
  const measure=event==="all" ? "focal-seconds" : "walking "+event+"s";
  $("ego-peer-context").textContent=`Kannadi ${counts[0].toLocaleString()} · Blank ${counts[1].toLocaleString()} ${measure}.`;
  const near=["Kannadi","Blank"].flatMap((label,f)=>{
    if (!counts[f]) return [];
    const [same,mixed]=egoPeerData.close[domain][f][rig][window].map(values=>values.map(value=>fmt(value,2)).join(" / "));
    return [`${label} ${same} same-trial, ${mixed} mixed`];
  });
  $("ego-peer-near").textContent=near.length ? `Average copies within 10 cm, ahead / behind · ${near.join(" · ")}.` : "";
  $("ego-peer-min").textContent=difference ? "−"+fmt(high,2) : "0";
  $("ego-peer-max").textContent=fmt(high,2);
  const palette=Array.from({length:11},(_,i)=>egoColor(high*(difference ? (i-5)/5 : i/10),high,difference));
  $("ego-peer-scale").style.background=`linear-gradient(to right,${palette.join(",")})`;
  updateEgoExamples(domain);
}

for (const control of [egoRig,egoEvent,egoLag,egoInBounds,egoDifference]) control.addEventListener("change",drawEgoPeerReport);
new ResizeObserver(drawEgoPeerReport).observe($("ego-peer-grid"));
