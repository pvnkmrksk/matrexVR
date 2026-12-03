"""Generate compact animated bilateral-band fields for the MATREX walking battery.

A field has 32 track origins. Tracks with the same longitudinal phase and
velocity share a moving transform. Their bodies are merged into one mesh per
appearance epoch. Replacements become visible only when that lane wraps.
"""
import hashlib
import json
import math
import struct
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from locust_cue_assets import SOURCE, decode_glb, encode_glb

WIDTH, LENGTH, SPEED, FIELD_END = 43.2, 28.1, 2.0, 61.0
GAIT_SAMPLES, STRIDE = 8, 1.5
EVENTS = (16.0, 38.0)
COMPONENTS = {5126: "<f4", 5123: "<u2", 5121: "u1"}
DIMS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


def unit(a):
    return a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-20)


def rotation(q):
    x, y, z, w = unit(np.asarray(q))
    return np.array([[1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w)],
                     [2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w)],
                     [2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)]])


def pose_at(keys, values, t, quaternion):
    i = max(1, min(len(keys) - 1, int(np.searchsorted(keys, t))))
    f = float(np.clip((t - keys[i-1]) / (keys[i] - keys[i-1]), 0, 1))
    a, b = values[i-1:i+1]
    if quaternion:
        dot = float(a @ b)
        if dot < 0:
            b, dot = -b, -dot
        if dot < 0.9995:
            theta = math.acos(dot)
            return (math.sin((1-f)*theta)*a + math.sin(f*theta)*b) / math.sin(theta)
    return (1-f)*a + f*b


@lru_cache(maxsize=1)
def source_mesh():
    raw = SOURCE.read_bytes()
    provenance = json.loads(SOURCE.with_suffix(".provenance.json").read_text())
    if hashlib.sha256(raw).hexdigest() != provenance["sha256"]:
        raise ValueError("Locust GLB differs from its source provenance")
    gl, binary = decode_glb(raw)

    def buffer(i):
        view = gl["bufferViews"][i]
        offset = view.get("byteOffset", 0)
        return binary[offset:offset+view["byteLength"]]

    def array(i):
        a = gl["accessors"][i]
        return np.frombuffer(buffer(a["bufferView"]), dtype=COMPONENTS[a["componentType"]],
                             count=a["count"]*DIMS[a["type"]], offset=a.get("byteOffset", 0)).reshape(a["count"], -1)

    p = gl["meshes"][0]["primitives"][0]
    attr = {k: array(v) for k, v in p["attributes"].items()}
    indices = array(p["indices"]).reshape(-1, 3)
    skin = gl["skins"][0]
    ibm = array(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1)
    animation = gl["animations"][0]
    channels = []
    for c in animation["channels"]:
        s = animation["samplers"][c["sampler"]]
        channels.append((c["target"]["node"], c["target"]["path"], array(s["input"]).ravel(), array(s["output"])))
    poses, norms = [], []
    for phase in range(GAIT_SAMPLES):
        nodes = [dict(n) for n in gl["nodes"]]
        for i, key, times, vals in channels:
            nodes[i][key] = pose_at(times, vals, times[-1]*phase/GAIT_SAMPLES, key == "rotation")
        matrices = {}

        def visit(i, parent):
            n = nodes[i]
            mat = np.eye(4)
            mat[:3, :3] = rotation(n.get("rotation", [0,0,0,1])) @ np.diag(n.get("scale", [1,1,1]))
            mat[:3, 3] = n.get("translation", [0,0,0])
            matrices[i] = parent @ mat
            for child in n.get("children", []):
                visit(child, matrices[i])

        for root in gl["scenes"][gl.get("scene", 0)]["nodes"]:
            visit(root, np.eye(4))
        bones = np.stack([matrices[i] for i in skin["joints"]]) @ ibm
        blend = (bones[attr["JOINTS_0"]] * attr["WEIGHTS_0"][:, :, None, None]).sum(axis=1)
        poses.append((blend @ np.c_[attr["POSITION"], np.ones(len(blend))][:, :, None])[:, :3, 0])
        norms.append(unit((blend[:, :3, :3] @ attr["NORMAL"][:, :, None])[:, :, 0]))
    poses = np.stack(poses)
    # Centre the body at a fixed track origin, using the same offset for every gait pose.
    poses[:, :, 2] -= (poses[0, :, 2].min() + poses[0, :, 2].max()) / 2
    poses[:, :, 1] -= poses[:, :, 1].min()
    areas = []
    for vertices in poses:
        yz = vertices[:, [2, 1]]
        pixel_scale = 100
        pixels = np.rint((yz-yz.min(axis=0))*pixel_scale).astype(int)
        mask = Image.new("1", tuple((pixels.max(axis=0)+1).tolist()))
        draw = ImageDraw.Draw(mask)
        for tri in pixels[indices]:
            draw.polygon([tuple(pt) for pt in tri], fill=1)
        areas.append(np.count_nonzero(np.asarray(mask))/pixel_scale**2)
    radius = math.sqrt(float(np.mean(areas))/math.pi)
    image = gl["images"][0]
    return (poses, np.stack(norms), attr["TEXCOORD_0"], indices,
            bytes(buffer(image["bufferView"])), radius, provenance["sha256"])


