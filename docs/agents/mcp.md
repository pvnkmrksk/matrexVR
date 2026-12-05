# MCP agent

Read [repository instructions](../../AGENTS.md), [custom-experiments.md](custom-experiments.md), and the [operator/client guide](../ai-control.md).
MATREX exposes local opt-in control (**29 MCP tools and 3 read-only JSON resources**, protocol version **2**) over its existing Unity workflow. The Python adapter must remain a pure transport layer, with all experiment decisions, schema defaults, and validation owned by the same production C# code used by the GUI.

## Implementation map

| File or area | Responsibility |
| --- | --- |
| `tools/matrex_control_mcp.py` and `.py.lock` | Pinned official Python SDK (`mcp==2.3.0`) stdio server, strict tool/resource schemas, fenced atomic mailbox |
| `Assets/Scripts/ExperimentControlEndpoint*.cs` | Unity-thread command execution, asset/scene discovery, modality-rich status, pre-experiment & replay lifecycle |
| `Assets/Scripts/ConfigurationUI/ConfigWorkbench.Control.cs` | Shared GUI document selection, revision/history/save, `ControlPreparationError`/`ControlModalInfo`, and `ControlPreExperiment` |
| `Assets/Scripts/ConfigurationUI/ConfigWorkspace.cs`, `ConfigDocument.cs` | Authoritative configuration documents, `.glb`/panorama/texture file checks, and cross-field validation |
| `Assets/Editor/Validation/ExperimentControlValidation.cs` | Real Unity endpoint and GUI integration checks (disposable project only) |
| `tools/test_matrex_control_mcp.py` | Official SDK tools/resources, strict schema rejection, and mailbox regressions |

## Rules and checks

- Initialization and discovery are read-only. Control stays disabled without `--control-dir`. Use a private directory per player, outside saved recordings.
- Keep `TOOLS` in `tools/matrex_control_mcp.py`, `ControlMethods` in `ExperimentControlEndpoint.Extended.cs`, and the tool table in `docs/ai-control.md` synchronized (`tools/validate_extension_contracts.py` checks parity automatically).
- Edit original `jsonText` with the optimistic `revision` just read. Preserve numeric literal precision and unknown fields; `effective` defaults are descriptive, not replacement JSON.
- Keep argument schemas strict (`additionalProperties: false`), errors structured, and resources read-only. Invalid/stale requests must never partially mutate drafts or create undo entries.
- Retain request expiry, application-instance fencing, `owner.lock`, 1 MiB payload bounds, and atomic `File.Replace`/move replacement. Never blindly retry a timed-out mutation: inspect `matrex_status` and `matrex_operation_get`.
- Start acceptance is asynchronous preparation, not proof of running or video recording. Inspect `preparationError`, `setupModalInfo`, `sequenceError`, `preExperiment`, and per-rig `freshPose`/`recorder` state. Guard `replay_open` on idle + non-finalizing state, and keep replay strictly read-only.

Run adapter and contract regressions before committing:

```sh
uv run --locked --script tools/matrex_control_mcp.py --help
uv run --with mcp==2.3.0 tools/test_matrex_control_mcp.py
python3 tools/validate_extension_contracts.py
python3 tools/test_native_recording_control.py
```

`ExperimentControlValidation.Run` (under `Assets/Editor/Validation/`) is the Unity integration gate and requires a disposable project carrying `KANNADI_VALIDATION_COPY`; see [runtime.md](runtime.md). Report protocol tests, Unity integration, standalone acceptance, and physical hardware checks separately.
