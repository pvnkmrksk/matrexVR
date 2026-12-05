<p align="center">
  <img src="docs/site/assets/favicon.svg" width="64" height="64" alt="MATREX VR">
</p>
<h1 align="center">MATREX VR</h1>
<p align="center"><strong>Closed-loop virtual environments for quantitative animal behaviour research</strong></p>
<p align="center">Nine experimental modalities · Multi-rig LED &amp; monitor routing · Lossless JSON + GUI + MCP · Self-documenting recordings &amp; Same-Build Replay</p>

<p align="center">
  <a href="https://github.com/pvnkmrksk/matrexVR/releases"><img src="https://img.shields.io/github/v/release/pvnkmrksk/matrexVR?style=flat-square&amp;label=release&amp;color=176b67" alt="Latest published release"></a>
  <a href="ProjectSettings/ProjectVersion.txt"><img src="https://img.shields.io/badge/Unity-6000.3.16f1-34445c?style=flat-square&amp;logo=unity&amp;logoColor=white" alt="Unity 6000.3.16f1"></a>
  <a href="https://github.com/pvnkmrksk/matrexVR/releases"><img src="https://img.shields.io/badge/platforms-Windows%20%C2%B7%20macOS%20%C2%B7%20Linux-596579?style=flat-square" alt="Windows, macOS and Linux"></a>
  <a href="https://pvnkmrksk.github.io/matrexVR/manual/"><img src="https://img.shields.io/badge/docs-0.5.0%20manual-176b67?style=flat-square&amp;logo=readthedocs&amp;logoColor=white" alt="Online documentation"></a>
  <a href="CITATION.cff"><img src="https://img.shields.io/badge/research-cite_this_software-596579?style=flat-square" alt="Software citation"></a>
</p>
<p align="center">
  <a href="https://pvnkmrksk.github.io/matrexVR/"><strong>Website</strong></a> ·
  <a href="docs/five-minute-start.md"><strong>5-Minute Quick Start</strong></a> ·
  <a href="docs/experimental-modalities.md"><strong>9 Modalities</strong></a> ·
  <a href="docs/optomotor.md"><strong>Optomotor Sweeps</strong></a> ·
  <a href="docs/satellite-terrain-rwt.md"><strong>Satellite Terrain (RWT)</strong></a> ·
  <a href="https://pvnkmrksk.github.io/matrexVR/manual/"><strong>Manual</strong></a> ·
  <a href="https://github.com/pvnkmrksk/matrexVR/releases"><strong>Downloads</strong></a>
</p>

---

**MATREX VR** (**MATRIX: Matrix Architecture for Terraforming Realistic Environments in X**, spanning land, water, and air) is a cross-platform Unity (`6000.3.16f1`) virtual-reality platform for tethered flight, spherical-treadmill walking, and multi-animal collective-behaviour experiments (`VR1`–`VR16`). It links real-time tracking streams to calibrated visual environments, records synchronized poses, populations, skies, and configuration snapshots with an automatic per-run `README.md`, and reconstructs every trial read-only in **Same-Build Replay**.

<p align="center"><img src="docs/site/assets/experiment-loop.svg" width="960" alt="Experiment loop: animal movement is measured by an external tracker, MATREX VR updates the visual world on up to 16 rigs, and complete configurations, data, and sky provenance are archived for analysis and replay."></p>

---

## Nine Experimental Modalities

Every modality is configured through the same visual **Stimulus Studio**, lossless JSON workspace (`ConfigWorkspace`), and opt-in **29-tool MCP server** ([full recipes & parameter guide](docs/experimental-modalities.md)):

