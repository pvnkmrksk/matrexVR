# Forest-floor choice and terrain rugosity

Choose a **Forest floor** experiment in the sequence library. Each preset starts the ant at the midpoint across the flat approach, facing between a mirrored pair of Tree01 beacons. Each sequence runs four 30-second blocks, in the order **RR** (both rough), **RS** (rough left, smooth right), **SR** (smooth left, rough right) and **SS** (both smooth). Left and right are from the ant’s starting viewpoint.

## Load one treatment and run all four spatial patterns

| Experiment | Visible floor | Eye height follows | Pitch and roll follow | Physical collider |
| --- | --- | --- | --- | --- |
| **Terrain-following walk** | Selected layout | Visible relief | Terrain slope | Selected layout |
| **Flat level walk** | Flat | Flat floor | Level | Flat |
| **Level gaze over terrain** | Selected layout | Visible relief | Level | Flat |
| **Terrain-following over flat ground** | Lowered plane | Hidden relief | Hidden layout’s slope | Selected layout |

![Four side views from the flat runway onto a rough patch, with walking eye height marked and arrows showing gaze](forest-floor-evidence/eye-and-gaze.png)

The rows follow sketches 1–4 in the [original drawing](forest-floor-evidence/experiment-sketch.png). Each starts on the level runway. The bracket measures **1.7 cm vertically from the ground the ant follows to its eye**. The arrows show the intended gaze cue at the same positions across rows. The live presets blend nearby terrain normals and ease changes in tilt across sharp seams. In the third experiment the eye follows the visible relief while gaze stays horizontal. In the fourth, both eye height and gaze follow the hidden relief. The ant sees a textured plane below it. [Scalable schematic (SVG)](forest-floor-evidence/eye-and-gaze.svg)

The fourth experiment places the visible plane at the **1st percentile of ground height** for each layout. The bake samples the highest supported surface in each 1 × 1 cm horizontal cell, including the runway, and skips holes. The plane sits below about 99% of that area. The visible plane is measured on the original mesh. The live eye follows a smoothed height profile and can pass below the plane in deep troughs. The table gives the original mesh reference with exact, unsmoothed eye height.

| Layout | Visible plane relative to runway | Sampled area with eye below plane at 1.7 cm |
| --- | ---: | ---: |
| RR · both rough | −12.63 cm | 0.375% |
| RS · rough left | −11.00 cm | 0.420% |
| SR · rough right | −11.07 cm | 0.426% |
| SS · both smooth | −5.38 cm | 0.094% |


## Configure a block

Select a block and open its forest-floor layout control. Choose **Layout** and **Experiment**, then **Apply to block**. The four sequence files live in `Examples/Rugosity/sequence-<experiment>.json`. Each block points to its own editable config under `Examples/Rugosity/<experiment>/`, for example `level-gaze-over-terrain/RS.json`. The four conditions use Unity prefabs and share the same imported world. The scene identifies the selected relief even when the visible floor is flat.

![Forest floor configuration dialog with layout and experiment selectors](forest-floor-evidence/selector.png)

The default eye height is **1.7 cm** above the sampled walking surface. **Eye height smoothing** rounds ledges in the eye path with a 1.5 cm sampling grid in the three relief-following presets. The rendered Blender mesh and physical colliders retain their original relief. Set this control to zero for exact mesh clearance. In the two slope-following presets, **Gaze smoothing radius** averages terrain normals within 1 cm, then **Gaze response** eases the tilt over time. **Flat level walk** keeps a fixed height and horizon. Adjust **Eye height above ground** to change the clearance. In `AboveGround` mode a positive experiment-level `aglHeight` takes precedence for both walking and flying. A zero or omitted value uses `rugosity.clearanceCm`. Acquisition presets use closed-loop tracking. To explore with the keyboard, turn off closed-loop position and orientation in a copy.

## Geometry and verification

The four evaluated Blender meshes include the runway, mirrored patches, authored relief and UVs. Smooth patches retain their original relief. The flat control uses a level surface with the forest-floor texture. The import applies each Blender world transform and the metric scene scale, then converts metres to centimetres once. One Unity walking unit is 1 cm. The terrain spans about 566 × 680 cm. Unity +Z points toward the choice, with the start at X = Z = 0, two metres from the entry edge. At Z = 140 cm the source mesh has a 2.39 cm wide opening centered on the runway axis. Along the axis it extends from Z = 138.18 to 141.59 cm. The follower holds its last supported position over a hole. Steer toward either tree to pass the opening.

