#!/usr/bin/env python3
"""Audit the generated schedules, stimuli and reference copies against the archived inputs."""

import argparse
import csv
import itertools
from collections import Counter
from pathlib import Path

from build_vincent_reconstruction import BLANK_FILE, CODES, ORDERS, PREFABS, SCENES, SOURCES, donors, read_json, sha
from locust_cue_assets import decode_glb


def verify(bundle):
    cfg = bundle/'config'
    meta = read_json(bundle/'design.json')
    archived = donors()
    model_by_code = meta['fieldModels']
    count = meta['membersPerOccupiedBand']
    assert count == {'archive':48, 'thesis32':32}[meta['population']]
    for code, filename in model_by_code.items():
        gl, _ = decode_glb((cfg/filename).read_bytes())
        ex = gl['extras']
        assert ex['code'] == code and ex['memberCount'] == count
        assert sum(len(row['slots']) for row in ex['rows']) == count
        clip, = gl['animations']
        assert clip['name'] == 'March'
        targets = Counter(c['target']['path'] for c in clip['channels'])
        assert targets['translation'] == 6 and bool(targets['weights']) == code.endswith('A')
    sources = bundle/'source_configs'
    for name, digest in read_json(sources/'sha256.json').items():
        assert sha(sources/name) == digest
    pair_for_file = {path.name: pair for pair,(path,_) in archived.items()}
    for pair,(path,sides) in archived.items():
        assert sha(sources/path.name) == sha(path)
        assert pair == tuple(PREFABS[sides[angle]['type']] for angle in (270,90))
    names = ('hour','archive-b','archive-c','thesis-c')
    manifests = {}
    for name,n in zip(names,(30,54,56,64)):
        steps = read_json(cfg/ORDERS/(name+'.json'))['sequences']
        with (bundle/'manifests'/(name+'.csv')).open() as fp:
            manifest = list(csv.DictReader(fp))
        pairs = [(r['left'],r['right']) for r in manifest]
        manifests[name] = pairs
        assert len(steps) == n*2 and len(manifest) == n
        for i,row in enumerate(manifest):
            isi, trial = steps[2*i:2*i+2]
            assert all(s['duration'] == 60 and s['sceneName']=='Choice' for s in (isi,trial))
            assert isi['parameters']['configFile'] == SCENES+'/blank-blank.json'
            assert trial['parameters']['configFile'] == row['config_file'] and trial['title']==row['sequence_title']
            assert int(row['planned_start_s']) == 120*i+60
        if name in SOURCES:
            assert sha(sources/SOURCES[name].name) == sha(SOURCES[name])
            original = [row['parameters']['configFile'] for row in read_json(SOURCES[name])['sequences']]
            assert original[::2] == [BLANK_FILE.name]*n
            assert pairs == [pair_for_file[ref] for ref in original[1::2]]
    pair_counts = Counter(manifests['hour'])
    assert pair_counts == {**{(a,b):2 if a!=b else 1 for a,b in itertools.product(CODES, repeat=2)},
                           ('BA','blank'):1,('blank','BA'):1}
    assert manifests['thesis-c'][:56] == manifests['archive-c']
    assert set(Counter(manifests['thesis-c']).values()) == {8}
    baseline = read_json(cfg/SCENES/'blank-blank.json')
    for a,b in [*pair_counts,('blank','blank')]:
        actual = read_json(cfg/SCENES/f'{a}-{b}.json')
        assert actual['closedLoopPosition'] and actual['closedLoopOrientation']
        assert actual['resetPositionOnStart'] and actual['resetRotationOnStart']
        assert all(actual[k]==v for k,v in baseline.items() if k not in ('objects','title'))
        assert (cfg/actual['skyboxPath']).is_file()
        fields = [o for o in actual['objects'] if o.get('lockAgentWithAnimalPosition')]
        assert [o for o in actual['objects'] if not o.get('lockAgentWithAnimalPosition')] == baseline['objects']
        assert len(fields) == (a!='blank')+(b!='blank')
        assert [(o['position']['x'],o['modelPath'],o['animationClip']) for o in fields] == [
            (x,model_by_code[code],'March') for code,x in ((a,-29.6),(b,29.6)) if code!='blank']
    assert (cfg/'sequenceConfig.json').read_bytes() == (cfg/ORDERS/(meta['defaultSchedule']+'.json')).read_bytes()
    print(f'{bundle}: {count} per band, 19 scenes, four schedules and historical left/right order verified')


if __name__ == '__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('bundle',type=Path,nargs='+')
    for folder in parser.parse_args().bundle:
        verify(folder)
