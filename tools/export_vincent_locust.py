"""Run within Blender to sample Vincent's archived animal at its actual frame rate.

blender -b --factory-startup --disable-autoexec --python tools/export_vincent_locust.py -- OUTPUT.npz
"""
import hashlib
from pathlib import Path
import sys

import bpy
import numpy as np


ROOT = Path(__file__).resolve().parents[1]
DONOR = ROOT / 'Assets/Prefabs/Locust/Locust.blend1'
SOURCE_SHA = '0bcb3b0f0b909fa0a8ec458ceddc8b521387fea1f851cc9d7de6c34f5a1fc311'


def export(source, output):
    bpy.ops.wm.open_mainfile(filepath=str(source))
    # The July source was saved in Edit Mode. The historical FBX importer
    # exports Object Mode, where the Armature modifier deforms the walking legs.
    if bpy.context.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    scene = bpy.context.scene
    animal = bpy.data.objects['Locust.001']
    armature = bpy.data.objects['Armature']
    graph = bpy.context.evaluated_depsgraph_get()
    triangles = None
    uvs = None

    def pose():
        nonlocal triangles, uvs
        evaluated = animal.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        try:
            mesh.calc_loop_triangles()
            mesh.calc_normals_split()
            if triangles is None:
                triangles = np.array([face.loops[:] for face in mesh.loop_triangles], dtype=np.uint16)
                uvs = np.array([loop.uv[:] for loop in mesh.uv_layers.active.data], dtype=np.float32)
                uvs[:, 1] = 1 - uvs[:, 1]  # Blender UV origin is at the lower left.
            normal_matrix = evaluated.matrix_world.to_3x3().inverted().transposed()
            p = np.array([(evaluated.matrix_world @ mesh.vertices[loop.vertex_index].co)[:] for loop in mesh.loops])
            n = np.array([(normal_matrix @ loop.normal).normalized()[:] for loop in mesh.loops])
            # Blender -> glTF Y-up, +Z forward. UnityGLTF mirrors the glTF X axis on import.
            return p[:, [0, 2, 1]] * [100, 100, -100], n[:, [0, 2, 1]] * [1, 1, -1]
        finally:
            evaluated.to_mesh_clear()

    scene.frame_set(1)
    armature.data.pose_position = 'REST'
    bpy.context.view_layer.update()
    rest_p, rest_n = pose()
    armature.data.pose_position = 'POSE'
    bpy.context.view_layer.update()
    frames = range(1, 181)
    poses, normals = zip(*(sample_frame(scene, frame, pose) for frame in frames))
    if np.max(np.abs(np.asarray(poses) - poses[0])) < 0.1:
        raise ValueError('The walking action did not deform the mesh')
    output.parent.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(output, positions=np.asarray(poses, dtype=np.float32), normals=np.asarray(normals, dtype=np.float32),
                        restPosition=rest_p.astype(np.float32), restNormal=rest_n.astype(np.float32),
                        uv=uvs, triangles=triangles, frameRate=scene.render.fps / scene.render.fps_base,
                        sourceSHA256=hashlib.sha256(source.read_bytes()).hexdigest())


def sample_frame(scene, frame, pose):
    scene.frame_set(frame)
    return pose()


if __name__ == '__main__':
    if hashlib.sha256(DONOR.read_bytes()).hexdigest() != SOURCE_SHA:
        raise ValueError('Historical Blender file differs from git commit 423392ed')
    destination, = sys.argv[sys.argv.index('--') + 1:]
    export(DONOR, Path(destination))
