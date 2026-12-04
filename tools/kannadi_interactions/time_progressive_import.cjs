"use strict";

const assert=require("node:assert/strict");
const {spawn}=require("node:child_process");
const {once}=require("node:events");
const {existsSync}=require("node:fs");
const {resolve,join}=require("node:path");
const {createInterface}=require("node:readline");
const {chromium}=require("playwright");

async function main() {
  const [source,destination,port="8897"]=process.argv.slice(2);
  if (!source || !destination || existsSync(destination)) {
    throw new Error("Usage: node time_progressive_import.cjs <run folder> <new private import directory> [port]");
  }
  const browser=await chromium.launch({executablePath:process.env.CHROME_BIN || undefined,headless:true});
  let server, closed;
  try {
    const page=await browser.newPage({viewport:{width:1540,height:960}});
    const errors=[];
    page.on("pageerror",error=>errors.push(error.message));
    await page.addInitScript(()=>{
      window.progressiveTiming={updates:[]};
      document.addEventListener("recordingchange",()=>{
        if (window.progressiveTiming.first || !replayProjection ||
            !replayTracks?.some(track=>track.some(Boolean))) return;
        window.progressiveTiming.first={ms:performance.now(),key:block.key,
          runs:blocksByRun.size,total:importProgress.total};
      });
      document.addEventListener("replaycatalogchange",()=>{
        window.progressiveTiming.updates.push({ms:performance.now(),runs:blocksByRun.size});
      });
    });

    const start=performance.now();
    const elapsed=()=>Math.round(performance.now()-start);
    server=spawn("python3",["-u",join(__dirname,"serve_recordings.py"),
      "--import-folder",resolve(source),"--import-dir",resolve(destination),"--port",port,"--no-open"],
      {stdio:["ignore","pipe","inherit"]});
    closed=once(server,"exit");
    const lines=createInterface({input:server.stdout});
    let first, availableMs, finishedMs;
    for await (const line of lines) {
      process.stderr.write(`[${elapsed()} ms] ${line}\n`);
      if (line.startsWith("Import failed ")) throw new Error(line);
      if (line.startsWith("Replay available ")) {
        availableMs=elapsed();
        first=(async ()=>{
          const navStart=elapsed();
          const response=await page.goto(line.slice("Replay available ".length),{waitUntil:"commit"});
          assert.ok(response?.ok(),"The first published viewer returned an HTTP error.");
          const pose=await page.waitForFunction(()=>window.progressiveTiming.first,undefined,{timeout:30_000});
          const opened=await pose.jsonValue();
          await pose.dispose();
          const tick=await page.evaluate(()=>{
            setCursor(Math.min(2,block.n-1));
            window.progressiveTiming.retained=true;
            return cursor;
          });
          return {...opened, firstPosesMs:Math.round(navStart+opened.ms),tick};
        })();
        first.catch(()=>server.kill("SIGINT"));
      }
      if (line.startsWith("Imported ")) {
        finishedMs=elapsed();
        break;
      }
    }

    assert.ok(first && finishedMs!==undefined,"The import did not publish and finish.");
    const opened=await first;
    const ready=await page.waitForFunction(total=>
      window.progressiveTiming.retained && blocksByRun.size===total &&
      document.getElementById("import-progress").hidden,opened.total,{timeout:30_000});
    await ready.dispose();
    const visibleMs=elapsed();
    const final=await page.evaluate(()=>({
      key:block.key,tick:cursor,runs:blocksByRun.size,blocks:blocks.length,
      updates:progressiveTiming.updates,
    }));
    assert.equal(final.key,opened.key,"Publishing later runs changed the active block.");
    assert.equal(final.tick,opened.tick,"Publishing later runs moved the replay cursor.");
    assert.deepEqual(errors,[]);
    console.log(JSON.stringify({firstReplayAvailableMs:availableMs,firstPosesMs:opened.firstPosesMs,
      firstBlock:opened.key,runsAtFirstDraw:opened.runs,importFinishedMs:finishedMs,
      allRunsVisibleMs:visibleMs,totalRuns:final.runs,totalBlocks:final.blocks,
      catalogUpdates:final.updates},null,2));
  } finally {
    await browser.close();
    if (server) {
      server.kill("SIGINT");
      await closed;
    }
  }
}

main().catch(error=>{
  console.error(error);
  process.exitCode=1;
});
