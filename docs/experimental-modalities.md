# Nine experimental modalities

MATREX VR supports nine core closed-loop and open-loop experimental modalities out of the box from one unified configuration workspace (`ConfigWorkspace`), lossless JSON schema catalog (`schemas.json`), MCP automation server (`tools/matrex_control_mcp.py`), and Same-Build Replay archive.

---

## Summary matrix

| # | Modality | Primary Scene(s) | Schema ID | World Units | Key Config Blocks | Ready-to-Run Examples (`Assets/StreamingAssets/Examples/`) |
| --- | --- | --- | --- | --- | --- | --- |
| **1** | **[Optomotor gratings & parameter sweeps](optomotor.md)** | `Optomotor` | `optomotor` | angular (`°`, `cpr`, `°/s`, `Hz`) | `stimuli[]` (`waveform`, `frequency`, `speed`, `contrast`, `dutyCycle`, `rotationAxis`) | `Optomotor/frequency-speed-sweep.example.json`, `Optomotor/yaw.example.json`, `Optomotor/pitch.example.json`, `Optomotor/roll.example.json` |
| **2** | **Simple visual stimuli (dots, bars, bands)** | `Choice`, `Kannadi`, `Optomotor` | `choice`, `kannadi`, `optomotor` | `cm` (`Choice`) or angular (`°`) | `objects[]` (`ScalingCylinder`, `Cylinder`, `Sphere`), `bogongVisual` (`shape: "Dot"`), or `Optomotor` (`f=1`, `Square`) | `Choice/binary-cylinders.example.json`, `Vincent/*`, `Swarm/angular-flicker.example.json` |
| **3** | **2-way & *N*-object Choice assays + `.glb` uploads** | `Choice`, `Choice_Selwyn`, `Choice_desync` | `choice`, `dynamic-choice` | `cm` (`Choice`) / `m` (`Choice_Selwyn`) | `objects[]` (`type` or `modelPath`, `position` / `polar`, `scale` / `targetSizeMeters`, `appearance`), `visibilityMatrix` | `Models/*`, `Sequences/custom-models.sequence.json`, `DynamicChoice/*`, `Experiments/PathAnglePilot/*` |
| **4** | **Complex forest, clutter, populations & rugosity** | `Choice_Selwyn`, `TerrainChoice_*`, `TerrainCueLab`, `Choice_Forrest`, `Kannadi` | `choice`, `kannadi`, `rugosity` | `cm` (`TerrainChoice_*`) / `m` (`Choice_Selwyn`, `TerrainCueLab`) | `objects[]` (`groundOnTerrain`), `swarm` / `agentGroups`, `populationMode` (`Swarm`/`Mirror`/`Mixed`), `rugosity` | `Sequences/dense-forest.sequence.json`, `Rugosity/*`, `Sequences/desert-locust-16rig.sequence.json` |
| **5** | **3D-scanned natural landscape mesh navigation** | `Choice`, `Choice_desync`, `Choice_Hangar3d` | `choice`, `dynamic-choice` | mesh-authored (`m` or `cm`) | `objects[]` (`type: "3dHangar"` or `modelPath: "...glb"`, `enableCollider: true`), `aglHeight` | `Choice_desync` (`3dHangar`), custom scanned `.glb` room/canopy meshes |
| **6** | **Real-world 360° photosphere panoramas** | `Choice`, `Choice_Selwyn`, `Kannadi`, `Choice_desync` | `choice`, `kannadi`, `dynamic-choice` | ∞ sky dome (`0–360°` yaw) | `skyboxPath`, `panoramaRotationDegrees`, `nightSky.horizonMaskDegrees` | `Flight/cue-ablation-*.example.json` (`LSM..___`), `Sequences/adaminaby-historical.example.json` |
| **7** | **Milky Way & arbitrary Earth night sky** | `Choice_Selwyn`, `Choice`, `Kannadi` | `choice`, `kannadi` | celestial (`lat`/`lon` `°`, UTC) | `nightSky` (`latitude`, `longitude`, `date`, `localTime`, `utcOffsetHours`, `northYawDegrees`, `exposure`, `advanceWithRealTime`) | `Flight/selwyn-live-sky.example.json`, `Flight/col-de-jaman-night-sky.example.json`, `Flight/chamonix-night-sky.example.json` |
| **8** | **[Continental-scale satellite terrain (RWT)](satellite-terrain-rwt.md)** | `Choice_Selwyn`, custom RWT scenes | `choice` | `1 unit = 1 m` (`farClipPlane: 65000`) | `aglHeight`, `walkingPositionGain: 0.01`, `nearClipPlane`, `farClipPlane`, `nightSky` / `sun` | `Sequences/real-world-terrain.sequence.json`, `Swarm/selwyn-milky-way-swarm-cycle.sequence.json` |
| **9** | **Heading assessment & closed-loop trim modes** | All scenes | all experiment schemas + `sequence` | circular degrees (`[0, 360)`) | `closedLoopOrientation`, `closedLoopPosition`, `gain`, `autoTrimSettings`, `headingReference` (`saveAs`), `headingReferenceId` | `Sequences/kinefly-auto-trim.example.json`, `Sequences/swarm-heading-angles.example.json`, `Swarm/selwyn-milky-way-swarm-cycle.sequence.json` |

