# Working in MATREX VR

MATREX VR is a cross-platform Unity (**6000.3.16f1**, pinned in `ProjectSettings/ProjectVersion.txt`) application for closed-loop animal behaviour experiments across flight, walking, and collective-behaviour apparatuses. The GitHub repository is `pvnkmrksk/matrexVR` (a local checkout may still be named `ledpanelVR`).

## Start each task

1. Read the user's request, this file, and the matching [agent task guide](docs/agents/README.md). When adding or modifying an experiment, scene, stimulus, or parameter, read [custom-experiments.md](docs/agents/custom-experiments.md) first.
2. Inspect `git status --short --branch`, recent commits, and the diff for files you intend to change. Existing edits and untracked files may belong to ongoing work. Start new changes from a clean worktree when unrelated work is present; continue existing work in place when that is the task. Never reset, clean, stash, or broadly stage existing work to make a task easier.
3. Read the implementation before changing code or documentation. Scope searches to explicit source directories (`Assets/Scripts`, `Assets/Editor`, `Assets/StreamingAssets`, `docs`, `tools`); exclude `Library`, `.local`, `.integration`, `.release-work`, `Preview`, `Builds`, and third-party trees.
4. Choose the smallest complete tier from the **4-Tier Extension Rule**:
   - **Tier 1 — Config & Portable Assets (Zero C#):** Author sequence/experiment JSON + self-contained `.glb` models, `Photosphere/` panoramas, or `SwarmData/` CSVs under `Config/` or `Assets/StreamingAssets/Examples/`.
   - **Tier 2 — Schema Parameter:** Add a typed field + `[Tooltip]` + `Validate()` to an existing config POCO, apply it in the owning controller, and regenerate `schemas.json` via `ConfigurationSchemaBuilder`.
   - **Tier 3 — Authored Scene / Satellite Terrain:** Add a Unity scene (e.g. Real World Terrain or 3D-scanned mesh) using existing `ChoiceController` / `RugosityWorld` components; register in `EditorBuildSettings.asset`, `ConfigSchema.ForScene`, and `choice-assets.json`.
   - **Tier 4 — Custom Controller:** Implement `IInSceneSequencer` (`InitializeScene`, `AdvanceStep`) + `IReplayStateParticipant` (`CaptureReplayState`, `RestoreReplayState` on `RecordedWorldStateTarget`) with deterministic `ExperimentRandom` streams and explicit resource teardown.
5. Implement, run `python3 tools/validate_extension_contracts.py` alongside the focused subsystem tests, inspect `git diff`, and update affected docs/manual pages. Carry out already authorized commits, pushes, and releases after verification without asking the user to repeat authorization.

Make routine implementation decisions from source and established conventions. Ask only when missing information changes the requested outcome, an action needs new authorization, or a real blocker cannot be resolved independently. Report what was completed, what was tested, and any remaining concrete limitation.

## Source map

| Area | First places to read |
| --- | --- |
| Startup, sequences, phases | `Assets/Scripts/MainController.cs`, `RuntimePaths.cs`, `DesktopQuickStart.cs`, `ExperimentPhases.cs`, `StimulusHeadingReference.cs` |
| Configuration and GUI | `Assets/Scripts/ConfigurationUI/ConfigWorkspace.cs`, `ConfigDocument.cs`, `ConfigSchema.cs`, `LosslessJson.cs`, `ConfigWorkbench*.cs`, `Assets/Editor/ConfigurationSchemaBuilder.cs` |
| Local agent control (MCP) | `tools/matrex_control_mcp.py` (`.py.lock`), `Assets/Scripts/ExperimentControlEndpoint*.cs`, `ConfigWorkbench.Control.cs`, [MCP guide](docs/ai-control.md) |
| Tracking and motion | `Assets/Scripts/ZmqListener.cs`, `TrackerWireDecoder.cs`, `ClosedLoop.cs`, `MigrationMotion.cs`, `TrackerProcessManager*.cs` |
| Recording, run `README.md`, replay | `Assets/Scripts/Loggers/`, `Assets/Scripts/Replay/`, [replay contract](docs/same-build-replay-contract.md) |
| Stimuli, scenes, terrains, skies | `Assets/Scenes/`, `Assets/Scripts/Optomotor/`, `Assets/Scripts/ChoiceController.cs`, `Assets/Scripts/DynamicSequenceController.cs`, `Assets/Scripts/Swarm/`, `Assets/Scripts/Rugosity/`, `Assets/Scripts/NightSky/`, `RuntimeRigRegistry.cs` |
| Templates and examples | `Assets/StreamingAssets/Templates/`, `Assets/StreamingAssets/Examples/`, [9 modalities guide](docs/experimental-modalities.md) |
| Native companions and packaging | `tools/companion_bundles.py`, `tools/native_patches/README.md`, `tools/build_local_desktop.py`, `tools/build_release.py` |
| Manual, website, hygiene gate | `docs/manual/navigation.json`, `tools/build_docs_site.py`, `docs/site/`, `tools/validate_extension_contracts.py` |

## Six non-negotiable contracts

1. **Shared GUI / JSON / MCP Workspace:** GUI forms, raw JSON, and MCP tools share `ConfigWorkspace`, `ConfigDocument`, `LosslessJson`, and `schemas.json`. Preserve unknown fields, untouched numeric literals, explicit `null`/`false`/`0`, optimistic revisions, undo history, and external-file conflict detection. Never add standalone `#if UNITY_EDITOR` JSON generator scripts under `Assets/Scripts/`.
2. **Backward Config Compatibility:** Add fields with safe defaults; never break recent sequence/experiment configs. Retain documented alias precedence (`agentSpeed` → `locustSpeed` → `locoSpeed`; `Animals`/`AnimalID` alongside legacy `Flies`/`FlyID`).
3. **Unity-Thread Ownership & Zero-Stall Frame Pacing:** Keep all Unity object, material, mesh, and rendering work on the main thread; sockets and disk writers run on bounded background workers. Avoid per-frame `FindObjectsOfType` or heap allocations in `Update`/`LateUpdate`, and isolate per-rig stimuli with `RuntimeRigRegistry.StimulusLayer(rigIndex)`.
4. **Self-Documenting Exported Datasets (`RunData/<run>/README.md`):** Every finalized recording folder seals a human- and machine-readable `README.md` alongside `recording_manifest.json` documenting rigs, animal metadata, coordinate frames/units (`cm` vs `m`), stimulus/phase schedule, file SHA-256 inventory, and CSV/`.matpop` columns. Archive all consumed external files through `ExperimentConfigFiles` (`RunConfigArchive`).
5. **Same-Build Read-Only Replay:** Replay uses the creating build and complete archived evidence without opening live trackers, starting writers, or mutating the saved run. Guard live coroutines/timers with `!ReplayExecutionContext.Active` and restore state via `IReplayStateParticipant`.
6. **Repository Hygiene & Asset Integrity:** Keep `.meta` files paired 1:1 with assets inside `Assets/` (and never commit `.meta` files outside `Assets/`). Keep commercial authoring plugins (`Assets/Infinity Code/Real World Terrain`), `RWT_Cache/`, `RealWorldTerrainPrefs.xml`, `Builds/`, and `.local/` git-ignored, keep every tracked file `< 95 MiB`, and never drop unreferenced debug JSON dumps into `docs/`.

## Validation and publication

Run `python3 tools/validate_extension_contracts.py` before committing any source, asset, MCP, or documentation change, together with the [role-specific checks](docs/agents/README.md). Unity `*Validation.cs` runners live in `Assets/Editor/Validation/` and require a disposable project copy carrying `KANNADI_VALIDATION_COPY` (`python3 tools/build_local_desktop.py --prepare-only --project .local/agent-check/project`). Record the exact scope checked; synthetic inputs and cross-built players do not establish physical camera calibration or LED scanout timing.

For acquisition builds, follow [experiments.md](docs/agents/experiments.md) to archive each committed revision's runnable build under `Builds/<experiment>/<build-id>/` alongside finalized `RunData/`. For public releases, use `build_release.py --ref COMMIT --version X.Y.Z` and follow the [release guide](docs/agents/release.md).
