# Which marching band does a walking locust choose?

One focal walker sees a band at each flank. Both band centers translate with that animal and keep their orientation in world coordinates. Turning changes the animal’s view. Walking toward a band cannot close the distance. Each occupied band contains 32 moving neighbors. This recreates the constant-distance geometry described in Vincent’s bachelor thesis (§3.2, Fig. 3). The 16-rig configuration gives each focal animal private bands and its own position and yaw. They share a trial clock and order.

## What the hour buys

The primary question is whether a locust steers toward the side where other locusts occupy the nearest tracks when both groups have *exactly the same membership*. The temporal question is whether its steering changes when new individuals enter a band that it has already been walking beside.

| Trials | What appears on the two flanks | What the comparison buys |
| ---: | --- | --- |
| 8 | Dots versus empty, gregarious locusts versus empty, then gregarious locusts versus dots. The direct competition uses each direction of longitudinal travel. | Distinguishes a response to dots alone from the weight they receive when a competing band is present. |
| 4 | Animated black locusts versus dots, then animated textured gregarious locusts versus animated black locusts. | Separates the contribution of articulated body shape from the extra contribution of surface appearance. Shape includes the movement of the legs. |
| 6 | In mixed bands, 24 nearby gregarious models versus eight distant ones, 24 more distant gregarious models versus eight nearest ones, then 16 near versus 16 far. Every other position contains a moving dot. | The first aligns number and proximity, the second makes them disagree, and the third holds composition constant. In the equal-count trial both flanks have 16 locusts and 16 dots. |
| 6 | All 32 locusts marching one way versus dots split 16/16 between the two directions, then exchange which form has the ordered flow. Add all-dots ordered versus all-dots split. | Tests whether organised dot motion can outweigh body appearance. Splitting directions also changes net optic flow and encounters. |
| 6 | Both sides start mixed. One has 24 locusts and eight dots, the other eight locusts and 24 dots. Stage a persistent majority reversal, a count-preserving sham, or a reversal that returns to the original assignment. | Measures updating during an encounter and whether the recent history of the same visible group affects steering. |
| 2 | Two identical all-gregarious bands. | Gives a side-bias and symmetry check with a nominal reference side assigned in advance. |

Four minutes settling, then 32 trials of 60 seconds with a 45-second blank after each. Total scheduled time is 3,600 seconds. Startup, transitions and saving can add wall time. Every comparison has a side-swapped repeat in the opposite half of the session. Each quarter has four left and four right reference assignments. Use different preassigned seeds across cohorts. A second seed changes ordering, initial field phase and locomotor direction. Consecutive seeds reverse the usual carrier direction.

### Three rounds of adversarial review

| Round | Objection | Revision and remaining interpretation |
| --- | --- | --- |
| 1 · What is a dot worth? | A locust moving in the direction of moving dots may be responding to the visual flow. A textured locust also differs from a black sphere in luminance, edges and gait. | Measure dots alone and in direct competition. Cross the longitudinal direction of both bands and include a textured-to-black-body comparison. Score fore–aft motion separately from attempted lateral approach. These tests can disfavor a model that treats same-path dots and locusts interchangeably. A recognition claim would require additional image controls. |
| 2 · Are they counting? | Eight close locusts can fill more of the eye than 24 distant ones. Counting and visual angle both fit many two-swarm choices. | Hold total moving objects at 32 per flank. Make proximity and locust count disagree, then equate locust counts as the primary comparison. A side bias on the primary identifies spatial weighting of visual form. Capture the focal-eye image before interpreting it as distance estimation or number processing. |
| 3 · Did the locust reconsider? | A turn after a scene cut could reflect a transient. A later difference can also follow from the heading and momentum acquired earlier. | Change who enters only at the lane boundaries. Match how many identities change at every arrival, with two change windows even on the sham. Compare a persistent reversal with sham during the switch, and compare the pulse with sham once every slot is identical again. Examine heading and walking state entering the final window to assess motor carryover. A history effect identifies a behavioral response to prior stimulation. |

