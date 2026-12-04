import fs from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath,pathToFileURL} from 'node:url';
import {execFileSync} from 'node:child_process';
const visual=path.resolve(process.argv[2]),skill=path.resolve(process.argv[3]),python=process.argv[4];
const trajectoryEdition=process.argv.includes('--trajectory-study');
const here=path.dirname(fileURLToPath(import.meta.url)),work=path.join(visual,trajectoryEdition?'trajectory-study/work':'cinema/work');
const verify=await fs.mkdtemp(path.join(work,'package-'));
const approvedDir=path.join(verify,'approved');await fs.mkdir(approvedDir);
const candidate=path.join(verify,'with-movies.pptx'),approved=path.join(approvedDir,'verified.pptx');
const receipt=JSON.parse(await fs.readFile(path.join(work,'story-receipt.json'),'utf8'));
const tableSlides=receipt.scenes.map((s,i)=>s.id.startsWith('appendix-ledger-')||s.id==='appendix-holds'?i+1:null).filter(Boolean);
execFileSync(python,[path.join(here,'embed_movies.py'),'--visual',visual,'--draft',path.join(work,'story-draft.pptx'),
 '--requests',path.join(work,'movie-slides.json'),'--target',candidate],{stdio:'inherit'});
const {finalizePresentation}=await import(pathToFileURL(path.join(skill,'container_tools/artifact_tool_utils.mjs')).href);
const tool=x=>path.join(skill,'container_tools',x);
await finalizePresentation({workspaceDir:visual,candidatePath:candidate,finalPath:approved,pythonExecutable:python,
 integrityValidatorPath:tool('inspect_presentation_package_integrity.py'),layoutValidatorPath:tool('inspect_presentation_layout_geometry.py'),
 layoutArgs:['--expected-slide-size-emu','12192000,6858000','--validate-heading-fit',...tableSlides.flatMap(n=>['--require-native-table-slide',String(n)])],
 requiredNativeTableOwnerSlides:tableSlides,explicitTotalSlideCount:receipt.slide_count,fontPolicy:{basis:'design',families:['STIX Two Text','Helvetica Neue']},
 verifyArtifactToolImport:true,receiptPath:path.join(verify,'validation.json')});
const final=path.join(visual,trajectoryEdition?'trajectory-study/Bogong trajectories.pptx':'deck/Bogong flight reconstruction.pptx');
await fs.rename(approved,final);
const validation=JSON.parse(await fs.readFile(path.join(verify,'validation.json'),'utf8'));
await fs.writeFile(path.join(work,'package-validation.json'),JSON.stringify({...validation,deliveredPath:final},null,2));
console.log(final);
