#!/usr/bin/env python3
"""Draw one body-centred gait cycle from the four reconstructed field GLBs."""

import argparse
import io
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from locust_cue_assets import decode_glb


CODES = ('GA', 'GI', 'BA', 'BI')
NAMES = ('Gregarious, animated', 'Gregarious, inanimate', 'Black, animated', 'Black, inanimate')
INK = '#203331'
GRAY = '#516365'
PAPER = '#f6f5ef'
TILE = np.array([249, 249, 245], dtype=np.float32)
TILT = np.deg2rad(6)
WIDTH, HEIGHT = 392, 143


def buffer_array(glb, data, i):
    accessor = glb['accessors'][i]
    view = glb['bufferViews'][accessor['bufferView']]
    dims = {'VEC3': 3, 'VEC2': 2, 'SCALAR': 1}[accessor['type']]
    dtype = {5126: '<f4', 5123: '<u2', 5125: '<u4', 5121: 'u1'}[accessor['componentType']]
    if 'byteStride' in view or 'sparse' in accessor:
        raise ValueError('Expected contiguous field geometry')
    offset = view.get('byteOffset', 0) + accessor.get('byteOffset', 0)
    return np.frombuffer(data, dtype, accessor['count'] * dims, offset).reshape(-1, dims)


def material(glb, data, index):
    pbr = glb['materials'][index]['pbrMetallicRoughness']
    tint = np.array(pbr.get('baseColorFactor', (1, 1, 1, 1))[:3])
    if 'baseColorTexture' not in pbr:
        return np.ones((1, 1, 3)) * tint * 255
    tex = glb['textures'][pbr['baseColorTexture']['index']]
    img = glb['images'][tex['source']]
    view = glb['bufferViews'][img['bufferView']]
    begin = view.get('byteOffset', 0)
    texture = Image.open(io.BytesIO(data[begin:begin + view['byteLength']])).convert('RGB')
    return np.asarray(texture, dtype=float) * tint


def project(points):
    x, y, z = points.T
    return np.stack((z, np.cos(TILT) * y - np.sin(TILT) * x,
                     np.cos(TILT) * x + np.sin(TILT) * y), axis=1)


def raster(p, n, uv, faces, albedo, camera):
    # Near-broadside orthographic projection and a depth buffer keep overlapped legs in order.
    supersample = 2
    halfwidth, midheight, scale = camera
    xyz = project(p)
    xyz[:, 0] = (WIDTH * .5 + (xyz[:, 0] - halfwidth) * scale) * supersample
    xyz[:, 1] = (HEIGHT * .5 - (xyz[:, 1] - midheight) * scale) * supersample
    color = np.broadcast_to(TILE, (HEIGHT * supersample, WIDTH * supersample, 3)).copy()
    depth = np.full(color.shape[:2], -np.inf)
    light = np.array([.50, .79, -.35])
    light /= np.linalg.norm(light)
    for tri in faces:
        pts = xyz[tri]
        x0, y0 = np.floor(pts[:, :2].min(axis=0)).astype(int)
        x1, y1 = np.ceil(pts[:, :2].max(axis=0)).astype(int)
        x0, y0 = max(x0, 0), max(y0, 0)
        x1, y1 = min(x1, color.shape[1]-1), min(y1, color.shape[0]-1)
        if x1 < x0 or y1 < y0:
            continue
        (ax, ay), (bx, by), (cx, cy) = pts[:, :2]
        denominator = (by-cy)*(ax-cx) + (cx-bx)*(ay-cy)
        if abs(denominator) < 1e-8:
            continue
        yy, xx = np.mgrid[y0:y1+1, x0:x1+1] + .5
        a = ((by-cy)*(xx-cx) + (cx-bx)*(yy-cy)) / denominator
        b = ((cy-ay)*(xx-cx) + (ax-cx)*(yy-cy)) / denominator
        weights = np.stack((a, b, 1-a-b), axis=-1)
        dz = weights @ pts[:, 2]
        d = depth[y0:y1+1, x0:x1+1]
        drawn = (weights.min(axis=-1) >= 0) & (dz > d)
        if not drawn.any():
            continue
        w = weights[drawn]
        coord = np.mod(w @ uv[tri], 1)
        tx, ty = (coord * np.array([albedo.shape[1], albedo.shape[0]])).astype(int).T
        normals = w @ n[tri]
        normals /= np.maximum(1e-8, np.linalg.norm(normals, axis=1, keepdims=True))
        lighting = .62 + .38 * np.clip(normals @ light, 0, 1)
        color[y0:y1+1, x0:x1+1][drawn] = albedo[ty, tx] * lighting[:, None]
        d[drawn] = dz[drawn]
    return Image.fromarray(np.uint8(np.clip(color, 0, 255))).resize((WIDTH, HEIGHT), Image.Resampling.LANCZOS)


def font(size, bold=False):
    names = ('DejaVuSans-Bold.ttf', 'Arial Bold.ttf', 'arialbd.ttf') if bold else ('DejaVuSans.ttf', 'Arial.ttf')
    for name in names:
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default(size=size)