Moving dots and social neighbors can elicit different directional responses in desert locusts. Object number and moving vertical edges also affect responses to motion stimuli. Together these findings motivate testing an explicit rule, such as treating all moving objects of a given retinal size the same, against a rule that weights their form and bearing. [Sayin et al., Science (2025)](https://doi.org/10.1126/science.adq7832) · [Bleichman et al., PNAS Nexus (2024)](https://academic.oup.com/pnasnexus/article/3/12/pgae537/7907998)

## The scene

The band centers lie at world x = ±29.6 cm and at the focal animal’s z. Each band occupies a 43.2 × 28.1 cm rectangle with eight depth ranks and four staggered longitudinal positions per rank. Members translate along world z at 2 cm/s, wrapping to the other end of the field. Black spheres, black articulated bodies and textured gregarious bodies use the same track origins. The model travels in its facing direction. Locusts use the project’s juvenile mesh and texture with staggered samples of its gait. The sphere radius, about 1.13 cm, matches the cycle-average broadside silhouette area of that mesh in an orthographic projection. In the actual scene the projected areas, occlusion, vertical edges and luminance depend on the animal’s heading and on depth. The diagram colors the meshes for legibility.

The temporal event requests occur at 16 and 38 s on the field animation clock. Every row changes as it wraps, taking at most a further 14.05 s. Each arrival group contains four tracks. Exactly two of its four members change form at each intervention on each flank. The net evidence can reverse, remain flat, or reverse and return. In the pulse and sham the final identities, track positions, gait phases and travel directions are identical *in the scene for the same clip time*. A focal animal that turned differently can still receive a different retinal image. The primary temporal contrasts have seven seconds of fully exchanged, stable membership in each window.

## Measured capacity

On the test Mac, a standalone one-rig acquisition averaged **59.4 frames/s** over the complete 60-second mixed pulse with App Nap disabled. Sixteen simultaneous rigs averaged **15.4 frames/s** over the complete pulse and approximately **22–23 frames/s** over the two primary depth trials. All 16 synthetic walkers passed the tracking and stimulus checks. Use the one-rig profile on independently benchmarked stations for the near-60 Hz implementation. Check the heavier scenes on the intended lab machine before scheduling 16 concurrent animals there. These measurements cover selected full trials and do not establish physical display scanout or hour-long stability.

## Run and regenerate

Use the updated MATREX player containing the focal-relative external-model support in Choice. The standard scene setting is `lockAgentWithAnimalPosition` on each external `modelPath`. The renderer binds a private copy of each field to the rig’s motion in x and z. An earlier player may accept the JSON while leaving the fields anchored in the room. Keep configuration, recordings and subject IDs in separate local directories.

To regenerate a new cohort under this checkout, use a Python environment containing NumPy and Pillow. Matplotlib is required to draw the design and score figures. Use a fresh output directory for each seed. The supplied 16-rig system file has loopback inputs and no physical calibration. Providing the apparatus file copies it verbatim. Keep its tracker resources and other relative dependencies accessible at the paths named in that file.

```sh
python3 tools/build_swarm_barrage.py --out .local/swarm-cohort02 --seed 1602 \
  --system /absolute/path/to/calibrated/system_config.json
python3 tools/plot_swarm_barrage.py .local/swarm-cohort02
```

The output has `config/sequenceConfig.json`, scene JSONs under `config/Examples/SwarmBarrage`, embedded field models under `config/Models/SwarmBarrage`, and `trial_manifest.csv`. Omit `--system` for an isolated 16-rig preview or pass `--rig-count 1` for the one-rig version. A calibrated one-rig configuration gives one animal per independently scheduled player. The setup command on this Mac is below. Use the same configuration and data options with a matched platform build elsewhere.

```sh
".local/swarm-barrage-preview/player-compact/MATREX VR.app/Contents/MacOS/MATREX VR" -NSAppSleepDisabled YES -configure \
  --config-dir "$PWD/.local/swarm-cohort02/config" \
  --data-dir "$PWD/.local/swarm-cohort02/RunData" \
  --control-dir "$PWD/.local/swarm-cohort02/Control"
```

In the portable kit, `config/` is the ready-made 16-rig preview. `profiles/system-one-rig-preview.json` is the one-rig alternative. To make an independent profile with its own inputs and recordings, regenerate as above with `--rig-count 1` or `--system`. The Mac launcher opens setup against the adjacent `config/` directory. When the kit is moved away from this checkout, set `MATREX_PLAYER` to the executable inside a compatible patched app.

Keep the animal-to-rig map and generated manifest with the recording. Assign animals to rig positions across days. Before a live session, replay a temporal scene at animal eye height on the actual panels. Inspect the nearest and furthest locust and dot for resolvable movement, brightness, overlap and the appearance of an entrant at each boundary. Measure frame intervals and recording throughput with every intended rig active. Check disk requirements including both the open run folder and its final archive on the actual recording volume.

To rebuild this feature from the source checkout on macOS, use `python3 tools/build_local_desktop.py --project .local/swarm-local-build/project --app ".local/swarm-local-build/player/MATREX VR.app" --version 0.5.26-barrage-local` with Unity 6000.3.16f1 and the project’s local build dependencies. Current source also fixes an obsolete constructor call in the terrain editor validation that otherwise prevents the player from compiling. The supplied Mac build uses the native companions from the installed preview.

## Read out choice and updating

The primary measure is signed walking displacement perpendicular to the march per valid second from 8 to 60 s. Positive means attempted approach toward the band with gregarious models on the nearest tracks. Each animal contributes the equal-weight average of the two mirrored equal-count trials. Valid immobility contributes zero. Heading, movement along the carrier direction and displacement per unit path are secondary. The first separates orientation from locomotion. The second distinguishes marching with the carrier from attempted lateral approach. Path normalization is undefined for a completely stationary trial. The trial-level velocity is distinct from a left/right occupancy score because the animal can never reach a band.

In temporal trials, positive is toward the flank that started with eight gregarious models. Plot signed movement and heading in one-second bins. Within each animal compare 31–38 s with its own 8–15 s baseline, then subtract the corresponding change on the count-preserving sham. Repeat for 53–60 s. A positive first-window effect on both reversal trials supports updating to the transferred evidence. A residual pulse-minus-sham effect in the last window measures history dependence after restoration. Compare it with the persistent reversal. A null result with wide between-animal uncertainty leaves the question open. A transient can be missed by a trial average, and some subjects may have remained stationary during the switch.

```sh
python3 tools/validate_swarm_barrage_recording.py /absolute/path/to/finalized/run
python3 tools/score_swarm_barrage.py /absolute/path/to/finalized/run \
  .local/swarm-cohort02/trial_manifest.csv --subjects /absolute/path/to/occupied.csv \
  --out .local/swarm-cohort02-scores --plot
```

The subject map is a CSV with `rig,animal` and one occupied rig per row. The scorer uses the archived presentation, actual animation clock, applied tracker evidence and same-frame focal poses. By default it requires at least 90% valid duration per window and a maximum 0.25 s gap. It writes one row per animal for the primary and temporal contrasts, plus trial-, condition- and time-resolved tables. The one-second table also gives the programmed number of gregarious models on near and far tracks on each side at each bin midpoint, read from the verified animation asset. Inspect the primary violin with individual animals and report the number of complete mirrored pairs. Use `--partial` only for documented diagnostics. The 16 animals share one session and stimulus order. Repeated frames, wraps and trials do not increase the number of independent animals. For confirmation, repeat the selected comparison in independently ordered cohorts and report cohort/day as well as animal variation.

## Where to spend the next cohort

1. **Who carries a directional change?** On both flanks give exactly eight of 32 members the same small turn for the same duration. In one field the eight are gregarious locusts, in the other eight are dots. Cross form, initial bearing and turn direction across trials. Use the focal animal’s time-locked turn toward the departing subset and its recovery. The overall motion perturbation is shared. The identity of the neighbors producing it changes. This is the next experiment I would run if the present battery shows form weighting.
2. **How long does one new neighbor matter?** Use a separately randomized sequence of sparse one- or two-member exchanges at the boundary, balanced for side, distance and current composition. Align focal angular velocity to actual entrant bearings. Fit a short-lag response model and test its predictions on held-out animals and a new session. This estimates when a piece of evidence affects steering more directly than counting spontaneous turns. The 32-trial battery supplies the effect size and temporal range for that design.
3. **Which visual features buy influence?** If the depth effect dominates, render depth-compensated bodies and dots and measure their moving edges, angular area and luminance on the LED panels. Then test preserved versus spatially rearranged gregarious markings on the same upright body. For backwards walking, independently cross body facing with direction of travel. For upside-down bodies, control the shift of legs and markings relative to the horizon. Those manipulations become interpretable once the screen identifies a feature worth isolating.
