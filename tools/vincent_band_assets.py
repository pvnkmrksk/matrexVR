"""Translate Vincent's archived hexagonal bands with the historical locust shape and gait."""

import hashlib
import math
from functools import lru_cache
from pathlib import Path

import numpy as np

from locust_cue_assets import ROOT, encode_glb
from swarm_barrage_assets import Writer

BODY = Path(__file__).with_name('vincent_data') / 'locust-2025.npz'
TEXTURE = ROOT / 'Assets/Prefabs/Locust/locust diffuse1.jpg'
BODY_SHA = '08ffc04de7c41377d1733dfe8a35081e1cb9110bcbd8800bbf9a4099fd05d277'
BLEND_SHA = '0bcb3b0f0b909fa0a8ec458ceddc8b521387fea1f851cc9d7de6c34f5a1fc311'
TEXTURE_SHA = 'fbf8492990d938bd3bcd430446d948629cce8bab1083a4ea325eb55fabe92c13'
WIDTH_CM, LENGTH_CM, HEX_CM, SPEED_CM_S = 43.2, 28.1, 2.7, 2.0
CLIP_END = 61.0
CODES = ('GA', 'GI', 'BA', 'BI')
MODES = ('archive', 'thesis32')


def checked_bytes(path, expected):
    data = path.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected:
        raise ValueError(f'Stimulus source checksum mismatch: {path}')
    return data


@lru_cache(maxsize=1)
def body():
    checked_bytes(BODY, BODY_SHA)
    with np.load(BODY, allow_pickle=False) as archive:
        result = {key: archive[key] for key in archive.files}
    if str(result['sourceSHA256']) != BLEND_SHA:
        raise ValueError('Body cache did not come from the July 2025 Blender file')
    return result


@lru_cache(maxsize=1)
def gait_basis():
    """Factor all 180 sampled poses, keeping the base pose and signed normal/position deltas."""
    source = body()
    poses = np.concatenate((source['positions'], source['normals']), axis=2)
    movement = (poses - poses[0]).reshape(len(poses), -1)
    # Use a fixed set of poses as the basis. This preserves a deterministic basis and
    # avoids platform-dependent sign conventions for singular vectors in exported fields.
    candidates = movement.astype(np.float64)
    basis_ids = []
    residual = candidates.copy()
    for _ in range(32):
        pivot = int(np.argmax(np.einsum('ij,ij->i', residual, residual)))
        basis_ids.append(pivot)
        axis = residual[pivot] / np.linalg.norm(residual[pivot])
        residual -= (residual @ axis)[:, None] * axis
    basis = movement[basis_ids]
    weights = np.linalg.lstsq(basis.astype(np.float64).T, candidates.T, rcond=None)[0].T.astype(np.float32)
    error = (weights @ basis - movement).reshape(poses.shape)
    max_cm = float(np.linalg.norm(error[:, :, :3], axis=2).max())
    max_normal = float(np.linalg.norm(error[:, :, 3:], axis=2).max())
    if max_cm > 0.001 or max_normal > 0.001:
        raise ValueError(f'Gait encoding exceeded tolerance ({max_cm} cm, {max_normal} normal)')
    return weights, basis.reshape(-1, *poses.shape[1:]), max_cm, max_normal


def rows_for(mode):
    if mode not in MODES:
        raise ValueError(f'Unknown historical population mode: {mode}')
    rows = []
    for r in range(math.floor(LENGTH_CM / (math.sqrt(3) * HEX_CM))):
        cols = [c for c in range(math.floor(WIDTH_CM / (2 * HEX_CM)))
                if mode == 'archive' or (r + c) % 3 != 1]
        # Both flanks had the same unmirrored lattice in the July source code.
        xs = [c * 2 * HEX_CM + r % 2 * HEX_CM - WIDTH_CM / 2 for c in cols]
        z = r * math.sqrt(3) * HEX_CM - LENGTH_CM / 2
        rows.append((cols, xs, z))
    return rows


def row_motion(z):
    first = (LENGTH_CM / 2 - z) / SPEED_CM_S
    times, values, wraps = [0.0], [z], []
    t = first
    while t <= CLIP_END:
        times.extend((t - 0.00001, t))
        values.extend((LENGTH_CM / 2 - SPEED_CM_S * 0.00001, -LENGTH_CM / 2))
        wraps.append(t)
        t += LENGTH_CM / SPEED_CM_S
    times.append(CLIP_END)
    values.append((z + SPEED_CM_S * CLIP_END + LENGTH_CM / 2) % LENGTH_CM - LENGTH_CM / 2)
    return times, [[0, 0, v] for v in values], wraps


def gait_curve(weights, fps):
    # The source action spans frame 1 through 180 at 120/1.001 fps. Its endpoints
    # differ slightly, so preserve the source loop discontinuity as well as the stride.
    period = (len(weights) - 1) / fps
    times, states = [], []
    for cycle in range(math.ceil(CLIP_END / period)):
        for frame in range(len(weights)):
            time = cycle * period + frame / fps
            if frame == len(weights) - 1:
                time -= 0.00001
            if time >= CLIP_END:
                if time > CLIP_END and times:
                    w = (CLIP_END - times[-1]) / (time - times[-1])
                    final = states[-1] * (1 - w) + weights[frame] * w
                else:
                    final = weights[frame]
                return times + [CLIP_END], np.vstack([*states, final])
            times.append(time)
            states.append(weights[frame])
    return times, np.vstack(states)


