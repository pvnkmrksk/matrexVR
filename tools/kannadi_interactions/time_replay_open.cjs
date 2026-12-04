"use strict";

// Run with Playwright available on Node's module path.
const {chromium}=require("playwright");

async function main() {
  const [address]=process.argv.slice(2);
  if (!address) throw new Error("Usage: node time_replay_open.cjs <loopback replay bookmark>");
  const url=new URL(address);
  const fragment=new URLSearchParams(url.hash.slice(1));
  const run=fragment.get("run"), number=fragment.get("block");
  if (url.protocol!=="http:" || url.hostname!=="127.0.0.1" ||
      !/^\d{8}_\d{6}$/.test(run || "") || !/^[1-9]\d*$/.test(number || "")) {
    throw new Error("Provide a loopback replay URL with an explicit run and block that has recorded swarm.");
  }
  const browser=await chromium.launch({executablePath:process.env.CHROME_BIN || undefined,headless:true});
  try {
    const page=await browser.newPage({viewport:{width:1540,height:960}});
    const key=run+"/"+number;
    await page.addInitScript(({key})=>{
      window.kannadiOpenTiming={};
      document.addEventListener("recordingchange",()=>{
        if (block?.key!==key) return;
        if (!replayProjection || !replayTracks?.some(track=>track.some(Boolean))) {
          window.kannadiOpenTiming.error="The selected block has no replayed poses.";
          return;
        }
        window.kannadiOpenTiming.posesMs=performance.now();
        if (!block.swarmChannels?.length) {
          window.kannadiOpenTiming.error="The selected block has no on-demand swarm streams.";
          return;
        }
        const note=document.getElementById("replay-stimulus-note");
        const observer=new MutationObserver(()=>{
          if (replaySwarm?.key===key && replaySwarm.frames.size) {
            const [tick,positions]=replaySwarm.frames.entries().next().value;
            window.kannadiOpenTiming.swarmMs=performance.now();
            window.kannadiOpenTiming.channel=replaySwarm.channel;
            window.kannadiOpenTiming.firstFrameSeconds=tick/hz;
            window.kannadiOpenTiming.firstFrameAgents=positions.length/2;
            window.kannadiOpenTiming.loadedFrames=replaySwarm.frames.size;
          } else if (note.textContent.startsWith("Loading")) {
            return;
          } else {
            window.kannadiOpenTiming.error=note.textContent;
          }
          observer.disconnect();
        });
        observer.observe(note,{childList:true});
      });
    },{key});
    const response=await page.goto(url.href,{waitUntil:"commit"});
    if (!response?.ok()) throw new Error(`Replay request failed (HTTP ${response?.status() ?? "unknown"}).`);
    const result=await page.waitForFunction(
      ()=>window.kannadiOpenTiming?.swarmMs || window.kannadiOpenTiming?.error,
      undefined,{timeout:180_000});
    await result.dispose();
    const timing=await page.evaluate(()=>{
      const state=window.kannadiOpenTiming;
      const request=performance.getEntriesByType("resource").find(entry=>
        new URL(entry.name).pathname.startsWith("/api/swarm/"));
      return {...state,swarmRequestMs:request?.duration,swarmBytes:request?.encodedBodySize};
    });
    if (timing.error) throw new Error(timing.error);
    console.log(JSON.stringify({run,block:Number(number),...timing,
      swarmAfterPosesMs:timing.swarmMs-timing.posesMs},null,2));
  } finally {
    await browser.close();
  }
}

main().catch(error=>{
  console.error(error.message);
  process.exitCode=1;
});
