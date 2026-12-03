# MATREX VR 0.4.9

Windows uses the managed socket backend for tracking and telemetry. In 0.4.8, the default-enabled telemetry publisher could fail while accepting connections and keep the player process alive after the Setup window closed.

## Published player checks

The Windows Server 2022 and 2025 runners both opened Setup and received two advancing VR1 telemetry samples. Both player processes remained active past the 150-second test deadline and the runner terminated them. The Ubuntu 24.04 runner launched the Linux archive, verified the portable Config and RunData folders and the Vincent and forest-floor sequences, and exited cleanly. [Published startup results and artifacts](https://github.com/pvnkmrksk/matrexVR/actions/runs/47012213170)

## Experiments and setup

- **Locust barrage.** Open **Setup → Load sequence → Locusts · Vincent dot barrage · 58 min 30 s** for a side-balanced run under one hour. Trials start with five seconds of empty arena and continue with sixty seconds of stimulus. Dots are matched to locusts for count and broadside silhouette area. The full barrage also includes GI/BA in both orientations. [Experiment protocol](vincent-dot-barrage.md)
- **Storage and presets.** Extract the player into a writable folder. MATREX creates **Config/** and **RunData/** beside the app or executable. Browse opens the active Config directory. Use **Add to presets** and **Remove from presets** to manage saved experiment references. [Setup](getting-started.md) · [Preset controls](configuration-ui.md)
- **Rugosity and moth replay.** Setup includes all four forest-floor treatments. Same-build replay restores the recorded procedural Bogong moth poses. Keep the player used for acquisition with the run directory. [Forest-floor treatments](rugosity.md) · [Moth stimulus and replay](generated-bogong-swarm.md)

The macOS Universal, Windows x86-64 and Linux x86-64 downloads each have a SHA-256 file. Tracker installation and physical panel calibration are specific to the apparatus.
