#!/usr/bin/env python3
"""Verify the playable Vincent dot schedules and compare their scenes with the historical reconstruction."""

import argparse
import csv
import tempfile
from collections import Counter
from pathlib import Path

from build_vincent_reconstruction import read_json, write_bundle
from locust_cue_assets import decode_glb, read_curve


DOT_COMPARISONS = [('dots', 'blank'), ('dots', 'GA'), ('dots', 'BI')]
LOCUST_COMPARISONS = [
    ('GA', 'GI'), ('BA', 'BI'), ('GA', 'BA'), ('GI', 'BI'), ('GI', 'BA'), ('BA', 'blank'), ('GA', 'blank')
]


def both_sides(comparisons):
    return {orientation for left, right in comparisons for orientation in ((left, right), (right, left))}


DOT_PAIRS = both_sides(DOT_COMPARISONS)
FULL_PAIRS = DOT_PAIRS | both_sides(LOCUST_COMPARISONS) | {('blank', 'blank')}
SCHEDULES = {'hour': (DOT_PAIRS, 10), 'under-hour': (DOT_PAIRS, 9),
             'single-pass': (DOT_PAIRS, 1), 'full-set': (FULL_PAIRS, 1)}


def check(ok, message):
    if not ok:
        raise ValueError(message)


def scene_file(pair):
    left, right = pair
    return f'Examples/Vincent/{left}-{right}.json'


def read_manifest(path):
    with path.open(newline='', encoding='utf-8-sig') as fp:
        return list(csv.DictReader(fp))


def verify_schedule(cfg, bundle, name, population):
    sequence = read_json(cfg/'Sequences/VincentDots'/f'{name}.json')
    manifest = read_manifest(bundle/'manifests'/f'{name}.csv')
    pairs, copies = SCHEDULES[name]
    steps = sequence['sequences']
    check(sequence.get('randomise') is True and sequence.get('randomSeedMode') == 'Random',
          f'{name}: the player must choose a fresh seed and shuffle on each start')
    check(sequence.get('loop') is False, f'{name}: sequence must stop after the authored rows')
    check(len(steps) == len(manifest) == len(pairs) * copies, f'{name}: wrong row count')
    check(len({step['title'] for step in steps}) == len(steps), f'{name}: ambiguous authored row titles')
    check(not {'order_seed', 'planned_start_s', 'trial', 'block'}.intersection(manifest[0]),
          f'{name}: the inventory must not claim a realized trial order, block or onset')
    counted_repeats = Counter()
    for index, (step, row) in enumerate(zip(steps, manifest)):
        left, right = pair = (row['left'], row['right'])
        ref = scene_file(pair)
        location = f'{name}, authored row {index}'
        check(not step.get('group'), f'{location}: each condition must shuffle independently')
        check(step['duration'] == 65 and step['sceneName'] == 'Choice',
              f'{location}: expected a 65-second Choice step')
        check(step['parameters']['configFile'] == row['config_file'] == ref,
              f'{location}: display does not match the inventory sides {left} / {right}')
        check(step['title'] == row['sequence_title'], f'{location}: inventory has the wrong title')
        check(int(row['authored_row']) == index, f'{location}: incorrect authored index')
        check(row['population_mode'] == population and
              tuple(int(row[key]) for key in ('prestimulus_s', 'stimulus_s', 'duration_s')) == (5, 60, 65),
              f'{location}: inventory has the wrong timing or population')
        counted_repeats[pair, int(row['repeat'])] += 1
    expected_repeats = Counter((pair, repeat) for pair in pairs for repeat in range(1, copies + 1))
    check(counted_repeats == expected_repeats, f'{name}: wrong conditions, repeats or side balance')


def track_curves(doc, data):
    clip, = doc['animations']
    check(clip['name'] == 'March', 'Field animation clip changed')
    curves = []
    for channel in clip['channels']:
        if channel['target']['path'] != 'translation':
            continue
        sampler = clip['samplers'][channel['sampler']]
        times = read_curve(doc, data, sampler['input'])
        xyz = read_curve(doc, data, sampler['output'])
        curves.append((xyz[0][2], sampler.get('interpolation', 'LINEAR'), times, xyz))
    return sorted(curves)


