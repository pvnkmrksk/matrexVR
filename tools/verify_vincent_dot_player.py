#!/usr/bin/env python3
"""Validate and show the dot comparisons on Vincent's actual native Choice player."""

import argparse
import bisect
import hashlib
import json
import math
import re
import shutil
import subprocess
import sys
from collections import Counter, defaultdict
from contextlib import ExitStack
from datetime import datetime
from tempfile import TemporaryDirectory
from pathlib import Path

import numpy as np

from locust_cue_assets import decode_glb
from score_locust_cue_pilot import journal
from test_vincent_band_assets import array
from verify_vincent_player import audit, draw_plate, native_run, panel, read, validate_schedules, write
from validate_swarm_barrage_recording import PoseFrames, rig_layers
from vincent_band_assets import rows_for


CASES = ('dots-blank', 'blank-dots', 'dots-GA', 'GA-dots', 'dots-BI', 'BI-dots')


def probe_config(source, dest, cases, stimulus_seconds, pre_seconds=5, production_cases=()):
    """Use a disposable copy so short acquisitions leave the production sequence untouched."""
    shutil.copytree(source, dest)
    sequence = read(source/'Sequences/VincentDots/single-pass.json')
    assert sequence['randomise'] and sequence['randomSeedMode'] == 'Random'
    selected = []
    for step in sequence['sequences']:
        ref = step['parameters']['configFile']
        if Path(ref).stem not in cases:
            continue
        doc = read(dest/ref)
        assert doc['preStimulus']['durationSeconds'] == 5
        if Path(ref).stem in production_cases:
            assert step['duration'] == 65 and doc['stimulus']['durationSeconds'] == 60
            selected.append(step)
        else:
            doc['preStimulus']['durationSeconds'] = pre_seconds
            doc['stimulus']['durationSeconds'] = stimulus_seconds
            write(dest/ref, doc)
            selected.append(dict(step, duration=pre_seconds + stimulus_seconds))
    assert len(selected) == len(cases)
    assert {Path(s['parameters']['configFile']).stem for s in selected} == set(cases)
    write(dest/'sequenceConfig.json', dict(sequence, sequences=selected))
    return selected


def model_curves(run, entries, mode):
    references = {o['modelPath'] for e in entries for o in e['config']['objects'] if o.get('lockAgentWithAnimalPosition')}
    result = {}
    slots = [(cols,x,z) for cols,x,z in rows_for(mode)]
    for item in read(run/'config_manifest.json')['files']:
        for ref in references.intersection(item.get('references', [])):
            archived = (run/item['snapshotPath']).resolve()
            assert run.resolve() in archived.parents
            data = archived.read_bytes()
            assert hashlib.sha256(data).hexdigest()==item['sha256']
            model, binary = decode_glb(data)
            extra = model['extras']
            assert extra['populationMode'] == mode
            assert extra['memberCount'] == sum(len(c) for c,_,_ in slots)
            clip, = model['animations']
            assert clip['name'] == 'March'
            rows = []
            assert len(model['nodes'][0]['children']) == len(extra['rows']) == len(slots)
            for i, index in enumerate(model['nodes'][0]['children']):
                spec = extra['rows'][i]
                cols, xs, z = slots[i]
                assert spec['slots']==cols and np.allclose(spec['xUnityCm'],xs) and abs(spec['z0Cm']-z)<1e-5
                channel, = [c for c in clip['channels'] if c['target']=={'path':'translation','node':index}]
                sampler = clip['samplers'][channel['sampler']]
                assert sampler['interpolation']=='LINEAR'
                times = array(model,binary,sampler['input']).ravel()
                values = array(model,binary,sampler['output']).copy()
                values[:,0] *= -1 # Native UnityGLTF mirrors the glTF x coordinate.
                rows.append((times,values,spec['wrapSeconds']))
            result[ref] = (extra['code'],rows)
    assert references==result.keys()
    return result