@lru_cache(maxsize=1)
def sphere():
    radius = source_mesh()[5]
    vertices, triangles = [], []
    n, m = 16, 10
    for j in range(m + 1):
        a = math.pi*j/m
        for i in range(n):
            b = math.tau*i/n
            vertices.append([math.sin(a)*math.cos(b), math.cos(a), math.sin(a)*math.sin(b)])
    for j in range(m):
        for i in range(n):
            a, b = j*n+i, j*n+(i+1)%n
            if j != 0:
                triangles.append((a, b, a+n))
            if j != m-1:
                triangles.append((a+n, b, b+n))
    normals = np.array(vertices)
    positions = normals*radius + [0, radius, 0]
    return positions, normals, np.zeros((len(normals), 2)), np.array(triangles)


def phase_offset(phase_seed):
    digest = hashlib.sha256(str(phase_seed).encode()).digest()
    return int.from_bytes(digest[:4], "big") / 2**32 * LENGTH


def timeline(parity, row, sign, seed):
    start = ((row + parity/2)*LENGTH/4 + phase_offset(seed)) % LENGTH
    s = 1 if sign == "+" else -1
    first = (LENGTH-start if s == 1 else start) / SPEED
    wraps = []
    t = first
    while t <= FIELD_END:
        if t > 1e-6:
            wraps.append(t)
        t += LENGTH/SPEED
    return start - LENGTH/2, s, wraps


class Writer:
    def __init__(self):
        self.binary = bytearray()
        self.views = []
        self.arrays = []
        self.cache = {}

    def buffer(self, data):
        self.binary.extend(b"\0" * (-len(self.binary) % 4))
        self.views.append(dict(buffer=0, byteOffset=len(self.binary), byteLength=len(data)))
        self.binary.extend(data)
        return len(self.views) - 1

    def array(self, values, kind, component=5126):
        a = np.asarray(values, dtype=COMPONENTS[component]).reshape(-1, DIMS[kind])
        data = np.ascontiguousarray(a).tobytes()
        key = (kind, component, data)
        if key not in self.cache:
            self.cache[key] = len(self.arrays)
            self.arrays.append(dict(bufferView=self.buffer(data), componentType=component, type=kind, count=len(a),
                                    min=a.min(axis=0).tolist(), max=a.max(axis=0).tolist()))
        return self.cache[key]


