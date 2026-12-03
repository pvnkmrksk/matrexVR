# Vincent’s 2025 locust mesh and gait

`locust-2025.npz` is a rendering cache of the historical locust Blender asset already distributed in this repository. It contains cm-scale skin positions, split vertex normals, loop UVs, indices, the unposed skeleton mesh and 180 whole-body gait samples. It contains no subject data. `tools/vincent_band_assets.py` checks the cache and original JPEG against their SHA-256 digests before building bands. These precomputed data let ordinary users regenerate each field using Python, NumPy and Pillow. Blender is needed only to rebuild the body cache.

| Input | SHA-256 |
| --- | --- |
| `Assets/Prefabs/Locust/Locust.blend` at historical git revision `423392ed`, byte identical to the existing `Assets/Prefabs/Locust/Locust.blend1` | `0bcb3b0f0b909fa0a8ec458ceddc8b521387fea1f851cc9d7de6c34f5a1fc311` |
| Gregarious diffuse JPG at that revision and in the current repository | `fbf8492990d938bd3bcd430446d948629cce8bab1083a4ea325eb55fabe92c13` |
| Exported cache, Blender 3.6.4 | `08ffc04de7c41377d1733dfe8a35081e1cb9110bcbd8800bbf9a4099fd05d277` |

From the repository root, reproduce the cache in a temporary directory. The exporter checks the historical `.blend1` digest, opens the file in Object Mode, records the unposed mesh, and samples `ArmatureAction` at every integer source frame from 1 through 180 at 120/1.001 fps. Object Mode is important because the file was saved in Edit Mode. The gait period is the elapsed time between the first and last sample, approximately 1.493158 s. GLB fields interpolate between these samples. Blender vertex coordinates map to glTF `(x,z,-y)` in cm. The original ground-relative vertical coordinates and orientation are retained. The head faces positive z. A commit dated 12 November 2025 (`a5a8d188`) replaced the source with a smaller body after the thesis. The preserved backup allows the earlier model to be sampled directly.

```sh
/Applications/Blender.app/Contents/MacOS/Blender -t 1 -b --factory-startup --disable-autoexec \
  --python-exit-code 1 --python tools/export_vincent_locust.py -- /tmp/vincent-locust-2025.npz
shasum -a 256 /tmp/vincent-locust-2025.npz
```

The black material in the 2025 Unity project (`Assets/Materials/Black.mat`, now `Assets/Materials/LocustBlack.mat`) is pure black with metallic and smoothness both 1. Gregarious uses the diffuse JPG, metallic 0 and smoothness 0.5. BA and GA share the animated skin and travel forward. BI and GI retain the rest skin and travel along the same paths. UnityGLTF imports normalized glTF colors and material parameters through the player’s shaders. A different renderer, color-space setting or physical LED calibration can change the image.

The archived `BandSpawner.GenerateHexagonalGrid` at `423392ed` calculates eight columns spaced 5.4 cm apart and six rows spaced `2.7√3` cm apart. Alternate rows are offset by 2.7 cm in x. With `prioritizeNumbers: false`, the source instantiates all 48 positions even though its `numberOfInstances` field reads 32. The `archive` mode preserves this behavior. The optional `thesis32` reconstruction retains four distributed members from each of the eight columns, holding all six depth rows and the same field extents. Vincent’s thesis states 32 per band and does not specify which positions these would have occupied. The GLB metadata identifies every exported site, the model code and both source digests.
