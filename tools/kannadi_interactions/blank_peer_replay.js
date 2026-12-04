const blankPeerTime=$("blank-peer-time");
const blankPeerPlay=$("blank-peer-play");
let blankPeerData, blankPeerRequest, blankPeerTimer;

function stopBlankPeerReplay() {
  clearInterval(blankPeerTimer);
  blankPeerTimer=null;
  blankPeerPlay.textContent="Play";
}

function blankPeerArena(id,focal,trace,peers,color) {
  const {ctx,w,h}=canvas(id);
  const scene=blankPeerData;
  const [bx,bz]=scene.boundary;
  const scale=Math.min((w-32)/bx,(h-32)/bz);
  const project=([x,z])=>[w/2+x*scale,h/2-z*scale];
  ctx.fillStyle="#102430";
  ctx.fillRect(0,0,w,h);
  const [left,top]=project([-bx/2,bz/2]);
  ctx.strokeStyle="#526e7b";
  ctx.strokeRect(left,top,bx*scale,bz*scale);
  let nearest, range=Infinity;
  for (const center of peers) {
    for (const offset of scene.offsets) {
      const copy=center.map((value,i)=>value+offset[i]).map((value,i)=>{
        const width=scene.boundary[i];
        return ((value+width/2)%width+width)%width-width/2;
      });
      const p=project(copy);
      ctx.beginPath();
      ctx.arc(...p,2.1,0,2*Math.PI);
      ctx.fillStyle="#77939d";
      ctx.fill();
      if (!focal) continue;
      const delta=copy.map((value,i)=>scene.seamless ? shortest(value-focal[i],scene.boundary[i]) : value-focal[i]);
      const distance=Math.hypot(...delta);
      if (distance<range) {
        nearest=copy;
        range=distance;
      }
    }
  }
  for (let i=1;i<trace.length;i++) {
    const a=trace[i-1], b=trace[i];
    if (a && b && Math.hypot(a[0]-b[0],a[1]-b[1])<20) line(ctx,project(a),project(b),color+"85",1.3);
  }
  if (!focal) return null;
  if (nearest) {
    if (!scene.seamless || Math.abs(Math.hypot(nearest[0]-focal[0],nearest[1]-focal[1])-range)<1e-4) {
      line(ctx,project(focal),project(nearest),"#ffc472",1.4);
    }
    point(ctx,project(nearest),"#ffc472",4);
  }
  point(ctx,project(focal),color,6);
  return Number.isFinite(range) ? range : null;
}

function drawBlankPeerReplay() {
  if (!blankPeerData || $("blank-peer-replay").hidden || !$("virtual-kannadi").open) return;
  const index=Number(blankPeerTime.value);
  const scene=blankPeerData;
  const peerPositions=scene.peers.map(peer=>peer.positions[index]).filter(Boolean);
  const [kannadi,blank]=scene.foci;
  const blankDistance=blankPeerArena("blank-peer-left",blank[index],blank.slice(Math.max(0,index-7),index+1),peerPositions,"#ffc191");
  const kannadiDistance=blankPeerArena("blank-peer-right",kannadi[index],kannadi.slice(Math.max(0,index-7),index+1),peerPositions,"#65efc5");
  const fmtDistance=value=>value==null ? "unavailable" : fmt(value,1)+" cm";
  blankPeerTime.setAttribute("aria-valuetext",elapsed(scene.times[index],0));
  $("blank-peer-readout").textContent=
    `${elapsed(scene.times[index],0)} · Blank ${fmtDistance(blankDistance)} · Kannadi ${fmtDistance(kannadiDistance)}`+
    (blank[index] && !scene.blank_inside[index] ? " · Blank position wrapped into the arena" : "");
}

function loadBlankPeerReplay(url) {
  if (!blankPeerRequest) {
    $("blank-peer-context").textContent="Loading reconstructed scene…";
    blankPeerRequest=fetch(url).then(response=>{
      if (!response.ok) throw new Error("The reconstruction could not be loaded.");
      return response.json();
    }).then(scene=>{
      blankPeerData=scene;
      blankPeerTime.max=scene.times.length-1;
      blankPeerTime.disabled=blankPeerPlay.disabled=false;
      $("blank-peer-context").textContent=
        `Trial ${scene.trial} · VR${scene.rig} · Blank block ${scene.blank_block} · Kannadi block ${scene.kannadi_block}`;
      $("blank-peer-donors").textContent=scene.peers.map(peer=>`VR${peer.rig} from trial ${peer.trial}`).join(" · ");
    }).catch(error=>{
      $("blank-peer-context").textContent=error.message;
      blankPeerRequest=null;
    });
  }
  blankPeerRequest.then(()=>requestAnimationFrame(drawBlankPeerReplay));
}

blankPeerTime.addEventListener("input",()=>{
  stopBlankPeerReplay();
  drawBlankPeerReplay();
});
blankPeerPlay.addEventListener("click",()=>{
  if (blankPeerTimer) return stopBlankPeerReplay();
  if (Number(blankPeerTime.value)>=Number(blankPeerTime.max)) blankPeerTime.value=0;
  drawBlankPeerReplay();
  blankPeerPlay.textContent="Pause";
  blankPeerTimer=setInterval(()=>{
    if (Number(blankPeerTime.value)>=Number(blankPeerTime.max)) return stopBlankPeerReplay();
    blankPeerTime.value=Number(blankPeerTime.value)+1;
    drawBlankPeerReplay();
  },1000);
});
$("virtual-kannadi").addEventListener("close",stopBlankPeerReplay);
new ResizeObserver(drawBlankPeerReplay).observe($("blank-peer-arenas"));
