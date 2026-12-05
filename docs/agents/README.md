# Agent task guides

Start with [AGENTS.md](../../AGENTS.md). These focused playbooks give any human contributor or AI coding agent (Claude Code, Codex, Antigravity, Cursor) enough architectural context and guardrails to extend MATREX VR cleanly without breaking core contracts or bloating the repository.

| Task | Guide | Expected handoff |
| --- | --- | --- |
| Adding custom experiments, parameters, terrains, or controllers | [Custom experiments & harness](custom-experiments.md) | Right-sized Tier 1–4 change, schema/MCP/replay/dataset-README parity, green `validate_extension_contracts.py` |
| README, onboarding, manual chapters, website | [Documentation](documentation.md) | Accurate instructions, regenerated `docs/site/`, passing link/search/hygiene checks |
| MCP adapter or Unity command endpoint | [MCP](mcp.md) | Shared-workspace parity across all 29 tools, protocol checks, clear async completion evidence |
| Core runtime, GUI, tracking, recording, replay | [Runtime](runtime.md) | Production change, focused `.NET`/Python regressions, disposable-copy Unity/player evidence |
| Kannadi archive, local browser replay, interaction references | [Kannadi replay](kannadi-replay.md) | Reproducible archive or import, exact replay links, traceable donor selection |
| Packaging a committed experiment for lab acquisition | [Experiment contributions](experiments.md) | Clean committed SHA, `Builds/<experiment>/<build-id>/` archive, finalized runs synced with player |
| Stable integration, versioning, packages, publication | [Release](release.md) | Reviewed revision, release verification, immutable tag, truthful notes and asset inventory |

For cross-cutting work, one integrating agent owns the final diff and validation. Delegate by files or subsystem, declare shared-file ownership before editing, and give each agent an explicit acceptance condition. Run independent reads and offline checks in parallel; keep dependent edits, Unity Editor runs, builds, and publication sequential. Never let two Unity processes open the same disposable project simultaneously.

## Common evidence and hygiene rules

Use the current code and the user's requirements as the source of truth. Always run:

```sh
python3 tools/validate_extension_contracts.py
```

before committing. Save generated logs, disposable Unity copies, and bulky scratch runs under git-ignored `.local/` output directories—never drop unreferenced dated JSON dumps into `docs/` or temporary `#if UNITY_EDITOR` generator scripts into `Assets/Scripts/`.

When a check fails, determine whether the failure comes from your change, a pre-existing unrelated issue, or a missing local tool/dependency. Fix failures in scope, report any remaining environmental boundary precisely, and never label an unexecuted check as passed or claim physical hardware timing from synthetic software tests.