---

## Modality details and configuration patterns

### 1. Optomotor stimuli & full parameter sweeps
Presenting 360° sinusoidal, square-wave, sawtooth, checkerboard, or coherent random-dot motion around `Yaw`, `Pitch`, or `Roll` with exact Michelson contrast and counterbalanced CW/pause/CCW sweeps. See the dedicated **[Optomotor quantification & parameter sweeps chapter](optomotor.md)** for full equations (`λ_θ`, `f_s`, `f_t`, retinal slip) and sweep JSONs.

### 2. Simple visual stimuli: dots, vertical bars, and moving bands
Simple reductionist stimuli require no custom scene—configure them directly in JSON:
- **Vertical bar fixation / stripe tracking (`Choice` or `Optomotor`):**
  - *Closed-loop landmark bar in `Choice`:* Add one `ScalingCylinder` or `Cylinder` in `objects[]` with polar coordinates (`"position": {"radius": 100, "angle": 0, "height": 0}`), `"material": "Black"` against `"uniformSkyColor": {"r": 1, "g": 1, "b": 1}`, or enable `visualAngleDegrees` on `ScalingCylinder` to hold constant subtended angular width regardless of walking distance!
  - *Pure angular bar on the 360° sphere in `Optomotor`:* Set `frequency: 1`, `waveform: "Square"`, `contrast: 1.0`, and `dutyCycle: 0.0833` (30° / 360° bar) with `closedLoopOrientation: true` and `speed: 0`.
- **Single or plural dots (`Kannadi`/`Swarm` or `Choice`):**
  - Use `agentVisual: "Bogong"` with `bogongVisual: { "shape": "Dot", "sizeMode": "Angular", "angularSizeDegrees": 2.5, "flickerHz": 0 }` for constant-subtense dots, or `Choice` `Sphere` / Vincent dot-barrage `.glb` recipes (`docs/vincent-dot-barrage.md`).

### 3. Choice assays: 2-way (A/B) or *N*-object placement, `.glb` upload & who-is-where
`ChoiceController` (`Choice`, `Choice_Selwyn`) and `DynamicSequenceController` (`Choice_desync`) accept an arbitrary-length `objects[]` array (`0`, `1`, `2`, or *N* objects):
- **Built-in shapes or custom `.glb` upload:** Set `"type"` to a scene catalog prefab (`Cylinder`, `ScalingCylinder`, `Sphere`, `Cube`, `tree01`, `Lemon Tree 1`, etc.) **or** set `"modelPath": "Models/MyStimulus.glb"` (or import a `.blend` file via **Import Blender…** in the GUI). Self-contained GLB 2.0 files are validated pre-start by `ConfigWorkspace` and archived byte-for-byte in `Configs/Snapshots/` for replay.
- **Setting physical size, scale, and position:**
  - *Cartesian placement:* `"position": {"x": -40, "y": 0, "z": 120}` and `"rotation": {"x": 0, "y": 0, "z": 0}`.
  - *Egocentric polar placement:* `"position": {"radius": 100, "angle": 30, "height": 0}` in `Choice` (`SceneObjectConfig`) or `"polar": {"radius": 100, "angle": 30, "height": 0}` in `Choice_desync` (`DynamicSequenceController`), visualized live on the 2D Top-Down Arena Map in `Stimulus Studio`.
  - *Sizing:* Use `"scale": {"x": 1, "y": 1, "z": 1}` for multiplier scaling, `"targetSizeMeters": 0.15` to normalize an imported `.glb`'s longest bounding-box dimension to an exact physical size, or `"visualAngleDegrees": 15` (`ScaleWithDistance`) for distance-invariant angular size. Set `"groundOnTerrain": true` to rest the mesh's lowest vertex (`bounds.min.y`) cleanly on uneven terrain.
