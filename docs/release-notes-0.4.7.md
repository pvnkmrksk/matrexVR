# MATREX VR 0.4.7

MATREX VR 0.4.7 adds the forest-floor walking experiments and brings the recording archive and indexed replay improvements from the 0.4.7 release candidate into the stable build.

## Forest-floor walking

- Choose **Terrain-following walk**, **Flat level walk**, **Level gaze over terrain** or **Terrain-following over flat ground** in the sequence library. Each visits RR, RS, SR and SS from the runway midpoint, facing mirrored Tree01 beacons.
- Eye clearance defaults to **1.7 cm**. The first experiment follows visible relief, the second is flat and level, and the third follows visible elevation with level gaze. The fourth follows hidden elevation and slope over a textured plane at each layout’s 1st percentile. The presets smooth ledges in the eye-height path and ease jumps in gaze at face seams. The Blender geometry and colliders retain their original shapes.
- The [forest-floor guide](rugosity.md) includes the four-condition schematic, camera views, controls and reproducible left/right trajectory check.

## Recordings and replay

- **Portable folder layout.** The Linux launcher uses `Config/`, `RunData/`, `Cache/`, and `Preferences/` beside the launcher. Run `./Open\ MATREX\ VR.sh --show-paths` to print the absolute defaults without starting the player. Replay displays the active recording root and can open older saved folders in place.
- **A guide with the data.** The package includes `RUN-DATA.md`. The recording library and newly created run folders include a `README.md` that explains the files, manifest fields, CSV columns, binary streams, clocks, optional video, and verification and export commands. [Run-data guide](../Assets/StreamingAssets/RunData_README.md)
- **Faster repeated playback.** Replay shows progress through each loading stage. It can reuse a local, lossless `.matpose` projection of the required animal fields. Animal CSVs remain the full permanent record. The local cache is generated during finalization or on demand when opening a saved recording.
- **Smaller population streams.** New `MATPOP02` recordings use independently compressed blocks with a frame index. `MATPOP01` and historical CSV/gzip population streams remain readable. The Python exporter can write ordinary CSV from either binary version. [Recorded data and units](data-formats.md)
- **Preserving evidence when a run is incomplete.** Population readers open files as needed, and playback can use surviving tracks from a partial copy. The player reports gaps and missing evidence. The creating build remains the best reference for full replay. [Replay contract](same-build-replay-contract.md)

## Downloads and verification

Use the ZIP and matching SHA-256 file for macOS Universal, Windows x86-64 or Linux x86-64. The release page contains the run summary and elevation plot for the native macOS player. Windows and Linux packages are cross-built. Physical tracking and LED timing depend on the apparatus. Keep the whole recording folder and the creating player for replay.
