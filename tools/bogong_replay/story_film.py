"""Assemble the narrated film from editable scene definitions, acquisition renders and exact timings."""
import argparse
from concurrent.futures import ThreadPoolExecutor
import hashlib
import json
import math
import os
from pathlib import Path
import subprocess
import wave

import numpy as np

HERE = Path(__file__).resolve().parent
FPS = 24
RATE = 24000


def run(cmd):
    subprocess.run([str(x) for x in cmd],check=True)


def state_hash(parts):
    h = hashlib.sha256()
    for part in parts:
        if isinstance(part,Path):
            h.update(part.read_bytes())
        else:
            h.update(str(part).encode())
    return h.hexdigest()


def stamp(t, vtt=True):
    ms=round(t*1000)
    return f'{ms//3600000:02}:{ms//60000%60:02}:{ms//1000%60:02}{"." if vtt else ","}{ms%1000:03}'


def assemble(visual,node,threads,trajectory_edition=False):
    cin=visual/('trajectory-study' if trajectory_edition else 'cinema')
    render_flags=['--trajectory-study'] if trajectory_edition else []
    filename='Bogong trajectories' if trajectory_edition else 'Bogong flight'
    work=cin/'work'
    motion=work/'motion'
    media=work/'sequence'
    media.mkdir(exist_ok=True)
    env=os.environ
    assert env.get('RUNTIME_NODE_MODULES')
    run([node,HERE/'story_render.mjs',visual,'preview',*render_flags])
    scenes=json.loads((work/'film-scenes.json').read_text())
    speech=json.loads((work/'voice/timing.json').read_text())
    # Each source frame and narration-sample boundary refers to elapsed film time.
    chapters=[]
    offset=0
    for i,sc in enumerate(scenes):
        key=sc['id']
        lead=2.2 if key=='sky' else .80 if sc.get('video') else .55
        length=lead+speech[key]['duration']+1.4
        if sc.get('video'):
            runtime=float(subprocess.check_output(['ffprobe','-v','error','-show_entries','format=duration','-of','csv=p=0',str(visual/sc['video'])],text=True).strip())
            length=max(length,runtime)
        nframes=math.ceil(length*FPS)
        chapters.append(dict(scene=sc,frame_start=offset,frames=nframes,lead=lead,poster=cin/'slides'/f'slide-{i+1:02}.png'))
        offset+=nframes
    def encode(ch):
        sc=ch['scene']; key=sc['id']
        destination=media/(key+'.mp4')
        stampfile=media/(key+'.sha256')
        length=ch['frames']/FPS
        parts=[ch['frames'],ch['poster'],HERE/'story_film.py',HERE/'story_render.mjs',HERE/'story_layout.mjs']
        if trajectory_edition:
            parts.append(HERE/'chronology_scenes.mjs')
        if sc.get('video'):parts.append(visual/sc['video'])
        hash_value=state_hash(parts)
        if destination.exists() and stampfile.exists() and stampfile.read_text()==hash_value:
            print(key,'cached',flush=True);return
        args=['ffmpeg','-hide_banner','-loglevel','error','-y']
        endpad=f'tpad=stop_mode=clone:stop_duration={length:.6f}'
        filters='scale=1920:1080:flags=lanczos,setsar=1,fps=24'
        special=key in ('sky','swarm')
        if sc.get('video'):
            args+=['-i',visual/sc['video']]
            if special:
                args+=['-loop','1','-framerate','24','-i',work/(key+'-overlay.png')]
                # Leave the first instant unobstructed; let the annotations disappear so the viewer can watch.
                graph=f'[0:v]{filters},{endpad}[field];[1:v]format=rgba,fade=t=in:st=1.6:d=1.1:alpha=1,fade=t=out:st=7.6:d=1.1:alpha=1[label];[field][label]overlay=shortest=1,format=yuv420p[v]'
            else:graph=f'[0:v]{filters},{endpad},format=yuv420p[v]'
        else:
            run([node,HERE/'story_render.mjs',visual,'motion',key,*render_flags])
            frames=motion/key
            count=json.loads((frames/'timing.json').read_text())['frames']
            # Give a drawn plot time to unfold while the speaker identifies the quantities.
            pace=1.45 if count>2 else 1
            args+=['-framerate','24','-start_number','0','-i',frames/'f-%04d.png']
            graph=f'[0:v]setpts={pace}*PTS,fps=24,{endpad},setsar=1,format=yuv420p[v]'
        args+=['-filter_complex_threads','2','-filter_complex',graph,'-map','[v]','-frames:v',ch['frames'],'-an','-c:v','libx264','-preset','veryfast','-crf','15','-threads','3','-pix_fmt','yuv420p','-video_track_timescale','24000','-movflags','+faststart',media/(key+'.partial.mp4')]
        run(args);(media/(key+'.partial.mp4')).replace(destination);stampfile.write_text(hash_value);print(key,f'{length:.1f}s',flush=True)

    with ThreadPoolExecutor(max_workers=threads) as pool:list(pool.map(encode,chapters))
    # Write one PCM timeline to avoid a new AAC encoder delay at each edit.
    title='A passing swarm' if trajectory_edition else 'Bogong moths under the Milky Way'
    credits=('Acquisition reconstructions and measured virtual paths from the Bogong flight archive.'
             if trajectory_edition else 'Photos by CSIRO Entomology, ScienceImage 2 and 6, cropped, CC BY 3.0. https://creativecommons.org/licenses/by/3.0/ . Natural-history source: Dreyer et al. (2025), doi:10.1038/s41586-025-09135-3.')
    meta=[';FFMETADATA1','title='+title,'artist=Bogong flight study','description='+credits+' Synthetic narration generated locally.']
    vtt=['WEBVTT',''];srt=[];counter=0
    with wave.open(str(media/'narration.wav'),'wb') as audio:
        audio.setparams((1,2,RATE,0,'NONE','not compressed'))
        for ch in chapters:
            sc=ch['scene'];key=sc['id'];start=ch['frame_start']/FPS
            with wave.open(str(work/'voice'/(key+'.wav')),'rb') as voice:
                assert voice.getframerate()==RATE and voice.getnchannels()==1
                buf=np.frombuffer(voice.readframes(voice.getnframes()),dtype='<i2')
            sample_count=ch['frames']*RATE//FPS
            samples=np.zeros(sample_count,dtype='<i2');head=round(ch['lead']*RATE)
            samples[head:head+len(buf)]=buf;audio.writeframesraw(samples.tobytes())
            meta+=['[CHAPTER]','TIMEBASE=1/24000',f'START={ch["frame_start"]*1000}',f'END={(ch["frame_start"]+ch["frames"])*1000}','title='+sc['title']]
            for sent in speech[key]['sentences']:
                # Split long spoken sentences at word boundaries; absolute sentence start/end are measured from PCM.
                words=sent['text'].split();blocks=[];line=''
                for word in words:
                    if line and len(line+' '+word)>78:
                        blocks.append(line);line=''
                    line=(line+' '+word).strip()
                if line:blocks.append(line)
                units=sum(len(line)+1 for line in blocks);elapsed=0
                for statement in blocks:
                    t0=start+ch['lead']+sent['start']+(sent['end']-sent['start'])*elapsed/units
                    elapsed+=len(statement)+1
                    t1=start+ch['lead']+sent['start']+(sent['end']-sent['start'])*elapsed/units
                    counter+=1
                    import textwrap
                    rows=textwrap.wrap(statement,width=43,break_long_words=False,break_on_hyphens=False)
                    vtt += [f'{stamp(t0)} --> {stamp(t1)}',*rows,'']
                    srt += [str(counter),f'{stamp(t0,False)} --> {stamp(t1,False)}',*rows,'']
    (cin/(filename+'.vtt')).write_text('\n'.join(vtt)+'\n')
    (media/'voice.srt').write_text('\n'.join(srt)+'\n')
    (media/'chapters.ffmetadata').write_text('\n'.join(meta)+'\n')
    (media/'shots.txt').write_text(''.join(f"file '{ch['scene']['id']}.mp4'\n" for ch in chapters))
    temp=work/'film.partial.mp4'
    run(['ffmpeg','-hide_banner','-loglevel','error','-y','-f','concat','-safe','1','-i',media/'shots.txt','-i',media/'narration.wav','-f','ffmetadata','-i',media/'chapters.ffmetadata','-i',media/'voice.srt','-map','0:v:0','-map','1:a:0','-map','3:s:0','-map_metadata','2','-map_chapters','2','-c:v','copy','-c:a','aac','-b:a','144k','-c:s','mov_text','-metadata:s:s:0','language=eng','-disposition:s:0','0','-metadata:s:a:0','language=eng','-movflags','+faststart',temp])
    probe=json.loads(subprocess.check_output(['ffprobe','-v','error','-show_streams','-show_chapters','-of','json',str(temp)]))
    streams=probe['streams']
    assert (streams[0]['width'],streams[0]['height'])==(1920,1080)
    assert [s['codec_name'] for s in streams[:3]]==['h264','aac','mov_text'] and int(streams[0]['nb_frames'])==offset
    assert len(probe['chapters'])==len(chapters) and abs(float(streams[1]['duration'])-offset/FPS)<.06
    temp.replace(cin/(filename+'.mp4'))
    (work/'film-receipt.json').write_text(json.dumps(dict(frames=offset,seconds=offset/FPS,chapters=[dict(id=c['scene']['id'],start=c['frame_start']/FPS,seconds=c['frames']/FPS) for c in chapters],captions=counter),indent=2))
    print(f'Finished {offset/FPS:.1f} s, {len(chapters)} chapters, {counter} captions.',flush=True)


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--visual',type=Path,required=True)
    p.add_argument('--node',required=True);p.add_argument('--threads',type=int,default=3)
    p.add_argument('--trajectory-study',action='store_true')
    args=p.parse_args();assemble(args.visual.resolve(),args.node,args.threads,args.trajectory_study)
