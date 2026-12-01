# Experiment contributions

## Source work

1. Follow the [clean-worktree instructions](../../AGENTS.md) before starting
   new changes. Check for staged, unstaged, and untracked source changes.
2. Keep the experiment's authored configuration, assets, launch scripts, and
   project changes in source control. Document the experiment conditions,
   setup, run instructions, and validation alongside the source.
3. Review and commit the source changes before building for acquisition.
   Build from the clean committed revision and record its full commit SHA.

## Runnable build

Save each new experiment in a dedicated `Builds/<experiment>/<build-id>/`
folder. Use a new build folder for each revision or rebuild used for acquisition
and preserve the player that created each recording.

Include the complete player for the target platform, its companion binaries,
the experiment and sequence configs, the rig config and calibration used for
the setup, and all referenced assets needed to run it. Include a launcher or
exact launch commands and document any required hardware, drivers, or services.
Use package-relative paths where supported so the folder can be moved without
access to the source checkout. Record the platform, source commit, player
build identity, and verification results in the package README.

Point `--config-dir` at the package's `Config/` directory and `--data-dir`
at its `RunData/` directory. Before collecting data, launch the packaged
player on the target setup, confirm it loads the intended configuration
and assets, and verify that a test run finalizes in the expected output
directory. Record which parts were verified on the apparatus. See the
[runtime guide](runtime.md) and [same-build replay contract](../same-build-replay-contract.md).

## Data share

`Builds/` is Git-ignored. Sync the entire `Builds/` tree to the data-saving
share, including the complete run directories once recording has finalized.
If a tracker writes elsewhere, include its finalized outputs with the
corresponding run and preserve the mapping. Preserve directory structure and
earlier builds on the share. Verify the destination contains the complete
player, configuration, and recording files for each synced run.