def board():
    img = Image.new('RGB', (868, 472), PAPER)
    d = ImageDraw.Draw(img)
    d.text((24, 11), 'Vincent’s four marching-band stimuli', font=font(27, True), fill=INK)
    d.text((25, 49), 'Body-centred view of one member. All four advance at 2 cm/s in the experiment.',
           font=font(17), fill=GRAY)
    corners = []
    for i, (code, title) in enumerate(zip(CODES, NAMES)):
        x, y = 24 + i % 2 * 420, 83 + i // 2 * 192
        d.text((x, y), code, font=font(20, True), fill=INK)
        d.text((x+44, y+1), title, font=font(18), fill=GRAY)
        d.rectangle([x-1, y+30, x+WIDTH, y+31+HEIGHT], fill='#d7dbd5')
        corners.append((x, y+31))
    return img, corners


def load_body(path):
    glb, data = decode_glb(path.read_bytes())
    node_ix, node = next((i, n) for i, n in enumerate(glb['nodes']) if 'mesh' in n)
    mesh = glb['meshes'][node['mesh']]
    primitive = mesh['primitives'][0]
    row = next(r for r in glb['extras']['rows'] if r['node'] == node['name'])
    count = glb['accessors'][primitive['attributes']['POSITION']]['count']
    vertices_per_member, remainder = divmod(count, len(row['slots']))
    if remainder:
        raise ValueError(f'Cannot separate row geometry into individual members in {path}')

    def member(i):
        return buffer_array(glb, data, i)[:vertices_per_member].astype(float)

    attrs = primitive['attributes']
    base, normals, uv = (member(attrs[k]) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0'))
    all_faces = buffer_array(glb, data, primitive['indices']).reshape(-1, 3)
    faces = all_faces[np.all(all_faces < vertices_per_member, axis=1)]
    if len(faces) != 310 or base.shape != (vertices_per_member, 3):
        raise ValueError(f'Unexpected historical body topology in {path}')
    albedo = material(glb, data, primitive['material'])
    targets = primitive.get('targets', [])
    if targets:
        delta = np.stack([member(t['POSITION']) for t in targets])
        normal_delta = np.stack([member(t['NORMAL']) for t in targets])
        anim = glb['animations'][0]
        channel = next(c for c in anim['channels'] if c['target']==dict(node=node_ix, path='weights'))
        sampler = anim['samplers'][channel['sampler']]
        if sampler.get('interpolation', 'LINEAR') != 'LINEAR':
            raise ValueError('Expected linearly interpolated walking poses')
        times = buffer_array(glb, data, sampler['input']).ravel()
        weights = buffer_array(glb, data, sampler['output']).reshape(len(times), len(delta))

    def pose(t):
        if not targets:
            return base, normals
        k = min(len(times)-2, max(0, int(np.searchsorted(times, t, side='right'))-1))
        blend = np.clip((t-times[k])/(times[k+1]-times[k]), 0, 1)
        w = (1-blend)*weights[k] + blend*weights[k+1]
        return base + np.einsum('t,tvc->vc', w, delta), normals + np.einsum('t,tvc->vc', w, normal_delta)

    # Row translation carries the first member's offset and is omitted for this view.
    return pose, uv, faces, albedo, glb['extras']['gaitPeriodS']


def make_guide(design_dir, output):
    design = json.loads((design_dir/'design.json').read_text())
    bodies = {code: load_body(design_dir/'config'/design['fieldModels'][code]) for code in CODES}
    periods = {b[-1] for b in bodies.values()}
    if len(periods) != 1:
        raise ValueError('Field models disagree on walking period')
    duration, = periods
    times = np.arange(30) * duration / 30
    poses = {c: [bodies[c][0](t) for t in times] for c in CODES}
    for c in CODES:
        varying = np.max(np.ptp([p for p, _ in poses[c]], axis=0))
        if (c.endswith('A') and varying < .1) or (c.endswith('I') and varying > 1e-6):
            raise ValueError(f'{c} gait evidence contradicts its treatment label')
    points = project(np.vstack([p for c in CODES for p, _ in poses[c]]))
    lo = points[:, :2].min(axis=0)
    hi = points[:, :2].max(axis=0)
    mid = (lo + hi) / 2
    scale = min((WIDTH-20)/(hi[0]-lo[0]), (HEIGHT-12)/(hi[1]-lo[1]))
    camera = (*mid, scale)
    base, corners = board()
    frozen = {}
    frames = []
    for i, t in enumerate(times):
        frame = base.copy()
        for c, at in zip(CODES, corners):
            if c in frozen:
                tile = frozen[c]
            else:
                tile = raster(*poses[c][i], *bodies[c][1:4], camera)
                if c.endswith('I'):
                    frozen[c] = tile
            frame.paste(tile, at)
        frames.append(frame)
    palette = frames[0].quantize(colors=256, method=Image.Quantize.MEDIANCUT)
    indexed = [f.quantize(palette=palette, dither=Image.Dither.NONE) for f in frames]
    # GIF stores hundredths of a second. Round cumulative rather than per-frame time.
    ticks = np.rint(np.arange(31)*duration/30*100).astype(int)
    output.parent.mkdir(parents=True, exist_ok=True)
    indexed[0].save(output, save_all=True, append_images=indexed[1:], loop=0, disposal=1,
                    duration=(np.diff(ticks)*10).tolist(), optimize=False)
    print(f'{len(indexed)} views · {duration:.3f} s per walking cycle · {output}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('design', type=Path, help='Generated Vincent reconstruction directory')
    parser.add_argument('--out', type=Path, required=True)
    args = parser.parse_args()
    make_guide(args.design, args.out)
