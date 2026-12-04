#!/usr/bin/env python3
"""Rebuild Vincent's constant-distance band series and the one-hour comparison."""

import argparse
import csv
import hashlib
import itertools
import json
import random
import shutil
import tempfile
from collections import Counter
from pathlib import Path

from build_locust_cue_pilot import ROOT, preview_system, scene, step, vec, write_json

ARCHIVE = ROOT / 'tests/fixtures/legacy-configs' if (ROOT / 'tests/fixtures/legacy-configs').is_dir() else ROOT / 'Assets/StreamingAssets/Archive'
STUDY = ARCHIVE / 'LegacyLocustInputs/archive'
BLANK_FILE = ARCHIVE / 'Legacy/bilateral_bandM_empty.json'
PREFIX = 'bilateral_bandH0_constant_distance_'
SCENES = 'Examples/Vincent'
ORDERS = 'Sequences/Vincent'
CODES = ('GA', 'GI', 'BA', 'BI')
PREFABS = dict(LocustBand='GA', InanimatedBand='GI', LocustBand_black='BA', InanimatedBand_black='BI')
BLANK = 'blank'
SOURCES = {'archive-b': STUDY / 'shuffle_leader_black_constant_distance_60_inanimated.json',
           'archive-c': STUDY / 'shuffle_leader_black_constant_distance_60_animated.json'}
FIELD_SETTINGS = dict(speed=2, mu=0, kappa=10000, numberOfInstances=32, gridType='Hexagonal',
                      spawnLengthX=43.2, spawnLengthZ=28.1, boundaryLengthX=43.2, boundaryLengthZ=28.1,
                      hexRadius=2.7, rotationAngle=0, visibleOffDuration=0, visibleOnDuration=.1,
                      flip=False, moveWithTransform=True, prioritizeNumbers=False)
TITLES = {'hour': 'One-hour bilateral comparison', 'archive-b': 'Archived series b, six repeats',
          'archive-c': 'Archived series c, seven repeats', 'thesis-c': 'Thesis series c, eight repeats'}


def read_json(path):
    return json.loads(path.read_bytes())


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def donors():
    """Derive anatomical left/right from the actual Unity bearings, not the filename."""
    result = {}
    for path in sorted(STUDY.glob(PREFIX + '*.json')):
        data = read_json(path)
        sides = {obj['position']['angle']: obj for obj in data['objects']}
        if set(sides) != {90, 270} or not data['closedLoopPosition'] or not data['closedLoopOrientation']:
            raise ValueError(f'Unexpected archived scene geometry in {path}')
        for obj in sides.values():
            if any(obj.get(key) != expected for key,expected in FIELD_SETTINGS.items()):
                raise ValueError(f'Archived band settings changed in {path}')
        pair = tuple(PREFABS[sides[angle]['type']] for angle in (270, 90))
        if pair in result:
            raise ValueError(f'Duplicate historical condition {pair}')
        result[pair] = (path, sides)
    if set(result) != set(itertools.product(CODES, repeat=2)):
        raise ValueError('The archive must contain the full four-by-four scene library')
    if any(v['numberOfInstances'] != 0 or not v['prioritizeNumbers'] for v in read_json(BLANK_FILE)['objects']):
        raise ValueError('Unexpected archived blank')
    return result


def archived_order(path, mapping, repeats, unique):
    rows = read_json(path)['sequences']
    pairs = []
    for i, row in enumerate(rows):
        ref = row['parameters']['configFile']
        if row['sceneName'] != 'Choice' or row['duration'] != 60:
            raise ValueError(f'Unexpected timing or scene in {path}, row {i+1}')
        if i % 2 == 0:
            if ref != BLANK_FILE.name:
                raise ValueError(f'Missing archived 60-second ISI in {path}, row {i+1}')
        else:
            pairs.append(mapping[ref])
    counts = Counter(pairs)
    if len(rows) != 2 * len(pairs) or len(counts) != unique or set(counts.values()) != {repeats}:
        raise ValueError(f'Archived repetitions differ in {path}')
    return pairs


