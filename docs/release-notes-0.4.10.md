# MATREX VR 0.4.10

This patch fixes a Windows shutdown issue. The 0.4.9 player could open Setup and publish live telemetry, then leave a process running after the operator quit. The player now stops the tracking listeners and telemetry publisher before releasing their shared NetMQ resources.

The published Windows player passed the native check on Windows Server 2022 and 2025. Each runner opened Setup with the default graphics and telemetry settings, received two advancing VR1 samples, closed the NetMQ context and exited with code zero. Ubuntu 24.04 also passed. All three runners verified the archive checksum, editable experiment starters and build-local storage. [0.4.10 native tests](https://github.com/pvnkmrksk/matrexVR/actions/runs/47016740296) · [0.4.9 comparison](https://github.com/pvnkmrksk/matrexVR/actions/runs/47012213170)

## Experiments and setup

Open **Setup → Load sequence → Locusts · Vincent dot barrage · 58 min 30 s** for 54 randomized trials, each with a five-second empty arena and sixty seconds of stimulus. The release includes the full set of locust controls, all four forest-floor treatments, same-build procedural moth replay, and the experiment preset library. Extract the archive into a writable folder to keep **Config/** and **RunData/** beside the app. [Vincent protocol](vincent-dot-barrage.md) · [Rugosity](rugosity.md) · [Moth replay](generated-bogong-swarm.md) · [Setup and presets](configuration-ui.md)

In the signed macOS player, a single simulated walker completed all six dot comparisons at their full duration. Two independently moving rigs also completed acquisition and 23 forward and reverse replay seeks. The four forest-floor treatments ran on all four layouts. The Bogong test recorded 64 moths and verified seven replay seeks. [Native stimulus views](https://github.com/pvnkmrksk/matrexVR/releases/download/v0.4.10/Vincent-locust-dot-pairs.png)

During a short 16-rig GA/dots trial on an M2 Pro, the player recorded 330 aligned frames in 12.03 seconds, averaging 27.3 frames/s against a 60 Hz target. All 16 fields followed their focal animals. A full-duration 16-animal session and physical LED scanout remain unverified. [Cadence measurements](https://github.com/pvnkmrksk/matrexVR/releases/download/v0.4.10/Vincent-16-rig-cadence.png)