The [16-layout camera sheet](forest-floor-evidence/animal-views.png) shows the actual Unity front-camera views from probes on both sides. The setup, clearance, heading and repeatable player test are described below.

![Front camera on the runway facing both Tree01 beacons on the both-rough layout](forest-floor-evidence/runway-start.png)

From the runway, the trees are 100 cm either side of center and 220 cm ahead. Each is about 40.5 cm tall. The left tree is mirrored horizontally. The trunk bases follow the visible floor in each experiment.

The four Unity meshes ship with this source checkout. Run the scene checks and plot their measurements in a fresh disposable project using Unity 6000.3.16f1 and Python with Matplotlib. On macOS:

```sh
FOREST_CHECK="$PWD/.local/forest-floor-check"
UNITY="/Applications/Unity/Hub/Editor/6000.3.16f1/Unity.app/Contents/MacOS/Unity"
python3 tools/build_local_desktop.py --prepare-only --project "$FOREST_CHECK/project"
"$UNITY" -batchmode -projectPath "$FOREST_CHECK/project" \
  -executeMethod TerrainTreatmentValidation.Run -logFile "$FOREST_CHECK/terrain-validation.log"
python3 tools/plot_forest_floor_profiles.py "$FOREST_CHECK/project/forest-floor-validation/results.json"
```

Open `forest-floor-profiles.png` beside `results.json` to compare the original visible surface, height reference and exact eye path along the left and right tracks. The JSON also contains the centerline samples. The illustrated runway transition above can be regenerated with `python3 tools/plot_forest_floor_profiles.py --schematic --output eye-and-gaze.svg`. For a measured close-up, supply the Unity report and add `--condition-example` to plot all four conditions on the same rough transect. The arrows show the recorded gaze direction projected into the forward/vertical plane, with its angle preserved. The close-up uses the same centimeter scale on both axes. The full matrix exaggerates height to show the profile of each track. To exercise the sequence-builder controls, run `ForestFloorWorkbenchValidation.Run` in the disposable project.

To compare against the original Blender geometry, set `FOREST_SOURCE` to the directory containing all four .blend files and `BLENDER` to the compatible Blender executable. The exporter evaluates the meshes and records source hashes, dimensions and independent ground-height samples. Re-import and validate in the disposable project. The optional `-forestFloorSource` argument enables comparison with the Blender samples.

```sh
FOREST_SOURCE="$HOME/Downloads/navrug_terrains"
"$BLENDER" --background --factory-startup --python-exit-code 1 \
  --python tools/export_forest_floor.py -- "$FOREST_SOURCE" "$FOREST_CHECK/source"
"$UNITY" -batchmode -projectPath "$FOREST_CHECK/project" \
  -executeMethod ForestFloorBuilder.Import -forestFloorSource "$FOREST_CHECK/source" \
  -quit -logFile "$FOREST_CHECK/import.log"
"$UNITY" -batchmode -projectPath "$FOREST_CHECK/project" \
  -executeMethod TerrainTreatmentValidation.Run -forestFloorSource "$FOREST_CHECK/source" \
  -logFile "$FOREST_CHECK/source-validation.log"
python3 tools/plot_forest_floor_profiles.py "$FOREST_CHECK/project/forest-floor-validation/results.json"
```

Run `python3 tools/build_forest_floor_presets.py --check` to verify the four sequence files and their sixteen row configs against the preset generator.

To exercise a built macOS player with isolated config and recording directories, run the packaged experiment smoke test with a new output folder.

```sh
python3 tools/test_forest_floor_player.py --app "/path/to/MATREX VR.app" --output .local/forest-player-check
```

For the signed macOS operator preview, use the built app and its full Git revision. The command creates a new versioned folder with its own editable setup and launcher. It opens **Terrain-following over flat ground** with keyboard controls. You can select any of the four experiments in the sequence library.

```sh
python3 tools/package_forest_floor_preview.py --app "/path/to/MATREX VR.app" --revision "$(git rev-parse HEAD)"
```

The standalone test accepts `--trial-seconds 0` to run the four packaged sequences at their full duration. Add `--blender-export "$FOREST_CHECK/source"` to check off-runway poses against the Blender export.

