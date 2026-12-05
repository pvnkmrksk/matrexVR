# Agent control through JSON and MCP

MATREX exposes its configuration, pre-experiment, acquisition, and replay workflow through **29 MCP tools and three read-only JSON resources**, built on the [official MCP Python SDK](https://py.sdk.modelcontextprotocol.io/) (`mcp==2.3.0`). Configuration, validation, defaults, undo history, and Start execute through the exact same C# `ConfigWorkspace`, `ConfigDocument`, `ConfigSchema`, and `ConfigWorkbench` methods used by the GUI.

Normal app launches enable no command endpoint. Control is an explicit local opt-in via `--control-dir` using control protocol **2** over stdio + an instance-fenced atomic local file mailbox (zero listening network ports).

| Package | Adapter location |
| --- | --- |
| macOS release / local preview | `MATREX VR.app/Contents/Resources/MCP/matrex_control_mcp.py` |
| Windows / Linux release | `MCP/matrex_control_mcp.py`, beside the player executable |
| Source checkout | `tools/matrex_control_mcp.py` (with `tools/matrex_control_mcp.py.lock`) |

---

## Connect a client

Create a private command directory outside saved recordings and launch an isolated profile:

```sh
mkdir -m 700 /absolute/path/MATREX-Control
open -n "/absolute/path/MATREX VR.app" --args \
  --control-dir "/absolute/path/MATREX-Control" \
  --config-dir "/absolute/path/Config" \
  --data-dir "/absolute/path/RunData" -configure
```

On Windows or Linux, pass the same `--control-dir`, `--config-dir`, `--data-dir`, and `-configure` flags to `MATREX VR.exe` or `MATREX VR.x86_64`.

Configure your MCP client (Claude Code, Codex, Cursor, Antigravity, or custom SDK client) with `uv`:

```json
{
  "mcpServers": {
    "matrex": {
      "command": "uv",
      "args": [
        "run", "--locked", "--script",
        "/absolute/path/matrexVR/tools/matrex_control_mcp.py",
        "--control-dir", "/absolute/path/MATREX-Control"
      ]
    }
  }
}
```

Verify connectivity without mutating state using [docs/mcp/inspect_connection.py](mcp/inspect_connection.py):

```sh
uv run --with mcp==2.3.0 docs/mcp/inspect_connection.py \
  --adapter "/absolute/path/matrexVR/tools/matrex_control_mcp.py" \
  --control-dir "/absolute/path/MATREX-Control"
```

---

## Available operations (29 tools + 3 resources)

| Area | Tools |
| --- | --- |
| Discovery & schemas | `matrex_discover`, `matrex_schemas` |
| Shared GUI workspace | `matrex_workspace_get`, `matrex_config_get`, `matrex_config_create`, `matrex_config_replace`, `matrex_config_save`, `matrex_config_history` |
| Select & validate | `matrex_setup_select`, `matrex_validate_setup` |
| Tracking preflight | `matrex_tracking_initialize`, `matrex_tracker_control` |
| Session/animal metadata | `matrex_metadata_get`, `matrex_metadata_set` |
| Pre-experiment & lifecycle | `matrex_pre_experiment`, `matrex_start_current`, `matrex_start_files`, `matrex_stop`, `matrex_status` |
| Native recorder override | `matrex_recorder_stop`, `matrex_operation_get` |
| Live runtime controls | `matrex_runtime_control` |
| Run library & replay | `matrex_recordings_list`, `matrex_replay_open`, `matrex_replay_close`, `matrex_replay_play`, `matrex_replay_seek`, `matrex_replay_view`, `matrex_replay_options` |

Read-only resources: `matrex://status`, `matrex://catalog`, and `matrex://schemas`.

### Discovery across all nine modalities (`matrex_discover`)
`matrex_discover` inventories compiled build scenes, scene compatibility aliases (`Swarm` → `Kannadi`), per-scene `rugositySurfaces`, `forestConditionPresets`, and `defaultCentimetersPerUnit` (`1` cm vs `100` cm = `1` m), registered `choice-assets.json` objects and materials, configuration JSONs (`configurationFiles`), portable `.glb` models (`modelFiles`), 360° panoramas (`panoramaFiles`, including `Photosphere/LSM.png`–`___.png`), swarm trajectory CSVs (`trajectoryFiles`), connected displays, and configured camera selections.

### Modality-rich status & async error visibility (`matrex_status`)
- **Setup & async preparation:** `setupOpen`, `setupStatus`, `preparationError` (captures tracker preflight or previous-run finalization errors before `MainController` starts), `setupModal` + `setupModalInfo` (dialog title/detail and previous-recording attention state), and `preExperiment` (`open`, `preparing`, `missingTrackingRigs`, `warnings`).
- **Live modality diagnostics (`diagnostics`):**
  - Per-rig `inputState`, `freshPose`, `secondsSinceLastPose`, `motionMode`, `closedLoopPosition`, `closedLoopOrientation`, `positionGain`, `orientationGain`, `headingReference` (`phase`: `disabled`/`observing`/`presented`/`error`, `remainingSeconds`, `meanHeadingDegrees`, `resultantLength`, `sampleCount`), `trackerProcess`, and `recorder`.
  - Active `optomotor` stimulus index & grating parameters, `dynamicChoice` activity, `rugosity` active surfaces/presets, `sky` (`nightSkyId`, `nightSkySampleUtc`), live `autoTrim`/`flightCheck`/`targetFrameRate`/`vSyncCount`, and `performance`.
- **Replay snapshot:** `replayReady`, `replayLoading`, `replayError`, `replayTime`, `replayDuration`, `replayPlaying`, and `replayOptions`.

---

## JSON, schema, and validation parity

- **Lossless revisions:** Edit the returned `jsonText` (never `effective`) and pass the optimistic `revision` to `matrex_config_replace`. Unknown keys and high-precision numeric lexemes survive intact; failed edits create zero undo entries. Pass `allowInvalidDraft: true` only when repairing a multi-file setup across steps.
- **Complete pre-start validation:** `ConfigWorkspace.Validate()` and `matrex_validate_setup` validate `schemas.json` (including `apparatusConfiguration`, `desktopQuickStart`, optomotor waveforms/bounds, clip planes, and `.glb` object sizing), verify `.glb` headers and embedded URIs on `modelPath`/`kannadiModelPath`, check `OptomotorConfig` stimuli/colors, validate `NightSkyConfig` date/time/timezone resolution, and enforce terrain surface and `headingReferenceId` ordering rules.
- **Pre-experiment workflow:** Pass `respectPreExperiment: true` to `matrex_start_current` / `matrex_start_files` (or call `matrex_pre_experiment {"action": "open"}`) to enter live closed-loop animal placement, inspect `status.preExperiment.missingTrackingRigs`, then call `matrex_pre_experiment {"action": "commit"}` to begin timed recording (or `{"action": "cancel"}` to return to setup).
- **Safe replay lifecycle:** `matrex_replay_open` refuses to interrupt an active or still-finalizing recording (`diagnostics.runFinalizing: true`). Call `matrex_replay_close` (or `matrex_stop`) to exit `ReplayScene` back to `ControlScene` cleanly without modifying saved data.

---

## End-to-end workflow summary

| Step | Tool call | Completion evidence |
| --- | --- | --- |
| 1. Inspect | `matrex_discover {}`, `matrex_status {}`, `matrex_workspace_get {}` | Protocol 2, intended `configRoot`/`runDataRoot`, idle setup |
| 2. Edit & save | `matrex_config_get` → `matrex_config_replace` → `matrex_config_save` | `validationErrors: []`, `dirty: false`, `conflict: false` |
| 3. Validate saved setup | `matrex_validate_setup {"systemFile": "…", "sequenceFile": "…"}` | `valid: true`, `errors: []` |
| 4. Tracking preflight | `matrex_tracking_initialize {}` | `diagnostics.setupPreparing: false`, no `preparationError`, `rigs[].freshPose: true` |
| 5. Optional placement | `matrex_pre_experiment {"action": "open"}` → `{"action": "commit"}` | `preExperiment.missingTrackingRigs: []`, then `sequenceRunning: true` |
| 6. Start & monitor | `matrex_start_current {}` → poll `matrex_status {}` | `sequenceRunning: true`, no `sequenceError` / `preparationError` |
| 7. Stop & seal | `matrex_stop {}` → poll `matrex_status {}` | `sequenceRunning: false`, `sequenceStopping: false`, `diagnostics.runFinalizing: false` |
| 8. Replay & close | `matrex_recordings_list {}` → `matrex_replay_open` → `matrex_replay_close {}` | `replayReady: true`, `replayLoading: false`, then `scene: "ControlScene"` |

## Validation

Run `uv run --with mcp==2.3.0 tools/test_matrex_control_mcp.py` (protocol, strict schema rejection, lossless 64-bit integer round-trip, transient `endpoint.json` swap retry, and timeout non-retry), `python3 tools/validate_extension_contracts.py` (1:1 Python/C#/doc tool parity), and `ExperimentControlValidation.Run` in a disposable Unity project ([historical standalone Mac review](mcp-control-validation-20261031.json)).