| # | Modality | Scene(s) & Units | Core Capabilities & Shipped Examples |
| :-: | :--- | :--- | :--- |
| **1** | **[Optomotor Gratings & Sweeps](docs/optomotor.md)** | `Optomotor` (`°`, `cpr`, `°/s`, `Hz`) | Full 360° × 180° spherical enclosure; `Sine`, `Square`, `Sawtooth`, `Checkerboard`, and `RandomDots` waveforms; linear Michelson contrast; `Yaw`/`Pitch`/`Roll` axes; counterbalanced log2 speed, spatial-frequency, and contrast sweeps (`Examples/Optomotor/`). |
| **2** | **Simple Visual Stimuli (Dots, Bars, Bands)** | `Choice`, `Kannadi`, `Optomotor` (`cm` or `°`) | Constant-subtense `ScalingCylinder` vertical stripes, 360° duty-cycle fixation bars, world- or angular-sized `Dot` fields (`bogongVisual`), and coherent moving bands (`Examples/Choice/`, `Examples/Vincent/`). |
| **3** | **2-Way & *N*-Object Choice + `.glb` Uploads** | `Choice`, `Choice_Selwyn`, `Choice_desync` (`cm` / `m`) | Binary (A/B) or arbitrary *N*-object arrays; self-contained `.glb` upload & Blender import; polar or Cartesian placement, physical `targetSizeMeters`, `groundOnTerrain`, per-rig `visibilityMatrix`, and asynchronous `time`/`area` triggers (`Examples/Models/`, `Examples/DynamicChoice/`). |
| **4** | **Complex Forest, Swarms & Rugosity** | `Choice_Selwyn`, `TerrainChoice_*`, `TerrainCueLab`, `Choice_Forrest`, `Kannadi` | Grounded multi-tree clutter corridors, 2D/3D von Mises or trajectory-replayed swarms (`SwarmData/`), **Kannadi (ಕನ್ನಡಿ)** hexagonal live-peer mirror matrices, and decoupled visual vs physical terrain relief (`Examples/Rugosity/`, `Examples/Kannadi/`). |
| **5** | **3D-Scanned Landscape Mesh Navigation** | `Choice`, `Choice_desync`, `Choice_Hangar3d` | Navigate *inside* photogrammetry/LiDAR meshes (`3dHangar` or custom `.glb` with `enableCollider: true`) with canopy-safe floor raycasting so walking/flying rigs track the understory floor without snapping onto ceilings or branches. |
| **6** | **Real-World 360° Photospheres** | `Choice`, `Choice_Selwyn`, `Kannadi`, `Choice_desync` | Equirectangular or horizon panoramas (`skyboxPath` from Google Street View, 360° cameras, phones, or rendered cue-ablation sets `Photosphere/LSM.png`–`___.png`) with `panoramaRotationDegrees` (`0–360°`) and automatic `Skyboxes/` archival. |
| **7** | **Milky Way & Arbitrary Earth Night Sky** | `Choice_Selwyn`, `Choice`, `Kannadi` | Offline NASA/Goddard SVS + ESA/Gaia star sphere oriented via Astronomy Engine for any `latitude`, `longitude`, `date`, `localTime` (`"now"` or fixed), `utcOffsetHours`, `northYawDegrees`, and `exposure` (`Examples/Flight/`). |
| **8** | **[Continental Satellite Terrain (RWT)](docs/satellite-terrain-rwt.md)** | `Choice_Selwyn` + custom RWT scenes (`1 unit = 1 m`) | Multi-tens-of-kilometres SRTM elevation + satellite orthoimagery (`nearClipPlane: 0.05 m`, `farClipPlane: 65000 m`), `aglHeight` flight/walking, seamless neighbor tiles, and RWT-free runtime portability. |
| **9** | **Heading Assessment, Gain & Auto-Trim** | All scenes (`[0, 360°)`) | Independent `closedLoopOrientation`/`closedLoopPosition`, trial `gain`, Kinefly flight-gated rolling median `autoTrimSettings`, continuous circular `headingReference` (`meanHeadingDegrees`, resultant *r*, cross-block `saveAs`/`headingReferenceId`), and 20 Hz ZMQ v2 telemetry. |