To validate moving trajectories, use NumPy and Matplotlib with the FF01 export and Unity geometry report from the commands above. This test drives a straight approach toward each beacon, records all 32 combinations, checks each frame against the independently smoothed Blender geometry, bounds abrupt changes in height and rotation, and plots eye elevation over time.

```sh
python3 tools/test_forest_floor_trajectories.py --app "/path/to/MATREX VR.app" \
  --blender-export "$FOREST_CHECK/source" \
  --geometry-report "$FOREST_CHECK/project/forest-floor-validation/results.json" \
  --output .local/forest-trajectory-check --revision "$(git rev-parse HEAD)"
```

### Signed macOS player validation

The signed player completed all sixteen 30-second blocks and finalized all four recordings. Every recorded pose matched the world-state frame and the selected presentation. The Unity transect shows how the four experiments change eye height and gaze at the same positions across a rough patch. [Measured eye heights and gaze](forest-floor-evidence/mixed-mode-poses.png)

In an earlier preview on a locked Mac with its display asleep, App Nap reduced the frame rate after one minute. In a single 85-second flat-floor trial, the player averaged 57.8 frames/s during the first minute and 13.3 frames/s during seconds 65–84. With the process argument `-NSAppSleepDisabled YES`, it averaged 57.8 frames/s in both windows. The preview launcher and macOS player test pass that argument on launch. For another macOS launcher, include it after `--args` when using `open`. Physical LED scanout requires a check at the apparatus. [Frame timing by trial and launch setting](forest-floor-evidence/macos-frame-cadence.png)

## Procedural TerrainCueLab walkthrough

For the separate procedural lab, choose `Examples/Rugosity/sequence.json` through **ControlScene**. It runs the four main conditions followed by three isolation controls, 30 seconds each, looping. Each condition starts at X = −60, Z = 0, facing +X, and moves at 5 cm/s. This crosses the rough/smooth boundary automatically. Arrow keys and A/D allow movement and steering; Ctrl+Space toggles autopilot. Turning or reverse input changes the route.

Files under `Assets/StreamingAssets/Examples/Rugosity/`:

- `sequence.json`: seven walkthrough conditions.
- `sequence-four-conditions.json`: only the four primary mesh combinations.
- `sequence-spatial-patterns.json`: matched visual/navigation geometry with four spatial patterns.
- `sequence-legacy-rugosity.json`: the earlier six conditions in the unchanged Rugosity_RS scene.

![Procedural TerrainCueLab cross-sections with a 1 cm eye clearance](terrain-cue-four-conditions.png)

This figure shows the historical TerrainCueLab’s 1 cm walkthrough. The October [camera audit](terrain-matrix-visual-review-20261027.md) also used the procedural terrain. Blue marks the visible surface, dashed orange marks navigation height and purple arrows show the eye position and heading. The forest-floor experiments use the authored Blender relief and a 1.7 cm starter setting.

The previous Selwyn sequence remains at `Examples/Sequences/selwyn-before-rugosity.json`.

For direct authoring, use **Tools → Rugosity → Open terrain cue lab**, or open `Assets/Scenes/TerrainCueLab.unity`. Select **Terrain cues — select to tune**:

1. Press Play and edit the surface dropdowns, height/orientation modes, clearance and normal response. Changes apply live without restarting.
2. If running a sequence, choose **InspectorOnly** to prevent the next trial from replacing your tuning. Builds always honor JSON.
3. **Keep current settings in scene after Stop** captures the current snapshot and restores it after Play ends. Save the scene afterward. Click again if you change more settings before stopping.
4. **Copy effective rugosity JSON** copies the settings. **Save rugosity into choice JSON…** preserves the other choice fields; phased documents receive `stimulus.rugosity`.

The lab's authored scene pose remains the canonical linear walkthrough. Its cameras now use the standard configured rig: start through **ControlScene** so a MainController supplies the apparatus layout. A directly opened scene without a loaded system configuration keeps stimulus cameras disabled, matching other configured scenes. In Edit mode, changing the Inspector updates visibility/collider roles; **Preview pose at current rig positions** applies height and orientation and supports Undo. Existing RS scenes do not acquire this component automatically.

## Apparatus routing and recordings

