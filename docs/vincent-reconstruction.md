# Vincent’s marching-band reconstruction

A focal walking locust sees a band at 90° on each flank. Both bands travel with its x–z position and keep a fixed heading in the room. Individual members advance along +z at 2 cm/s and wrap at the end of their 28.1 cm tracks. A turn changes which neighbors the animal sees. Vincent’s thesis (§3.2 and Fig. 3) and the archived `bilateral_bandH0_constant_distance_*` files specify a 43.2 × 28.1 cm field with centers 29.6 cm from the animal, a hexagonal grid with 2.7 cm radius, `mu=0`, `kappa=10000`, and continuous visibility. Historical code snapshot `423392ed` and its saved run orders are the reference for this reconstruction. The changes requested for this edition are the sandy ground, graduated neutral sky, symmetric lighting and two one-sided BA controls.

## What the focal animal sees

| Code | Body | Legs | Translation |
| --- | --- | --- | --- |
| GA | Gregarious markings | Walk cycle | 2 cm/s |
| GI | Same gregarious phenotype | Historical rest pose | 2 cm/s |
| BA | Black locust material | Walk cycle | 2 cm/s |
| BI | Same black phenotype | Historical rest pose | 2 cm/s |
| blank | Sand and sky | No animal | No band |

**GI versus BA is the cue conflict.** The colored bodies glide in their rest pose while the black bodies walk through their gait. Both bands advance at the same speed. Both orientations have their own scene JSON. Filenames and `trial_manifest.csv` give **physical left first** for a forward-facing focal animal. The historical JSON lists its 90° object first, which is on the physical right. Deriving sides from the actual bearings prevents the conflict and unilateral controls from being mislabeled.

### Which population to use

* **`archive`** runs the original spacing and grid-fill rule. The saved files specify 32 members and `prioritizeNumbers=false`. The historical spawner computes eight columns of 5.4 cm spacing and six rows of √3 × 2.7 cm spacing, producing **48 members per occupied flank**. Both flanks retain the same world-oriented stagger and parallel march.
* **`thesis32`** uses **32 members per occupied flank**, the number reported in §3.2. It retains sites spread over the same hexagonal field. The subset is a reconstruction choice. The files identify a discrepancy between the written description and the saved implementation. Identifying which count an individual historical animal saw would require its acquisition evidence.

The stimulus donor is the project’s surviving historical Blender model. The November 2025 asset edit changed the evaluated body size and UV coordinates. The reconstruction uses geometry, UV coordinates, rest pose and gait samples exported from the older rig. Both frozen and animated bodies use the same locomotor trajectory. The walk cycle is about 1.49 s. The reconstructed clip restarts with each presentation. Phenotype and animation names identify the digital treatments presented to the focal animal.

The donor cache, component hashes, exporter command and historical prefab mapping are documented in the [stimulus provenance](../tools/vincent_data/README.md). A comparison against the July Git snapshot matched all 19 archived scene and shuffle JSON files byte for byte.

The floor is a continuous sand-colored, fine-grained surface. Sky luminance depends only on elevation, with the brighter end overhead. The panorama uses neutral RGB 201 at the horizon and 241 at the zenith before rendering. The sun points straight down, so neither flank has a preferred lighting direction. The two bands retain their historical lattice offsets and their different bodies can cast different silhouettes. The launcher selects `Very High` for soft cast shadows. Use the same quality on the acquisition player. A different quality setting can remove shadows even when the scene’s sun configuration is correct.

## Which sequence to run

| Sequence | Conditions and repeats | Scheduled duration |
| --- | --- | ---: |
| `hour` | Every one of the six distinct two-code comparisons appears twice in each orientation (24 trials). GA/GA, GI/GI, BA/BA and BI/BI appear once each. BA/blank and blank/BA appear once each. | 60 min |
| `archive-b` | Exact order from the saved GI series. All nine ordered pairings of GA, GI and BI, six repeats each. | 108 min |
| `archive-c` | Exact order from the saved BA series. BA/BI, BA/GI, BA/GA and GA/BI in both orientations, seven repeats per ordered condition. | 112 min |
| `thesis-c` | The eight ordered BA-series conditions, eight repeats as reported in §3.2c. The first seven use the archived order. A seeded additional repeat supplies the missing eighth. | 128 min |