| Choice & forest | Satellite terrain & Milky Way | Kannadi · ಕನ್ನಡಿ |
| :---: | :---: | :---: |
| [![Choice forest scene](docs/site/assets/gallery/forest-choice.jpg)](https://pvnkmrksk.github.io/matrexVR/manual/gallery.html#forest-choice) | [![Selwyn terrain and Milky Way](docs/site/assets/gallery/milky-way-terrain.jpg)](https://pvnkmrksk.github.io/matrexVR/manual/gallery.html#milky-way-terrain) | [![Kannadi mirror matrix](docs/site/assets/gallery/kannadi.jpg)](https://pvnkmrksk.github.io/matrexVR/manual/gallery.html#kannadi) |

---

## 5-Minute Quick Start (No Hardware Required)

1. **Download & extract:** Grab the latest archive for **Windows**, **macOS**, or **Linux** from [GitHub Releases](https://github.com/pvnkmrksk/matrexVR/releases) and extract the entire ZIP to a writable folder. No Unity Editor or Python installation is required to run the player.
2. **Launch the demo:** Open `MATREX VR.exe` (Windows), `MATREX VR.app` (macOS), or `MATREX VR.x86_64` (Linux; pass `-configure` if an existing profile has `autoStart: true`). On a fresh profile, select **Night sky → Start demo**.
3. **Explore & stop:** Steer with **Arrow keys** and **A / D** (`Ctrl+Space` toggles forward autopilot; `Tab` toggles the operator HUD). After ~30 seconds, press **Escape** once (or **Back to setup**) and wait for recording finalization to finish.
4. **Inspect & replay:** Open **Replay & Data** in the left rail, inspect the generated run `README.md`, and click **Replay selected** (`Space` play/pause, `Left/Right` seek, switch between **God's-eye** overview and animal viewports).

For live acquisition, open **Hardware & Rigs** to configure `VR1`–`VR16` display layouts (LED panels or multi-monitor), tracker backends ([**Rekkefly**](https://github.com/pvnkmrksk/rekkefly) / `Kinefly` for flight; [**HejjéTrac**](https://github.com/pvnkmrksk/hejjetrac) / `FicTrac` for walking), and native video recording. Full walkthroughs: [Five-minute start](docs/five-minute-start.md) · [Getting started](docs/getting-started.md) · [Tracker integration](docs/tracker-integration.md).

---

## Optomotor Parameter Quantification & Sweep Recipes

In `Optomotor`, every stimulus step in `stimuli[]` specifies exact physical grating and motion quantities across the 360° spherical enclosure ([complete chapter & derivations](docs/optomotor.md)):

- **Spatial wavelength & frequency:** `frequency` `f` (cycles / 360° revolution, `cpr`) sets azimuthal period `λ_θ = 360° / f` and angular spatial frequency `f_s = f / 360` cycles/deg (`cpd`).
- **Angular velocity & temporal frequency:** `speed` `|ω|` (`deg/s`) and `clockwise` (`true` = `+ω`, `false` = `−ω` around `Yaw`, `Pitch`, or `Roll`) produce open-loop temporal frequency `f_t = |ω| · f / 360` Hz (e.g. `f = 16 cpr`, `|ω| = 36 °/s` → `λ_θ = 22.5°`, `f_t = 1.60 Hz`).
- **Linear Michelson contrast & waveforms:** `I(θ, t) = I_mean · [1 + c · W(f · θ − φ(t))]` with `contrast` `c ∈ [0, 1]`, `waveform` `W ∈ {"Sine", "Square", "Sawtooth", "Checkerboard", "RandomDots"}`, `dutyCycle` `d ∈ [0, 1]` (set `f = 1, Square, d = Δθ / 360°` for a single bar of width `Δθ`), and chromatic endpoints `color1` / `color2`.
- **Closed-loop retinal slip:** When `closedLoopOrientation: true`, `ω_slip = ω_drum − ω_animal` is logged alongside `DrumAngleDeg`, `SpatialWavelengthDeg`, `SpatialFrequencyCpd`, and `TemporalFrequencyHz`.

```json
{
  "title": "Optomotor · Counterbalanced Log2 Speed Sweep",
  "loop": false,
  "stimuli": [
    { "duration": 10.0, "waveform": "Sine", "frequency": 16.0, "contrast": 1.0, "speed": 36.0, "clockwise": true,  "rotationAxis": "Yaw", "closedLoopOrientation": false },
    { "duration": 5.0,  "waveform": "Sine", "frequency": 16.0, "contrast": 1.0, "speed": 0.0,  "clockwise": true,  "rotationAxis": "Yaw", "closedLoopOrientation": false },
    { "duration": 10.0, "waveform": "Sine", "frequency": 16.0, "contrast": 1.0, "speed": 36.0, "clockwise": false, "rotationAxis": "Yaw", "closedLoopOrientation": false }
  ]
}
```

Ready-to-run sweeps in `Assets/StreamingAssets/Examples/Optomotor/` (and the interactive **Sweep Builder** in `Stimulus Studio`) cover log2 speed (`4.5–288 °/s`), log2 spatial frequency (`2–128 cpr`), Michelson contrast (`0.02–1.0`), and 3-axis `Yaw`/`Pitch`/`Roll` protocols.

---

## Self-Documenting Recordings & Same-Build Replay

Every experiment writes a sealed timestamped directory under `RunData/<yyyyMMdd_HHmmss>/` containing:

- **`README.md` (auto-generated per run):** Human- and script-readable dataset guide summarizing run timing/outcome, `VR1`–`VR16` hardware & animal metadata, coordinate frames (`+X` right/east, `+Y` up, `+Z` forward/north; `cm` vs `m`), executed stimulus/phase schedule, SHA-256 file inventory, **exact per-file CSV and `.matpop` column dictionaries**, and copy-paste Python (`pandas` + `tools/unpack_population.py`) loader snippets.
- **Immutable provenance & streams:** `recording_manifest.json`, `config_manifest.json`, `Configs/Snapshots/` (exact consumed JSON, `.glb`, texture, and trajectory bytes), `Skyboxes/` (generated/loaded panoramas + UTC manifests), `presentations.jsonl`, `world_state.jsonl`, `AnimalMetadata.json`, per-rig `*.csv`, binary `MATPOP02` `*.matpop` population logs, and optional synchronized tracker video (`media_manifest.json`).
- **Read-only Same-Build Replay:** Reopen any finalized folder via **Replay & Data** or `--replay-session <folder>` ([replay guide](docs/replay.md) · [contract](docs/same-build-replay-contract.md) · [data formats](docs/data-formats.md)).

---

## Local MCP Automation, Satellite Terrains & AI-Agent Extension

- **JSON & MCP Agent Control (`tools/matrex_control_mcp.py`):** Launch MATREX with `--control-dir /abs/path/control` to expose **29 strict MCP tools and 3 read-only JSON resources** over the official Python MCP SDK (`mcp==2.3.0`, stdio, zero network ports). GUI, JSON, and MCP share one `ConfigWorkspace` with optimistic revisions and undo history ([MCP guide](docs/ai-control.md)).
- **Adding Satellite Terrains ([docs/satellite-terrain-rwt.md](docs/satellite-terrain-rwt.md)):** Step-by-step workflow using Unity's **Real World Terrain** plugin to generate SRTM + orthoimagery tiles into `Assets/RWT_Result/<Site>/` (`1 unit = 1 m`, `<= 95 MiB`/file) so scenes build and replay on any machine without RWT installed.
- **Extending MATREX with Coding Agents ([AGENTS.md](AGENTS.md) & [docs/agents/custom-experiments.md](docs/agents/custom-experiments.md)):** Structured **4-Tier Extension Playbook** (Tier 1 zero-code JSON/assets → Tier 2 schema parameter → Tier 3 RWT/mesh scene → Tier 4 `IInSceneSequencer` + `IReplayStateParticipant`) guarded by `python3 tools/validate_extension_contracts.py`.

### Build from source (macOS local preview)

Install **Unity 6000.3.16f1** (plus Rust & reviewed companion archives for native companion bundling; see [tools/native_patches/README.md](tools/native_patches/README.md)):

```sh
git clone https://github.com/pvnkmrksk/matrexVR.git
cd matrexVR
python3 tools/validate_extension_contracts.py
python3 tools/build_local_desktop.py
```

Launch `Preview/Open MATREX VR.command` (`Preview/Config` and `Preview/RunData` persist across rebuilds). Software validation suites use synthetic or archived inputs; physical camera calibration, display routing, and LED scanout timing must always be verified on the experimental apparatus ([release history](docs/releases.md)).

---

## Tracking Ecosystem, Licensing & Citation

- **Ecosystem:** [**Rekkefly**](https://github.com/pvnkmrksk/rekkefly) (wing-angle flight) · [**HejjéTrac**](https://github.com/pvnkmrksk/hejjetrac) (spherical-treadmill walking) · [**Daari Deepa**](https://pvnkmrksk.github.io/trajectory-dashboard/) (optional live ZMQ telemetry & trajectory viewer) · [Credits & third-party notices](docs/project-credits.md).
- **Cite MATREX VR:** Use [CITATION.cff](CITATION.cff) alongside the exact release tag or Git commit SHA recorded in `recording_manifest.json` ([citation & sky credits](https://pvnkmrksk.github.io/matrexVR/manual/citation.html)).
