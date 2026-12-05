# Runtime and replay agent

Read [repository instructions](../../AGENTS.md), [custom-experiments.md](custom-experiments.md), the [ownership map](../manual/architecture.md), and the [same-build replay contract](../same-build-replay-contract.md) before changing acquisition, logging, or replay. New configuration behavior must flow through the original experiment controllers, self-documenting `<run>/README.md` export (`DatasetReadmeGenerator`), and complete archived inputs.

## Choose the relevant checks

Production C# contract runners use a local `.NET` SDK and the pinned `Newtonsoft.Json` DLL via `tools/_dotnet_test_env.py` (no network/NuGet fetches). Always pair focused regressions with `python3 tools/validate_extension_contracts.py`.

| Change | Starting checks |
| --- | --- |
| Extension hygiene, `.meta` pairing, `<95 MiB`, scenes, MCP parity | `python3 tools/validate_extension_contracts.py`; `python3 tools/test_extension_contracts.py` |
| Config documents, templates, defaults | `python3 tools/test_config_compatibility.py`; `python3 tools/test_effective_config.py`; `python3 tools/validate_config_templates.py` |
| Apparatus, display routing, paths | `python3 tools/test_apparatus_profile.py`; `python3 tools/test_system_display_routing.py`; `python3 tools/test_desktop_profile_paths.py` |
| Tracker input or recording ownership | `python3 tools/test_tracker_contracts.py`; `python3 tools/test_native_recording_control.py`; `python3 tools/test_native_tracker_interop.py --help` |
| Trial-local auto-trim overrides and rig selection | `KineflyAutoTrimValidation.Run` in a disposable Unity project |
| Archive, `<run>/README.md`, saved runs, replay | `python3 tools/test_replay_archive.py`; `python3 tools/test_recording_summary.py`; `python3 tools/test_recording_seal.py`; `python3 tools/test_replay_media.py` |
| GUI actions, selection, focus, tooltips | `python3 tools/test_primary_workbench_action.py`; `python3 tools/test_sequence_selection.py`; `python3 tools/test_workbench_keyboard_focus.py` |
| Scene/terrain/optomotor contracts | `python3 tools/test_terrain_scene_compatibility.py`; `python3 tools/test_terrain_treatments.py`; `python3 tools/test_world_starters.py` |

Unity Editor validation runners live under `Assets/Editor/Validation/*Validation.cs`.

## Disposable Unity work

Prepare a marked disposable copy (`KANNADI_VALIDATION_COPY`) without touching an operator's profile:

```sh
python3 tools/build_local_desktop.py --prepare-only --project .local/agent-check/project
```

Run a Unity validation method against that disposable project:

```sh
/Applications/Unity/Hub/Editor/6000.3.16f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -projectPath .local/agent-check/project \
  -executeMethod SameBuildReplayValidation.Run \
  -logFile .local/agent-check/unity.log
```

Do not pass `-quit` to runners that enter Play Mode asynchronously. Graphics checks require a display-capable session (`-nographics` alters camera/shader coverage). For end-to-end record $\to$ replay verification:

```sh
python3 tools/run_replay_roundtrip.py \
  --project .local/agent-check/project --output .local/agent-check/roundtrip
```

## Integration checklist

Preserve one-frame identity across consumed tracker samples, world poses, animations, populations, and `world_state.jsonl`. Drain all background writers and generate `<run>/README.md` before sealing `recording_manifest.json`. Keep replay strictly read-only, retain explicit `Mesh`/`Material`/`Texture2D` cleanup across `reloadScene: false` transitions, regenerate `schemas.json` + `docs/site/` whenever schema fields change, and keep every asset paired with its `.meta` file.
