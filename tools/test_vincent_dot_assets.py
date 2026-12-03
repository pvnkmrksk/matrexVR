#!/usr/bin/env python3
"""Check exported dot counts, tracks, surface contact and projected size against Vincent's GA."""

import argparse
import tempfile
from pathlib import Path

import numpy as np

from locust_cue_assets import decode_glb
from vincent_band_assets import body, write_field
from vincent_dot_assets import write_dots
from vincent_environment import FLOOR_Y_CM


def accessor(doc, binary, index):
    info = doc['accessors'][index]
    view = doc['bufferViews'][info['bufferView']]
    dtype = {5123:'<u2', 5126:'<f4'}[info['componentType']]
    dims = {'VEC3':3, 'SCALAR':1}[info['type']]
    return np.frombuffer(binary, dtype=dtype, count=info['count']*dims,
                         offset=view.get('byteOffset', 0) + info.get('byteOffset', 0)).reshape(-1, dims)


def projected_area(vertices, faces, strips=180):
    """Integrate the union of triangle/scan-line intersection intervals in the yz plane."""
    outlines = vertices[faces][:, :, [1, 2]]
    y0, z0 = outlines[:, :, 0], outlines[:, :, 1]
    y1, z1 = np.roll(y0, -1, axis=1), np.roll(z0, -1, axis=1)
    width = np.ptp(y0) / strips
    y = (y0.min() + (np.arange(strips) + .5)*width)[:, None, None]
    crossed = (y0 > y) != (y1 > y)
    slope = np.divide(z1-z0, y1-y0, out=np.zeros_like(z0), where=y1!=y0)
    z = z0 + (y-y0)*slope
    lo = np.where(crossed, z, np.inf).min(axis=2)
    hi = np.where(crossed, z, -np.inf).max(axis=2)
    order = np.argsort(lo,axis=1)
    lo = np.take_along_axis(lo, order, axis=1)
    hi = np.take_along_axis(hi, order, axis=1)
    prev = np.maximum.accumulate(hi, axis=1)
    lo[:, 1:] = np.maximum(lo[:, 1:], prev[:, :-1])
    return np.maximum(0, hi-lo).sum() * width


def translation_tracks(doc, binary):
    clip, = doc['animations']
    assert clip['name'] == 'March'
    tracks = {}
    for chan in clip['channels']:
        if chan['target']['path'] != 'translation':
            continue
        curve = clip['samplers'][chan['sampler']]
        assert curve['interpolation'] == 'LINEAR'
        name = doc['nodes'][chan['target']['node']]['name']
        tracks[name] = (accessor(doc,binary,curve['input']),accessor(doc,binary,curve['output']))
    return tracks


def verify(mode, path, ga_path, reference_area):
    doc, binary = decode_glb(path.read_bytes())
    ga, ga_binary = decode_glb(ga_path.read_bytes())
    meta = doc['extras']
    assert meta['code'] == 'dots' and meta['populationMode'] == mode
    assert meta['bodyCacheSHA256'] == ga['extras']['bodyCacheSHA256']
    assert meta['rows'] == ga['extras']['rows']
    assert doc['materials'][0]['pbrMetallicRoughness'] == dict(metallicFactor=1,roughnessFactor=0,baseColorFactor=[0,0,0,1])
    dot_tracks = translation_tracks(doc,binary)
    locust_tracks = translation_tracks(ga,ga_binary)
    assert len(doc['animations'][0]['channels']) == len(dot_tracks) == len(locust_tracks) == 6
    n = 0
    actual_area = None
    radius = meta['dotRadiusCm']
    for node,row in zip(doc['nodes'][1:], meta['rows']):
        assert node['name'] == row['node']
        times, translations = dot_tracks[node['name']]
        ref_times, ref_translations = locust_tracks[node['name']]
        np.testing.assert_array_equal(times,ref_times)
        np.testing.assert_array_equal(translations,ref_translations)
        p, = doc['meshes'][node['mesh']]['primitives']
        assert 'targets' not in p and p['material'] == 0
        positions = accessor(doc,binary,p['attributes']['POSITION']).reshape(-1,meta['sphereVerticesPerDot'],3)
        assert len(positions) == len(row['slots'])
        normals = accessor(doc,binary,p['attributes']['NORMAL']).reshape(positions.shape)
        faces = accessor(doc,binary,p['indices']).reshape(-1,3)
        assert np.all(faces < positions.shape[0]*positions.shape[1])
        # Every face belongs to one sphere. Check outward triangle winding, including both poles.
        local_members = faces // positions.shape[1]
        assert np.all(local_members == local_members[:, :1])
        for k,verts in enumerate(positions):
            sphere_faces = faces[local_members[:,0]==k] - k*positions.shape[1]
            triangles = verts[sphere_faces]
            outward = np.cross(triangles[:,1]-triangles[:,0],triangles[:,2]-triangles[:,0])
            assert np.all((outward*normals[k][sphere_faces[:,0]]).sum(axis=1)>0)
            center = np.array([-(row['xUnityCm'][k]-row['xUnityCm'][0]), FLOOR_Y_CM+radius,
                               meta['sizeMatch']['meanCentroidZCm']])
            np.testing.assert_allclose(verts-center,radius*normals[k],atol=.00001,rtol=0)
            np.testing.assert_allclose(np.linalg.norm(normals[k],axis=1),1,atol=.00001,rtol=0)
            assert abs(verts[:,1].min()-FLOOR_Y_CM)<1e-5
            if actual_area is None:
                actual_area = projected_area(verts,sphere_faces,strips=360)
        n += len(positions)
    assert n == meta['memberCount'] == ga['extras']['memberCount'] == (48 if mode=='archive' else 32)
    assert abs(actual_area/reference_area-1)<.01
    print(f'{mode}: {n} dots · {2*radius:.4f} cm diameter · {actual_area:.4f} cm² dot versus {reference_area:.4f} cm² gait-average (independent scan-line check)')


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--config',type=Path,help='Audit an existing generated profile config directory containing one or both populations')
    args=parser.parse_args()
    source=body()
    areas=np.array([projected_area(v,source['triangles']) for v in source['positions']])
    reference_area=((areas[:-1]+areas[1:])*.5).mean()
    with tempfile.TemporaryDirectory() as temp:
        cfg=args.config or Path(temp)
        modes=('archive','thesis32') if args.config is None else tuple(mode for mode in ('archive','thesis32')
                      if (cfg/f'Models/Vincent2025/{mode}-dots.glb').is_file())
        if not modes:
            parser.error('No Vincent dot fields found in the supplied config directory')
        for mode in modes:
            if args.config is None:
                write_dots(cfg,mode)
                write_field(cfg,'GA',mode)
            field_dir=cfg/'Models/Vincent2025'
            verify(mode,field_dir/f'{mode}-dots.glb',field_dir/f'{mode}-GA.glb',reference_area)


if __name__=='__main__':
    main()