The earlier lab used a hand-created fullscreen camera with no `ViewportSetter` and no `DataLogger`. That bypassed configured LED face order, pixel dimensions, display offsets and rig duplication, and could produce a run with no playable pose rows. `TerrainCueLab` and the four new scenes now share the ordinary `VR1` prefab, including `ViewportSetter`, `ClosedLoop` and `DataLogger`. `RuntimeRigRegistry` creates the configured number of animals; every clone is discovered by the terrain controller. Each rig therefore uses the system JSON's camera allow-list, display routing and panel rectangles. Desktop preview uses its configured single front view.

The October 2026 version of `TerrainChoiceRuntimeValidation.Run` exercised the procedural choice environment through MainController, with simulated stationary input. Its 64 trials covered the 16 treatments on one LED rig, four horizontal rigs, four vertical rigs and one desktop rig. [Historical results](terrain-choice-runtime-validation-results.json) include panel routing, terrain following, saved poses and replay reconstruction. The [historical texture provenance](terrain-texture-provenance.json) describes the procedural lab’s 4096 × 4096 ground image.

## Configuration and isolation controls

The following JSON is a procedural TerrainCueLab walkthrough with a 1 cm eye height. An empty `heightSurface` inherits collision in AboveGround mode. An empty `normalSurface` inherits collision in SurfaceNormal mode. WorldUp keeps the rig level.

```json
{
  "objects": [],
  "closedLoopPosition": false,
  "closedLoopOrientation": false,
  "initialPosition": { "x": -60, "y": 1, "z": 0 },
  "initialRotation": { "x": 0, "y": 90, "z": 0 },
  "resetPositionOnStart": true,
  "resetRotationOnStart": true,
  "autopilotEnabled": true,
  "autopilotSpeed": 5,
  "rugosity": {
    "enabled": true,
    "visualSurface": "RoughSmooth",
    "collisionSurface": "Flat",
    "heightSurface": "",
    "normalSurface": "",
    "heightMode": "AboveGround",
    "orientationMode": "SurfaceNormal",
    "centimetersPerUnit": 1,
    "clearanceCm": 1,
    "normalRadiusCm": 0,
    "normalSamples": 5,
    "tiltResponse": 0
  }
}
```

Optional overrides separate the camera's height and orientation effects:

| Choice file | Height | Orientation | Purpose |
| --- | --- | --- | --- |
| `control-height-only.json` | AGL over RoughSmooth, despite Flat collision | WorldUp | Up/down movement without pitch/roll |
| `control-tilt-only.json` | Absolute world Y = 1 | RoughSmooth normal | Tilt without vertical movement; Flat visual surface |
| `control-fixed-pose.json` | Absolute world Y = 1 | WorldUp | Visible RoughSmooth geometry with fixed height and level orientation |

The old `visual-rs-level-agl.json` is the earlier **height-only** experiment, not a pure flat-navigation condition: it deliberately follows the visible RS terrain for height despite Flat collision. It remains supported with that explicit meaning.

Precedence at every trial/phase boundary is **authored scene settings → choice/phase patch → sequence patch**. Omitted or null fields preserve the authored baseline; an empty height/normal ID means “inherit collision.” A new trial starts from the authored baseline, so previous overrides do not leak. Config is not reapplied every frame; Inspector changes remain until the next boundary. `enabled: false` restores authored renderer/collider states and releases pose control. Disabling the component also releases control without changing other scenes.

| Setting | Meaning |
| --- | --- |
| `visualSurface` | Rendered geometry |
| `collisionSurface` | Physical collider set and default navigation reference |
| `heightSurface` / `normalSurface` | Optional independent references for isolation controls |
| `heightMode` | `AboveGround` adds clearance to the reference; `Absolute` uses fixed world Y |
| `orientationMode` | `SurfaceNormal` follows the reference normal; `WorldUp` removes pitch/roll |
| `clearanceCm` | Vertical clearance in centimeters when experiment-level AGL is off |
| `centimetersPerUnit` | 1 for centimeter scenes; 100 for meter scenes |
| `absoluteHeight` | Fixed world Y in scene units |
| `heightSmoothingCm` | Grid spacing for a continuous eye-height reference above ground; 0 samples the exact mesh |
| `normalRadiusCm` | Spatial averaging radius; 0 samples the center alone |
| `normalSamples` | Additional ring samples, 1–32 |
| `tiltResponse` | 0 is exact; positive values smooth the up vector, in inverse seconds |