- **Placing who is where across rigs (`VR1`–`VR16`):**
  - Per-rig starting poses (`vrConfigs[]` / `mirrorSpawn`: `"Grid"` or `"Random"`) place each animal independently, while `visibilityMatrix` (`16×16` observer-by-source matrix) controls whether animals run in isolated private arenas or observe specific peers in shared social space.
  - In `Choice_desync`, `sync: false` lets each animal progress independently through `steps[]` using `time` or spatial `area` triggers (`shape: "box"` or `"cylinder"`, `triggerOnExit`, `timeoutSeconds`) and optional `adaptiveDecision` staircases.

### 4. Complex forest scenes, clutter, swarms & visual/physical rugosity
Combine multi-scale landmark clutter, collective agent populations, and decoupled visual vs physical terrain relief:
- **Grounded forest clutter:** `Examples/Sequences/dense-forest.sequence.json` places 90 `tree01` landmarks grounded onto `Choice_Selwyn` relief around an open central flight/walking corridor (`walkingPositionGain: 0.01`, `aglHeight: 1.6`). `Choice_Forrest` provides a dense multi-species forest scene.
- **Populations & Kannadi (`Kannadi.unity`):** Switch seamlessly across `populationMode: "Swarm"` (generated von Mises 2D/3D flocks or recorded `SwarmData/*.csv` trajectories with `agentGroups[]`), `"Mirror"` (**Kannadi · ಕನ್ನಡಿ**, hexagonal rings of live-tracked peer animals), and `"Mixed"` (shared swarm + live peers).
- **Visual vs navigation rugosity (`TerrainCueLab` & `TerrainChoice_*`):** `RugosityConfig` (`visualSurface`, `collisionSurface`, `heightSurface`, `normalSurface`, `heightMode`, `orientationMode`, `clearanceCm`, `textureScale`) independently decouples what the animal *sees* from how its eye height and body pitch/roll follow rough (`RS`/`RoughSmooth`/`RoughRough`) vs flat (`Flat`/`LowPlane`/`SmoothSmooth`) terrain (`docs/rugosity.md`).

### 5. Natural landscape from 3D-scanned environment mesh (inside-mesh navigation)
Navigate inside or through photogrammetry / LiDAR 3D-scanned environments (forest understories, burrows, hangars, rock crevices):
- **Built-in scanned mesh:** `Choice_Hangar3d` and the `3dHangar` prefab (`Assets/28.11.2025 OBJ/`) provide a complete textured 3D scan ready in build settings.
- **Custom 3D scan workflow:** Export your photogrammetry scan (Polycam, RealityCapture, Metashape, Blender) as an uncompressed self-contained `.glb` (`< 95 MiB`), place it in `Config/Models/`, reference it via `modelPath` with `"enableCollider": true` (which generates `MeshCollider` surfaces on imported geometry), and set `aglHeight` (e.g. `0.02`–`1.5` m).
- **Inside-mesh canopy/ceiling safety:** `MigrationMotion` and `RugositySurface` raycast from just above the rig's current eye height (`eyeY + stepUpMargin`) rather than from +∞ skyward, so an animal walking or flying *inside* a 3D-scanned room, tunnel, or forest canopy tracks the floor beneath it rather than snapping onto the roof or upper branches!

### 6. Real-world 360° photosphere panoramas (infinitely distant cues)
Present real-world panoramic imagery captured from a 360° camera (Ricoh Theta / Insta360), smartphone panorama, Blender/Cycles render, or Google Street View equirectangular export as an infinitely distant visual surround:
- Set `"skyboxPath": "Photosphere/adaminaby.png"` (or any `.png`/`.jpg`/`.hdr` inside `Config/Photosphere/` or `StreamingAssets/Photosphere/`, including the 8 cue-ablation panoramas `Photosphere/LSM.png` through `Photosphere/___.png`).
- Use `"panoramaRotationDegrees"` (`0–360°`) to rotate the horizon azimuth (for conflict or cue-rotation assays!) and `nightSky.horizonMaskDegrees` when masking lower elevations.
- Both full 2:1 equirectangular spheres (360° × 180°) and cropped cylindrical/horizon panoramas are mapped without distortion via `NightSky/Panorama.shader` and archived automatically in `Skyboxes/` with SHA-256 provenance for Same-Build Replay.