def audit_probe(run, mode, cases=CASES):
    entries = list(journal(run/'presentations.jsonl'))
    models = model_curves(run,entries,mode)
    # Choice may rebuild the sand and stimulus mounts on the same frame.
    # Check every recorded clip against the actual private field mounts on the same frame.
    expected = {e['id']:e for e in entries if e['phase'] == 'stimulus'}
    for frame in journal(run/'world_state.jsonl'):
        entry = expected.get(frame['presentationId'])
        if entry is None:
            continue
        for target in frame['targets']:
            if target['key'] != 'choice' or not target['animation']:
                continue
            roots = {n['path'] for n in target['nodes'] if n['path'] and '/' not in n['path'] and n['layer'] != 0}
            clips = [a['path'] for a in json.loads(target['animation'])['legacy']]
            if sorted(roots) != sorted(clips):
                raise ValueError(f"{entry['parameters']['configFile']}, frame {frame['frame']}: "
                                 f"recorded field mounts {sorted(roots)} differ from clip paths {sorted(clips)}")
    stats = dict(maximumRowErrorCm=0., rowSamples=0, observedWraps=0, renderedMembersPerOccupiedBand=48 if mode=='archive' else 32)
    previous = {}
    # Unity exposes a float clip clock. Its reported value and the evaluator can
    # straddle a 10-microsecond wrap segment. Keep the allowed interval much
    # shorter than one rendered frame and check the archived spatial envelope.
    wrap_clock_tolerance = .00025
    def check_field(entry, code, sign_index, mount, nodes, t, frame):
        models_here = [o['modelPath'] for o in entry['config']['objects'] if o.get('lockAgentWithAnimalPosition') and
                       (o['position']['x']>0)==bool(sign_index)]
        assert len(models_here)==1
        expected_code, rows = models[models_here[0]]
        assert code==expected_code
        for i,(times,values,wraps) in enumerate(rows):
            path = f'{mount}/0/{i}'
            lane = nodes[path]
            assert lane['active'] and lane['layer']==nodes[mount]['layer']
            j = min(max(bisect.bisect_right(times,t),1),len(times)-1)
            f = min(1.,max(0.,(t-float(times[j-1]))/float(times[j]-times[j-1])))
            expected = values[j-1]+f*(values[j]-values[j-1])
            observed = lane['p']
            err = max(abs(float(p)-v) for p,v in zip(expected,observed))
            if err >= .01 and any(abs(t-w) <= wrap_clock_tolerance for w in wraps):
                low, high = t - wrap_clock_tolerance, t + wrap_clock_tolerance
                for axis, coordinate in enumerate(observed):
                    endpoints = np.interp([low, high], times, values[:, axis])
                    samples = np.r_[endpoints, values[(times >= low) & (times <= high), axis]]
                    assert samples.min() - .01 <= coordinate <= samples.max() + .01, (frame, code, axis, coordinate)
                stats['wrapBoundarySamples'] = stats.get('wrapBoundarySamples', 0) + 1
            else:
                assert err < .01, (frame,code,mount,i,t,observed,expected)
                stats['maximumRowErrorCm']=max(err,stats['maximumRowErrorCm'])
            stats['rowSamples']+=1
            key=entry['id'],path
            if key in previous:
                pt, pz = previous[key]
                if 0<t-pt<.25 and abs(observed[2]-pz)>25:
                    assert any(pt-wrap_clock_tolerance<=w<=t+wrap_clock_tolerance for w in wraps)
                    stats['observedWraps']+=1
            previous[key]=t,observed[2]
    result = audit(run,cases=cases,verify_field=check_field)
    assert set(result['testedCases'])==set(cases) and stats['rowSamples']>0 and stats['observedWraps']>0
    result.update(stats, completeAnimationAudit=True)
    return result


