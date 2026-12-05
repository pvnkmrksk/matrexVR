# Replay a recorded experiment

**Same-Build Replay** (`ReplayScene` / `ReplayController`) reconstructs a recorded experiment strictly read-only from its **complete saved run folder**: animal trajectories, hashed configuration snapshots (`Configs/Snapshots/`), archived sky panoramas (`Skyboxes/`), binary population streams (`*.matpop`), world-state journals (`presentations.jsonl`, `world_state.jsonl`), and synchronized tracker camera footage (`media/`). It never substitutes today's live `Config/` files for historical inputs and never opens live trackers or modifies source recordings.

See the [Same-Build Replay contract](same-build-replay-contract.md) and [Saved data formats](data-formats.md) (plus the auto-generated `<run>/README.md` inside every `0.5.0+` run folder).

---

## Open a saved run

Keep the entire `<run>/` directory together with the MATREX VR build that created it (extract `.zip` archives before opening):

1. **From the Studio (`Replay & Data`):** Select any finalized recording in `RunData/` (or click **Browse…** to inspect a folder on an external drive or network share), review its generated `README.md` and evidence summary, and click **Replay selected**. Active or still-finalizing runs remain locked until their writers drain and `recording_manifest.json` is sealed.
2. **From the command line:**
   ```sh
   # Linux / Windows
   "./MATREX VR.x86_64" --replay-session "/absolute/path/to/RunData/20261205_143000"

   # macOS
   open "/absolute/path/MATREX VR.app" --args --replay-session "/absolute/path/to/RunData/20261205_143000"
   ```
3. **Over MCP (`matrex_control_mcp.py`):** Call `matrex_recordings_list`, `matrex_replay_open {"directory": "…"}`, poll `matrex_status` until `replayReady: true` and `replayLoading: false`, control playback with `matrex_replay_play`, `matrex_replay_seek`, `matrex_replay_view`, and `matrex_replay_options`, and return to setup with `matrex_replay_close` ([MCP guide](ai-control.md)).

On first open, Replay indexes `MATPOP02` `.matpop` blocks and caches parsed pose timelines under `Cache/MatrexReplay/` outside `RunData/`, leaving the source run untouched.

---

## Timeline, camera views, and tooltips

- **Transport:** `Space` plays/pauses (`0.1×`–`4×` speed); `Left / Right` seeks ±1 s (`Shift` for ±10 s); `N / M` jumps to the previous/next recorded presentation step. Hovering any transport, view, trail, or footage button displays a contextual explanation tooltip.
- **Split, God's-eye & Animal views:**
  - **Split** pairs the interactive 3D **God's-eye** overview alongside up to 16 naturally ordered (`VR1`–`VR16`) first-person animal feeds.
  - **God's-eye overview:** Right-drag or `I/J/K/L` to orbit, middle-drag or `W/A/S/D`/`Q/E` to pan, wheel to zoom, click any animal marker to follow, `Fit` to frame all trajectories, and toggle **Perspective** (inspecting 3D flight + archived Milky Way / panorama skies) vs **Top-down** (with optional **High contrast** population rendering) and configurable **Trails** (`0.25–120 s`).
  - **Human vs Real panel-pixel mode:** **Human** renders smooth letterboxed first-person views; **Real** previews the archived LED panel pixel resolution with point-sampled scaling.

---

## Record and replay tracker video

- **Owned Automatic vs Manual video (`native-recording-control.md`):** When `saveTrackerVideo: true` and `recordingControl: "Experiment"` are used with a compatible [**Rekkefly**](https://github.com/pvnkmrksk/rekkefly) or [**HejjéTrac**](https://github.com/pvnkmrksk/hejjetrac) companion, camera frames align to Unity poses via `consumed-frame-id` (`media_manifest.json`). External footage can also be linked explicitly via **Media tools… → Import footage…** with an optional `operator-offset` ([recorded-media contract](recorded-media-contract.md) · [video diagnosis](replay-video-diagnosis-20261027.json)).
- **Daari Deepa linked plots:** On bundles including the reviewed [**Daari Deepa**](https://pvnkmrksk.github.io/trajectory-dashboard/) companion, **Trajectory plots** synchronizes external 2D/3D trajectory plots with Unity's replay playhead over loopback port `8061` (separate from live acquisition port `8060`).

---

## What is restored and fidelity boundaries

Replay verifies SHA-256 digests in `config_manifest.json`, loads the original Unity scene additively with live acquisition components frozen (`ReplayExecutionContext.Active`), restores archived `.glb` models, textures, Optomotor grating states (`OptomotorRecordedState`), Dynamic Choice swaps/skyboxes, `RugosityWorld` surface roles, `Skyboxes/` textures across real-time celestial updates, and `RecordedAnimationState` skeletal/Bogong wing phases ([round-trip verification](replay-roundtrip-validation.md) · [lifecycle results](lifecycle-replay-validation-results.json) · [camera checks](replay-camera-review-20261027-results.json) · [resize checks](replay-preview-resize-20261027-results.json)).

Whenever an older or partial folder lacks an optional stream or snapshot, Replay surfaces an explicit **Fidelity warning** rather than guessing or substituting current disk defaults. Replay is a deterministic software reconstruction of recorded evidence, not a physical photodiode measurement of LED scanout timing.
