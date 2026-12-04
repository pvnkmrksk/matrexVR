"use strict";

const importHeader={"X-Matrex-Import":"1"};
const importDialog=$("import-recordings");
const importStatus=$("import-status");
let importing=false, dropDepth=0;
const allowedImport=(path)=>/\d{8}_\d{6}_[^/]+?_VR(?:[1-9]|1[0-6])(?:[ _-][^/]*)?_\.csv$/i.test(path) ||
  /simulatedlocustdata[^/]*\.(?:csv(?:\.gz)?|matpop)$/i.test(path) ||
  /(?:^|\/)(?:[^/]*_)?(?:sequenceConfig|system_config)\.json$|(?:^|\/)(?:recording_manifest|config_manifest|AnimalMetadata|FlyMetaData)\.json$|(?:^|\/)experiment_phases\.jsonl$|\/Configs\/Files\/.+\.json$/i.test(path);

async function localJSON(path,options) {
  const response=await fetch(path,{cache:"no-store",...options});
  const payload=await response.json();
  if (!response.ok) throw new Error(payload.message || "The local replay could not read this folder.");
  return payload;
}

async function browseDatasets() {
  if (location.protocol!=="http:") return;
  try {
    const {archive,datasets}=await localJSON("/api/datasets");
    const choices=[[archive,"November archive"],...datasets.map(item=>[item.url,item.label])];
    options("dataset",choices,location.pathname);
    $("dataset-row").hidden=datasets.length===0;
  } catch {
    // The viewer can also be opened as an offline HTML file.
  }
}

function showImportProgress(progress) {
  const status=$("import-progress");
  status.hidden=!progress || progress.state==="ready";
  if (!progress) return;
  const ready=`${progress.completed} of ${progress.total} runs ready.`;
  const message=progress.state==="error" ? `Import stopped. ${ready} ${progress.message}` :
    `${ready} ${progress.message || "Importing the remaining recordings…"}`;
  if (status.textContent!==message) status.textContent=message;
}

async function followImport() {
  if (!importProgress || location.protocol!=="http:") return;
  let progress=importProgress;
  const id=location.pathname.split("/")[2];
  showImportProgress(progress);
  while (progress.state==="building") {
    await new Promise(resolve=>setTimeout(resolve,700));
    try {
      const snapshot=await localJSON(`/api/import/${id}/catalog?after=${progress.completed}`);
      progress=snapshot.importProgress;
      if (snapshot.blocks) updateReplayCatalog(snapshot);
      showImportProgress(progress);
    } catch {
      $("import-progress").textContent="Waiting for the local import server…";
    }
  }
}

async function* folderFiles(entry,base="") {
  const path=base+entry.name;
  if (entry.isFile) {
    if (allowedImport(path)) yield {path,file:await new Promise((ok,fail)=>entry.file(ok,fail))};
    return;
  }
  const reader=entry.createReader();
  for (;;) {
    const children=await new Promise((ok,fail)=>reader.readEntries(ok,fail));
    if (!children.length) return;
    for (const child of children) yield* folderFiles(child,path+"/");
  }
}

async function importFolder(entries,label) {
  if (importing) return;
  if (!importDialog.open) importDialog.showModal();
  if (location.protocol!=="http:") {
    importStatus.textContent="Start the local replay command and open its browser URL to import folders.";
    return;
  }
  importing=true;
  $("import-folder").disabled=true;
  let job, building=false;
  try {
    importStatus.textContent="Reading the selected folder…";
    job=(await localJSON("/api/import",{method:"POST",headers:importHeader})).id;
    const endpoint="/api/import/"+job;
    let files=0, bytes=0;
    for await (const {file,path} of entries) {
      if (!allowedImport(path)) continue;
      importStatus.textContent=`Reading ${++files} files · ${(bytes/1e6).toFixed(0)} MB · ${file.name}`;
      await localJSON(endpoint+"?path="+encodeURIComponent(path),{method:"PUT",headers:importHeader,body:file});
      bytes+=file.size;
    }
    if (!files) throw new Error("No recognized MATREX recording files were found in this folder.");
    await localJSON(endpoint+"?label="+encodeURIComponent(label),{method:"POST",headers:importHeader});
    building=true;
    importStatus.textContent="Preparing replay poses and the recording index…";
    for (;;) {
      const state=await localJSON(endpoint);
      if (state.url) {
        location.assign(state.url);
        return;
      }
      if (state.state==="error") throw new Error(state.message);
      if (state.message) importStatus.textContent=state.message;
      await new Promise(resolve=>setTimeout(resolve,700));
    }
  } catch (error) {
    importStatus.textContent=error.message;
    if (job && !building) localJSON("/api/import/"+job,{method:"DELETE",headers:importHeader}).catch(()=>{});
  } finally {
    importing=false;
    $("import-folder").disabled=false;
    $("import-folder").value="";
  }
}

$("dataset").addEventListener("change",event=>location.assign(event.target.value+"?browse=1"));
$("import-folder").addEventListener("change",event=>{
  const files=[...event.target.files];
  if (files.length) importFolder(files.map(file=>({file,path:file.webkitRelativePath || file.name})),
    files[0].webkitRelativePath.split("/")[0] || "MATREX recordings");
});
const main=document.querySelector("main");
document.addEventListener("dragenter",event=>{
  if (!event.dataTransfer.types.includes("Files")) return;
  event.preventDefault();
  dropDepth++;
  main.dataset.dropping="";
});
document.addEventListener("dragover",event=>{
  if (event.dataTransfer.types.includes("Files")) event.preventDefault();
});
document.addEventListener("dragleave",()=>{
  if (--dropDepth<=0) {dropDepth=0;delete main.dataset.dropping;}
});
document.addEventListener("drop",event=>{
  if (!event.dataTransfer.types.includes("Files")) return;
  event.preventDefault();
  dropDepth=0;
  delete main.dataset.dropping;
  const roots=[...event.dataTransfer.items].filter(item=>item.kind==="file")
    .map(item=>item.webkitGetAsEntry?.()).filter(Boolean);
  if (!roots.length) {
    if (!importDialog.open) importDialog.showModal();
    importStatus.textContent="Use the folder picker for this browser.";
    return;
  }
  async function* selected() {for (const root of roots) yield* folderFiles(root);}
  importFolder(selected(),roots.length===1 ? roots[0].name : "MATREX recordings");
});
document.addEventListener("DOMContentLoaded",()=>{
  browseDatasets();
  followImport();
  if (new URLSearchParams(location.search).has("browse")) $("recordings").showModal();
});
