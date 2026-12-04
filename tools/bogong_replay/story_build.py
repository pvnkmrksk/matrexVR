"""Rebuild the annotated flight presentation from the private study and packed-scene captures."""
import argparse
import os
from pathlib import Path
import subprocess
import sys

TOOLS = Path(__file__).resolve().parent


def rebuild(args):
    study = args.study.resolve()
    visual = study/'Flight visualization'
    cinema = visual/'cinema'
    work = cinema/'work'
    runtime = args.runtime.resolve()
    node = runtime/'node/bin/node'
    bundled_python = runtime/'python/bin/python3'
    speech = args.speech_python or work/'voice-runtime/bin/python'
    environment = {**os.environ, 'PYTHONDONTWRITEBYTECODE':'1',
                   'MPLCONFIGDIR':str(work/'matplotlib'),
                   'RUNTIME_NODE_MODULES':str(runtime/'node/node_modules')}
    def call(executable, script, *arguments):
        subprocess.run([str(x) for x in [executable,TOOLS/script,*arguments]], check=True, env=environment)

    if args.stage in ('all','data'):
        call(sys.executable,'story_evidence.py','--study',study,'--out',cinema/'study.json',
             '--presentation',7073,'--clip-start',162,'--clip-seconds',6)
        call(sys.executable,'story_model.py','--study',study,'--out',cinema/'model.json','--preview')
        call(sys.executable,'story_inputs.py','--visual',visual)
        call(sys.executable,'story_appendix_inputs.py','--visual',visual)
        call(sys.executable,'story_overhead.py','--study-json',cinema/'study.json','--out',cinema)
        call(sys.executable,'story_model_motion.py','--model',cinema/'model.json','--out',cinema/'model-motion.mp4')
    if args.stage in ('all','film'):
        call(node,'story_render.mjs',visual,'headers')
        call(speech,'story_voice.py',work)
        call(sys.executable,'story_film.py','--visual',visual,'--node',node)
    if args.stage in ('all','deck'):
        call(node,'story_render.mjs',visual,'all')
        call(node,'story_publish.mjs',visual,args.skill,bundled_python)
    if args.stage in ('all','atlas'):
        call(sys.executable,'build_atlas.py','--visual',visual)
        call(sys.executable,'story_verify.py','--visual',visual)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--study',type=Path,required=True)
    parser.add_argument('--runtime',type=Path,required=True,help='Bundled workspace dependency root')
    parser.add_argument('--skill',type=Path,required=True,help='Installed presentations skill directory')
    parser.add_argument('--speech-python',type=Path,help='Python with kokoro-onnx and soundfile')
    parser.add_argument('--stage',choices=['all','data','film','deck','atlas'],default='all')
    rebuild(parser.parse_args())