Heading is preserved even while orientation is smoothed. Keyboard/autopilot and tracking translation use a horizontal movement frame while the terrain controller owns the pose. Terrain-induced pitch/roll therefore does not reduce horizontal speed or introduce steering. Legacy delayed pose resets are skipped for explicitly enabled rugosity trials. `MigrationMotion` retains its wind but yields height correction while rugosity is active.

## Use existing terrain assets

A RugositySurface explicitly registers Terrain components, MeshFilters for sampling, Renderers for appearance and Colliders for physical roles. Register alternatives on a RugosityWorld; assign rig targets or let it find this scene's ClosedLoop rigs. Keep GameObjects active so visibility and collision remain independent. Do not include unrelated trees, animals or scenery in these arrays.

Sampling reads the assigned geometry even when hidden or when its colliders are disabled. This is a **kinematic ground follower**, not a Rigidbody locomotion or wall/cave solver. Meshes need Read/Write enabled. TerrainData supports holes and boundaries and must remain world-up. Mesh sampling supports transforms/nonuniform scale; call `InvalidateGeometry()` after modifying vertex data in place. The highest vertical ground intersection is selected. Missing ground or walking outside the navigation footprint retains the last valid position.

In the older `visual-terrain_navigation-flat.json` walkthrough the eye follows a flat plane. Visible peaks can rise above that path. The Level gaze over terrain experiment instead follows the visible terrain’s height.

Effective config and Inspector changes are recorded as `RUGOSITY_STATE` messages and, with a MasterDataLogger, appended to `rugosity_states.jsonl` with UTC time and frame number. The normal config archive preserves the input files.

## Procedural lab checks

Use a **disposable project copy** containing the `KANNADI_VALIDATION_COPY` marker. The runners may rewrite test sequence/system configs there. Do not run them against the authoring project.

```sh
Unity -batchmode -projectPath /path/to/disposable-copy \
  -executeMethod RugosityValidation.Run -logFile /tmp/terrain-cues.log
Unity -batchmode -projectPath /path/to/disposable-copy \
  -executeMethod RugosityValidation.RunLegacy -logFile /tmp/terrain-cues-legacy.log
Unity -batchmode -projectPath /path/to/disposable-copy \
  -executeMethod TerrainCueSequenceValidation.Run -logFile /tmp/terrain-cues-sequence.log
```

Do not add `-quit`; the runners exit after Play/Edit checks. Restore the active sequence from the example before testing the full sequence runner, because it shortens durations in its disposable copy.

The new checks compare sampled heights to **independent Unity MeshCollider ray intersections**, verify the four spatial profiles, clearance above visible geometry, renderer/collider selection, heading under smoothing, centimeter conversion, transformed meshes, hidden TerrainData, bounds, Inspector/config precedence and retention after Stop. Autopilot traversal goes through actual Keyboard movement and LateUpdate. A separate run starts ControlScene and advances all seven trials through the real MainController. The unchanged older scene is tested with its original six files.

Results and native camera renders are kept beside this guide. `terrain-cue-cross-sections.json` records the sampled geometry and poses used by `tools/draw_terrain_cues.py` to regenerate the PNG/SVG schematic. Hardware timing and live tracking are outside these checks.

### Verified on 25 October 2026

- Unity 6000.3.16f1: **4,570** new-lab checks passed, including independent collider intersections, synthetic tracking displacement, analytic normal checks, 60 traversal frames per condition, and keeping Inspector settings after Stop.
- Original Rugosity_RS scene: **2,391** checks passed with its six unchanged configs.
- Actual ControlScene auto-start: **43** checks passed across all seven conditions, using shortened durations only in the disposable copy.
- Inherited Choice/night-sky regression: **70** checks passed.
- Static validation: **84** JSON templates/examples, **88** scene/catalog dependency files, unique GUIDs, preserved archive hashes and build registration passed.

On the measured new-lab traversal, matched terrain and hidden terrain both moved from approximately **1.002 to 1.799 cm** in world Y with up to **9.53°** tilt. Flat navigation stayed at **1 cm with 0° tilt** despite the visible bumps. The height-only and tilt-only controls isolate those effects as intended.
