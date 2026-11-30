"""Run inside Blender 5.2+ with -- SOURCE_DIRECTORY OUTPUT_DIRECTORY.

Export the evaluated surfaces and original Base Color for ForestFloorBuilder.Import.
Positions, normals, UV seams and triangle samples all come from the selected scene.
"""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import sys

import bpy
import numpy as np
from mathutils.bvhtree import BVHTree

LAYOUTS = {"rs": "RoughSmooth", "sr": "SmoothRough", "ss": "SmoothSmooth", "rr": "RoughRough"}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def values(collection, field, width, dtype):
    array = np.empty(len(collection) * width, dtype=dtype)
    collection.foreach_get(field, array)
    return array.reshape(-1, width)


def convert(path, name, output):
    bpy.ops.wm.open_mainfile(filepath=str(path), load_ui=False)
    scene = bpy.context.scene
    if scene.unit_settings.system != 'METRIC':
        raise ValueError(f"Expected a metric scene in {path.name}")
    obj, = [o for o in scene.objects if o.type == 'MESH' and not o.hide_render]
    obj = obj.evaluated_get(bpy.context.evaluated_depsgraph_get())
    mesh = obj.data
    mesh.calc_loop_triangles()
    coords = values(mesh.vertices, 'co', 3, '<f4')
    matrix = np.asarray(obj.matrix_world, dtype=np.float64)
    meters = (coords @ matrix[:3, :3].T + matrix[:3, 3]) * scene.unit_settings.scale_length
    # Start 2 m from the entry edge, centered across the course on the shared flat approach.
    front = meters[:, 0].max()
    origin = np.array([front - 2, .5 * (meters[:, 1].min() + meters[:, 1].max()),
                       np.median(meters[meters[:, 0] > front - .5, 2])])
    # Unity +X is Blender +Y (right when facing -X), +Y is up, +Z heads into the choice.
    basis = np.array([[0, 1, 0], [0, 0, 1], [-1, 0, 0]])
    xyz = ((meters - origin) @ basis.T * 100).astype('<f4')
    triangles = values(mesh.loop_triangles, 'loops', 3, '<i4')
    corners = values(mesh.loops, 'vertex_index', 1, '<i4').ravel()
    uv = values(mesh.uv_layers.active.data, 'uv', 2, '<f4')
    normals = values(mesh.corner_normals, 'vector', 3, '<f4') @ np.linalg.inv(matrix[:3, :3]) @ basis.T
    normals /= np.maximum(np.linalg.norm(normals, axis=1, keepdims=True), 1e-12)
    # Each Unity vertex carries a single UV and normal. Preserve discontinuities at seams.
    attributes = np.column_stack([xyz[corners], normals, uv]).astype('<f4')
    vertices, indices = np.unique(attributes, axis=0, return_inverse=True)
    tris = indices.ravel()[triangles].astype('<i4')
    # The axis transform reverses handedness. Unity front faces use clockwise winding
    # (cross products still point toward their geometric normals in Unity mesh space).
    tri_xyz = vertices[tris, :3]
    face_normals = np.cross(tri_xyz[:, 1] - tri_xyz[:, 0], tri_xyz[:, 2] - tri_xyz[:, 0])
    if np.sum(face_normals[:, 1]) < 0:
        tris = tris[:, ::-1].copy()
    if np.median(vertices[:, 4]) < 0:
        vertices[:, 3:6] *= -1
    with (output / (name + '.mesh')).open('wb') as file:
        file.write(struct.pack('<4sII', b'FF01', len(vertices), tris.size))
        file.write(vertices.tobytes())
        file.write(tris.tobytes())

    if name == 'RoughSmooth':
        flat = vertices.copy()
        flat[:, 1] = 0
        flat[:, 3:6] = [0, 1, 0]
        flat, remap = np.unique(flat, axis=0, return_inverse=True)
        with (output / 'Flat.mesh').open('wb') as file:
            file.write(struct.pack('<4sII', b'FF01', len(flat), tris.size))
            file.write(flat.tobytes())
            file.write(remap.ravel()[tris].astype('<i4').tobytes())

    used = {p.material_index for p in mesh.polygons}
    material_index, = used
    tree = obj.material_slots[material_index].material.node_tree
    shader = next(n for n in tree.nodes if n.type == 'BSDF_PRINCIPLED')
    node = shader.inputs['Base Color'].links[0].from_node
    image = node.image.packed_file.data
    # Blender packs the JPEG with up to three alignment bytes after its EOI marker.
    # The existing Unity material already uses the exact JPEG through that marker.
    albedo = Path(__file__).resolve().parents[1] / 'Assets/TerrainCueLab/ForestFloorAlbedo.jpg'
    jpg = albedo.read_bytes()
    if not jpg.endswith(b'\xff\xd9') or not image.startswith(jpg) or len(image) - len(jpg) > 3:
        raise ValueError(f'{path.name} uses a different Base Color from the packaged forest-floor material.')
    bvh = BVHTree.FromPolygons(xyz.tolist(), corners[triangles].tolist(), all_triangles=True)
    samples = []
    for z in range(0, 401, 5):
        for x in (-100, 0, 100):
            hit, _, _, _ = bvh.ray_cast((x, 1000, z), (0, -1, 0), 2000)
            samples.append(dict(x=x, z=z, y=None if hit is None else hit.y))
    return dict(layout=name, file=path.name, sourceSha256=digest(path.read_bytes()), sourceVertices=len(coords),
                triangles=len(tris), unityVertices=len(vertices), originMeters=origin.tolist(), albedo=albedo.name,
                albedoSha256=digest(jpg), packedAlbedoSha256=digest(image), minCm=xyz.min(0).tolist(), maxCm=xyz.max(0).tolist(), samples=samples)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('source', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args(sys.argv[sys.argv.index('--') + 1:])
    args.output.mkdir(parents=True, exist_ok=True)
    results = [convert((args.source / f'nav_rug_{key}.blend').resolve(), name, args.output)
               for key, name in LAYOUTS.items()]
    (args.output / 'reference.json').write_text(json.dumps(results, indent=2) + '\n')
    print('Exported four forest-floor meshes and their independent Blender ray samples.')
