# Release and integration agent

Read [repository instructions](../../AGENTS.md), [release history](../releases.md),
the [packaged quickstart](../release-quickstart.txt), and
[native companion provenance](../../tools/native_patches/README.md). A local
preview, a pushed commit, a Git tag, and a GitHub release with desktop assets are
different deliverables; report each accurately.

## Establish the stable revision

1. Inspect `git status`, `git branch -avv`, remotes, tags, and recent history.
   Fetch the remote before deciding what is missing from `main`.
2. Compare candidate changes against the current remote base and their validation
   evidence. Existing dirty runtime work is not automatically ready to publish.
   Integrate complete dependency sets, including new source files and `.meta`
   files, rather than cherry-picking an isolated call site.
3. Use explicit file staging and review `git diff --cached --check` and
   `git diff --cached`. Preserve unrelated user edits. If a clean checkout is
   needed, use a separate worktree; do not discard or stash the shared workspace.
4. Run the focused subsystem checks and packaging checks on the exact candidate
   revision. For a documentation-only patch, describe that scope plainly; do not
   attach older binaries under a new version or claim a fresh player validation.

Determine the next version from actual published releases and tags. Keep the
Unity application version, citation/release metadata, quickstart, and notes
consistent with the intended release scope. Do not move an existing release tag.
When push/publication is already authorized, carry it through after verification
without another confirmation round. Otherwise finish the concrete reviewable
change and request only the missing publication authorization.

## Packaging checks and build

```sh
python3 tools/test_build_release_prepare.py
python3 tools/test_build_identity.py
python3 tools/test_companion_bundles.py
node tools/test_release_downloads.cjs
```

Desktop archives require an activated Unity 6000.3.16f1 Editor with the selected
macOS, Windows Mono, and Linux Mono build modules. `build_release.py` packages the
pinned `--ref`, ignoring unrelated working-tree source edits; it still uses the
current packaging helper/builder, companion locks and selected quickstart. Keep
those inputs under review and retain their hashes/manifests.

For example, substitute the reviewed immutable commit and chosen version:

```sh
python3 tools/build_release.py --ref COMMIT --version X.Y.Z --platform all \
  --local-native-camera-fix \
  --local-dashboard-archive .integration/local-dashboard/DaariDeepa-macos-arm64.zip
```

Linux packaging refreshes the stock locust walk-cycle asset for its target in the disposable project when the pinned source includes the baker. The step writes `Linux-locust-bake.log` beside the build log.

The Linux package builds its native launch executable with `cc` on x86-64 Linux or Zig on another build host. The released player needs neither compiler. For a launcher regression, run `python3 tools/test_linux_startup.py` and launch the staged package on Linux with no renderer arguments. Verify that Setup opens, the startup recovery works after an early renderer failure, and closing an open player exits normally.

The reviewed dashboard archive and Rust/native prerequisites are explained in
the companion guide. Choose a fresh `--workspace` for a rebuild; the helper
refuses to reuse an output directory. It emits ZIPs, release manifests, and
SHA-256 files under `.release-work/release-X.Y.Z/` by default. It never uploads.
`build_local_desktop.py` instead snapshots working-tree source into `Preview/`
and is for local review, not proof of a pinned public build.

Check the ZIPs, embedded source identity, executable architectures, and the
included `START-HERE.txt` before publication:

```sh
python3 tools/verify_release.py --workspace .release-work/release-X.Y.Z \
  --version X.Y.Z --ref COMMIT
```

Add `--require-streaming-asset` for each example or template the release promises.
The command writes `verification.json` beside the ZIPs. Review companion
provenance in the manifests and smoke-test the actual player. Distinguish a
cross-build from a native walkthrough and retain known platform/hardware limits.

## Publish and verify

Push stable commits to the authorized branch with ordinary fast-forward safety;
do not force-update shared history. Create the version tag on the exact tested
commit and publish notes that state behavior, evidence, and actual asset scope.
For desktop releases, upload the newly built OS archives and SHA-256 files.
For source/documentation releases, state that no new desktop archives are
included. Verify the remote branch SHA, tag target, release page, and uploaded
asset names after publication.

GitHub Pages deploys committed `docs/site` content on matching pushes to `main`.
Regenerate manual sources before pushing and check the deployment when website
changes are part of the release. A release is complete only when the requested
remote state and intended published artifacts are present, or a specific external
blocker has been reported with the completed local work preserved.

After uploading a desktop release, run the native Windows and Linux startup
checks against its published ZIPs and checksums from GitHub Actions.

```sh
gh workflow run release-startup.yml --ref main -f tag=v0.4.10
gh run list --workflow release-startup.yml --limit 3
gh run watch RUN_ID --exit-status
```

Each clean runner verifies the tag, archive checksum and embedded source
revision, then launches the extracted player through the Windows executable or
the Linux launcher. The checks open Setup, capture its framebuffer and confirm
that the default Config and RunData folders appear beside the player with the
Vincent and forest-floor sequences seeded in Config. The run artifacts contain
the player log, screenshot, paths and result for each OS image. The Windows
Server 2022 and 2025 jobs use the player's default renderer and subscribe to
local telemetry. Both require two advancing samples and a clean process exit.
On timeout they capture thread stacks from the test player when the Windows SDK
debugger is available. Ubuntu runs the player on a virtual display.

Run the same archive check on the release Mac. Supply the actual tag, revision
and directory containing its ZIP and checksum. The tool verifies the app's code
signature and uses a fresh extraction beside the evidence folder. A disposable
Config file keeps the lab's existing settings isolated during startup.

```sh
python3 tools/verify_native_release_startup.py --packages .release-work/release-X.Y.Z \
  --tag vX.Y.Z --revision FULL_COMMIT_SHA --output .local/release-mac-setup
```

For the acquisition and replay checks, run `tools/test_forest_floor_player.py`
and `tools/test_bogong_replay_player.py` with `--app` pointing to the extracted
app and a separate fresh `--output` for each test. The [Vincent protocol](../vincent-dot-barrage.md)
gives the commands for the moving locust fields.
