#!/usr/bin/env python3
"""Check decoded field geometry, materials and actual motion against Vincent's pinned donor."""

import argparse
import hashlib
import json
import tempfile
from pathlib import Path

import numpy as np

from locust_cue_assets import decode_glb
from vincent_band_assets import (BLEND_SHA, BODY_SHA, CODES, LENGTH_CM, MODES, TEXTURE_SHA,
                                body, write_field)


def array(doc, binary, index):
    a = doc['accessors'][index]
    view = doc['bufferViews'][a['bufferView']]
    data = binary[view.get('byteOffset', 0):][:view['byteLength']]
    dtype = {5123: '<u2', 5126: '<f4'}[a['componentType']]
    return np.frombuffer(data, dtype=dtype).reshape(a['count'], {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']])


def close(measured, expected, tolerance=.00005):
    np.testing.assert_allclose(measured, expected, atol=tolerance, rtol=0)


def check_field(path, code, mode):
    source = body()
    model, binary = decode_glb(path.read_bytes())
    animated, colored = code[1] == 'A', code[0] == 'G'
    metadata = model['extras']
    expected_n = 48 if mode == 'archive' else 32
    assert metadata['memberCount'] == expected_n
    assert (metadata['code'], metadata['populationMode']) == (code, mode)
    assert metadata['sourceBlendSHA256'] == BLEND_SHA and metadata['bodyCacheSHA256'] == BODY_SHA
    expected_mesh = source['positions'][0] if animated else source['restPosition']
    expected_normals = source['normals'][0] if animated else source['restNormal']
    assert np.abs(source['restPosition'] - source['positions'][0]).max() > 1
    pbr = model['materials'][0]['pbrMetallicRoughness']
    assert (pbr['metallicFactor'], pbr['roughnessFactor']) == ((0, .5) if colored else (1, 0))
    if colored:
        view = model['bufferViews'][model['images'][0]['bufferView']]
        embedded = binary[view['byteOffset']:][:view['byteLength']]
        assert hashlib.sha256(embedded).hexdigest() == TEXTURE_SHA
        assert pbr['baseColorTexture']['index'] == 0
    else:
        assert pbr['baseColorFactor'] == [0, 0, 0, 1] and 'images' not in model
    clip, = model['animations']
    assert clip['name'] == 'March'
    assert len(clip['channels']) == (12 if animated else 6)
    paths = {(c['target']['node'], c['target']['path']): clip['samplers'][c['sampler']] for c in clip['channels']}
    offsets = []
    for r, placement in enumerate(metadata['rows']):
        idx = r + 1
        node = model['nodes'][idx]
        mesh = model['meshes'][node['mesh']]
        primitive, = mesh['primitives']
        positions = array(model, binary, primitive['attributes']['POSITION'])
        actual_n = len(positions) // len(expected_mesh)
        cols = placement['slots']
        assert actual_n == len(cols)
        expected_x = np.array(cols) * 5.4 + (r % 2) * 2.7 - 21.6
        for k, mesh_vertices in enumerate(positions.reshape(actual_n, *expected_mesh.shape)):
            close(mesh_vertices + [node['translation'][0], 0, 0], expected_mesh - [expected_x[k], 0, 0])
        offsets.extend((r, c) for c in cols)
        close(array(model, binary, primitive['attributes']['NORMAL'])[:len(expected_mesh)], expected_normals)
        close(array(model, binary, primitive['attributes']['TEXCOORD_0'])[:len(expected_mesh)], source['uv'])
        initial = r * 2.7 * np.sqrt(3) - LENGTH_CM / 2
        travel = paths[idx, 'translation']
        t = array(model, binary, travel['input']).ravel()
        coords = array(model, binary, travel['output'])
        assert np.all(np.diff(t) > 0) and t[0] == 0 and t[-1] == 61
        close(coords[:, 0], -expected_x[0])
        close(coords[:, 1], 0)
        # Sample actual exported interpolation at 31 distinct times on each recurrent track.
        for time in np.linspace(.123, 59.987, 31):
            z = (initial + 2 * time + LENGTH_CM / 2) % LENGTH_CM - LENGTH_CM / 2
            close(np.interp(time, t, coords[:, 2]), z)
        if animated and r == 0:
            weights = paths[idx, 'weights']
            times = array(model, binary, weights['input']).ravel()
            assert np.all(np.diff(times) > 0) and times[-1] == 61
            frames = array(model, binary, weights['output']).reshape(len(times), -1)
            deltas = np.array([array(model, binary, target['POSITION'])[:len(expected_mesh)]
                               for target in primitive['targets']])
            dnorm = np.array([array(model, binary, target['NORMAL'])[:len(expected_mesh)]
                              for target in primitive['targets']])
            for i, controls in enumerate(frames[:180]):
                close(expected_mesh + np.einsum('t,tvc->vc', controls, deltas), source['positions'][i], .001)
                close(expected_normals + np.einsum('t,tvc->vc', controls, dnorm), source['normals'][i], .001)
            close(times[180], 179 / float(source['frameRate']))
            close(frames[180:360], frames[:180])
        if not animated:
            assert 'targets' not in primitive and (idx, 'weights') not in paths
    assert len(set(offsets)) == expected_n
    assert not (set(range(6)) - {r for r, c in offsets})
    assert all(sum(c == col for _, c in offsets) == expected_n // 8 for col in range(8))


def check_recorded_gait(run):
    """Compare realized Unity morphs against their creating GLBs on the same recorded clip clock."""
    from score_locust_cue_pilot import journal

    entries = {}
    for e in journal(run / 'presentations.jsonl'):
        fields = [o['modelPath'] for o in e['config'].get('objects', [])
                  if o.get('enabled', True) and o.get('modelPath', '').startswith('Models/Vincent2025/')]
        if fields:
            entries[e['id']] = (len(e['rigsAfterApply']), fields)
    files = json.loads((run / 'config_manifest.json').read_text(encoding='utf-8-sig'))
    assert files['complete'] and entries
    refs = {f for _, fields in entries.values() for f in fields}
    models = {}
    for item in files['files']:
        for ref in refs.intersection(item.get('references', [])):
            path = (run / item['snapshotPath']).resolve()
            assert run.resolve() in path.parents
            data = path.read_bytes()
            assert hashlib.sha256(data).hexdigest() == item['sha256']
            doc, binary = decode_glb(data)
            clip, = doc['animations']
            code = doc['extras']['code']
            assert code in CODES and doc['extras']['sourceBlendSHA256'] == BLEND_SHA
            curves = {}
            for i, idx in enumerate(doc['nodes'][0]['children']):
                primitive, = doc['meshes'][doc['nodes'][idx]['mesh']]['primitives']
                weights = [c for c in clip['channels'] if c['target'] == {'node': idx, 'path': 'weights'}]
                if code[1] == 'I':
                    assert not weights and 'targets' not in primitive
                    continue
                channel, = weights
                curve = clip['samplers'][channel['sampler']]
                assert curve['interpolation'] == 'LINEAR'
                times = array(doc, binary, curve['input']).ravel()
                values = array(doc, binary, curve['output']).reshape(len(times), -1)
                # Every model within a merged row receives identical position deltas.
                vertices = len(body()['restPosition'])
                delta = np.stack([array(doc, binary, t['POSITION'])[:vertices] for t in primitive['targets']])
                curves[i] = (times, values, delta)
            models[ref] = (code, len(doc['nodes'][0]['children']), curves)
    assert set(models) == refs
    summary = dict(renderedFrames=0, animatedRows=0, rigidRows=0, maxWeightError=0.0,
                   maxVertexErrorCm=0.0, minimumNativeWeight=0.0, maximumNativeWeight=0.0)
    seen = set()
    target = pid = None
    for f in journal(run / 'world_state.jsonl'):
        if f['presentationId'] != pid:
            target = None
            pid = f['presentationId']
        if pid not in entries:
            continue
        for change in f['targets']:
            if change['key'] == 'choice':
                target = change
        assert target is not None and target['animation']
        evidence = json.loads(target['animation'])
        clocks = {s['path']: next(c['time'] for c in s['clips'] if c['name'] == 'March' and c['enabled'])
                  for s in evidence['legacy'] if any(c['name'] == 'March' and c['enabled'] for c in s['clips'])}
        poses = {p['path']: np.asarray(p['weights']) for p in evidence.get('blendShapes') or []}
        rigs, fields = entries[pid]
        nodes = {n['path']: n for n in target['nodes']}
        mounts = sorted(clocks, key=int)
        assert len(mounts) == rigs * len(fields)
        for rig_index in range(rigs):
            group = mounts[rig_index*len(fields):(rig_index+1)*len(fields)]
            assert len({nodes[key]['layer'] for key in group}) == 1
            for key, ref in zip(group, fields):
                code, rows, curves = models[ref]
                seen.add(code)
                for r in range(rows):
                    path = f'{key}/0/{r}'
                    assert path in nodes
                    if code[1] == 'I':
                        assert path not in poses
                        summary['rigidRows'] += 1
                        continue
                    observed = poses.pop(path)
                    times, weights, delta = curves[r]
                    t = clocks[key]
                    assert times[0] <= t <= times[-1]
                    i = np.searchsorted(times, t, side='right').clip(1, len(times)-1)
                    u = (t - float(times[i-1])) / float(times[i] - times[i-1])
                    expected = weights[i-1] * (1-u) + weights[i] * u
                    # The pinned UnityGLTF importer creates mesh blend frames at weight one.
                    # No 100x rescaling is appropriate for its SetBlendShapeWeight evidence.
                    err = observed - expected
                    error_cm = float(np.linalg.norm(np.einsum('t,tvc->vc', err, delta), axis=1).max())
                    summary['maxWeightError'] = max(summary['maxWeightError'], float(np.max(np.abs(err))))
                    summary['maxVertexErrorCm'] = max(summary['maxVertexErrorCm'], error_cm)
                    summary['minimumNativeWeight'] = min(summary['minimumNativeWeight'], float(observed.min()))
                    summary['maximumNativeWeight'] = max(summary['maximumNativeWeight'], float(observed.max()))
                    summary['animatedRows'] += 1
        assert not poses, 'Unmatched morph renderer in recording'
        summary['renderedFrames'] += 1
    assert summary['animatedRows'] > 0 and summary['renderedFrames'] > 1
    assert summary['maxWeightError'] < .005 and summary['maxVertexErrorCm'] < .001, summary
    return {**summary, 'codes': sorted(seen)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--config', type=Path, help='Validate existing field assets in a generated profile')
    parser.add_argument('--run', type=Path, help='Verify archived Unity gait against the recorded model and clip time')
    parser.add_argument('--mode', choices=MODES, action='append')
    args = parser.parse_args()
    if args.run:
        print(json.dumps(check_recorded_gait(args.run), indent=2))
        return
    with tempfile.TemporaryDirectory() as work:
        for mode in args.mode or MODES:
            for code in CODES:
                if args.config:
                    path = args.config / f'Models/Vincent2025/{mode}-{code}.glb'
                else:
                    path = Path(work) / write_field(work, code, mode)
                check_field(path, code, mode)
    print('Verified archived mesh, 180 source gait poses, rigid rest pose, materials, lattice and periodic motion for every requested field.')


if __name__ == '__main__':
    main()