def build_field(side, states, directions, swap_kind, seed):
    poses, normals, uv, indices, texture, radius, source_hash = source_mesh()
    w = Writer()
    img = w.buffer(texture) if any("G" in state for state in states) else None
    nodes = [{"name":"Field", "children":[]}]
    meshes, mesh_cache, channels, samplers = [], {}, [], []

    def channel(node, path, times, values, kind, interp="LINEAR"):
        samplers.append(dict(input=w.array(times,"SCALAR"), output=w.array(values,kind), interpolation=interp))
        channels.append(dict(sampler=len(samplers)-1, target=dict(node=node,path=path)))

    def mesh(members, forms, s):
        key = (tuple(members), tuple(forms), s)
        if key in mesh_cache:
            return mesh_cache[key]
        primitives = []
        has_legs = any(form != "D" for form in forms)
        for black in (False, True):
            ps, ns, uvs, faces = [], [], [], []
            delta_p = [[] for _ in range(GAIT_SAMPLES-1)]
            delta_n = [[] for _ in range(GAIT_SAMPLES-1)]
            offset = 0
            for idx, form in zip(members, forms):
                if (form != "G") != black:
                    continue
                d, r = divmod(idx, 4)
                # Positive glTF X imports as negative Unity X. Depth grows away from the animal.
                x = (1 if side == "left" else -1) * ((d+.5)*WIDTH/8-WIDTH/2)
                if form == "D":
                    p, n, tex, faces_i = sphere()
                    sequence = np.broadcast_to(p, (GAIT_SAMPLES, *p.shape))
                    normal_seq = np.broadcast_to(n, (GAIT_SAMPLES, *n.shape))
                else:
                    phase = (3*d+r+seed) % GAIT_SAMPLES
                    orient = np.array([s, 1, s])  # proper 180-degree yaw for a negative-Z track
                    sequence = np.roll(poses, -phase, axis=0)*orient
                    normal_seq = np.roll(normals, -phase, axis=0)*orient
                    tex, faces_i = uv, indices
                ps.append(sequence[0] + [x, 0, 0])
                ns.append(normal_seq[0])
                uvs.append(tex)
                faces.append(faces_i.astype(np.int32)+offset)
                if has_legs:
                    for k in range(1, GAIT_SAMPLES):
                        delta_p[k-1].append(sequence[k]-sequence[0])
                        delta_n[k-1].append(normal_seq[k]-normal_seq[0])
                offset += len(sequence[0])
            if not ps:
                continue
            primitive = dict(attributes=dict(POSITION=w.array(np.concatenate(ps),"VEC3"),
                                              NORMAL=w.array(np.concatenate(ns),"VEC3"),
                                              TEXCOORD_0=w.array(np.concatenate(uvs),"VEC2")),
                             indices=w.array(np.concatenate(faces),"SCALAR",5123), material=int(black))
            if has_legs:
                primitive["targets"] = [dict(POSITION=w.array(np.concatenate(p),"VEC3"),
                                             NORMAL=w.array(np.concatenate(n),"VEC3"))
                                        for p,n in zip(delta_p, delta_n)]
            primitives.append(primitive)
        entry = dict(primitives=primitives)
        if has_legs:
            entry["weights"] = [0.]*(GAIT_SAMPLES-1)
        meshes.append(entry)
        mesh_cache[key] = (len(meshes)-1, has_legs)
        return mesh_cache[key]

    stride_times = np.arange(math.floor(FIELD_END*GAIT_SAMPLES/STRIDE)+1)*STRIDE/GAIT_SAMPLES
    weights = np.eye(GAIT_SAMPLES)[np.arange(len(stride_times)) % GAIT_SAMPLES, 1:]
    # The extra second keeps both gait and translation defined past the 60 s trial.
    groups = []
    for parity in (0,1):
        for r in range(4):
            for direction in "+-":
                members = [d*4+r for d in range(parity,8,2) if directions[d*4+r] == direction]
                if not members:
                    continue
                start,s,wraps = timeline(parity,r,direction,seed)
                lane = len(nodes)
                nodes.append(dict(name=f"Track_{parity}_{r}_{direction}", children=[]))
                nodes[0]["children"].append(lane)
                t, z = [0.], [start]
                for wrap in wraps:
                    if wrap > .00002:
                        t.append(wrap - .00001)
                        z.append(s * (LENGTH / 2 - SPEED * .00001))
                    t.append(wrap)
                    z.append(-s * LENGTH / 2)
                if FIELD_END > t[-1]+.00001:
                    t.append(FIELD_END)
                    z.append(((start + s * SPEED * FIELD_END + LENGTH / 2) % LENGTH) - LENGTH / 2)
                channel(lane,"translation",t,[[0,0,v] for v in z],"VEC3")
                times = [0.] + ([next(v for v in wraps if v >= e) for e in EVENTS] if swap_kind == "turnover" else [])
                looks = [tuple(state[i] for i in members) for state in states]
                groups.append(dict(slots=members, direction=direction, initialZ=start, changeTimes=times[1:]))
                for look in dict.fromkeys(looks):
                    index, animated = mesh(members, look, s)
                    body = len(nodes)
                    nodes.append(dict(name="Bodies_"+str(body),mesh=index))
                    nodes[lane]["children"].append(body)
                    if len(set(looks)) > 1:
                        # Keep a positive scale on hidden nodes. Zero scale yields singular skin matrices
                        # in some importers. The residual is orders below a physical display pixel.
                        vis = [[1.]*3 if current == look else [0.000001]*3 for current in looks]
                        nodes[body]["scale"] = vis[0]
                        channel(body,"scale",times,vis,"VEC3","STEP")
                    if animated:
                        channel(body,"weights",stride_times,weights.ravel(),"SCALAR")
    gmat = dict(name="Gregarious",pbrMetallicRoughness=dict(metallicFactor=0,roughnessFactor=1))
    if img is not None:
        gmat["pbrMetallicRoughness"]["baseColorTexture"] = dict(index=0)
    bmat = dict(name="Black",pbrMetallicRoughness=dict(baseColorFactor=[.012,.012,.012,1],metallicFactor=0,roughnessFactor=1))
    doc = dict(asset=dict(version="2.0",generator="MATREX bilateral swarm barrage"),
               scene=0, scenes=[dict(nodes=[0])], nodes=nodes, meshes=meshes, materials=[gmat,bmat],
               animations=[dict(name="March",samplers=samplers,channels=channels)],
               buffers=[dict(byteLength=len(w.binary))], bufferViews=w.views, accessors=w.arrays,
               extras=dict(sourceSHA256=source_hash, side=side, states=states, directions=directions,
                           phaseSeed=seed,dotRadiusCm=radius, groups=groups))
    if img is not None:
        doc.update(images=[dict(bufferView=img,mimeType="image/jpeg")], textures=[dict(source=0)])
    return encode_glb(doc,w.binary)


def write_field(config_dir, side, states, directions, swap_kind, phase_seed):
    if not states:
        return None
    if (side not in ("left","right") or len(directions)!=32 or set(directions)-set("+-")
            or any(len(s)!=32 or set(s)-set("GBD") for s in states)
            or (swap_kind,len(states)) not in (("static",1),("turnover",3))):
        raise ValueError("Invalid bilateral field specification")
    signature = json.dumps([side,states,directions,swap_kind,phase_seed], separators=(",",":")).encode()
    name = hashlib.sha256(signature).hexdigest()[:16]
    rel = f"Models/SwarmBarrage/{side}-{name}.glb"
    path = Path(config_dir)/rel
    if not path.exists():
        path.parent.mkdir(parents=True,exist_ok=True)
        path.write_bytes(build_field(side,states,directions,swap_kind,phase_seed))
    return rel
