"""Build size-matched black spheres on the original Vincent walking-band tracks."""

import math
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from locust_cue_assets import decode_glb, encode_glb, read_curve
from swarm_barrage_assets import Writer
from vincent_band_assets import body, build_field
from vincent_environment import FLOOR_Y_CM

PIXELS_PER_CM = 256
LATITUDES = 16
LONGITUDES = 32


@lru_cache(maxsize=1)
def silhouette_match():
    """Measure projected triangle unions and their centroid, viewing the animal along x."""
    source = body()
    poses = source['positions'][:, :, [2, 1]]  # the silhouette plane is longitudinal z and height y
    origin = poses.min(axis=(0, 1))
    size = tuple(np.ceil((poses.max(axis=(0, 1)) - origin) * PIXELS_PER_CM).astype(int) + 3)
    z_coords = origin[0] + (np.arange(size[0]) - 1) / PIXELS_PER_CM
    areas, z_centroids = [], []
    for pose in poses:
        image = Image.new('1', size)
        brush = ImageDraw.Draw(image)
        projected = np.rint((pose - origin) * PIXELS_PER_CM).astype(np.int32) + 1
        for triangle in projected[source['triangles']].reshape(-1, 6).tolist():
            brush.polygon(triangle, fill=1)
        columns = np.asarray(image).sum(axis=0)
        occupied = columns.sum()
        areas.append(occupied / PIXELS_PER_CM**2)
        z_centroids.append(np.dot(z_coords, columns) / occupied)
    # The walking action spans 179 frame intervals. Its two endpoint poses
    # each receive half the weight of an interior sample in the cycle average.
    weights = np.ones(len(poses))
    weights[[0, -1]] = 0.5
    return dict(meanAreaCm2=float(np.average(areas, weights=weights)),
                phaseMinAreaCm2=float(min(areas)), phaseMaxAreaCm2=float(max(areas)),
                meanCentroidZCm=float(np.average(z_centroids, weights=weights)),
                poses=len(poses), pixelsPerCm=PIXELS_PER_CM)


def sphere_geometry(radius, z_center):
    normals = [[0, -1, 0]]
    faces = []
    for ring in range(1, LATITUDES):
        lat = math.pi * (ring / LATITUDES - 0.5)
        for col in range(LONGITUDES):
            lon = math.tau * col / LONGITUDES
            normals.append([math.cos(lat)*math.cos(lon), math.sin(lat), math.cos(lat)*math.sin(lon)])
    north = len(normals)
    normals.append([0, 1, 0])
    last_row = north - LONGITUDES
    for col in range(LONGITUDES):
        nxt = (col + 1) % LONGITUDES
        faces.append((0, 1+col, 1+nxt))
        faces.append((last_row+col, north, last_row+nxt))
        for ring in range(LATITUDES - 2):
            lower = 1 + ring*LONGITUDES
            upper = lower + LONGITUDES
            faces.append((lower+col, upper+col, lower+nxt))
            faces.append((lower+nxt, upper+col, upper+nxt))
    normals = np.asarray(normals)
    vertices = radius * normals + [0, FLOOR_Y_CM + radius, z_center]
    return vertices, normals, np.asarray(faces, dtype=np.int32)


def build_dots(population_mode):
    # BI already has one translating mount per row and Vincent's black material.
    # Retain those exact transforms, keyframes and material, replacing only the bodies.
    gltf, old_binary = decode_glb(build_field('BI', population_mode))
    writer = Writer()
    for sampler in gltf['animations'][0]['samplers']:
        for key in ('input', 'output'):
            index = sampler[key]
            sampler[key] = writer.array(read_curve(gltf, old_binary, index), gltf['accessors'][index]['type'])
    match = silhouette_match()
    # At broadside this tessellation has a regular 2*LATITUDES-gon outline.
    unit_silhouette_area = LATITUDES * math.sin(math.pi / LATITUDES)
    radius = math.sqrt(match['meanAreaCm2'] / unit_silhouette_area)
    vertices, normals, triangles = sphere_geometry(radius, match['meanCentroidZCm'])
    old = gltf['extras']
    rows = old['rows']
    done = set()
    for row_node, row in zip(gltf['nodes'][1:], rows):
        mesh_index = row_node['mesh']
        if mesh_index in done:
            continue
        done.add(mesh_index)
        xs = row['xUnityCm']
        # glTF x has the opposite sign from Unity x. The row node carries the first site's x.
        positions = np.concatenate([vertices - [x-xs[0], 0, 0] for x in xs])
        faces = np.concatenate([triangles + k*len(vertices) for k in range(len(xs))])
        primitive = dict(attributes=dict(POSITION=writer.array(positions, 'VEC3'),
                                         NORMAL=writer.array(np.tile(normals, (len(xs), 1)), 'VEC3')),
                         indices=writer.array(faces, 'SCALAR', 5123), material=0)
        gltf['meshes'][mesh_index] = dict(primitives=[primitive])
    gltf['asset']['generator'] = 'MATREX Vincent locomotor field with area-matched black spheres'
    gltf['extras'] = dict(code='dots', populationMode=population_mode, memberCount=old['memberCount'],
                         sourceBlendSHA256=old['sourceBlendSHA256'], bodyCacheSHA256=old['bodyCacheSHA256'],
                         rows=rows, dotRadiusCm=radius, dotDiameterCm=2*radius,
                         sphereVerticesPerDot=len(vertices), tangentHeightCm=FLOOR_Y_CM,
                         sizeMatch=dict(view='orthographic broadside', reference='one historical walking locust', **match))
    gltf.update(accessors=writer.arrays, bufferViews=writer.views, buffers=[dict(byteLength=len(writer.binary))])
    return encode_glb(gltf, writer.binary)


def write_dots(config_dir, population_mode='archive'):
    """Write the self-contained field and return its profile-relative model path."""
    relative = f'Models/Vincent2025/{population_mode}-dots.glb'
    path = Path(config_dir) / relative
    data = build_dots(population_mode)
    path.parent.mkdir(parents=True, exist_ok=True)
    if not path.exists() or path.read_bytes() != data:
        path.write_bytes(data)
    return relative
