"""Prepare the publication figures and their source values for the private presentation."""
import argparse
import csv
import json
import importlib.util
import numpy as np
import pandas as pd
from pathlib import Path
import subprocess

from PIL import Image, ImageOps

PHOTOS = {
    'moth': 'https://upload.wikimedia.org/wikipedia/commons/f/fb/CSIRO_ScienceImage_2_Agrotis_infusa_the_Bogong_Moth.jpg',
    'aggregation': 'https://upload.wikimedia.org/wikipedia/commons/3/3a/CSIRO_ScienceImage_6_Migrating_Bogong_Moths.jpg',
}
PANELS = [
    ('PerpendicularSwarm_90', '03a10a5913', 'Right', 'Flapping'),
    ('PerpendicularSwarm_neg90', 'ae0e3d5bd0', 'Left', 'Flapping'),
    ('PerpendicularSwarm_90_noflap', 'df5d2b3702', 'Right', 'Static'),
    ('PerpendicularSwarm_neg90_noflap', '450fd39ccf', 'Left', 'Static'),
]


def read(path):
    with path.open() as stream:
        return list(csv.DictReader(stream))


def prepare(visual):
    work = visual / 'cinema/work'
    work.mkdir(parents=True, exist_ok=True)
    for name, url in PHOTOS.items():
        original = work / (name + '.jpg')
        if not original.exists():
            subprocess.run(['curl', '-LfsS', '--retry', '2', '-o', str(original), url], check=True)
        with Image.open(original) as photo:
            target = ImageOps.fit(photo.convert('RGB'), (1170, 1440), centering=(.5, .52)) if name == 'moth' else ImageOps.fit(photo.convert('RGB'), (1344, 1440), centering=(.64, .5))
            target.save(work / (name + '-crop.jpg'), quality=93)
    results = visual.parent / 'results'
    study = results / 'experiment-report'
    research = results / 'research-report'
    individual = read(study / 'four-panel-animal-headings.csv')
    estimates = {r['folder']: r for r in read(study / 'four-panel-reproduction.csv')}
    events = {r['configuration_id']: r for r in read(study / 'whole-trial/individual/moth-counts-and-holding.csv')}
    groups = []
    for folder, config, side, wing in PANELS:
        row = estimates[folder]
        angles = [float(r['angle_deg']) for r in individual if r['folder'] == folder]
        assert len(angles) == int(row['n'])
        groups.append(dict(side=side, wing=wing, angles=angles, mean=float(row['mean_deg']), n=len(angles),
                           reportedMean=float(row['screenshot_mean_deg']), reportedN=int(row['screenshot_n']),
                           event=events[config], config=config))
    cross = read(research / 'cycles/cycle-contrasts.csv')
    cycle = sorted([r for r in cross if r['side']=='Both sides' and r['measure']=='final_gain_deg' and r['cohort_rule']=='Same moths all five cycles' and r['comparison']=='Same cycle'],key=lambda x:int(x['cycle']))
    assert len(cycle)==5
    info = dict(groups=groups, calendar=read(research / 'archive/recording-family-counts.csv'),
                config=read(visual / 'figures/verified-configurations.csv'),
                stellar=read(study / 'stellar-controls.csv'), stellarPoints=[r for r in read(study / 'stellar-individuals.csv') if r['scope']=='Rendered sky geometry 2'], cycle=cycle,
                contrasts=read(research / 'model/assay-calibration.csv'),
                nights=read(research / 'model/across-nights.csv'),
                trends=read(research / 'cycles/same-moth-trends.csv'))
    # Reconstruct the broad identified-moth sky cohort and reconcile it to the published analysis.
    blocks = pd.read_csv(study/'presentations.csv.gz',low_memory=False,usecols=['flight_pass','filter_animal_id','star_control','screen_R','heading_north_deg'])
    sky = blocks[blocks.flight_pass & blocks.star_control & blocks.screen_R.ge(0)].dropna(subset=['filter_animal_id','heading_north_deg'])
    vectors = sky.assign(z=np.exp(1j*np.deg2rad(sky.heading_north_deg))).groupby('filter_animal_id')['z'].agg(['mean','size'])
    vectors = vectors.loc[vectors['size']>=2,'mean']
    angles = np.rad2deg(np.angle(vectors))
    mean_vector = np.exp(1j*np.deg2rad(angles)).mean()
    controls = [r for r in read(study/'stellar-sensitivity.csv') if float(r['heading_R_min'])==0 and int(r['min_presentations'])==2]
    control = next(r for r in controls if r['control']=='Milky Way')
    assert len(angles)==int(control['n']) and np.isclose(abs(mean_vector),float(control['R']))
    assert np.isclose(np.rad2deg(np.angle(mean_vector)),float(control['mean_deg']))
    info['broadSky'] = dict(points=angles.tolist(),controls=controls,paired=read(study/'stellar-sky-vs-blank.csv')[0])
    # Replay the archive's published null with its original seed and network, retaining the group paths.
    spec = importlib.util.spec_from_file_location('archive_migration_model', research/'model/collective_model.py')
    archived = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(archived)
    compass, noise, initial = archived.make_schedule('no error',archived.SEED,0,0)
    states = archived.run_state(.70,compass,noise,initial.copy())
    pol = float(np.abs(np.concatenate([t for t,_ in states])).mean())
    progress = float(states[-1][1].real.mean())
    original = next(row for row in read(research/'model/scenario-summary.csv') if row['scenario']=='No directional seed' and float(row['social_weight'])==.70)
    assert np.isclose(pol,float(original['mean_polarization'])) and np.isclose(progress,float(original['mean_goalward_progress']))
    paths = [[(0.,0.)]+[(float((night+1)*v[k].imag),float((night+1)*v[k].real)) for night,(_,v) in enumerate(states)] for k in range(24)]
    info['noCompass']=dict(paths=paths,polarization=pol,progress=progress,replicates=archived.REPS)
    (work / 'figure-values.json').write_text(json.dumps(info, allow_nan=False, separators=(',',':')))
    print(f'{sum(g["n"] for g in groups)} moth–condition observations, {len(info["config"])} configurations')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--visual', required=True, type=Path)
    prepare(parser.parse_args().visual)
