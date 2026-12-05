# Getting started

**First time? Follow the [five-minute demo, recording and replay guide](five-minute-start.md).** This page covers platform installation, apparatus setup, storage paths, operator shortcuts, and source development for **MATREX VR 0.5.0**.

Download the archive for **Windows**, **macOS**, or **Linux** from [GitHub Releases](https://github.com/pvnkmrksk/matrexVR/releases) (or the [download website](https://pvnkmrksk.github.io/matrexVR/)) and extract the **entire ZIP** into a writable directory. Keep the player executable, `_Data` folder, native companion directory, and `START-HERE.txt` together.

## Launch and configure

- **Windows:** open `MATREX VR.exe` beside its `_Data` folder and DLLs.
- **macOS:** open `MATREX VR.app` (universal Apple Silicon / Intel). On ad-hoc signed builds, use Finder's **Open** action or System Settings → Privacy & Security if prompted.
- **Linux:** open `MATREX VR.x86_64` (or `Open MATREX VR.sh`) in an X11/Wayland graphical session with hardware OpenGL/Vulkan drivers (`chmod +x` if extraction cleared execute bits).

Pass `-configure` to enter setup immediately even if an existing sequence has `autoStart: true`:

```sh
# Linux
"./MATREX VR.x86_64" -configure

# macOS
open "/path/to/MATREX VR.app" --args -configure
```

Inside the Universal Dark Studio's four operator destinations:

1. **Run:** Launch hardware-free demos on fresh profiles, inspect the active sequence plan, toggle `Save swarm data` / `Save tracker video`, and enter experimenter and per-animal metadata (`AnimalID`, sex, age, notes; hardware routing keys remain `VR1`–`VR16`).
2. **Experiment** (`① Experiment Presets → ② Sequence Steps → ③ Step Details`):
   - **① Experiment Presets:** Browse and load featured starters across all [nine experimental modalities](experimental-modalities.md) plus 29 ready-made sequences.
   - **② Sequence Steps:** Add, reorder, group, loop, or shuffle steps, configure `preExperimentScene` live placement, and set per-step `duration`, `gain`, and `autoTrim`.
   - **③ Step Details:** Edit progressive schema-aligned section cards—including the interactive Optomotor Sweep Builder, 2D Top-Down Choice Arena Map, `.glb` / Blender importer (`Built-in` vs `Custom .glb`), 4-tile Sky Picker, `N × N` peer visibility matrix, and lossless `JSON` inspector.
3. **Recordings:** Browse completed runs, read each dataset's formatted `<run>/README.md` guide and manifest summary, and launch read-only **Same-Build Replay**.
4. **Rig Setup:** Switch between **Desktop Demo**, **LED Panel Arena** (`DRBLFU` face mapping), and **Multi-Monitor** setups, focus individual `[VR1]–[VR16]` rig tabs (`sphereDiameter`, display pixel map, ZMQ endpoints) for [**Rekkefly**](https://github.com/pvnkmrksk/rekkefly) (`closedLoopMode: "Rekkefly"` / legacy `"Kinefly"` flight) or [**HejjéTrac**](https://github.com/pvnkmrksk/hejjetrac) (`"Hejjetrac"` / legacy `"FicTrac"` walking), and run **Launch tracker / Initialize tracking** preflight checks without creating an experiment run folder ([tracker integration](tracker-integration.md) · [native recording control](native-recording-control.md)).

## Configuration and data locations

Portable desktop archives keep writable **`Config/`** and **`RunData/`** directories beside the player (falling back to a per-installation user-profile folder when installed in a read-only OS directory):

| Environment | Configuration (`RuntimePaths.ConfigRoot`) | Recordings (`RuntimePaths.RunDataRoot`) |
| --- | --- | --- |
| Unity Editor (`6000.3.16f1`) | `Assets/StreamingAssets` | `Assets/RunData` |
| Writable desktop archive / `Preview/` | `Config/` | `RunData/` (also discovers `MATREX VR RunData/`) |
| Protected OS installation | `Application.persistentDataPath/Installations/<id>/Config` | `Application.persistentDataPath/Installations/<id>/RunData` |

Override either root explicitly on the command line (and optionally enable local MCP control via `--control-dir`; see [ai-control.md](ai-control.md)):

```sh
"./MATREX VR.x86_64" -configure \
  --config-dir "/absolute/path/Config" \
  --data-dir "/absolute/path/RunData"
```

## Controls

Focus the player window during a run (text entry in metadata fields automatically suppresses hotkeys):

| Keys / gesture | Action |
| --- | --- |
| `R` | Reset rigs to the active experiment's initial pose. |
| `P` / `O` | Toggle closed-loop position / orientation tracking (when manual controls are enabled). |
| `Arrow keys` / `A`, `D` | Manual translation and yaw steering (`C`/`Z` vertical, `W`/`S` pitch, `E`/`Q` roll when enabled). |
| `Ctrl+Space` | Toggle forward autopilot at `autopilotSpeed` (automatically disabled in `Optomotor`). |
| `Shift+Up/Down` · `Shift+W/S` | Increment/decrement manual translation or turn speed. |
| `Tab` | Hide/restore operator HUD, FPS, and overview overlays during a run; field navigation in setup. |
| `Escape` (on release) | Stop run and return to setup (`ControlScene`); from idle setup, close a dialog or return to `Run` (or exit standalone player from `Run`). |
| Right / middle drag; wheel | Orbit / pan / zoom the operator overview or Replay **God's-eye** camera. |
| Replay: `Space` · `Left/Right` · `N/M` | Play/pause · seek ±1 s (`Shift` for ±10 s) · previous/next sequence step. |

Flight rigs additionally support `+/-` yaw gain, `Ctrl+Y` yaw-rate toggle, `1–9` and `0` (**Next animal**) rig selection through `VR16`, and `[` / `]` DC trim offset ([full Input System reference](unity6-controls.md)).

## Self-documenting recordings

Keep the **entire `<run>/` folder** intact: every finalized session seals `<run>/README.md`, `recording_manifest.json`, `config_manifest.json`, `Configs/Snapshots/`, `Skyboxes/`, `AnimalMetadata.json`, `presentations.jsonl`, `world_state.jsonl`, rig `*.csv` files, binary `*.matpop` population streams, and optional `media_manifest.json` tracker footage ([data formats](data-formats.md) · [run snapshots](run-config-snapshots.md) · [replay](replay.md)).

## Source and tracker setup

Clone [pvnkmrksk/matrexVR](https://github.com/pvnkmrksk/matrexVR) and open it in **Unity 6000.3.16f1** (`ProjectSettings/ProjectVersion.txt`), starting from `Assets/Scenes/ControlScene.unity`. On macOS, build a complete local desktop bundle with `python3 tools/build_local_desktop.py` ([native companion build notes](../tools/native_patches/README.md)).

To add custom experiments, parameters, or Real World Terrain satellite scenes, follow [Custom experiments & agent harness](agents/custom-experiments.md) and [Satellite terrains (RWT)](satellite-terrain-rwt.md), and run `python3 tools/validate_extension_contracts.py` before committing.

## If the first run does not work

| Symptom | Next step |
| --- | --- |
| Experiment auto-starts before setup appears | Press **Escape** once, or launch with `-configure` and turn off **Auto start** in `Experiment → Sequence Steps`. |
| Fresh demo is hidden on an already-configured rig | Launch with isolated `--config-dir` and `--data-dir` paths to inspect a clean demo profile without altering your apparatus config. |
| No live closed-loop motion | Confirm each rig's ZMQ host/port and backend (`Rekkefly` vs `Hejjetrac`) in **Rig Setup**, and inspect live `freshPose` status in preflight or `Tab` HUD. |
| Run missing from Recordings list | Wait for background recording finalization to finish, click **Refresh**, or use **Browse…** in **Recordings** to select an external run folder. |
| Source project fails to compile | Verify exact Unity **6000.3.16f1** in Unity Hub and let Package Manager finish restoring `Packages/packages-lock.json`. |