def audit_phases(run, cases, pre_seconds):
    steps = read(run/'sequenceConfig.json')['sequences']
    entries = list(journal(run/'presentations.jsonl'))
    with (run/'experiment_phases.jsonl').open(encoding='utf-8-sig') as recorded:
        events = [json.loads(line) for line in recorded if line.strip()]
    assert len(entries) == len(events) == 2*len(steps)
    baseline_snapshots = {}
    seen_rows = []
    order = []
    gaps = []
    displacement = []
    for i, (pre, stim) in enumerate(zip(entries[::2], entries[1::2])):
        row = pre['authoredRow']
        seen_rows.append(row)
        assert row == stim['authoredRow'] and pre['executionStep'] == stim['executionStep'] == i
        assert pre['phase'] == events[2*i]['phase'] == 'preStimulus'
        assert stim['phase'] == events[2*i+1]['phase'] == 'stimulus'
        assert events[2*i]['durationSeconds'] == pre_seconds
        ref = steps[row]['parameters']['configFile']
        assert pre['parameters']['configFile'] == stim['parameters']['configFile'] == ref
        case = Path(ref).stem
        order.append(case)
        gap = stim['configuredAtUnityTime'] - pre['configuredAtUnityTime']
        gaps.append(gap)
        assert pre_seconds-.001 <= gap < pre_seconds+.5, (case, gap)
        assert not any(o.get('lockAgentWithAnimalPosition') for o in pre['config']['objects'])
        fields = [o for o in stim['config']['objects'] if o.get('lockAgentWithAnimalPosition')]
        assert len(fields) == 2 - case.split('-').count('blank')
        baseline_snapshots[pre['id']] = 0
        for before, after in zip(stim['rigsBeforeApply'], stim['rigsAfterApply']):
            assert before['id'] == after['id'] and before['position'] == after['position']
            assert before['rotation'] == after['rotation']
            displacement.append(math.dist(before['position'], [pre['config']['initialPosition'][a] for a in ('x','y','z')]))
    assert Counter(order) == Counter(cases) and sorted(seen_rows) == list(range(len(steps)))
    stimulus = {e['id']:e for e in entries if e['phase']=='stimulus'}
    rigs = [r['vrId'] for r in read(run/'system_config.json')['configs']]
    layers = rig_layers(rigs)
    rig_mask = sum(1 << layer for layer in layers.values())
    checked_mounts = 0
    maximum_error = 0.
    clocks = defaultdict(list)
    recorded_ends = {}
    with ExitStack() as stack:
        poses = PoseFrames(run, rigs, stack)
        for frame in journal(run/'world_state.jsonl'):
            pid = frame['presentationId']
            recorded_ends[pid] = frame['unityTime']
            for target in frame['targets']:
                if target['key'] != 'choice':
                    continue
                if pid in baseline_snapshots:
                    assert not target['animation'] and all(node['layer']==0 for node in target['nodes'])
                    baseline_snapshots[pid] += 1
                    continue
                entry = stimulus[pid]
                case = Path(entry['parameters']['configFile']).stem
                for camera in frame['renderEnvironment']['cameras']:
                    if camera['rig'] in layers:
                        assert (camera['cullingMask'] & rig_mask) == 1 << layers[camera['rig']]
                for rig in rigs:
                    pose = poses.get(rig, frame['frame'], pid)
                    if rig == rigs[0]:
                        clocks[case].append(float(pose['monotonicTime']))
                    px,pz = (float(pose['GameObjectPos'+axis]) for axis in 'XZ')
                    mounts = sorted((n['p'] for n in target['nodes']
                                     if n['path'] and '/' not in n['path'] and n['layer']==layers[rig]),
                                    key=lambda position:position[0])
                    expected = [side for code,side in zip(case.split('-'),(-29.6,29.6)) if code!='blank']
                    assert len(expected) == len(mounts)
                    for (x,y,z),offset in zip(mounts,expected):
                        error=math.hypot(x-px-offset,z-pz)
                        assert error < .005, (frame['frame'],rig,error)
                        maximum_error = max(maximum_error,error)
                        checked_mounts += 1
    assert set(clocks) == set(cases) and checked_mounts > 0
    rates = {case:dict(frames=len(ts),elapsed=ts[-1]-ts[0],meanHz=(len(ts)-1)/(ts[-1]-ts[0]),
                       p99IntervalMs=float(np.percentile(np.diff(ts),99)*1000))
             for case,ts in clocks.items() if len(ts)>1 and ts[-1]>ts[0]}
    assert min(baseline_snapshots.values()) > 0
    coverage = {}
    for event, entry in zip(events, entries):
        if entry['phase'] == 'stimulus':
            seconds = event['durationSeconds']
            assert steps[entry['authoredRow']]['duration'] == pre_seconds + seconds
            span = recorded_ends[entry['id']] - event['startedAt']
            assert seconds - .25 <= span <= seconds + .5, (entry['id'], seconds, span)
            case = Path(entry['parameters']['configFile']).stem
            coverage[case] = dict(configuredSeconds=seconds, recordedThroughSeconds=span)
    seed = read(run/'reproducibility.json')
    assert seed['mode'] == 'Random'
    return dict(order=order, resolvedSeed=seed['resolvedSeed'], preStimulusSeconds=gaps, stimulusCoverage=coverage,
                preStimulusGeometryChecks=sum(baseline_snapshots.values()),
                stimulusFieldChecks=checked_mounts, maximumFieldOffsetErrorCm=maximum_error, cadence=rates,
                maxDistanceFromStartAtUninterruptedOnsetCm=max(displacement))


