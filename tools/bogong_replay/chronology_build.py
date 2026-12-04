"""Build the chronological trajectory talk from the verified private Bogong archive."""
import argparse
import os
from pathlib import Path
import subprocess
import sys

HERE=Path(__file__).resolve().parent


def build(args):
    study=args.study.resolve()
    visual=study/"Flight visualization"
    out=visual/"trajectory-study"
    work=out/"work"
    assets=out/"assets"
    work.mkdir(parents=True,exist_ok=True)
    assets.mkdir(exist_ok=True)
    runtime=args.runtime.resolve()
    node=runtime/"node/bin/node"
    voice=visual/"cinema/work/voice-runtime/bin/python"
    env={**os.environ,"RUNTIME_NODE_MODULES":str(runtime/"node/node_modules"),
         "PYTHONDONTWRITEBYTECODE":"1","MPLCONFIGDIR":str(work/"mplcache")}
    def call(command,script,*rest):
        subprocess.run([str(x) for x in [command,HERE/script,*rest]],check=True,env=env)
    if args.stage in ("data","all"):
        call(sys.executable,"chronology_history.py","--study",study,"--out",assets,"--plots")
        call(sys.executable,"chronology_individual.py","--study",study,"--out",assets)
        call(sys.executable,"chronology_whole_night.py","--study",study,"--assets",assets)
        call(sys.executable,"chronology_population.py","--study",study,"--out",assets)
        call(sys.executable,"chronology_inputs.py","--visual",visual)
        call(sys.executable,"chronology_pov.py","--visual",visual)
    if args.stage in ("film","all"):
        call(node,"story_render.mjs",visual,"headers","--trajectory-study")
        call(voice,"story_voice.py",work,"--models",visual/"cinema/work")
        call(sys.executable,"story_film.py","--visual",visual,"--node",node,"--trajectory-study")
    if args.stage in ("deck","all"):
        call(node,"story_render.mjs",visual,"all","--trajectory-study")
        call(node,"story_publish.mjs",visual,args.skill,runtime/"python/bin/python3","--trajectory-study")
    if args.stage in ("publish","all"):
        call(sys.executable,"chronology_publish.py","--visual",visual)
        call(sys.executable,"build_atlas.py","--visual",visual)


if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--study",type=Path,required=True)
    p.add_argument("--runtime",type=Path,required=True)
    p.add_argument("--skill",type=Path,required=True)
    p.add_argument("--stage",choices=["all","data","film","deck","publish"],default="all")
    build(p.parse_args())
