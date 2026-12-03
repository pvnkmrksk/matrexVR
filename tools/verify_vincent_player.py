#!/usr/bin/env python3
"""Capture Vincent pair scenes in an isolated MATREX player and audit two synthetic walkers."""

import argparse
import json
import math
import shutil
import subprocess
import time
from collections import defaultdict
from contextlib import ExitStack
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont
import numpy as np

from build_locust_cue_pilot import preview_system
from matrex_control_mcp import Mailbox
from locust_tracking_fixture import start_tracking_fixture, stop_tracking_fixture
from score_locust_cue_pilot import journal
from validate_swarm_barrage_recording import PoseFrames, checkpoint_nodes, rig_layers

CASES = ('GI-BA', 'BA-GI', 'BA-blank', 'blank-BA', 'GA-BI', 'blank-blank')


def write(path, value):
    path.write_text(json.dumps(value, indent=2, allow_nan=False) + '\n')


def read(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def prepare(source, dest, cases, rigs, duration, frozen=False, moving=False, authored_steps=None, randomise=False):
    cfg = dest / 'config'
    shutil.copytree(source, cfg)
    sequence = read(source / 'sequenceConfig.json')
    steps = []
    for i, case in enumerate(cases):
        relative = f'Examples/Vincent/{case}.json'
        scene = read(cfg / relative)
        if frozen:
            # An elevated virtual observer exposes the sand underneath the restrained row.
            scene.update(resetPositionOnStart=True, resetRotationOnStart=True,
                         initialPosition={'x':0,'y':8,'z':0}, initialRotation={'x':0,'y':0,'z':0})
            for obj in scene['objects']:
                if obj.get('lockAgentWithAnimalPosition'):
                    obj['animationSpeed'] = 0
                    # Turn the right calibration band by a half turn. Both cameras now see the identical frozen body aspect.
                    if obj['position']['x']>0:
                        obj['rotation']['y']+=180
            write(cfg / relative, scene)
        steps.append(dict(title=case, sceneName='Choice', duration=duration, reloadScene=i == 0,
                          gain=1, autoTrim=False, parameters=dict(configFile=relative)))
    trial = dict(sequence, autoStart=True, randomise=randomise, loop=False,
                 sequences=steps if authored_steps is None else authored_steps)
    write(cfg / 'sequenceConfig.json', trial)
    system = preview_system()
    system['configs'] = system['configs'][:rigs]
    for i, rig in enumerate(system['configs']):
        # Only the explicit moving probe subscribes to the test fixture.
        rig.update(zmqPort=(49401 if moving else 49461) + i, targetDisplay=0, desktopPreview=False)
    system.update(targetDisplay=0, frameOverlay={'visible':False})
    write(cfg / 'system_config.json', system)
    return cfg


def native_run(app, source, out, pairs, rigs, duration, quality, capture=False, frozen=False, moving=False,
               authored_steps=None, randomise=False):
    out.mkdir(parents=True, exist_ok=False)
    cfg = prepare(source, out, pairs, rigs, duration, frozen, moving, authored_steps, randomise)
    command = [str(app), '-NSAppSleepDisabled', 'YES', '-screen-quality', quality,
               '--config-dir', str(cfg), '--data-dir', str(out / 'RunData'),
               '--control-dir', str(out / 'control'), '-logFile', str(out / 'player.log')]
    if capture:
        command.extend(['--desktop-diagnostics', str(out / 'native-frame')])
    write(out / 'command.json', command)
    fixture = start_tracking_fixture(out, rigs, app, 'orbit', base_port=49400) if moving else None
    try:
        with (out / 'launcher.log').open('w') as log:
            proc = subprocess.Popen(command, stdout=log, stderr=subprocess.STDOUT)
            try:
                scheduled = sum(s['duration'] for s in authored_steps) if authored_steps else duration * len(pairs)
                deadline = time.monotonic() + 50 + scheduled
                while time.monotonic() < deadline:
                    if proc.poll() is not None:
                        raise RuntimeError(f'Native player exited early; inspect {out / "player.log"}')
                    for manifest in (out / 'RunData').glob('*/recording_manifest.json'):
                        try:
                            life = read(manifest)['lifecycle']
                        except (json.JSONDecodeError, KeyError):
                            continue
                        if life.get('error'):
                            raise RuntimeError(str(life['error']))
                        if (life.get('endReason') == 'completed' and life.get('writersDrained')
                              and manifest.parent.with_suffix('.zip').exists()
                              and (not capture or (out / 'native-frame.png').exists())):
                            return manifest.parent
                    time.sleep(.2)
                raise TimeoutError(f'No finalized native run for {out}')
            finally:
                if proc.poll() is None:
                    proc.terminate(); proc.wait(timeout=15)
    finally:
        if fixture:
            stop_tracking_fixture(fixture)


def validate_schedules(app, source, out, order_directory='Sequences/Vincent'):
    out.mkdir()
    cfg = out/'config'
    shutil.copytree(source, cfg)
    command = [str(app), '-NSAppSleepDisabled','YES','-configure','-screen-quality','Very High',
               '--config-dir',str(cfg),'--data-dir',str(out/'RunData'),'--control-dir',str(out/'control'),
               '-logFile',str(out/'player.log')]
    write(out/'command.json',command)
    with (out/'launcher.log').open('w') as log:
        proc = subprocess.Popen(command,stdout=log,stderr=subprocess.STDOUT)
        try:
            deadline = time.monotonic()+35
            while not (out/'control/endpoint.json').is_file():
                if proc.poll() is not None or time.monotonic()>deadline:
                    raise RuntimeError(f'Native setup did not initialize {out}')
                time.sleep(.15)
            mailbox = Mailbox(out/'control',timeout=40)
            checks = {}
            for path in [cfg/'sequenceConfig.json', *sorted((cfg/order_directory).glob('*.json'))]:
                proof = mailbox.call('validate',{'systemFile':str(cfg/'system_config.json'),'sequenceFile':str(path)})
                checks[str(path.relative_to(cfg))]=proof
                write(out/'full-config-validation.json',checks)
                if not proof.get('ok') or not proof['result']['valid']:
                    raise ValueError(f'Native validation failed for {path.name}: {proof}')
        finally:
            if proc.poll() is None:
                proc.terminate(); proc.wait(timeout=15)


def audit(run, cases=CASES, verify_field=None):
    entries = {item['id']:item for item in journal(run / 'presentations.jsonl')}
    active = tuple(r['vrId'] for r in read(run/'system_config.json')['configs'])
    layers = rig_layers(active)
    wanted_mask = sum(1 << v for v in layers.values())
    movement = defaultdict(list)
    clips = defaultdict(list)
    row_positions = defaultdict(list)
    morphs = defaultdict(set)
    max_offset, frames = 0., 0
    clock = defaultdict(list)
    with ExitStack() as stack:
        pose = PoseFrames(run, active, stack)
        state = {}
        for frame in journal(run / 'world_state.jsonl'):
            pid = frame['presentationId']
            if pid not in entries:
                continue
            entry = entries[pid]; case = Path(entry['parameters']['configFile']).stem
            ids = case.split('-')
            if case not in cases or case == 'blank-blank' or entry.get('phase') == 'preStimulus':
                continue
            for target in frame['targets']:
                if target['key'] == 'choice':
                    state[pid] = checkpoint_nodes(target), json.loads(target['animation'])
            if pid not in state:
                continue
            nodes, animation = state[pid]
            cameras = defaultdict(list)
            for cam in frame['renderEnvironment']['cameras']:
                rig = cam['rig']
                if rig in layers:
                    assert cam['cullingMask'] & wanted_mask == 1 << layers[rig], (rig, cam['camera'])
                    cameras[rig].append(cam['camera'])
            assert all(len(cameras[rig]) == 4 for rig in active)
            for rig in active:
                observed = pose.get(rig, frame['frame'], pid)
                px, pz = (float(observed['GameObjectPos' + axis]) for axis in 'XZ')
                if rig == active[0]:
                    clock[case].append(float(observed['monotonicTime']))
                movement[rig].append([px, pz, float(observed['GameObjectRotY'])])
                seen = []
                for actor in animation['legacy']:
                    key = actor['path']; mount = nodes[key]
                    if mount['layer'] != layers[rig]:
                        continue
                    offset = mount['p'][0] - px
                    i = int(offset > 0)
                    code = ids[i]
                    assert code != 'blank', (case, key, rig)
                    err = math.hypot(abs(offset) - 29.6, mount['p'][2] - pz)
                    max_offset = max(max_offset,err)
                    assert err < .005, (frame['frame'], rig, err)
                    times = [c['time'] for c in actor['clips'] if c['enabled'] and c['name'] == 'March']
                    assert len(times) == 1
                    if verify_field is not None:
                        verify_field(entry, code, i, key, nodes, times[0], frame['frame'])
                    item = (case,rig,code)
                    clips[item].append(times[0]); seen.append(code)
                    descendants = [n for k,n in nodes.items() if k.startswith(key + '/')]
                    assert all(n['layer'] == layers[rig] for n in descendants)
                    translations = tuple(round(n['p'][2],3) for n in descendants)
                    row_positions[item].append(translations)
                    weights = tuple(round(v,3) for shape in animation.get('blendShapes',[]) or []
                                    if shape['path'].startswith(key + '/') for v in shape['weights'])
                    morphs[item].add(weights)
                assert sorted(seen) == sorted(c for c in ids if c != 'blank'), (seen,case,rig)
            frames += 1
    assert frames > 5 and len(movement) == len(active)
    for k,times in clips.items():
        assert max(times)-min(times) > .3 and len(set(row_positions[k])) > 2, k
        if k[2].endswith('A'):
            assert len(morphs[k]) > 2, ('missing articulated motion',k)
        else:
            assert len(morphs[k]) == 1, ('rigid gait changed',k)
    walk = {r:sum(math.dist(a[:2],b[:2]) for a,b in zip(ps,ps[1:])) for r,ps in movement.items()}
    assert min(walk.values()) > .3 and len({tuple(tuple(x) for x in ps) for ps in movement.values()}) == len(active), walk
    rates={case:dict(frames=len(ts),elapsed=ts[-1]-ts[0],meanHz=(len(ts)-1)/(ts[-1]-ts[0]),
                     p99IntervalMs=float(np.percentile(np.diff(ts),99)*1000)) for case,ts in clock.items()}
    return dict(renderedFrames=frames,rigs=len(active),cadence=rates,testedCases=sorted({k[0] for k in clips}),
                maximumOffsetErrorCm=max_offset, syntheticTravelCm=walk,
                uniqueLegPoses={'.'.join(k):len(v) for k,v in morphs.items()})


def panel(out, case, side):
    raw = Image.open(out / case / 'native-frame.png').convert('RGB')
    x = 256 if side == 'left' else 0
    return raw.crop((x, 0, x+128, 128))


def draw_plate(out, pairs, title='Vincent’s bilateral stimuli',
               subtitle='Native animal-eye views of the reconstructed scenes'):
    font_dir = Path('/System/Library/Fonts/Supplemental')
    def font(n, bold=False):
        f = font_dir / ('Arial Bold.ttf' if bold else 'Arial.ttf')
        return ImageFont.truetype(str(f) if f.exists() else 'DejaVuSans.ttf', n)
    plate = Image.new('RGB',(890,146+len(pairs)*160),'#f8f6f0'); draw = ImageDraw.Draw(plate)
    ink='#243537'; secondary='#4b6263'
    draw.text((32,17),title,fill=ink,font=font(35,True))
    draw.text((33,68),subtitle,fill=secondary,font=font(20))
    draw.text((402,110),'Left panel',fill=ink,font=font(20,True)); draw.text((662,110),'Right panel',fill=ink,font=font(20,True))
    names={'GA':'gregarious, animated','GI':'gregarious, rigid','BA':'black, animated','BI':'black, rigid','blank':'empty','dots':'black dots'}
    for i,case in enumerate(pairs):
        y = 145 + 160*i; left,right=case.split('-');draw.text((33,y+10),f'{left} / {right}',font=font(27,True),fill=ink)
        draw.text((34,y+65),f'L   {names[left]}',font=font(18),fill=secondary);draw.text((34,y+94),f'R   {names[right]}',font=font(18),fill=secondary)
        for s,x in [('left',392),('right',654)]:
            pic=panel(out,case,s); pic.save(out/case/f'{s}.png')
            plate.paste(pic.resize((142,142),Image.Resampling.NEAREST),(x,y))
        if i<len(pairs)-1:draw.line((32,y+151,854,y+151),fill='#d5dad3')
    plate.save(out/'native-pairs.png')


def check_environment(out):
    images = [np.asarray(panel(out,'blank-blank',s),dtype=int) for s in ('left','right')]
    # Upper half is clear sky at the eye; the central x band avoids horizon and seams.
    a,b = (im[4:54,15:113] for im in images)
    row = a.mean(axis=(1,2))
    assert row[0] > row[-1]+4 and np.max(np.ptp(a,axis=2))<=2, (row[0], row[-1])
    assert np.abs(a.mean(axis=1)-b.mean(axis=1)).max() < 3
    ground = images[0][91:122,10:118].mean(axis=(0,1))
    assert ground[0]>ground[1]>ground[2] and ground[0]-ground[2]>8, ground
    return dict(skyUpperRowMeanRgb=float(row[0]), skyLowerRowMeanRgb=float(row[-1]),
                maxMeanLeftRightSkyDifference=float(np.abs(a.mean(axis=1)-b.mean(axis=1)).max()),
                lowerGroundMeanRgb=ground.tolist())


def shadow_proof(out):
    results = {}
    masks = []
    plate = Image.new('RGB',(920,700),'#f8f6f0')
    draw = ImageDraw.Draw(plate)
    def label(x,y,val,size=19,bold=False):
        face = Path('/System/Library/Fonts/Supplemental')/('Arial Bold.ttf' if bold else 'Arial.ttf')
        draw.text((x,y),val,font=ImageFont.truetype(str(face) if face.exists() else 'DejaVuSans.ttf',size),fill='#243537')
    label(26,16,'Do the two flanks cast comparable shadows?',31,True)
    label(27,65,'Identical rigid gregarious models, fixed at the same aspect to each camera. Virtual eye height 8 cm.',18)
    for j,title in enumerate(('Shadows disabled','Overhead light and shadows','Detected shadow on sand')):
        label(105+j*267,105,title,18,True)
    for i,side in enumerate(('left','right')):
        fields = {}
        for quality in ('Very High','Very Low'):
            for case in ('GI-GI','blank-blank'):
                framebuffer = panel(out/quality,case,side)
                fields[quality,case] = np.asarray(framebuffer, dtype=int)
        hi = fields['Very High','GI-GI']; lo = fields['Very Low','GI-GI']
        low_change = np.abs(fields['Very Low','blank-blank']-lo).max(axis=2)
        # Clear the no-shadow body and its anti-aliased margin from the high-quality residual.
        foreground = np.pad(low_change > 6, 1, constant_values=True)
        perimeter = np.logical_or.reduce([foreground[y:y+128,x:x+128] for x in range(3) for y in range(3)])
        dark = (fields['Very High','blank-blank']-hi).mean(axis=2)
        shadow = (dark>=10) & ~perimeter & (np.indices(dark.shape)[0]>64)
        masks.append(shadow)
        marked = hi.copy()
        marked[shadow]=[39,146,224]
        for j,array in enumerate((lo,hi,marked)):
            plate.paste(Image.fromarray(array.astype('uint8')).resize((256,256),Image.Resampling.NEAREST),(105+267*j,139+265*i))
        label(22,245+i*265,side.title(),20,True)
        results[side]=dict(darkenedGroundPixelsOutsideBodyMargin=int(shadow.sum()),
                           brightestBodyDifferenceInLowQualityMask=int(low_change.max()))
    results['leftRightMaskIntersectionOverUnion']=float(np.logical_and(*masks).sum()/np.logical_or(*masks).sum())
    label(26,670,'Blue marks darkened ground pixels beyond a one-pixel margin around the unshadowed body.',17)
    plate.save(out/'shadow-check.png')
    write(out/'shadow-check.json',results)
    if any(results[s]['darkenedGroundPixelsOutsideBodyMargin']<1 for s in ('left','right')) or results['leftRightMaskIntersectionOverUnion']<.9:
        raise ValueError(f'Symmetric shadow control failed: {results}')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--profile',required=True,type=Path,help='Generated folder with config and manifest')
    parser.add_argument('--player',required=True,type=Path,help='Patched MATREX executable')
    parser.add_argument('--out',required=True,type=Path,help='New private output directory')
    parser.add_argument('--cases',nargs='+',choices=CASES,default=list(CASES))
    parser.add_argument('--rigs',type=int,choices=range(1,17),default=2,help='Independent synthetic walkers in tracking mode')
    parser.add_argument('--seconds',type=int,choices=range(2,31),default=3,help='Seconds per native tracking trial')
    parser.add_argument('--mode',choices=('all','images','tracking','shadow','validate'),default='all')
    args=parser.parse_args(); source=(args.profile/'config').resolve(); app=args.player.resolve(); out=args.out.resolve()
    if not app.is_file() or not (source/'sequenceConfig.json').is_file():parser.error('Player and generated profile must exist')
    out.mkdir(exist_ok=False,parents=True)
    if args.mode in ('all','images'):
        for case in args.cases:
            native_run(app,source,out/case,[case],1,9,'Very High',capture=True)
        draw_plate(out,args.cases)
        if 'blank-blank' in args.cases:
            write(out/'environment.json',check_environment(out))
    if args.mode in ('all','tracking'):
        cases=[c for c in args.cases if c!='blank-blank']
        run=native_run(app,source,out/f'{args.rigs}-rig',cases,args.rigs,args.seconds,'Very High',moving=True)
        evidence=audit(run);write(out/'world-audit.json',evidence);print(evidence)
    if args.mode=='shadow':
        for quality in ('Very High','Very Low'):
            for case in ('GI-GI','blank-blank'):
                native_run(app,source,out/quality/case,[case],1,9,quality,capture=True,frozen=True)
        shadow_proof(out)
    if args.mode in ('validate','all','tracking'):
        validate_schedules(app,source,out/'validation')


if __name__ == '__main__':
    main()
