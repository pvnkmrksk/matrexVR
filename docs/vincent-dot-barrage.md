# Vincent’s randomized dot-swarm barrage

In Setup, choose **Load sequence → Locusts · Vincent dot barrage** and select a duration. The sequence compares a band of black dots with three alternatives. Each animal sees both physical side assignments.

| Alternative | Dots on the left | Dots on the right |
| --- | --- | --- |
| Empty flank | dots / blank | blank / dots |
| Gregarious locusts with walking legs | dots / GA | GA / dots |
| Black locusts in a fixed leg pose | dots / BI | BI / dots |

BI still moves across the ground. Dots and locusts occupy the same hexagonal sites and advance in +z at 2 cm/s with the same boundary wraps. The centers of the occupied bands follow the focal animal in x and z, offset by −29.6 cm and +29.6 cm in the world frame. Turning changes the animal’s view. The sand, bright grey sky with an elevation gradient and overhead shadows use the [Vincent reconstruction](vincent-reconstruction.md).

## Trial timing and order

Each sequence row references one phased Choice experiment. For the first **5 seconds**, both flanks show the empty arena. The animal starts the trial at Vincent’s initial pose and can walk or turn during this prestimulus. For the next **60 seconds**, MATREX presents the assigned bands and carries the animal’s current position and heading into the stimulus. Each trial therefore lasts **65 seconds**. The ground, sky and lighting are the same in both phases.

| Sequence in `config/Sequences/VincentDots/` | Rows | Scheduled time |
| --- | ---: | ---: |
| `hour.json`, the default | Each of the six side assignments ten times | 65 min |
| `under-hour.json` | Each side assignment nine times | 58 min 30 s |
| `single-pass.json` | Each side assignment once | 6 min 30 s |
| `full-set.json`, including Vincent’s other controls | Twenty directional trials and one scored blank/blank | 22 min 45 s |

The full set adds GA/GI, BA/BI, GA/BA, GI/BI, the GI/BA shading–gait conflict, BA/blank and GA/blank in both directions. Each uses the same five-second prestimulus. GI and BI have fixed legs. GA and BA have walking legs.

The sequence uses `"randomise": true`, `"randomSeedMode": "Random"` and `"loop": false`. On each start, MATREX draws a fresh seed and shuffles the entire row list once. Side balance is exact over the complete sequence. Consecutive trials can repeat a comparison or immediately reverse its sides. All animals on a shared 16-rig player receive the same sequence order, with independent focal movement.

The generated `trial_manifest.csv` lists the authored left and right assignments. For the actual order and stimulus onsets, use the recording’s `presentations.jsonl`. Select entries with `phase` equal to `stimulus`, order by `executionStep` and join their zero-based `authoredRow` to `authored_row` in the CSV. The presentation journal also records each prestimulus onset. The resolved per-run seed is in `reproducibility.json`. Scheduled time excludes startup, transitions and saving.

Keep the player that creates each recording for same-build replay. Each recorded stimulus frame includes the sampled gait weights for articulated models and the camera masks for each rig. At phase changes the player removes retiring field objects before indexing the new field’s animations. The fix applies to newly acquired recordings.

## Dot size and count

The dot is a **3.365 cm** black sphere with the historical black-body material. Its broadside silhouette covers approximately **8.83 cm²**, matched to the gait-averaged filled side-view area of one historical walking locust. The sphere touches the sand. Its fore–aft position follows the average silhouette centroid relative to the track origin. Viewing angle, stance and occlusion affect the silhouettes in the eye-level display.

The default `archive` profile reproduces Vincent’s grid-fill settings, giving **48** dots or locusts per occupied flank. The `thesis32` profile uses **32** of the same lattice sites to match the count in the written thesis.

## Open or rebuild

The desktop release includes the archive-density sequence, scenes, models and sky. Loading a sequence preserves the active walking apparatus configuration. For a separate single- or sixteen-rig profile, use the builder below. Generated preview systems use simulated tracker ports. On macOS, set `MATREX_PLAYER` to the executable inside the release app before launching a separate profile. On Windows or Linux, start the player with `--config-dir` pointing to the generated `config` folder and `--data-dir` pointing to its recording folder.

Each profile includes all four sequences and their corresponding CSV inventories under `manifests/`. The builder selects which sequence to install as `config/sequenceConfig.json`. Run these commands from the checkout or the root of the extracted kit with Python, NumPy and Pillow. Use a fresh output directory for each build.

```sh
python3 tools/build_vincent_dot_barrage.py --out .local/dots-hour \
  --population archive --system /absolute/path/to/calibrated/system_config.json
python3 tools/build_vincent_dot_barrage.py --out .local/dots-six \
  --population thesis32 --schedule single-pass --rig-count 1
python3 tools/test_vincent_dot_barrage.py .local/dots-hour
```

To repeat the acquisition and replay check from the source checkout, use the fixed player executable and a fresh output directory. The check drives two simulated walkers through all six side assignments and includes a full-length GA/dots trial.

```sh
python3 tools/verify_vincent_dot_player.py --profile .local/dots-hour \
  --player "/path/to/MATREX VR.app/Contents/MacOS/MATREX VR" \
  --out .local/dots-replay-check --mode replay --rigs 2
```

Each configuration can be reused across cohorts. Run `python3 tools/package_vincent_reconstruction.py --study dots --archive PATH_TO_48 --thesis32 PATH_TO_32 --out /path/to/new-kit.zip` to package both population profiles and the rebuild tools.

## Measure cadence with 16 rigs

From the source checkout, run the timing check with a 16-rig profile. It drives 16 simulated tracker streams for one GA/dots presentation. For a plot of an existing recording, start with the second command. Use Python with NumPy and Matplotlib installed.

```sh
python3 tools/verify_vincent_dot_player.py --profile .local/dots-hour \
  --player "/path/to/player-executable" --mode timing --rigs 16 --out .local/dots-timing
python3 tools/plot_vincent_rig_cadence.py .local/dots-timing \
  --out .local/dots-cadence-figure
```

The plotter accepts the timing-check directory or a timestamped `RunData` directory. It verifies that all 16 rigs recorded the same frame IDs and counts each shared frame once. The PNG shows a violin with one dot per complete stimulus second and a time series in acquisition order. The overall mean uses all elapsed stimulus frame intervals, including the final partial second. The companion JSON records the player build, presentation ID, per-second counts, interval percentiles and each rig's planar path length. Use `--case` for another unique comparison or `--presentation-id` to select one repeat. Each invocation writes to a fresh output directory.
