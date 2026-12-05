# Custom experiments & extensible agent harness

Read [AGENTS.md](../../AGENTS.md), the [9 experimental modalities guide](../experimental-modalities.md), and the [same-build replay contract](../same-build-replay-contract.md) before writing code. MATREX VR is designed so external researchers using AI coding agents can add new behavioral paradigms, terrains, and stimuli **without forking core controllers, breaking replay/GUI/MCP parity, or polluting the repository**.

---

## 1. Choose the lowest extension tier that solves the experiment

Always evaluate **Tier 1 → Tier 4** in order and stop at the lowest tier that satisfies the scientific protocol:

| Tier | When to use | Files touched | C# / Rebuild needed? |
| --- | --- | --- | --- |
| **Tier 1: JSON + Portable Assets** | Parameter sweeps, 2-way or *N*-object Choice assays, custom `.glb` 3D objects/scans, 360° photospheres (`skyboxPath`), Milky Way coordinates (`nightSky`), swarm/Kannadi couplings, multi-phase (`preStimulus`/`stimulus`/`postStimulus`) protocols, heading assessment | `Config/` (standalone) or `Assets/StreamingAssets/Examples/<Modality>/` + `.glb` / `.png` / `.csv` | **None** — runs immediately in any published `0.5.0+` desktop player |
| **Tier 2: Additive Config Parameter** | Adding a new numeric/enum/boolean setting or stimulus waveform to an existing modality (`Choice`, `Optomotor`, `Kannadi`/`Swarm`, `Rugosity`, `NightSky`, `DynamicChoice`) | Owning config POCO + controller + `ConfigurationSchemaBuilder.cs` + `schemas.json` + `ConfigWorkspace.cs` + example JSON | **Yes** — C# edit + schema regeneration |
| **Tier 3: New Authored Scene / Satellite Terrain** | New continental satellite terrain via **Real World Terrain** ([step-by-step RWT guide](../satellite-terrain-rwt.md)), new multi-surface `RugosityWorld`, or multi-asset authored Unity scene reusing `ChoiceController` / `Kannadi` | `Assets/Scenes/<Scene>.unity`, `Assets/RWT_Result/<Site>/`, `EditorBuildSettings.asset`, `choice-assets.json`, `ConfigSchema.ForScene` (if non-`choice`) | **Yes** — Unity scene + player build |
| **Tier 4: New Stimulus Controller** | Fundamentally new closed-loop stimulus mechanics that cannot be expressed as objects, shaders, trajectories, or phases inside existing controllers | Dedicated subfolder `Assets/Scripts/<Feature>/` implementing `IInSceneSequencer` + `IReplayStateParticipant` + logger columns + `ConfigSchema.ForScene` + `ConfigurationSchemaBuilder.cs` | **Yes** — full lifecycle + replay + dataset-README parity |

> **Anti-pattern warning:** Never write hardcoded `#if UNITY_EDITOR` C# scripts in `Assets/Scripts/` just to emit a JSON file into `StreamingAssets/`. If you want a parametric sweep generator, either emit standard JSON via a clean Python script in `tools/` or add an undoable `ConfigWorkspace` helper in `ConfigurationUI`.

---

## 2. Step-by-step implementation rules by tier

### Tier 1 — Authoring JSON & portable assets
1. Copy the closest starter from `Assets/StreamingAssets/Templates/` or `Assets/StreamingAssets/Examples/`.
2. Put self-contained `.glb` models (uncompressed GLB 2.0 with embedded PNG/JPEG textures—no Draco/BasisU compression or external `.bin`/texture URIs) in `Models/`, equirectangular or horizon panoramas in `Photosphere/`, and swarm trajectories in `SwarmData/`.
3. Validate with `python3 tools/validate_config_templates.py` (or `matrex_validate_setup` over MCP). All referenced files are automatically snapshotted by `ExperimentConfigFiles` (`RunConfigArchive`) at run start.

### Tier 2 — Adding a parameter to an existing modality
1. **Config POCO:** Add the field/property with a backward-compatible default (so existing JSON files omitting the key keep their exact prior behavior) and a clear `[Tooltip("...")]` attribute with physical units (`degrees`, `deg/s`, `Hz`, `cm`, `metres`).
2. **Validation:** Add range/cross-field checks in the POCO's `Validate()` method and in `Assets/Scripts/ConfigurationUI/ConfigWorkspace.cs` so invalid drafts are caught identically in the GUI, `matrex_validate_setup`, and `matrex_config_replace`.
3. **Schema & GUI/MCP Parity:** Register constraints, units, enums, and `visibleWhen`/`enabledWhen` rules in `Assets/Editor/ConfigurationSchemaBuilder.cs`, regenerate `Assets/Resources/ConfigurationUI/schemas.json` (in Unity via `Tools -> Experiment setup -> Regenerate JSON schemas`), and add plain-English help in `Assets/Resources/ConfigurationUI/field-help.json`.
4. **Controller & Replay:** Apply the parameter in both initial load (`InitializeScene`) and in-scene step transitions (`AdvanceStep`), and ensure `IReplayStateParticipant` / `presentations.jsonl` captures it so Same-Build Replay reproduces the exact visual state.

