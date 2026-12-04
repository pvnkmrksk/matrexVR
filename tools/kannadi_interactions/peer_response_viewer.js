const turningData=JSON.parse($("peer-response-data").textContent);
const encounterReport=turningData?.kind==="encounters";
const turningDialog=$("peer-response");
let activeTurningExample=null;

for (const [id,query] of [["neighbor-distance","neighbors"],["stage-comparison","stages"]]) {
  const plot=$(id+"-plot");
  if (!plot.dataset.src) continue;
  const openPlot=()=>{
    stop();
    if (!plot.getAttribute("src")) plot.src=plot.dataset.src;
    $(id).showModal();
  };
  $(id+"-open").hidden=false;
  $(id+"-open").addEventListener("click",openPlot);
  if (new URLSearchParams(location.search).get(query)==="1") {
    document.addEventListener("DOMContentLoaded",openPlot);
  }
}

const virtualPlot=$("virtual-kannadi-plot");
const virtualViews=[
  ["traces","Individual time series","Twenty recorded and twenty matched virtual nearest-avatar traces for each tracked animal."],
  ["median","Full-trace medians","Violin and swarm plots of one median per trace, shown per animal and pooled across all traces."],
  ["mean","Full-trace means","Violin and swarm plots of one mean per trace, shown per animal and pooled across all traces."],
  ["trial","Paired by trial","For each trial, one point per recorded animal and one matched virtual point. Lines connect each pair."],
  ["blank","Blank among Kannadi peers","Trace violins and paired tests for recorded Blank and Kannadi paths evaluated against the same Kannadi peers."],
  ["blanktraces","Blank focal time series","Twenty reconstructed nearest-avatar traces for each Blank animal with the same-trial and mixed Kannadi peer groups."],
  ["blankreplay","Blank projection replay",""],
  ["ego","Egocentric peer heatmaps",""],
  ["direction","Nearby walking agreement","Walking direction agreement for nearby pairs, with mixed peers and Blank controls, including comparisons by distance."],
  ["blankcontrols","Walking agreement with Blank controls","Five trial distributions show live and mixed Kannadi beside the same wrapped Blank tracks with same-trial Blank, mixed Blank and mixed Kannadi peers."],
  ["validation","Six behavioral checks","Six trial-level comparisons of proximity, staying close, walking direction, starts, stops and turning between live Kannadi, mixed peers and projected Blank."],
  ["starttest","Paired front excess at starts","Front occupancy contrasts for all 16 animals, from two seconds before to two seconds after walking starts, with paired trial tests."],
  ["startmap","Start heatmap within three body lengths","Egocentric heatmap of the extra same-trial concentration at walking starts in Kannadi compared with projected Blank within a three-body-length radius."],
  ["stoptest","Paired front excess at stops","Front occupancy contrasts for all 16 animals, from two seconds before to two seconds after each stop, with paired trial tests."],
  ["stopmap","Stop heatmap within three body lengths","Egocentric heatmap of the extra same-trial concentration in Kannadi compared with projected Blank within a three-body-length radius."],
].filter(([key])=>virtualPlot.dataset[key]);
if (virtualViews.length) {
  const search=new URLSearchParams(location.search);
  const selection=$("virtual-kannadi-view");
  options(selection.id,virtualViews.map(([key,label])=>[key,label]),search.get("view"));
  $("virtual-kannadi-views").hidden=virtualViews.length===1;
  const selectVirtualPlot=()=>{
    const [key,,description]=virtualViews.find(([key])=>key===selection.value);
    const replay=key==="blankreplay";
    const ego=key==="ego";
    $("blank-peer-replay").hidden=!replay;
    $("ego-peer-report").hidden=!ego;
    virtualPlot.hidden=replay || ego;
    if (replay) {
      loadBlankPeerReplay(virtualPlot.dataset[key]);
      return;
    }
    stopBlankPeerReplay();
    if (ego) {
      loadEgoPeerReport(virtualPlot.dataset[key]);
      return;
    }
    virtualPlot.alt=description;
    if (virtualPlot.getAttribute("src")!==virtualPlot.dataset[key]) virtualPlot.src=virtualPlot.dataset[key];
  };
  const openVirtualPlot=()=>{
    stop();
    selectVirtualPlot();
    $("virtual-kannadi").showModal();
  };
  selection.addEventListener("change",selectVirtualPlot);
  $("virtual-kannadi-open").hidden=false;
  $("virtual-kannadi-open").addEventListener("click",openVirtualPlot);
  if (search.get("virtual")==="1") document.addEventListener("DOMContentLoaded",openVirtualPlot);
}

function turningPair() {
  const turn=activeTurningExample;
  return turn && block?.run===turningData.run && block.block===turn.block &&
    focus===turn.focal && peer===turn.source && selectedCopy===turn.copy ? turn : null;
}

function turningInterval(event, review=turningData) {
  const start=event.cue+review.lag;
  return [start,start+review.window];
}

function turningLabel(event) {
  const copy=event.copy===0 ? "root copy" : "copy "+event.copy;
  return `${rigName(event.focal)} → ${rigName(event.source)} · ${copy}`;
}

function turningSeconds(event) {
  return (event.interval ?? turningInterval(event)).map(second=>elapsed(second,1)).join("–");
}