Each trial starts with the same **60-second empty arena**, followed by a **60-second stimulus**. Thus even the first trial begins with a blank, as it does in the archived shuffles. The original controller reset the walking pose at scene entry. Here each blank and each stimulus explicitly reset position and heading, with the rig at (0, 1, 0) facing +z. Closed-loop translation and yaw are enabled. The one-hour battery preserves the 60/60 timing while changing repeat counts. BA/BA has an archived scene file but was absent from the saved b and c shuffles. The BA/blank pair is an extension made by removing one entire band from BA/BA. The unoccupied flank still displays the experimental ground and sky.

## Build and open

Use the source checkout and the MATREX build that supports `lockAgentWithAnimalPosition` on an external Choice model. This player was built in Unity 6000.3.16f1. For example, from the project root, using a Python environment with NumPy and Pillow. The pinned geometry cache allows normal builds without Blender.

```sh
python3 tools/build_vincent_reconstruction.py --out .local/vincent-reconstruction --population archive
python3 tools/build_vincent_reconstruction.py --out .local/vincent-thesis32 --population thesis32
python3 tools/test_vincent_reconstruction.py .local/vincent-reconstruction .local/vincent-thesis32
```

The default is the one-hour comparison and one simulated walking rig. To preselect a full historical sequence, add `--schedule archive-b`, `--schedule archive-c` or `--schedule thesis-c`. To change the one-hour order or the extra eighth repeat, set `--seed`. `--rig-count 16` creates an uncalibrated 16-rig preview. For acquisition, use `--system /absolute/path/to/calibrated/system_config.json` in a fresh output directory and keep the tracker and other relative dependencies accessible. The generator copies that file verbatim. Each participant uses its own rig’s position and heading.

Open `Open Vincent reconstruction.command` on this Mac to enter setup. For an extracted kit on a different Mac, set `MATREX_PLAYER` to the compatible executable inside the app. For other platforms, launch a matched MATREX executable using `-configure -screen-quality "Very High"` and separate `--config-dir`, `--data-dir` and `--control-dir` paths. Check the displayed population and schedule before acquisition. For an hour dedicated to replication, use a single density consistently across the cohort, retain the manifest, and log physical panel brightness/refresh and tracker calibration alongside the archived profile.

The active sequence is `config/sequenceConfig.json`. The four named alternatives are in `config/Sequences/Vincent/`. Each has its own CSV in `manifests/`. The pair and blank scenes are in `config/Examples/Vincent/`. `source_configs/` preserves the original donor JSONs, the two original shuffle files, the empty-scene definition and their SHA-256 values. The one-hour manifest identifies the donor and its physical orientation for every trial. Generated files, calibration and trial evidence stay outside version control under `.local/`.

## Checking the reconstruction

For a frame-level check, the native test presents the conflict and unilateral controls in both orientations, plus GA/BI and the empty arena. It compares each field center with the independently tracked focal pose, inspects camera masks, and checks whether the realized gait changes while the field advances. The shadow test uses matching frozen GI geometry on both flanks, compares enabled and disabled shadows against their corresponding empty backgrounds, and counts darkened floor pixels outside the body silhouettes. The elevated observer used for that check is a diagnostic camera. The study retains the ordinary animal-eye view.

```sh
python3 tools/test_vincent_band_assets.py
python3 tools/verify_vincent_player.py --profile .local/vincent-reconstruction \
  --player "$PWD/.local/swarm-barrage-preview/player-compact/MATREX VR.app/Contents/MacOS/MATREX VR" \
  --out .local/vincent-check --mode all
python3 tools/verify_vincent_player.py --profile .local/vincent-reconstruction \
  --player "$PWD/.local/swarm-barrage-preview/player-compact/MATREX VR.app/Contents/MacOS/MATREX VR" \
  --out .local/vincent-shadows --mode shadow
```

The native checks require the source checkout, its MATREX control and synthetic tracking tools, and a working graphics session. To create a portable input bundle after building both profiles, run `python3 tools/package_vincent_reconstruction.py --archive .local/vincent-reconstruction --thesis32 .local/vincent-thesis32 --out .local/vincent-stimuli.zip`. The two profile directories work with the same patched player. The archive also contains the stimulus source data and rebuild tools. Keep the compatible player separately on the acquisition computer.
