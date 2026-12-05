# Five minutes: demo → recording → replay

Try MATREX VR (**v0.5.0**) without a camera, animal, or LED panels. In five minutes after extracting a desktop archive, you will run a closed-loop visual world, inspect its auto-generated dataset `README.md`, and scrub its **Same-Build Replay**.

## 1. Extract and open

[Download the latest archive for your operating system](https://github.com/pvnkmrksk/matrexVR/releases/latest), extract the **entire ZIP** to a writable folder, and keep all extracted files together:

| System | Open |
| --- | --- |
| Windows | `MATREX VR.exe` (keep its adjacent `_Data` folder and DLLs together). |
| macOS | `MATREX VR.app` (if macOS Gatekeeper prompts on an ad-hoc signed build, use Finder's **Open** action or Privacy & Security → **Open Anyway**). |
| Linux | `MATREX VR.x86_64` (or `Open MATREX VR.sh`) in a graphical desktop (`chmod +x` if needed). |

No Unity Editor or Python installation is needed. On a local macOS source build, double-click **`Preview/Open MATREX VR.command`** (`Preview/Config` and `Preview/RunData` persist across rebuilds).

**Checkpoint:** The Universal Dark Studio opens on **Run**. If an existing profile has `autoStart: true`, press **Escape** once (or launch with `-configure`) to return to setup.

## 2. Start the hardware-free demo

On a fresh desktop profile, leave **Night sky** (or **Forest**) selected and click **Start demo**. Under **Demo options**, you can switch between simulated flying input and keyboard walking controls. To test a clean demo profile without touching an existing calibrated apparatus, pass explicit `--config-dir` and `--data-dir` paths ([storage options](getting-started.md#configuration-and-data-locations)).

**Checkpoint:** The 3D world renders and the operator HUD appears (`Tab` hides/restores operator overlays).

## 3. Explore, then stop after ~30 seconds

Focus the player window: use **Arrow keys** to translate, **A / D** to turn, **Ctrl+Space** to toggle forward autopilot, and **R** to reset pose. After ~30 seconds, press **Escape** once (or click **Back to setup**) and wait for the saving indicator to finish draining writers and sealing the run folder.

**Checkpoint:** Setup returns with zero errors; pose CSVs, `Configs/Snapshots/`, `Skyboxes/`, `README.md`, and `recording_manifest.json` are sealed.

## 4. Inspect `<run>/README.md` and replay the run

Open **Recordings** in the left rail, select your newest completed recording, inspect **Summary & Animals**, **Dataset Guide (`README.md`)**, and **Files & Manifest**, and click **Replay selected**:

- **Space** pauses/resumes; **Left / Right** seeks 1 s (**Shift + Left/Right** seeks 10 s); **N / M** jumps between sequence steps.
- Toggle between the **God's-eye** 3D trajectory overview (right-drag to orbit, wheel to zoom) and synchronized first-person animal views (**Human** smooth vs **Real** LED panel pixel preview).

**Checkpoint:** Scrubbing moves the animal and restores the exact archived sky and world state read-only ([replay guide](replay.md)).

## 5. Next steps

- **Explore all 9 modalities:** Open **Experiment → ① Experiment Presets** (`Alt+3`) to load prepared sequences for Optomotor sweeps, Choice + `.glb` models, Forest-floor rugosity, Milky Way skies, and Kannadi social coupling ([9 modalities guide](experimental-modalities.md)).
- **Connect real hardware:** Configure `VR1`–`VR16` displays and [**Rekkefly**](https://github.com/pvnkmrksk/rekkefly) / [**HejjéTrac**](https://github.com/pvnkmrksk/hejjetrac) trackers in **Rig Setup** (`Alt+5`) ([getting started](getting-started.md#launch-and-configure)).
- **Automate or extend:** Connect an MCP client ([ai-control.md](ai-control.md)) or add custom experiments and satellite terrains ([AGENTS.md](../AGENTS.md) · [satellite-terrain-rwt.md](satellite-terrain-rwt.md)).
