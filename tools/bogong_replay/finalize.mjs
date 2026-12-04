import fs from 'node:fs/promises';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const workspaceDir=path.resolve(process.argv[2]);
const skill=path.resolve(process.argv[3]);
const pythonExecutable=path.resolve(process.argv[4]);
const work=path.join(workspaceDir,'work/deck');
const {finalizePresentation}=await import(pathToFileURL(path.join(skill,'container_tools/artifact_tool_utils.mjs')).href);
const tool=name=>path.join(skill,'container_tools',name);
const receipt=JSON.parse(await fs.readFile(path.join(work,'deck-receipt.json'),'utf8'));
const finalFolder=path.join(workspaceDir,'deck');
await fs.mkdir(finalFolder,{recursive:true});
await finalizePresentation({
  workspaceDir,
  candidatePath:path.join(work,'candidate-media.pptx'),
  finalPath:path.join(finalFolder,'Bogong flight reconstruction.pptx'),
  pythonExecutable,
  integrityValidatorPath:tool('inspect_presentation_package_integrity.py'),
  layoutValidatorPath:tool('inspect_presentation_layout_geometry.py'),
  layoutArgs:['--expected-slide-size-emu','12192000,6858000','--validate-heading-fit'],
  explicitTotalSlideCount:receipt.slide_count,
  fontPolicy:{basis:'design',families:['Arial']},
  verifyArtifactToolImport:true,
  receiptPath:path.join(work,'package-validation.json'),
});