def schedules(library, seed):
    mapping = {path.name: pair for pair, (path, _) in library.items()}
    b = archived_order(SOURCES['archive-b'], mapping, 6, 9)
    c = archived_order(SOURCES['archive-c'], mapping, 7, 8)
    extra = sorted(set(c))
    random.Random(seed).shuffle(extra)
    # Each half has all six mixed pairs both ways. Distribute the other six trials
    # across halves and keep the two one-sided controls in opposite halves.
    hetero = [(a, b) for a, b in itertools.permutations(CODES, 2)]
    rng = random.Random(seed)
    homo = [(c, c) for c in CODES]
    one_side = [('BA', BLANK), (BLANK, 'BA')]
    rng.shuffle(homo)
    rng.shuffle(one_side)
    hour = []
    for half in range(2):
        block = hetero + homo[2*half:2*half+2] + [one_side[half]]
        rng.shuffle(block)
        if hour and block[0] == hour[-1]:
            block[0], block[-1] = block[-1], block[0]
        hour.extend(block)
    return {'hour': hour, 'archive-b': b, 'archive-c': c, 'thesis-c': c + extra}


def write_system(dest, system, rig_count):
    if system is None:
        cfg = preview_system()
        cfg['configs'] = cfg['configs'][:rig_count]
        write_json(dest, cfg)
        return
    cfg = read_json(system)
    rigs = cfg.get('configs', [])
    walking = {'0','3','fictrac','hejjetrac','hejjétrac','hejjetrak'}
    if not 1 <= len(rigs) <= 16 or any(str(v.get('closedLoopMode','FicTrac')).casefold() not in walking for v in rigs):
        raise ValueError('Supply a walking-tracker system with one to sixteen configured rigs')
    shutil.copyfile(system, dest)


def band_scene(left, right, models, sides, cfgdir):
    """Build one focal-relative pair from the archived bearings, scale and apparatus."""
    from vincent_environment import apply_environment

    cfg = scene(f'Vincent · left {left} / right {right}', settle=True)
    cfg.update(closedLoopPosition=True, walkingPositionGain=1)
    for code, angle, sign in ((left, 270, -1), (right, 90, 1)):
        if code == BLANK:
            continue
        donor = sides[angle]
        if donor['position']['radius'] != 29.6:
            raise ValueError('Mismatch between the historical band and its generated placement')
        cfg['objects'].append(dict(modelPath=models[code], animationClip='March', animationSpeed=1,
            lockAgentWithAnimalPosition=True, position=vec(sign * donor['position']['radius'], 0, 0),
            rotation=vec(0, 0, 0), scale=donor['scale']))
    return apply_environment(cfg, cfgdir)


