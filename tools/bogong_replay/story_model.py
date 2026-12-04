#!/usr/bin/env python3
"""Build figure-ready data for the Bogong compass and motion model sequence."""

import argparse
import csv
import json
from math import asin, atan2, cos, degrees, hypot, radians, sin
from pathlib import Path


MODEL = Path('results/research-report/model')
REVIEW = Path('results/research-report/review/model')
ASSAY = Path('results/experiment-report/flapping-check')
CONDITIONS = [(90, 30), (-90, 30), (90, 0), (-90, 0)]
ILLUSTRATIVE_WEIGHT = .25


def records(root, path):
    with (root / path).open(newline='', encoding='utf-8-sig') as file:
        return list(csv.DictReader(file))


def one(rows, **fields):
    found = [row for row in rows if all(row.get(key) == str(value) for key, value in fields.items())]
    if len(found) != 1:
        raise ValueError(f'Expected one source row for {fields}, found {len(found)}')
    return found[0]


def numeric(row, *fields):
    return {field: float(row[field]) for field in fields}


def cue_vector(weight, relative_swarm_deg):
    """Use a forward-up heading diagram with positive angles to the right."""
    theta = radians(relative_swarm_deg)
    compass = [0., 1 - weight]
    swarm = [weight * sin(theta), weight * cos(theta)]
    combined = [a + b for a, b in zip(compass, swarm)]
    result = hypot(*combined)
    return dict(weight=weight, relative_swarm_deg=relative_swarm_deg, compass=compass, swarm=swarm,
                combined=combined, direction_deg=degrees(atan2(*combined)),
                unit_result=[x / result for x in combined] if result > 1e-12 else None)


def invert_projection(projection, concentration):
    """Map a nonnegative projection to a possible 90° cue weight."""
    if not 0 <= projection <= concentration:
        return None
    if projection == concentration:
        return 1.
    angle = asin(projection / concentration)
    x, y = sin(angle), cos(angle)
    return x / (x + y)


def empirical(root):
    cell_path = ASSAY / 'panel-by-filter.csv'
    calibration_path = MODEL / 'assay-calibration.csv'
    panels = records(root, cell_path)
    cells = []
    for side, flap in CONDITIONS:
        a = one(panels, min_straightness=0.0, side=side, flap=flap)
        cells.append(dict(side=side, flap_hz=flap, animals=int(a['n']), nights=int(a['nights']),
                          **numeric(a, 'mean_signed_deg', 'R', 'mean_swarm_projection')))
    calibrated = records(root, calibration_path)
    evidence = [{**numeric(row, 'estimate', 'lo95', 'hi95'), 'measure':row['measure'], 'units':row['units']}
                for row in calibrated]
    anchor = one(calibrated, measure='Drift and baseline adjusted')
    reference = numeric(anchor, 'reference_R', 'min_observed_panel_R', 'max_observed_panel_R')
    strict = one(evidence, measure='Drift adjusted, stronger MW halves')
    if strict['estimate'] >= 0:
        raise ValueError('The storyboard caption describing the stricter screen needs review')
    return dict(cells=cells, evidence=evidence, reference=reference, cue_source=str(cell_path),
                calibration_source=str(calibration_path),
                selection='No extra straightness cutoff for the four recreated panel means',
                limitations=['The positive and static treatments were run on disjoint nights.',
                             'The drift correction changes sign in a stricter Milky Way subset.',
                             'The matched-window outcome in degrees remains compatible with zero.',
                             'The programmed swarm is external to the focal, tethered moth.'])


def vector_demo(assay):
    anchor = one(assay['evidence'], measure='Drift and baseline adjusted')
    concentration = assay['reference']['reference_R']
    nominal = invert_projection(anchor['estimate'], concentration)
    if not nominal:
        raise ValueError('Conditional cue-weight diagram requires a positive supported anchor')
    bound = [invert_projection(anchor[key], concentration) for key in ('lo95', 'hi95')]
    sensitivity = [invert_projection(anchor['estimate'], assay['reference'][key])
                   for key in ('max_observed_panel_R', 'min_observed_panel_R')]
    curve = []
    for index in range(101):
        w = index / 100
        z = cue_vector(w, 90)
        y = z['unit_result'][0]
        curve.append(dict(weight=w, shift_deg=z['direction_deg'], projection=y*concentration,
                          projection_low_dispersion=y*assay['reference']['max_observed_panel_R'],
                          projection_high_dispersion=y*assay['reference']['min_observed_panel_R']))
    return dict(coordinates='x is rightward, y is forward along the moth’s Milky Way bearing; positive angle is rightward',
                equation='unit((1−w)·compass + w·prescribed_swarm)',
                reduction_at_right_angle='angle = atan2(w, 1−w); projected group mean = R × sin(angle)',
                forward_compass_deg=0, conditional_weight=nominal, conditional_weight_interval=bound,
                weight_at_observed_dispersion_extremes=sensitivity,
                calibrated_shift_deg=cue_vector(nominal, 90)['direction_deg'],
                examples=[dict(key=key, **cue_vector(w, side)) for key,w,side in
                          [('compass_only',0,90),('conditional_right',nominal,90),('conditional_left',nominal,-90),
                           ('equal_weights',.5,90),('swarm_only',1.,90)]],
                curve=curve, assumptions=['Both input directions have unit length before weighting.',
                    'The diagram uses perpendicular inputs, an unchanged compass bearing at w=0, and fixed angular dispersion.',
                    'The positive branch uses one adjusted projection estimate. The confidence interval converts only that estimate’s interval at fixed R.',
                    'Null coupling remains a live explanation across analyses. No field coupling value is fitted.'])