function updateTurningReadout() {
  const turn=turningPair();
  $("turning-moment").hidden=!turn;
  if (!turn) return;
  $("turning-label").textContent=
    `${turningLabel(turn)} · ${turningSeconds(turn)} · heading error ${fmt(turn.start_error,0)}° → ${fmt(turn.end_error,0)}°` +
    (turn.param==="encounter" ? " to the entry bearing" : "");
  const row=recording[cursor];
  if (turn.param==="encounter" && row?.a?.fresh && finite(row.a.logged[2])) {
    const error=Math.abs(shortest(turn.bearing-row.a.logged[2],360));
    $("turning-heading").textContent=`Mint arrow shows recorded heading · ${fmt(error,0)}° from the avatar’s bearing at entry`;
    return;
  }
  if (!row?.target || row.target.gap<=1e-5 || !finite(row.a?.logged[2])) {
    $("turning-heading").textContent="The recorded heading or avatar position is unavailable at this time.";
    return;
  }
  const [dx,dz]=row.target.delta;
  const bearing=Math.atan2(dx,dz)*180/Math.PI;
  const error=Math.abs(shortest(bearing-row.a.logged[2],360));
  $("turning-heading").textContent=`Mint arrow shows recorded heading · ${fmt(error,0)}° from the avatar now`;
}

function openTurningBookmark(item, query) {
  const param=query.has("encounter") ? "encounter" : "turn";
  const index=Number(query.get(param));
  const review=encounterReport && param==="turn" ? turningData.legacy : turningData;
  const event=review?.examples?.[index-1];
  if (!event || item.run!==review.run || item.block!==event.block || !item.offsets?.[event.copy] ||
      !item.rigs.includes(event.focal) || !item.rigs.includes(event.source)) return false;
  turningDialog.close();
  selectViewer(false,false);
  $("replay-span").value="block";
  $("arena-mode").value="focal";
  $("rings").checked=false;
  $("compare").value="raw";
  $("measure").value="gap";
  zoomed=true;
  $("zoom").textContent="Fit both cubes";
  $("zoom").setAttribute("aria-pressed","true");
  const interval=turningInterval(event,review);
  chooseBlock(item.key,{
    focalRig:event.focal,peerRig:event.source,copy:event.copy,second:interval[0],
    turningExample:{...event,index,param,interval},
  });
  return true;
}

function openTurningDialog() {
  if (!turningData || turningDialog.open) return;
  stop();
  const plot=$("peer-response-plot");
  if (!plot.getAttribute("src")) plot.src="peer-response-review.png";
  turningDialog.showModal();
}

if (turningData) {
  const button=$("peer-response-open");
  const param=encounterReport ? "encounter" : "turn";
  button.hidden=false;
  button.addEventListener("click",openTurningDialog);
  if (encounterReport) {
    button.textContent=$("peer-response-title").textContent="Avatar encounters";
    $("peer-response-plot").alt="Trial violins and points for one-second heading changes, large turns, duration near the encountered copy, and time near any copy.";
    $("peer-response-method").textContent=
      `An encounter starts when the distance to a peer copy drops from outside to within ${turningData.radius} cm between one-second samples. We measure the animal’s heading from entry to one second later against the copy’s direction at entry. The turning analysis includes animals that moved at least ${turningData.speed} cm in the preceding second and initially faced 30°–150° from the copy. Time near the same copy counts consecutive in-range samples for up to five seconds. The paired Blank stage uses its own recorded tracks with the same arena wrapping and avatar offsets. Those virtual copies were never displayed. The first ${turningData.onset} s are omitted.`;
  } else $("peer-response-method").textContent=
    `The score weights each recorded heading change by how directly it turns toward or away from the nearest peer avatar within ${turningData.radius} cm. Other-trial scenes pair the same focal recording with avatars from a different repeat at the same stage step and elapsed time.`;
  $("peer-response-example-note").textContent=encounterReport ?
    "Selected Kannadi encounters with visibly large turns. Use Before turn and After turn to step through the same one-second comparison measured in the plot." :
    "Selected examples with a clear turn and the same avatar copy nearby. Use Before turn and After turn to compare the focal animal’s recorded heading.";
  $("peer-response-examples").replaceChildren(...turningData.examples.map((event,i)=>{
    const row=document.createElement("li"), link=document.createElement("a"), detail=document.createElement("small");
    const bookmark=new URLSearchParams({
      run:turningData.run,block:String(event.block),t:turningInterval(event)[0].toFixed(1),[param]:String(i+1),
    });
    link.href=location.pathname+"#"+bookmark.toString();
    link.textContent=`${turningLabel(event)} · ${trialLabel(event.trial)} · ${turningSeconds(event)}`;
    detail.textContent=encounterReport ?
      `Heading rotated ${fmt(Math.abs(event.yaw_turn),0)}° · error to the entry bearing ${fmt(event.start_error,0)}° → ${fmt(event.end_error,0)}° · ${event.dwell} s near that copy afterward` :
      `Heading error ${fmt(event.start_error,0)}° → ${fmt(event.end_error,0)}° · cue distance ${fmt(event.gap,1)} cm`;
    row.append(link,detail);
    return row;
  }));
  for (const [i,id] of ["turning-start","turning-end"].entries()) {
    $(id).addEventListener("click",()=>{
      const turn=turningPair();
      if (turn) {
        stop();
        setCursor(turn.interval[i]*hz);
      }
    });
  }
  const search=new URLSearchParams(location.search);
  if (["encounters","turning"].some(name=>search.get(name)==="1")) {
    document.addEventListener("DOMContentLoaded",openTurningDialog);
  }
}
