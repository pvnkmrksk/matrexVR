"""Write the neutral sky and sandy Choice floor for the Vincent reconstruction."""

import io
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image

from locust_cue_assets import encode_glb
from swarm_barrage_assets import Writer

FLOOR_MODEL = 'Models/Vincent/Sand.glb'
SKY_IMAGE = 'Photosphere/Vincent/GrayElevation.png'
FLOOR_Y_CM = 0.025
HALF_EXTENT_CM = 131072
TILE_CM = 16
SAND_SEED = 45701
HORIZON_GRAY = 201
ZENITH_GRAY = 241
SHADOW_QUALITY = 'Very High'


def panorama():
    """Equirectangular grayscale image, identical at every longitude."""
    height = 256
    elevation = (0.5 - (np.arange(height) + 0.5) / height) * np.pi
    # Scale with elevation above the horizon so even the horizontal faces show the gradient.
    gray = HORIZON_GRAY + (ZENITH_GRAY - HORIZON_GRAY) * np.maximum(0, np.sin(elevation))
    pixels = np.broadcast_to(np.rint(gray).astype('uint8')[:, None], (height, height * 2))
    return Image.fromarray(pixels).convert('RGB')


def sand_texture():
    """A low-contrast periodic sand texture with paired left/right texture samples."""
    rng = np.random.default_rng(SAND_SEED)
    width = 256
    frequency = np.fft.fftfreq(width)
    k2 = frequency[:, None] ** 2 + frequency[None, :] ** 2
    spectrum = np.fft.fft2(rng.standard_normal((width, width)))

    def level(sigma):
        smooth = np.fft.ifft2(spectrum * np.exp(-2 * np.pi**2 * sigma**2 * k2)).real
        # Mirroring maps head-on left and right cameras to the same sand underfoot.
        paired = (smooth + smooth[:, ::-1]) / 2
        return (paired - paired.mean()) / paired.std()

    grains = 2.4 * level(0.65) + 2.1 * level(2.4) + 1.5 * level(7)
    # The bright panorama also lights the scene. The native camera clipped the
    # red and green channels of a higher-reflectance test tile under this sun.
    rgb = np.clip(np.rint(np.array([113, 98, 72]) + grains[:, :, None]), 0, 255).astype('uint8')
    return Image.fromarray(rgb)


@lru_cache(maxsize=1)
def floor_glb():
    writer = Writer()
    edge = HALF_EXTENT_CM
    # x/z plane, counter-clockwise seen from above in right-handed glTF space.
    points = [[-edge, 0, -edge], [-edge, 0, edge], [edge, 0, edge], [edge, 0, -edge]]
    textures = [[x / TILE_CM, z / TILE_CM] for x, _, z in points]
    attrs = dict(POSITION=writer.array(points, 'VEC3'), NORMAL=writer.array([[0, 1, 0]] * 4, 'VEC3'),
                 TEXCOORD_0=writer.array(textures, 'VEC2'))
    faces = writer.array([0, 1, 2, 0, 2, 3], 'SCALAR', 5123)
    image = io.BytesIO()
    sand_texture().save(image, 'PNG')
    image_buffer = writer.buffer(image.getvalue())
    material = dict(name='Dry fine sand', pbrMetallicRoughness=dict(
        baseColorTexture=dict(index=0), metallicFactor=0, roughnessFactor=1))
    gltf = dict(asset=dict(version='2.0', generator='MATREX Vincent reconstruction'),
                scene=0, scenes=[dict(nodes=[0])], nodes=[dict(name='World-fixed sand surface', mesh=0)],
                meshes=[dict(primitives=[dict(attributes=attrs, indices=faces, material=0)])],
                images=[dict(bufferView=image_buffer, mimeType='image/png')],
                textures=[dict(source=0, sampler=0)], samplers=[dict(wrapS=10497, wrapT=10497,
                                                                   magFilter=9729, minFilter=9987)],
                materials=[material], accessors=writer.arrays, bufferViews=writer.views,
                buffers=[dict(byteLength=len(writer.binary))],
                extras=dict(tileCm=TILE_CM, halfExtentCm=HALF_EXTENT_CM, seed=SAND_SEED))
    return encode_glb(gltf, writer.binary)


def apply_environment(cfg, config_dir):
    """Apply the same environment to pair, single-band, blank and settling scenes."""
    config_dir = Path(config_dir)
    sky = config_dir / SKY_IMAGE
    if not sky.exists():
        sky.parent.mkdir(parents=True, exist_ok=True)
        panorama().save(sky)
    floor = config_dir / FLOOR_MODEL
    floor_bytes = floor_glb()
    if not floor.exists() or floor.read_bytes() != floor_bytes:
        floor.parent.mkdir(parents=True, exist_ok=True)
        floor.write_bytes(floor_bytes)
    cfg.pop('uniformSkyColor', None)
    cfg.pop('nightSky', None)
    cfg['skyboxPath'] = SKY_IMAGE
    cfg['backgroundColor'] = dict.fromkeys(('r', 'g', 'b'), HORIZON_GRAY / 255)
    cfg['backgroundColor']['a'] = 1
    cfg['sun'] = dict(enabled=True, intensity=1, color=dict(r=1, g=1, b=1, a=1),
                      rotation=dict(x=90, y=0, z=0))
    if not any(obj.get('modelPath') == FLOOR_MODEL for obj in cfg.setdefault('objects', [])):
        cfg['objects'].append(dict(modelPath=FLOOR_MODEL, position=dict(x=0, y=FLOOR_Y_CM, z=0),
                                   rotation=dict(x=0, y=0, z=0), scale=dict(x=1, y=1, z=1)))
    return cfg