### Tier 3 — Adding a scene or Real World Terrain
Follow [docs/satellite-terrain-rwt.md](../satellite-terrain-rwt.md) in full:
1. Keep commercial authoring packages (`Assets/Infinity Code/Real World Terrain`), `RWT_Cache/`, and `RealWorldTerrainPrefs.xml` git-ignored; commit only standalone Unity `TerrainData`, `TerrainLayer`, and textures (`< 95 MiB` per file) under `Assets/RWT_Result/<Site>/` with paired `.meta` files.
2. Clone the rig/controller hierarchy from `Choice_Selwyn.unity` (for `1 unit = 1 m` satellite terrains, `nearClipPlane = 0.05`, `farClipPlane = 65000`) or `Choice.unity` (for `1 unit = 1 cm` arena scenes) so `RuntimeRigRegistry` can clone `VR1..VR16` cleanly.
3. Enable the scene in `ProjectSettings/EditorBuildSettings.asset`, list its built-in prefabs/materials in `Assets/Resources/ConfigurationUI/choice-assets.json`, and map its schema in `ConfigSchema.ForScene` (`ChoiceController` scenes default to `"choice"` automatically).

### Tier 4 — Implementing a custom `IInSceneSequencer` controller
Every custom scene controller must satisfy five lifecycle hooks:
1. **`IInSceneSequencer` (`InitializeScene` & `AdvanceStep`):**
   - Support both flat JSON (`ExperimentConfigFiles.ReadAllText(configFile)`) and phased payloads (`ExperimentPhases.IsPhase(parameters) ? ExperimentPhases.Read(parameters)`).
   - Reset/release all generated native Unity objects (`Destroy(mesh)`, `Destroy(material)`, `Destroy(texture)`) on `AdvanceStep` and `OnDestroy` so `reloadScene: false` sequences never leak GPU memory across hundreds of trials.
2. **Deterministic Randomness & Multi-Rig Isolation:**
   - Draw stimulus random numbers from `ExperimentRandom` (never unseeded `System.Random` or unrecorded `UnityEngine.Random`), so `reproducibility.json` and `random_streams.jsonl` document every draw.
   - Place private per-animal visual stimuli on `RuntimeRigRegistry.StimulusLayer(rigIndex)` (`VR1..VR16`), never on the shared default layer unless all animals intentionally share one world object.
3. **Heading Assessment Integration:**
   - When `headingReference.enabled` is true, attach/query `StimulusHeadingReference.For(rig)` and defer or rotate stimulus presentation via `result.Resolve(angle)` / `StimulusHeadingReference.RotateStimulus` without resetting the animal's pose at stimulus onset.
4. **Data Logging & Exported Dataset `README.md`:**
   - Record per-frame or per-transition stimulus parameters through a `DataLogger` subclass or `presentations.jsonl` / `world_state.jsonl` so `DatasetReadmeGenerator` automatically documents the new CSV files and columns in `<run>/README.md` before `RecordingSessionFinalizer` seals `recording_manifest.json`.
5. **Same-Build Read-Only Replay (`IReplayStateParticipant`):**
   - Attach `RecordedWorldStateTarget` (with a stable `Key`) + an `IReplayStateParticipant` component.
   - When `ReplayExecutionContext.Active` is `true`, disable autonomous motion/coroutines/timers/ZMQ/file writes and reconstruct the exact rendered frame in `RestoreReplayState(JToken state)`!

---

## 3. Pre-commit verification checklist

Run these commands from your clean worktree before committing:

```sh
# 1. Repository hygiene, .meta pairing, <95 MiB limit, scene/MCP/template contracts
python3 tools/validate_extension_contracts.py
python3 tools/test_extension_contracts.py

# 2. Offline C# & JSON configuration/compatibility regressions
python3 tools/validate_config_templates.py
python3 tools/test_config_compatibility.py
python3 tools/test_effective_config.py
python3 tools/test_terrain_scene_compatibility.py
python3 tools/test_world_starters.py

# 3. MCP protocol & mailbox regressions
uv run --with mcp==2.3.0 tools/test_matrex_control_mcp.py

# 4. Regenerate & verify static documentation site (when schemas or docs changed)
python3 tools/build_docs_site.py
python3 tools/test_docs_site.py
node tools/test_manual_search.cjs
```

When runtime rendering, scene loading, or replay state changed, also prepare a marked disposable Unity copy (`python3 tools/build_local_desktop.py --prepare-only --project .local/agent-check/project`) and run `SameBuildReplayValidation.Run` / `ExperimentControlValidation.Run` as documented in [runtime.md](runtime.md).
