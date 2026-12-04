"""Render speech locally, retaining exact sentence times for optional captions."""
import argparse
import hashlib
import json
from pathlib import Path
import re
import numpy as np
import onnxruntime as rt
from kokoro_onnx import Kokoro
import soundfile as sf


def render(work,models=None):
    models=models or work
    out = work/'voice'
    out.mkdir(exist_ok=True)
    opt = rt.SessionOptions()
    opt.intra_op_num_threads = 3
    opt.inter_op_num_threads = 1
    session = rt.InferenceSession(str(models/'kokoro-v1.0.onnx'), opt, providers=['CPUExecutionProvider'])
    engine = Kokoro.from_session(session, str(models/'voices-v1.0.bin'))
    receipt = {}
    for ch in json.loads((work/'story-narration.json').read_text()):
        key, prose = ch['id'], ch['narration']
        destination = out/(key+'.wav')
        stamp = out/(key+'.json')
        offsets=ch.get('sentenceOffsets')
        source_text='bf_emma-1.0-v1|'+prose
        if offsets is not None:
            source_text+=json.dumps(offsets)
        source = hashlib.sha256(source_text.encode()).hexdigest()
        if destination.exists() and stamp.exists():
            cached=json.loads(stamp.read_text())
            if cached['source']==source:
                receipt[key]=cached
                continue
        chunks = []
        bounds = []
        elapsed = 0
        sentences=re.split(r'(?<=[.!?])\s+',prose)
        if offsets is not None and len(sentences)!=len(offsets):
            raise ValueError(f"{key}: supply one offset per spoken sentence")
        for i,sentence in enumerate(sentences):
            spoken = sentence.replace('Bogong','Boh-gong').replace('ID261','eye dee two sixty one').replace('A bearing','A phase bearing')
            audio, rate = engine.create(spoken,voice='bf_emma',speed=1.0,lang='en-gb')
            assert rate==24000 and len(audio)>1200
            if offsets is not None:
                silence=max(0,round(offsets[i]*rate)-elapsed)
                if silence:
                    chunks.append(np.zeros(silence,dtype=np.float32))
                    elapsed+=silence
            bounds.append(dict(start=elapsed/rate,end=(elapsed+len(audio))/rate,text=sentence))
            chunks.extend([audio,np.zeros(round(.24*rate),dtype=np.float32)])
            elapsed+=len(audio)+len(chunks[-1])
        values=np.concatenate(chunks)
        sf.write(destination,values,rate,subtype='PCM_16')
        receipt[key]=dict(source=source,sentences=bounds,duration=len(values)/rate)
        stamp.write_text(json.dumps(receipt[key],indent=2))
        print(key,round(len(values)/rate,1),flush=True)
    (out/'timing.json').write_text(json.dumps(receipt,indent=2))


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('work',type=Path)
    p.add_argument('--models',type=Path,help='Existing local speech model directory')
    args=p.parse_args();render(args.work,args.models)