def capture_pairs(app, src, out):
    for case in CASES:
        with TemporaryDirectory(dir=out) as tmp:
            source = Path(tmp)/'config'
            # The player's screenshot trigger fires once, five seconds after startup.
            # Shorten only the preview's blank baseline so it captures the requested phase.
            steps = probe_config(src, source, [case], 7, pre_seconds=1)
            run = native_run(app, source, out/case, [], 1, 8, 'Very High', capture=True,
                             authored_steps=steps, randomise=True)
        proof = audit_phases(run, [case], 1)
        pre, stim = list(journal(run/'presentations.jsonl'))
        capture_time = (out/case/'native-frame.png').stat().st_mtime
        onset = datetime.fromisoformat(re.sub(r'(\.\d{6})\d+', r'\1', stim['onsetUtc'])).timestamp()
        assert onset < capture_time < onset + 7, (case, capture_time-onset)
        proof['captureSecondsAfterStimulusOnset'] = capture_time - onset
        # The sand and sky have no pixels this dark in the band of the panel containing the horizon.
        counts = [int((np.asarray(panel(out,case,side)).mean(axis=2)[50:100] < 65).sum())
                  for side in ('left','right')]
        assert all((n == 0) == (code == 'blank') for n,code in zip(counts,case.split('-')))
        proof['leftAndRightDarkPixels'] = counts
        write(out/case/'phase-evidence.json', proof)
    draw_plate(out, CASES, 'Vincent’s dot comparisons',
               'Native left and right eye-level panels during stimulus · both side assignments')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--profile',required=True,type=Path)
    parser.add_argument('--player',required=True,type=Path)
    parser.add_argument('--out',required=True,type=Path,help='Fresh private output folder')
    parser.add_argument('--mode',choices=('images','validate','tracking','timing','replay'),required=True)
    parser.add_argument('--rigs',type=int,choices=range(1,17),default=2)
    args=parser.parse_args()
    profile=args.profile.resolve(); src=profile/'config'; app=args.player.resolve(); out=args.out.resolve()
    density=read(profile/'design.json')['population']
    out.mkdir(parents=True,exist_ok=False)
    if args.mode=='images':
        capture_pairs(app,src,out)
    elif args.mode=='validate':
        validate_schedules(app,src,out/'validation','Sequences/VincentDots')
    else:
        timing = args.mode == 'timing'
        replay = args.mode == 'replay'
        cases = ['GA-dots'] if timing else list(CASES)
        seconds = 12 if timing else 4
        receipts = []
        with TemporaryDirectory(dir=out) as tmp:
            source = Path(tmp)/'config'
            steps = probe_config(src, source, cases, seconds, production_cases=['GA-dots'] if replay else [])
            for i in range(1 if timing or replay else 2):
                run = native_run(app, source, out/f'launch-{i+1}', [], args.rigs, seconds+5,
                                 'Very High', moving=True, authored_steps=steps, randomise=True)
                assert read(run/'sequenceConfig.json')['sequences'] == steps
                receipt = audit_phases(run, cases, 5)
                assert receipt['maxDistanceFromStartAtUninterruptedOnsetCm'] > .1
                receipts.append(receipt)
                if i == 0:
                    write(out/'world-audit.json', dict(audit_probe(run, density, cases=cases), cadence=receipt['cadence']))
        if not timing and not replay:
            assert receipts[0]['resolvedSeed'] != receipts[1]['resolvedSeed']
            if receipts[0]['order'] == receipts[1]['order']:
                raise ValueError('Independent seeds drew the same valid permutation; rerun the probe.')
        write(out/'phase-and-order-audit.json', receipts)
        if replay:
            subprocess.run([sys.executable, str(Path(__file__).with_name('run_native_replay_audit.py')),
                            '--app', str(app), '--recording', str(run), '--output', str(out/'replay'),
                            '--rigs', str(args.rigs), '--every-presentation'], check=True)


if __name__=='__main__':
    main()