def write_bundle(out, seed, mode, selected, system, rig_count):
    from vincent_band_assets import write_field

    saved = donors()
    orders = schedules(saved, seed)
    cfgdir = out / 'config'
    cfgdir.mkdir(parents=True)
    write_system(cfgdir / 'system_config.json', system, rig_count)
    profiles = cfgdir / 'Systems/Vincent'
    profiles.mkdir(parents=True)
    for count in (1, 16):
        write_system(profiles / f'preview-{count}.json', None, count)
    sources = out / 'source_configs'
    sources.mkdir()
    originals = [path for path, _ in saved.values()] + list(SOURCES.values()) + [BLANK_FILE]
    for path in originals:
        shutil.copyfile(path, sources / path.name)
    write_json(sources / 'sha256.json', {p.name: sha(p) for p in originals})
    models = {c: str(write_field(cfgdir, c, mode)) for c in CODES}
    source_for = {}
    pairs = list(saved) + [('BA', BLANK), (BLANK, 'BA'), (BLANK, BLANK)]
    for left, right in pairs:
        if (left, right) == (BLANK, BLANK):
            source_path, sides = BLANK_FILE, {}
        else:
            source_path, sides = saved.get((left, right), saved['BA','BA'])
        source_for[left, right] = source_path.name
        if any(code != BLANK and PREFABS[sides[angle]['type']] != code
               for code, angle in ((left, 270), (right, 90))):
            raise ValueError('Mismatch between the historical band and its assigned phenotype')
        cfg = band_scene(left, right, models, sides, cfgdir)
        write_json(cfgdir / SCENES / f'{left}-{right}.json', cfg)
    for name, order in orders.items():
        seq, manifest = [], []
        for trial, (left,right) in enumerate(order, 1):
            title = f'Vincent {trial:02d} · L {left} · R {right}'
            ref = f'{SCENES}/{left}-{right}.json'
            seq.extend([step(f'ISI {trial:02d}', f'{SCENES}/blank-blank.json', 60, reload=(trial==1)), step(title, ref, 60)])
            origin = 'added BA/blank control' if BLANK in (left,right) else 'archived pair'
            manifest.append(dict(trial=trial,left=left,right=right,planned_start_s=120*trial-60,duration_s=60,
                sequence_title=title,config_file=ref,source_scene=source_for[left,right],origin=origin,
                population_mode=mode,sequence=name,order_seed=seed if name=='hour' or (name=='thesis-c' and trial>56) else ''))
        doc = dict(title=f'Vincent · {TITLES[name]} · {mode}',autoStart=False,loop=False,randomise=False,
                   randomSeedMode='Fixed',randomSeed=seed,sequences=seq)
        write_json(cfgdir / ORDERS / (name+'.json'), doc)
        index = out/'manifests'/(name+'.csv')
        index.parent.mkdir(exist_ok=True)
        with index.open('w',newline='',encoding='utf-8') as fp:
            writer=csv.DictWriter(fp,fieldnames=list(manifest[0]))
            writer.writeheader()
            writer.writerows(manifest)
        if selected==name:
            shutil.copyfile(cfgdir/ORDERS/(name+'.json'),cfgdir/'sequenceConfig.json')
            shutil.copyfile(index,out/'trial_manifest.csv')
    write_json(out/'design.json',dict(defaultSchedule=selected,seed=seed,population=mode,
        membersPerOccupiedBand=48 if mode=='archive' else 32,fieldModels=models,
        secondsPerStimulus=60,secondsPerPrecedingBlank=60,
        scheduleDurationsSeconds={name:120*len(rows) for name,rows in orders.items()},
        historicalCodeSnapshot='423392ed',sourceConfigHashes='source_configs/sha256.json'))
    shutil.copy2(ROOT/'tools/open_vincent_reconstruction.command', out/'Open Vincent reconstruction.command')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out',type=Path,default=ROOT/'.local/vincent-reconstruction')
    parser.add_argument('--seed',type=int,default=1601,help='Order of one-hour trials and of the reconstructed eighth series-c repeat')
    parser.add_argument('--population',choices=['archive','thesis32'],default='archive')
    parser.add_argument('--schedule',choices=TITLES,default='hour')
    apparatus=parser.add_mutually_exclusive_group()
    apparatus.add_argument('--system',type=Path,help='Copy a calibrated walking-system JSON verbatim into the output')
    apparatus.add_argument('--rig-count',type=int,choices=range(1,17),default=1,metavar='1..16')
    args=parser.parse_args()
    if not 0 <= args.seed < 2**31:
        parser.error('Use a nonnegative signed 32-bit seed')
    out=args.out.resolve()
    if out.exists():
        parser.error(f'Select a new output directory to preserve {out}')
    out.parent.mkdir(parents=True,exist_ok=True)
    try:
        with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
            stage=Path(tmp)/'bundle'
            write_bundle(stage,args.seed,args.population,args.schedule,args.system,args.rig_count)
            stage.rename(out)
    except (OSError,ValueError,ImportError) as exc:
        parser.exit(1,f'{exc}\n')
    print(f'{out} · {args.schedule} · {args.population}')


if __name__ == '__main__':
    main()