def build_field(code, population_mode):
    if code not in CODES:
        raise ValueError(f'Unknown Vincent stimulus: {code}')
    rows = rows_for(population_mode)
    source = body()
    colored, animated = code[0] == 'G', code[1] == 'A'
    base = source['positions'][0] if animated else source['restPosition']
    normals = source['normals'][0] if animated else source['restNormal']
    nodes = [{'name': 'VincentBand', 'children': []}]
    meshes, mesh_ids, samplers, channels, placement = [], {}, [], [], []
    writer = Writer()
    material = dict(name='locust diffuse1' if colored else 'Black', pbrMetallicRoughness=(
        dict(metallicFactor=0, roughnessFactor=.5, baseColorTexture=dict(index=0)) if colored else
        dict(metallicFactor=1, roughnessFactor=0, baseColorFactor=[0, 0, 0, 1])))
    image = writer.buffer(checked_bytes(TEXTURE, TEXTURE_SHA)) if colored else None
    max_error = normal_error = 0.0
    if animated:
        weights, deltas, max_error, normal_error = gait_basis()
        times, gait = gait_curve(weights, float(source['frameRate']))
        gait_sampler = len(samplers)
        samplers.append(dict(input=writer.array(times, 'SCALAR'), output=writer.array(gait, 'SCALAR'), interpolation='LINEAR'))
    for r, (cols, xs, z) in enumerate(rows):
        # Shift the moving row node by its first x, reusing identical relative meshes.
        offsets = tuple(c - cols[0] for c in cols)
        if offsets not in mesh_ids:
            geometry = np.concatenate([base + [-c * 2 * HEX_CM, 0, 0] for c in offsets])
            normal = np.tile(normals, (len(cols), 1))
            uv = np.tile(source['uv'], (len(cols), 1))
            triangles = np.concatenate([source['triangles'].astype(np.int32) + i * len(base) for i in range(len(cols))])
            primitive = dict(attributes=dict(POSITION=writer.array(geometry, 'VEC3'), NORMAL=writer.array(normal, 'VEC3'),
                                             TEXCOORD_0=writer.array(uv, 'VEC2')), material=0,
                             indices=writer.array(triangles, 'SCALAR', 5123))
            mesh = dict(primitives=[primitive])
            if animated:
                primitive['targets'] = [dict(POSITION=writer.array(np.tile(d[:, :3], (len(cols), 1)), 'VEC3'),
                                             NORMAL=writer.array(np.tile(d[:, 3:], (len(cols), 1)), 'VEC3')) for d in deltas]
                mesh['weights'] = [0] * len(deltas)
            mesh_ids[offsets] = len(meshes)
            meshes.append(mesh)
        times, translations, wraps = row_motion(z)
        for position in translations:
            position[0] = -xs[0]
        node = len(nodes)
        nodes[0]['children'].append(node)
        nodes.append(dict(name=f'Row_{r}', translation=translations[0], mesh=mesh_ids[offsets]))
        translation_sampler = len(samplers)
        samplers.append(dict(input=writer.array(times, 'SCALAR'), output=writer.array(translations, 'VEC3'), interpolation='LINEAR'))
        channels.append(dict(sampler=translation_sampler, target=dict(path='translation', node=node)))
        if animated:
            channels.append(dict(sampler=gait_sampler, target=dict(path='weights', node=node)))
        placement.append(dict(node=f'Row_{r}', slots=cols, xUnityCm=xs, z0Cm=z, wrapSeconds=wraps))
    extras = dict(code=code, populationMode=population_mode, memberCount=sum(len(cols) for cols, _, _ in rows),
                  sourceBlendSHA256=BLEND_SHA, bodyCacheSHA256=BODY_SHA, gaitPeriodS=179 / float(source['frameRate']),
                  gaitPositionErrorCm=max_error, gaitNormalError=normal_error, sourceGaitSamples=180,
                  rows=placement)
    gltf = dict(asset=dict(version='2.0', generator='MATREX Vincent 2025 band reconstruction'), scene=0,
                scenes=[dict(nodes=[0])], nodes=nodes, meshes=meshes, materials=[material],
                animations=[dict(name='March', samplers=samplers, channels=channels)], extras=extras,
                buffers=[dict(byteLength=len(writer.binary))], bufferViews=writer.views, accessors=writer.arrays)
    if colored:
        gltf.update(textures=[dict(source=0)], images=[dict(bufferView=image, mimeType='image/jpeg')])
    return encode_glb(gltf, writer.binary)


def write_field(config_dir, code, population_mode='archive'):
    if code not in CODES or population_mode not in MODES:
        raise ValueError(f'Unknown band treatment or density: {code}, {population_mode}')
    relative = f'Models/Vincent2025/{population_mode}-{code}.glb'
    path = Path(config_dir) / relative
    if not path.exists():
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(build_field(code, population_mode))
    return relative