def verify_scenes(cfg, model_paths, source):
    baseline = read_json(source/'Examples/Vincent/blank-blank.json')
    phase_keys = {'enabled', 'durationSeconds', 'title'}
    background = {k:v for k,v in baseline.items() if k != 'title'}
    floor, = baseline['objects']
    for ref in (baseline['skyboxPath'], floor['modelPath']):
        check((cfg/ref).read_bytes() == (source/ref).read_bytes(), f'Modified sky or sand asset {ref}')
    anchor = read_json(source/'Examples/Vincent/GA-GI.json')['objects'][0]
    for pair in sorted(FULL_PAIRS):
        ref = scene_file(pair)
        scene = read_json(cfg/ref)
        check(set(scene).issubset({'title', 'description', 'comments', 'preStimulus', 'stimulus', 'postStimulus'}),
              f'{ref}: stray flat experiment settings outside the phases')
        post = scene.get('postStimulus') or {}
        check(not post.get('enabled', False), f'{ref}: unexpected poststimulus gap')
        pre = scene['preStimulus']
        stimulus = scene['stimulus']
        check(pre.get('enabled') is True and pre['durationSeconds'] == 5,
              f'{ref}: expected a five-second prestimulus')
        check(stimulus.get('enabled', True) is True and stimulus['durationSeconds'] == 60,
              f'{ref}: expected a 60-second stimulus')
        check({k:v for k,v in pre.items() if k not in phase_keys} == background,
              f'{ref}: prestimulus differs from the historical empty arena or initial walking pose')
        expected_arena = {**background, 'resetPositionOnStart':False, 'resetRotationOnStart':False}
        check({k:v for k,v in stimulus.items() if k not in phase_keys | {'objects'}} ==
              {k:v for k,v in expected_arena.items() if k != 'objects'},
              f'{ref}: stimulus arena or pose-continuity policy differs')
        objects = stimulus['objects']
        check([obj for obj in objects if not obj.get('lockAgentWithAnimalPosition')] == [floor],
              f'{ref}: incorrect sand floor or additional world object')
        fields = sorted((obj for obj in objects if obj.get('lockAgentWithAnimalPosition')),
                        key=lambda obj: obj['position']['x'])
        expected_fields = []
        for side, code in zip((-29.6,29.6), pair):
            if code != 'blank':
                expected_fields.append({**anchor, 'modelPath':model_paths[code],
                                        'position':{**anchor['position'],'x':side}})
        check(fields == expected_fields, f'{ref}: wrong side, code, focal anchor or movement settings')


def verify_models(cfg, model_paths, count, source, reference_design):
    check(set(model_paths) == {'GA','GI','BA','BI','dots'}, 'Expected four locust models and one dot model')
    for code in ('GA','GI','BA','BI'):
        check((cfg/model_paths[code]).read_bytes() == (source/reference_design['fieldModels'][code]).read_bytes(),
              f'{code}: historical GLB differs from Vincent reconstruction')
    greg, greg_data = decode_glb((cfg/model_paths['GA']).read_bytes())
    dots, dot_data = decode_glb((cfg/model_paths['dots']).read_bytes())
    check(dots['extras']['memberCount'] == greg['extras']['memberCount'] == count, 'Dot/locust count differs')
    check(dots['extras']['rows'] == greg['extras']['rows'], 'Dot/locust lattice locations differ')
    check(track_curves(greg, greg_data) == track_curves(dots, dot_data), 'Dot/locust animated translations differ')
    check(all(ch['target']['path']=='translation' for ch in dots['animations'][0]['channels']),
          'Unexpected dot animation channel')


def verify(bundle, reference=None, system=None):
    bundle = Path(bundle)
    cfg = bundle/'config'
    design = read_json(bundle/'design.json')
    mode, selected = design['population'], design['defaultSchedule']
    count = {'archive':48, 'thesis32':32}[mode]
    check(design['membersPerOccupiedBand'] == count, 'Density variant mislabeled')
    check((design['secondsPerPrestimulus'], design['secondsPerStimulus']) == (5, 60),
          'Design metadata gives incorrect phase durations')
    check(both_sides(design['comparisons']) == DOT_PAIRS and
          both_sides(design['fullSetComparisons']) == FULL_PAIRS,
          'Design metadata differs from the intended comparisons')
    for name, (pairs, copies) in SCHEDULES.items():
        verify_schedule(cfg, bundle, name, mode)
        check(design['scheduleDurationsSeconds'][name] == len(pairs) * copies * 65,
              f'{name}: design metadata gives the wrong total duration')
    check((cfg/'sequenceConfig.json').read_bytes() == (cfg/'Sequences/VincentDots'/f'{selected}.json').read_bytes(),
          'Active sequence differs from the selected schedule')
    check((bundle/'trial_manifest.csv').read_bytes() == (bundle/'manifests'/f'{selected}.csv').read_bytes(),
          'Active manifest differs from the selected schedule')
    with tempfile.TemporaryDirectory() as work:
        if reference is None:
            reference = Path(work)/'vincent'
            write_bundle(reference, 1601, mode, 'hour', None, 1)
        source = Path(reference)/'config'
        original = read_json(Path(reference)/'design.json')
        check(original['population'] == mode, 'Reference must have the same population mode')
        verify_scenes(cfg, design['fieldModels'], source)
        verify_models(cfg, design['fieldModels'], count, source, original)
    if system is not None:
        check((cfg/'system_config.json').read_bytes() == Path(system).read_bytes(), 'Apparatus file differs from source')
    print(f'{bundle}: {count} per band; randomized 60-, 54-, 6- and 21-row sequence inventories, '
          'left/right balance, native 5/60-second phases and historical arena verified')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('bundle', type=Path, nargs='+')
    parser.add_argument('--reference', type=Path, help='Compare with an existing Vincent reconstruction of the same density')
    parser.add_argument('--system', type=Path, help='Require an exact copy of this calibrated system JSON')
    arguments = parser.parse_args()
    for folder in arguments.bundle:
        verify(folder, arguments.reference, arguments.system)
