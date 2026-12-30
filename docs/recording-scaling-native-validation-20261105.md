# Standalone recording scaling, 5 November 2026

All six ordinary standalone stages and twelve A/B datasets passed. The creating version 0.5.26 app was unchanged; all owned processes exited. After each A stop, a 15-second B recording ran while A remained queued; every pose/population/world frame and source/ZIP byte comparison passed.

The workload was 16 rigs with 64 private native locusts each and 64 RBLF cameras configured at 128², full recording/network/HUD, synthetic 120 Hz input per rig, and no physical video. Ordinary DesktopDisplay used 3024×1898 fullscreen, overriding the requested 1920×1080 window.

| A minutes | Actual seconds | Validated frames | FPS | Handoff upper ms | Full save seconds | Folder GB | ZIP GB |
|---:|---:|---:|---:|---:|---:|---:|---:|
| 1 | 60.101 | 3,560 | 59.23 | 394 | 32.927 | 0.186 | 0.070 |
| 5 | 300.191 | 17,697 | 58.95 | 392 | 105.660 | 0.916 | 0.341 |
| 15 | 900.151 | 44,045 | 48.93 | 444 | 220.183 | 2.272 | 0.841 |
| 30 | 1800.190 | 85,481 | 47.48 | 442 | 394.330 | 4.392 | 1.611 |
| 60 | 3600.345 | 179,173 | 49.77 | 454 | 811.667 | 9.195 | 3.359 |
| 120 | 7200.054 | 362,237 | 50.31 | 432 | 1659.595 | 18.535 | 6.725 |

Handoff values are external polling upper bounds. Full save includes the B pause; the [scaling analysis](recording-scaling-analysis-20261105.md) separates pause-adjusted service bounds and observed operator wait. These are wall times, not worker CPU times.

The two-hour recording contains 362,237 world frames, 370,930,688 population rows, and 5,795,792 pose rows. Its complete save took 27m 39.6s, while the next-run handoff was observed within 432 ms. Its 18.535 GB folder and 6.725 GB ZIP use 25.260 GB combined. Independent post-save verification took 965.715 s separately.

This series does not establish stable 60 FPS: the longer acquisitions averaged about 47.5–50.3 FPS on the actual native fullscreen. No per-frame p95/p99 was measured; bounded window CPU/GPU/FPS observations are retained in the JSON. No new rendering change or GC policy was introduced.

[Native receipt](recording-scaling-native-validation-20261105.json). Raw outputs: /Users/pavan/src/ledpanelVR/.local/recording-scaling-series-20261105.
