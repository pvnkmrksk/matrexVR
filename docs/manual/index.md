# MATREX VR manual

MATREX VR (**v0.5.0**) connects real-time animal tracking to quantitative closed-loop virtual environments in Unity (`6000.3.16f1`). Use this manual to run experiments from a standalone desktop archive, configure any of the nine experimental modalities, interpret self-documenting recordings, automate runs over MCP, or extend the source.

## Choose your starting point

| Goal | Start here |
| --- | --- |
| Try a hardware-free demo, save a run, and replay it | [Five-minute start](../five-minute-start.md) |
| Browse all 9 experimental modalities & starter recipes | [Nine experimental modalities](../experimental-modalities.md) and [native gallery](gallery.md) |
| Quantify optomotor gratings & run parameter sweeps | [Optomotor & parameter sweeps](../optomotor.md) |
| Install, configure hardware, and connect trackers | [Getting started](../getting-started.md), [Configuration studio](../configuration-ui.md), and [Tracker integration](../tracker-integration.md) |
| Add a new satellite terrain with Real World Terrain | [Satellite terrains (RWT)](../satellite-terrain-rwt.md) |
| Extend MATREX VR with custom experiments or AI coding agents | [Custom experiments & agent harness](../agents/custom-experiments.md) and [Agent guides](../agents/README.md) |
| Automate configuration, runs, and replay via MCP | [Agent and MCP control](../ai-control.md) |
| Understand runtime ownership, cameras, and motion | [Runtime architecture](architecture.md), [Component index](components.md), [Rigs and viewports](viewports.md), [ClosedLoop](closed-loop.md), and [Input contracts](input-contracts.md) |
| Look up any schema property path | [Full generated schema atlas](generated/schema-index.md) and [Parameter reference](../configuration-reference.md) |
| Read exported data, `<run>/README.md`, and Same-Build Replay | [Recording pipeline](recording-pipeline.md), [Saved data formats](../data-formats.md), and [Replay a recorded run](../replay.md) |

## End-to-end signal flow

1. **Hardware & Rigs (`system_config.json`):** Assigns `VR1`–`VR16` routing identities, tracker ZMQ endpoints/modes (`Rekkefly`/`Kinefly` flight or `Hejjetrac`/`FicTrac` walking), and `ViewportSetter` LED-panel or monitor layouts.
2. **Sequence & Stimuli (`sequenceConfig.json` + experiment JSON):** Chains scenes and phases (`preStimulus` → `stimulus` → `postStimulus`) through one shared lossless `ConfigWorkspace` across GUI, JSON, and MCP.
3. **Closed-loop execution:** `ZmqListener` decodes tracker packets on background workers; `ClosedLoop`, `MigrationMotion`, and `StimulusHeadingReference` update rig poses on the Unity main thread; scene controllers render isolated or shared stimuli.
4. **Self-documenting archival:** `MasterDataLogger` and `RecordingSessionFinalizer` drain all pose CSVs, `MATPOP02` `.matpop` streams, `Configs/Snapshots/`, and `Skyboxes/`, generate `<run>/README.md` (`DatasetReadmeGenerator`), and seal `recording_manifest.json`.
5. **Read-only Same-Build Replay:** `ReplayController` reconstructs animal trajectories, first-person views, sky panoramas, populations, and synchronized tracker video without live hardware or source mutation.

An **animal** is the biological subject driving a rig (`AnimalID`, `speciesName`); an **agent** is a simulated, mirrored (**Kannadi · ಕನ್ನಡಿ**), or replayed virtual individual; `VR1`–`VR16` are hardware routing keys.

## Coordinates, units, and evidence boundaries

Unity world axes are **+X right/east**, **+Y up**, and **+Z forward/north**, with positive yaw turning `+Z` clockwise toward `+X`. Arena walking and forest-floor rugosity scenes (`Choice`, `TerrainChoice_*`, `Rugosity_RS`) use **centimetres (`1 unit = 1 cm`)**; satellite terrain and migration scenes (`Choice_Selwyn`, `TerrainCueLab`) use **metres (`1 unit = 1 m`)**.

Software validation suites establish parser, lifecycle, rendering, and replay invariants under synthetic or archived inputs; physical camera calibration, display mapping, and LED scanout timing must always be verified on the experimental apparatus ([hardware checks](hardware.md) · [citation](citation.md) · [downloads](../site/index.html#downloads)).
