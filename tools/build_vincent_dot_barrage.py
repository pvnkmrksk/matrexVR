#!/usr/bin/env python3
"""Build a native randomized MATREX sequence for Vincent's marching bands and matched dots."""

import argparse
import csv
import shutil
import tempfile
from pathlib import Path

from build_locust_cue_pilot import ROOT, step, write_json
from build_vincent_reconstruction import BLANK, CODES, SCENES, band_scene, donors, write_system
from vincent_band_assets import write_field
from vincent_dot_assets import write_dots

DOTS = 'dots'
COMPARISONS = ((DOTS, BLANK), (DOTS, 'GA'), (DOTS, 'BI'))
LOCUST_COMPARISONS = (('GA', 'GI'), ('BA', 'BI'), ('GA', 'BA'), ('GI', 'BI'),
                      ('GI', 'BA'), ('BA', BLANK), ('GA', BLANK))
FULL_COMPARISONS = LOCUST_COMPARISONS + COMPARISONS + ((BLANK, BLANK),)
ORDERS = 'Sequences/VincentDots'
PRESTIMULUS_SECONDS = 5
STIMULUS_SECONDS = 60
TRIAL_SECONDS = PRESTIMULUS_SECONDS + STIMULUS_SECONDS
SCHEDULES = {
    'hour': (COMPARISONS, 10),  # Historical filename for the ten-repeat session.
    'under-hour': (COMPARISONS, 9),
    'single-pass': (COMPARISONS, 1),
    'full-set': (FULL_COMPARISONS, 1),
}
LAUNCHER = 'Open Vincent dot barrage.command'


def orientations(comparisons):
    for left, right in comparisons:
        yield left, right
        if left != right:
            yield right, left


def write_schedule(out, name, comparisons, repeats, mode, selected):
    steps = []
    inventory = []
    for repeat in range(1, repeats + 1):
        for left, right in orientations(comparisons):
            title = f'Dot barrage · L {left} / R {right} · repeat {repeat:02d}'
            ref = f'{SCENES}/{left}-{right}.json'
            # The player loads Choice on startup, regardless of which authored row runs first.
            steps.append(step(title, ref, TRIAL_SECONDS, reload=False))
            inventory.append(dict(authored_row=len(steps) - 1, repeat=repeat, left=left, right=right,
                                  sequence_title=title, config_file=ref, prestimulus_s=PRESTIMULUS_SECONDS,
                                  stimulus_s=STIMULUS_SECONDS, duration_s=TRIAL_SECONDS, population_mode=mode))
    sequence = out/'config'/ORDERS/f'{name}.json'
    total_seconds = len(steps) * TRIAL_SECONDS
    minutes, seconds = divmod(total_seconds, 60)
    elapsed = f'{minutes} min {seconds} s' if seconds else f'{minutes} min'
    write_json(sequence, dict(title=f'Vincent dot barrage · {len(steps)} trials · {elapsed} · {mode}', autoStart=False, loop=False,
                              randomise=True, randomSeedMode='Random', sequences=steps))
    manifest = out/'manifests'/f'{name}.csv'
    manifest.parent.mkdir(exist_ok=True)
    with manifest.open('w', newline='', encoding='utf-8') as fp:
        writer = csv.DictWriter(fp, fieldnames=list(inventory[0]))
        writer.writeheader()
        writer.writerows(inventory)
    if name == selected:
        shutil.copyfile(sequence, out/'config/sequenceConfig.json')
        shutil.copyfile(manifest, out/'trial_manifest.csv')
    return total_seconds


def write_bundle(out, mode, selected, system, rig_count):
    cfgdir = out/'config'
    cfgdir.mkdir(parents=True)
    write_system(cfgdir/'system_config.json', system, rig_count)
    profiles = cfgdir/'Systems/Vincent'
    profiles.mkdir(parents=True)
    for count in (1, 16):
        write_system(profiles/f'preview-{count}.json', None, count)

    saved = donors()
    models = {code: str(write_field(cfgdir, code, mode)) for code in CODES}
    models[DOTS] = str(write_dots(cfgdir, mode))
    geometry = saved['GA', 'GA'][1]
    blank = band_scene(BLANK, BLANK, models, geometry, cfgdir)
    pre = dict(blank, title='Vincent · empty arena', enabled=True, durationSeconds=PRESTIMULUS_SECONDS)
    for left, right in orientations(FULL_COMPARISONS):
        sides = saved.get((left, right), saved['GA', 'GA'])[1]
        stim = band_scene(left, right, models, sides, cfgdir)
        # Keep displacement and heading accumulated during the empty phase at band onset.
        stim.update(enabled=True, durationSeconds=STIMULUS_SECONDS,
                    resetPositionOnStart=False, resetRotationOnStart=False)
        write_json(cfgdir/SCENES/f'{left}-{right}.json', dict(title=stim['title'], preStimulus=pre, stimulus=stim))

    durations = {name: write_schedule(out, name, comparisons, repeats, mode, selected)
                 for name, (comparisons, repeats) in SCHEDULES.items()}
    write_json(out/'design.json', dict(defaultSchedule=selected, population=mode,
        membersPerOccupiedBand=48 if mode == 'archive' else 32, fieldModels=models,
        comparisons=COMPARISONS, fullSetComparisons=FULL_COMPARISONS, hourlyRepeatsPerOrientation=SCHEDULES['hour'][1],
        secondsPerPrestimulus=PRESTIMULUS_SECONDS, secondsPerStimulus=STIMULUS_SECONDS,
        scheduleDurationsSeconds=durations, historicalCodeSnapshot='423392ed'))
    launcher = out/LAUNCHER
    shutil.copyfile(ROOT/'tools/open_vincent_dot_barrage.command', launcher)
    launcher.chmod(0o755)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out', type=Path, default=ROOT/'.local/vincent-dots-65s', help='New output directory')
    parser.add_argument('--population', choices=['archive', 'thesis32'], default='archive')
    parser.add_argument('--schedule', choices=SCHEDULES, default='hour',
                        help='hour: 65 min; under-hour: 58 min 30 s; single-pass: 6 min 30 s; full-set: 22 min 45 s')
    group = parser.add_mutually_exclusive_group()
    group.add_argument('--rig-count', type=int, choices=range(1, 17), default=1, metavar='1..16')
    group.add_argument('--system', type=Path, help='Use a byte-for-byte copy of a calibrated walking system')
    args = parser.parse_args()
    out = args.out.resolve()
    if out.exists():
        parser.error('Choose an unused output path')
    out.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=out.parent) as tmp:
        stage = Path(tmp)/'bundle'
        write_bundle(stage, args.population, args.schedule, args.system, args.rig_count)
        stage.rename(out)
    print(f'{out} · {args.schedule} · {args.population} · random order at run start')


if __name__ == '__main__':
    main()
