#!/usr/bin/env python3
"""Plot the shared stimulus frame cadence from a 16-rig Vincent recording."""

import argparse
from collections import Counter
import csv
import json
from pathlib import Path

import matplotlib
matplotlib.use('Agg')
import matplotlib.pyplot as plt
import numpy as np


def load(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))


def summarize(source, case, presentation_id):
    journal = source / 'presentations.jsonl'
    if not journal.is_file():
        matches = list(source.glob('launch-1/RunData/*/presentations.jsonl'))
        if len(matches) != 1:
            raise ValueError('Supply a recording directory or a timing-check directory with one launch-1 run.')
        journal, = matches
    run = journal.parent
    presentations = [json.loads(line) for line in journal.read_text(encoding='utf-8-sig').splitlines() if line.strip()]
    stimuli = [(entry['id'], Path(entry['parameters']['configFile'].replace('\\', '/')).stem)
               for entry in presentations if entry['phase'] == 'stimulus']
    matches = [(key, title) for key, title in stimuli
               if (presentation_id is None or presentation_id == key) and (case is None or case == title)]
    if len(matches) != 1:
        raise ValueError(f'Expected one stimulus, found {len(matches)}. Select --case or --presentation-id from {journal}.')
    key, case = matches[0]
    system = load(run / 'system_config.json')
    rigs = {rig['vrId']: [] for rig in system['configs']}
    if len(rigs) != 16:
        raise ValueError(f'Expected 16 configured rigs, found {len(rigs)}.')
    for path in sorted(run.glob('*.csv')):
        with path.open(encoding='utf-8-sig', newline='') as stream:
            rows = csv.DictReader(stream)
            if not {'VR', 'unityFrame', 'presentationId', 'monotonicTime', 'GameObjectPosX', 'GameObjectPosZ'}.issubset(rows.fieldnames or []):
                continue
            for row in rows:
                if row['presentationId'] == key and row['VR']:
                    rigs[row['VR']].append((int(row['unityFrame']), float(row['monotonicTime']),
                                            float(row['GameObjectPosX']), float(row['GameObjectPosZ'])))
    first_rig = next(iter(rigs))
    reference = np.array(rigs[first_rig])
    if len(reference) < 2 or not np.all(np.diff(reference[:, 0]) > 0):
        raise ValueError(f'Missing or out-of-order frames for {first_rig}.')
    paths = {}
    for rig, samples in rigs.items():
        data = np.array(samples)
        if len(data) != len(reference) or not np.array_equal(data[:, 0], reference[:, 0]):
            raise ValueError(f'{rig} frame IDs differ from {first_rig}.')
        if not np.all(np.isfinite(data)) or not np.all(np.diff(data[:, 1]) > 0):
            raise ValueError(f'Invalid positions or frame times for {rig}.')
        positions = data[:, 2:]
        paths[rig] = dict(firstToLastCm=float(np.linalg.norm(positions[-1] - positions[0])),
                          pathCm=float(np.linalg.norm(np.diff(positions, axis=0), axis=1).sum()))
    times = reference[:, 1] - reference[0, 1]
    complete = int(times[-1])
    if complete < 1:
        raise ValueError('A complete second of stimulus frames is required.')
    counts, _ = np.histogram(times[times < complete], bins=np.arange(complete + 1))
    quantiles = np.percentile(np.diff(times) * 1000, [0, 50, 90, 95, 99, 100])
    return dict(player=load(run / 'replay_contract.json')['player'], stimulus=case, presentationId=key,
                rigs=len(rigs), referenceRig=first_rig, renderedFrames=len(times), spanSeconds=float(times[-1]),
                meanHz=(len(times) - 1) / float(times[-1]), perCompleteSecondCounts=counts.tolist(),
                intervalMs=dict(zip(('min', 'p50', 'p90', 'p95', 'p99', 'max'), quantiles.tolist())),
                rigPaths=paths, targetFrameRate=system.get('targetFrameRate'), vSyncCount=system.get('vSyncCount'))


def draw(summary, output, condition):
    counts = summary['perCompleteSecondCounts']
    freq = Counter(counts)
    color = '#247982'
    fig, (distribution, timeline) = plt.subplots(1, 2, figsize=(8.6, 4),
                                                  width_ratios=[1, 1.8], layout='constrained')
    if len(freq) > 1:
        body, = distribution.violinplot(counts, positions=[0], widths=.65, showextrema=False)['bodies']
        body.set(facecolor=color, edgecolor=color, alpha=.19)
    spacing = min(.065, .60 / max(freq.values()))
    for count, repeats in sorted(freq.items()):
        offsets = (np.arange(repeats) - (repeats - 1) / 2) * spacing
        distribution.scatter(offsets, [count] * repeats, s=22, color=color, edgecolor='white', linewidth=.5, zorder=3)
    rate = summary['meanHz']
    distribution.hlines(rate, -.35, .35, color='#953f2b', linewidth=2, label=f'{rate:.1f} Hz overall')
    distribution.set(xticks=[], xlim=(-.48, .48), xlabel='Complete stimulus seconds', ylabel='Recorded frames per second')
    distribution.legend(frameon=False, loc='upper left', fontsize=9)
    timeline.plot(np.arange(1, len(counts) + 1), counts, '.-', color=color)
    timeline.set(xlabel='Second of stimulus', ylabel='Recorded frames per second')
    timeline.xaxis.get_major_locator().set_params(integer=True)
    target = summary['targetFrameRate']
    for axis in (distribution, timeline):
        axis.spines[['right', 'top']].set_visible(False)
        axis.grid(axis='y', color='#d9dbd5', linewidth=.6)
        axis.set_axisbelow(True)
    distribution.margins(y=.25)
    if target is not None and target > 0:
        timeline.axhline(target, color='#606b64', ls='--', lw=1, label=f'{target:g} Hz target')
        timeline.legend(loc='upper right', frameon=False, fontsize=9)
    timeline.set_ylim(bottom=0)
    fig.suptitle(f"16-rig Vincent cadence during {summary['stimulus'].replace('-', ' versus ')}", fontweight='bold')
    subtitle = f"{summary['renderedFrames']} recorded stimulus frames · {len(counts)} complete seconds"
    timeline.set_title((condition + ' · ' if condition else '') + subtitle, fontsize=9)
    fig.savefig(output, dpi=180)
    plt.close(fig)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('run', type=Path, help='Timestamped recording or verify_vincent_dot_player.py timing output')
    select = parser.add_mutually_exclusive_group()
    select.add_argument('--case', help='Unique directional comparison (default GA-dots)')
    select.add_argument('--presentation-id', help='Recorded stimulus ID, for a repeated comparison')
    parser.add_argument('--condition', help='Optional factual label for the run, e.g. isolated player')
    parser.add_argument('--out', required=True, type=Path, help='Fresh directory for the PNG and JSON')
    args = parser.parse_args()
    try:
        summary = summarize(args.run, None if args.presentation_id else args.case or 'GA-dots', args.presentation_id)
        args.out.mkdir(parents=True, exist_ok=False)
        draw(summary, args.out / 'cadence-16rig.png', args.condition)
        if args.condition:
            summary['runCondition'] = args.condition
        (args.out / 'cadence-16rig.json').write_text(json.dumps(summary, indent=2) + '\n', encoding='utf-8')
    except (OSError, KeyError, ValueError) as error:
        parser.exit(1, f'{error}\n')
    print(f"{summary['meanHz']:.4f} Hz across {summary['renderedFrames']} recorded stimulus frames. {args.out}")


if __name__ == '__main__':
    main()