### 7. Milky Way mode: arbitrary night sky from anywhere on Earth
Generate scientifically calibrated, stars-and-Milky-Way celestial spheres completely offline from the bundled NASA/Goddard SVS + ESA/Gaia J2000 star map and Astronomy Engine (`docs/night-sky.md`):
- Configure `nightSky` on any `Choice`, `Choice_Selwyn`, `Kannadi`, or `Optomotor` block:
  - **Any location on Earth:** `latitude` ([−90°, +90°], south negative) and `longitude` ([−180°, +180°], east positive)—e.g. Australian Snowy Mountains Selwyn (`-35.8944, 148.4539`), Alpine Col de Jaman (`46.4539, 6.9936`), Chamonix (`45.9237, 6.8694`), Konstanz (`47.6896, 9.1881`), or Southern/Northern Hemisphere mirror controls.
  - **Arbitrary epoch & clock:** Explicit `date` (`"yyyy-MM-dd"`), `localTime` (`"HH:mm:ss"` or `"now"`), `utcOffsetHours` (e.g. `11`, `1`, `5.5`) or IANA/Windows `timeZoneId`, `advanceWithRealTime` + `updateIntervalMinutes` (`1–60` min).
  - **Celestial calibration:** `northYawDegrees` (`0–360°`, enabling virtual cue-conflict rotations against magnetic coils!), linear `exposure`, `faintDetailCutoff`, `maskBelowHorizon` + `horizonMaskDegrees`, and `imageWidth` (`1024`, `2048`, `4096`).
- Every generated sky texture, represented UTC timestamp, and observer parameter set is saved under `<run>/Skyboxes/` and restored frame-accurately in Replay.

### 8. Real-world satellite terrain at continental scale
Fly or walk across multi-tens-of-kilometres digital elevation models textured with real satellite orthoimagery:
- **Shipped example (`Choice_Selwyn`):** 59.4 km × 51.5 km two-tile Snowy Mountains satellite terrain (`1 Unity unit = 1 metre`, `nearClipPlane: 0.05 m`, `farClipPlane: 65000 m`), combinable with `nightSky`, `aglHeight` (`10 m`, `100 m`, `1000 m`), `windSpeed`/`windDirection`, and 3D migratory swarms.
- **Adding new regions:** Follow the **[Step-by-step Real World Terrain (RWT) authoring guide](satellite-terrain-rwt.md)** to generate any continental or local field site on Earth into `Assets/RWT_Result/<Site>/` so collaborators and CI builds render it natively without owning the commercial RWT plugin.

### 9. Heading assessment modes, open/closed loop, gain & auto-trim
MATREX VR provides four complementary mechanisms for measuring and referencing animal orientation (`docs/heading-reference-telemetry.md`, `docs/kinefly-auto-trim.md`):
1. **Open-loop vs closed-loop per-axis control & gain:**
   - Independent `closedLoopOrientation` and `closedLoopPosition` switches on every experiment/phase/optomotor step.
   - Flight yaw-rate gain (`sequence.sequences[].gain` or live `+/-` keys), walking displacement/yaw gains (`walkingPositionGain`, `walkingOrientationGain`—e.g. `0.01` to map centimetre treadmill output into metre-scale scenes), force/torque Tirbala gains, and simulated `windSpeed`/`windDirection` vector drift.
2. **Flight gate & automatic Kinefly baseline trim (`autoTrimSettings`):**
   - Rolling mean/median wingbeat symmetry offset estimator (`windowSeconds`, `centerStatistic: "median"`, `aggressiveness`, `maxOffsetRadians`) gated by real-time flight qualification (`flightCheckEnabled`, `flightWingSumThreshold`) so tethered insects are trimmed during baseline flight and frozen (`autoTrim: false`) during test phases.
3. **Continuous circular heading assessment (`headingReference` & `headingReferenceId`):**
   - `StimulusHeadingReference` samples each rig's true rendered heading over `[startOffsetSeconds, startOffsetSeconds + windowSeconds]` without pausing or resetting the animal, computing circular mean meanHeadingDegrees = atan2(meanSin, meanCos) in [0°, 360°) and resultant vector length r in [0, 1], logged to `heading_reference.jsonl` and live ZMQ telemetry (`matrex.telemetry.v2`).
   - Set `"saveAs": "baseline_stars"` in a measurement block, then set `"useHeadingReference": true, "headingReferenceId": "baseline_stars"` on subsequent swarm or landmark blocks (`randomise: false`) to present stimuli at exact angles (0°, ±90°, 180°) relative to each individual animal's own preferred migratory bearing!
