# MATREX VR 0.4.8

## Desktop setup

On macOS, Windows and Linux, extract the package to a writable folder. Launch MATREX to create **Config/** and **RunData/** beside the app or executable. Open the configuration browser to start in the active Config folder. Explicit directory options take precedence. When the installation is read-only, setup displays the writable fallback location. Existing configurations and recordings stay accessible. [Desktop setup](getting-started.md)

Use **Add to presets** on an experiment or selected block. **Presets** in the sidebar opens the saved list. **Remove from presets** removes the shortcut and preserves the underlying JSON and its sequence uses. [Workbench guide](configuration-ui.md)

## Experiments and replay

- **Locust choice.** In Setup, open **Load sequence** and choose Vincent’s dot barrage. All six physical side assignments compare dots with blank, walking gregarious locusts or black locusts with fixed legs. The arena is empty for five seconds, followed by sixty seconds of stimulus. The 60-trial sequence totals 65 minutes. The 54-trial option totals 58 minutes 30 seconds. The 21-trial full barrage also includes the GI/BA cue conflict in both orientations. MATREX draws a fresh shuffle at each start. The private fields follow each focal walker, and the recording preserves the leg poses rendered during each stimulus. [Experiment protocol](vincent-dot-barrage.md)
- **Moth replay.** For recordings containing procedural Bogong moths and dots, replay reconstructs the recorded individuals from their saved poses and visual state. New procedural samples preserve the quaternion used to draw each moth. Keep the acquisition build with its recordings.
- **Rugosity.** The four forest-floor starters retain the terrain-following, flat, level-gaze and hidden-relief treatments across the RR, RS, SR and SS layouts. [Forest-floor setup](rugosity.md)

## Platforms

The desktop packages target macOS Universal, Windows x86-64 and Linux x86-64. The accompanying SHA-256 files identify each archive. The tracker installations and calibration used for acquisition are local to the apparatus.