def simulation(root):
    summary_path = MODEL / 'scenario-summary.csv'
    within_path = MODEL / 'within-night.csv'
    across_path = MODEL / 'across-nights.csv'
    summary = records(root, summary_path)
    series = records(root, within_path)
    across = records(root, across_path)
    selections = [('No directional seed', 0., 'No compass, no copying'),
                  ('No directional seed', .7, 'No compass, strong copying'),
                  ('Weak compass', 0., 'Weak compass, no copying'),
                  ('Weak compass', .25, 'Weak compass, some copying')]
    cases = []
    for scenario, w, label in selections:
        a = one(summary, scenario=scenario, social_weight=w)
        trace = sorted((row for row in series if row['scenario'] == scenario and float(row['social_weight']) == w),
                       key=lambda row: int(row['step']))
        if [int(row['step']) for row in trace] != list(range(1, 49)):
            raise ValueError(f'Incomplete model update sequence for {scenario!r}, {w}')
        cases.append(dict(scenario=scenario, weight=w, label=label, groups=int(a['simulated_groups']),
                          animals_per_group=int(a['units_per_group']),
                          summary=numeric(a, 'mean_polarization', 'mean_goalward_progress', 'median_absolute_route_error_deg'),
                          updates=[dict(step=int(row['step']), **numeric(row, 'mean_polarization', 'mean_goalward_progress')) for row in trace]))
    routes = []
    for scenario in ('Independent night error', 'Persistent shared error'):
        rows = [r for r in across if r['scenario'] == scenario and float(r['social_weight']) == ILLUSTRATIVE_WEIGHT]
        if sorted(int(r['nights']) for r in rows) != list(range(1, 9)):
            raise ValueError(f'Incomplete model night sequence for {scenario!r}')
        routes.append(dict(scenario=scenario, weight=ILLUSTRATIVE_WEIGHT,
                           nights=[dict(night=int(r['nights']), **numeric(r, 'median_absolute_route_error_deg', 'route_error_p10', 'route_error_p90'))
                                   for r in sorted(rows, key=lambda row: int(row['nights']))]))
    return (dict(cases=cases, sources=[str(summary_path), str(within_path)],
                 metrics={'mean_polarization':'How closely headings line up, regardless of direction',
                          'mean_goalward_progress':'Mean heading component along a stipulated correct direction'},
                 assumptions=['The model uses groups of 64 agents on a fixed eight-neighbour ring.',
                              'No directional seed means the model supplies no preferred destination direction.',
                              'The weak compass is an assumed noisy but unbiased cue with expected projection 0.10.',
                              'Weights are hypothetical, and updates have no conversion to seconds.']),
            dict(cases=routes, source=str(across_path),
                 dispersion='p10 and p90 span the middle 80% of simulated route errors, not empirical confidence limits',
                 assumptions=['Every night covers the same abstract duration and travel scale.',
                              'Moderate compass accuracy and 25° night-error dispersion are assumed.',
                              'One model redraws the shared compass error each night. The other retains the same error.',
                              'Total displacement sums heading vectors. A persistent directional error does not add another turn at each update.']))


def alternative(root):
    moment_path = REVIEW / 'matched-moment-counterexample.csv'
    route_path = REVIEW / 'across-night-counterexample.csv'
    pulse_path = REVIEW / 'seed-pulse.csv'
    rows = records(root, moment_path)
    route_rows = records(root, route_path)
    preferred = ('Reciprocal model', 'Shared cue, new each night', 'Shared cue, persistent component')
    models = []
    for label in preferred:
        a = one(rows, model=label)
        models.append(dict(model=label, groups=int(a['groups']), **numeric(a, 'goalward_progress', 'rms_polarization',
                          'lag1_real_cross_moment', 'route_error_n8'),
                          nights=[dict(night=int(r['nights']), **numeric(r, 'median_abs_route_error_deg'))
                                  for r in route_rows if r['model'] == label]))
    pulses = records(root, pulse_path)
    return dict(models=models, sources=[str(moment_path), str(route_path), str(pulse_path)],
                pulse=[dict(weight=float(a['social_weight']), lag=int(a['lag']), observer_class=a['observer_class'],
                            **numeric(a, 'mean_signed_projection', 'lo', 'hi')) for a in pulses],
                limitation='A fitted shared-cue null can reproduce the model heading moments and nearly match its eight-night route error.',
                discriminating_test='Randomize one demonstrator’s turn direction with the receiver’s sky and panorama fixed. Test a signed response in visible neighbours against hidden and motion-matched non-moth controls.')


