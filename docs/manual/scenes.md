# Scenes and capabilities

A **scene** supplies authored geometry, rig templates, and a controller (`IInSceneSequencer`). An **experiment JSON** supplies stimulus, sky, and motion parameters. A **sequence JSON** orders blocks, durations, gains, and phase groups. Prefer configuring a new JSON recipe or `.glb` asset in an existing scene before authoring a new Unity scene; see [Nine experimental modalities](../experimental-modalities.md).

## Compact desktop scene set

| Scene | World scale | Purpose & controller |
| --- | --- | --- |
| `ControlScene` | UI only | Operator Studio (`ConfigWorkbench`), hardware setup, pre-experiment, and run launcher (`MainController`) |
| `Optomotor` | Angular (`°`) | Full 360° × 180° grating/dot enclosure and parameter sweeps (`OptomotorSceneController`; [optomotor guide](../optomotor.md)) |
| `Choice` | `1 unit = 1 cm` | Binary (A/B) or *N*-object choice assays, bars (`ScalingCylinder`), custom `.glb` models, panoramas, and night skies (`ChoiceController`) |
| `Choice_desync` | `1 unit = 1 cm` | Per-animal asynchronous multi-step sequences, time/area triggers, adaptive staircases, and Ant `PathGround` (`DynamicSequenceController`) |
| `Choice_Selwyn` | `1 unit = 1 m` | 59.4 × 51.5 km Snowy Mountains satellite terrain (`near=0.05`, `far=65000`), AGL flight, forest clutter, swarms, and Milky Way (`ChoiceController`) |
| `Choice_Forrest` | `1 unit = 1 cm/m` | Multi-species dense forest landmark environment (`ChoiceController`) |
| `Choice_Hangar3d` | Mesh scale | 3D-scanned photogrammetry interior/landscape environment (`ChoiceController`) |
| `Kannadi` | Configurable (`worldUnitsPerMetre`) | **Kannadi (ಕನ್ನಡಿ)** hexagonal peer-mirror matrix (`Mirror`), generated/replayed populations (`Swarm`), and combined (`Mixed`) collective VR (`Kannadi`) |
| `TerrainCueLab` | `1 unit = 1 m` | Independent visual vs navigation surface, height, and body-tilt decoupling (`ChoiceController` + `RugosityWorld`) |
| `TerrainChoice_RoughLeft_SmoothRight` | `1 unit = 1 cm` | Forest-floor spatial choice: rough left / smooth right with 5 cue-decoupling presets (`RugosityWorld`) |
| `TerrainChoice_SmoothLeft_RoughRight` | `1 unit = 1 cm` | Counterbalanced smooth left / rough right layout (`RugosityWorld`) |
| `TerrainChoice_BothSmooth` | `1 unit = 1 cm` | Both-smooth spatial control (`RugosityWorld`) |
| `TerrainChoice_BothRough` | `1 unit = 1 cm` | Both-rough spatial control (`RugosityWorld`) |
| `Rugosity_RS` | `1 unit = 1 cm` | Preserved historical `RS` / `Flat` rugosity scene (`RugosityWorld`) |
| `ReplayScene` | Archived scene | Read-only Same-Build Replay timeline, God's-eye overview, first-person feeds, and tracker video (`ReplayController`) |

Legacy sequences naming `"sceneName": "Swarm"` automatically resolve to `"Kannadi"` with `populationMode: "Swarm"` via `SceneCompatibility`.

## Choice objects, bars, `.glb` models, and scanned meshes

`ChoiceController` and `DynamicSequenceController` place any number of objects (`objects[]`) using built-in catalog prefabs (`Cylinder`, `ScalingCylinder`, `Sphere`, `Cube`, `tree01`, `3dHangar`, etc.) or self-contained `.glb` models (`modelPath`), with Cartesian `position` or egocentric `polar` coordinates, `targetSizeMeters` or `visualAngleDegrees` sizing, `groundOnTerrain` mesh-bottom placement, and `enableCollider` for walking/flying inside 3D-scanned meshes.

## Swarm populations

Generated populations use canonical `agentCount`, `agentSpeed`, and `agentSpeedStdDev` fields (while retaining `numberOfLocusts`, `locustSpeed`, and `locoSpeed` compatibility aliases). Support spans 2D walking bands, 3D von Mises migratory flocks (`Bogong` physical flapping moths or constant-angle `Dot`s), `agentGroups[]` mixtures, and recorded `SwarmData/*.csv` trajectory playback ([generated swarms](../generated-bogong-swarm.md) · [swarm playback](../swarm-playback.md)).

## Kannadi: the mirror matrix

**ಕನ್ನಡಿ (Kannadi) means “mirror” in Kannada.** In `Mirror` and `Mixed` modes, `Kannadi` replicates live-tracked peer animal poses across `numberOfRings` hexagonal rings (`0` rings = 1 body per visible peer; `1` ring = 7 bodies; `2` rings = 19 bodies) spaced by `hexRadius`. The `visibilityMatrix` (`N × N` observer-by-source matrix, diagonal off by default) controls exactly which peer populations each `VR1`–`VR16` observer sees, enabling seamless transitions from private swarm entrainment (`preStimulus`) to live social coupling (`stimulus`).

## Night sky, panoramas, and terrains

Any `Choice`, `Choice_Selwyn`, `Kannadi`, or `Optomotor` block can select uniform background color, an explicit 360° or horizon panorama (`skyboxPath` + `panoramaRotationDegrees`), or an offline astronomical `nightSky` computed from observer latitude, longitude, date/UTC, and `northYawDegrees`. Panorama backgrounds supply distant visual cues only; navigable relief comes from Unity `Terrain` tiles ([adding satellite terrains](../satellite-terrain-rwt.md)), `RugosityWorld` surfaces ([rugosity guide](../rugosity.md)), or `MeshCollider`-enabled `.glb` scans.

## Optomotor

`OptomotorSceneController` drives a closed 360° × 180° spherical grating/dot shader across `Sine`, `Square`, `Sawtooth`, `Checkerboard`, and `RandomDots` waveforms with linear Michelson contrast and `Yaw`/`Pitch`/`Roll` rotation; see [Optomotor & parameter sweeps](../optomotor.md).

## Scene extension boundary

When existing scenes and JSON/asset parameters suffice, stay in Tier 1 (JSON + `.glb`/panorama). To add new satellite terrains or custom controllers, follow [Satellite terrains (RWT)](../satellite-terrain-rwt.md) and [Custom experiments & agent harness](../agents/custom-experiments.md).