def build(root):
    assay = empirical(root)
    vectors = vector_demo(assay)
    within, across = simulation(root)
    control = alternative(root)
    return dict(schema_version=1,
                sequence=[
                    dict(key='assay', title='The cue conflict',
                         point='Keep the moth’s own Milky Way heading at zero and rotate the programmed swarm 90° to either side.'),
                    dict(key='vector_demo', title='A possible compromise heading',
                         point='Combine a stronger forward compass contribution with a weaker perpendicular motion contribution.'),
                    dict(key='within_night', title='Agreement does not supply a destination',
                         point='In this model, copying can increase group alignment even when average movement toward the target stays near zero.'),
                    dict(key='across_nights', title='Shared errors can persist',
                         point='Independent compass errors can cancel across nights. A shared bias can keep producing cross-track movement.'),
                    dict(key='counterexample', title='What would distinguish copying',
                         point='The same route-level statistics can arise from common visual information. Perturb one visible neighbour without changing the receiver’s cues.')],
                assay=assay, vector_demo=vectors, within_night=within, across_nights=across, counterexample=control,
                conclusion='The assay is compatible with a transient response to swarm-like motion. It does not measure copying, natural cue access, or improvement in wild migratory routes.')


def render_preview(data, output):
    import matplotlib
    matplotlib.use('Agg')
    import matplotlib.pyplot as plt
    from matplotlib.patches import FancyArrowPatch

    ink, compass_color, swarm_color, result_color = '#173631', '#52658e', '#b35440', '#087d74'
    fig, axes = plt.subplots(1,3,figsize=(11.8,4.0),layout='constrained')
    fig.suptitle('A heading compromise can change alignment without revealing a destination',fontweight='bold',fontsize=15,color=ink)
    a,b,c = axes
    vector = next(v for v in data['vector_demo']['examples'] if v['key'] == 'conditional_right')
    for end, color, label in [(vector['compass'],compass_color,'Compass'),(vector['swarm'],swarm_color,'Swarm'),
                               (vector['combined'],result_color,f"Combined · {vector['direction_deg']:.0f}°")]:
        a.add_patch(FancyArrowPatch((0,0),end,arrowstyle='-|>',mutation_scale=14,color=color,lw=2.2,label=label))
    a.axhline(0,color='#c8d6d1',lw=.8); a.axvline(0,color='#c8d6d1',lw=.8)
    a.set(xlim=(-.12,.87),ylim=(-.11,1.),aspect='equal',title='A · 90° cue illustration',xlabel='Rightward component',ylabel='Forward component',xticks=[0,.25,.5,.75])
    a.legend(frameon=False,loc='upper right',fontsize=7.5)
    cases = data['within_night']['cases']; marks=['o','s','o','s']
    for i,case in enumerate(cases):
        o=case['summary']; color=compass_color if case['scenario'].startswith('No') else result_color
        b.scatter(o['mean_polarization'],o['mean_goalward_progress'],color=color,s=49,marker=marks[i],label=case['label'])
    b.axhline(0,color='#98aba4',lw=.9); b.set(xlim=(0,.62),ylim=(-.015,.15),title='B · Simulated alignment vs progress',xlabel='Group alignment',ylabel='Goalward projection')
    b.legend(frameon=False,loc='upper right',fontsize=6.9)
    for i,case in enumerate(data['across_nights']['cases']):
        x=case['nights']; color=compass_color if i==0 else swarm_color
        c.plot([p['night'] for p in x],[p['median_absolute_route_error_deg'] for p in x],color=color,lw=2,marker='o',ms=3,label=case['scenario'])
    c.set(title='C · Simulated route errors',xlabel='Model nights',ylabel='Median route error (°)',xticks=[1,2,4,6,8]);c.legend(frameon=False,fontsize=7)
    for ax in axes:
        ax.spines[['top','right']].set_visible(False); ax.tick_params(labelsize=8,colors=ink)
        ax.grid(axis='y',color='#e4ede8',lw=.7);ax.set_axisbelow(True)
    for suffix in ('.png','.svg'):
        fig.savefig(output.with_suffix(suffix),dpi=180,facecolor='white')
    plt.close(fig)


def main():
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--study', type=Path, required=True, help='Private study directory holding the existing results tree')
    cli.add_argument('--out', type=Path, required=True, help='Output JSON in the ignored visualization directory')
    cli.add_argument('--preview', action='store_true', help='Write a three-panel PNG and SVG next to the JSON')
    args = cli.parse_args()
    data = build(args.study)
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(json.dumps(data, ensure_ascii=False, indent=2, allow_nan=False)+'\n', encoding='utf-8')
    if args.preview:
        render_preview(data, args.out)


if __name__ == '__main__':
    main()
