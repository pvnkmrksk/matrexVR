# Maintain the local Kannadi replay

Start with [the operator guide](../../tools/kannadi_interactions/QUICKSTART.md)
and the [analysis commands](../../tools/kannadi_interactions/README.md).
The MATREX browser app loads cached tracking and stimulus positions for
behavioral review. The [Unity replay contract](../same-build-replay-contract.md)
covers exact playback with the creating player and its archived environment.

The [Bogong flight presentation runbook](../../tools/bogong_replay/README.md) covers the Selwyn recordings, pre-workbench player lighting, recorded bearings and local film and slide builds.

## Source map

| Work | Entry points under `tools/kannadi_interactions/` |
| --- | --- |
| Inventory and build identification | `scan_archive.py`, `build_evidence.py`, `replay_inputs.py` |
| Pose timestamps, freshness, and experiment context | `extract.py`, `analyze.py` |
| Atlas, index and replay build | `trial_atlas.py`, `recording_viewer.py`, `replay_web.py`, `recording_atlas_index.html` |
| Replay controls, periodic geometry and block labels | `recording_viewer.html`, `recording_viewer.js`, `global_replay.js` |
| Local serving and folder import | `./replay`, `serve_recordings.py`, `replay_import.js`, `replay_imports.py`, `import_recording.py` |
| SimulatedLocustData, alignment and on-demand cache | `lazy_swarm.py`, `swarm_frames.py`, `swarm_matpop.py` |
| Shared focal and pooled analysis, movement filters, donor selection and trial permutation tests | `pooled_summary.js`, `collective_worker.js` |
| Focal panels and precomputed window screen | `collective_viewer.js`, `collective_worker.js`, `screen_collective.cjs` |
| Recorded Kannadi groups compared with virtual groups built from distinct trials | `virtual_kannadi.py` |
| Recorded Blank and Kannadi focal paths placed among identical Kannadi peers | `blank_with_kannadi.py`, `blank_peer_replay.js` |
| Egocentric peer occupancy around recorded starts and stops | `egocentric_peers.py`, `ego_peer_viewer.js` |
| Trial-paired test of front occupancy at stops and body-length map | `stop_front_test.py` |
| Methods validation with matched live, mixed and Blank peer scenes | `interaction_validation.py` |
| Paired Blank, Swarm and Kannadi stages | `compare_stages.py` |
| Focal exposure to Kannadi copies and recorded Swarm agents | `compare_visual_density.py` |
| Paired nearest-neighbor distance comparison | `nearest_distances.py` |
| Measured one-second avatar encounters, trial violins and example bookmarks | `avatar_encounters.py`, `peer_response_viewer.js` |
| Earlier directed 5 Hz response screen | `peer_responses.py`, `peer_response_review.py` |
| Offline pair, steering, bounded-stage and close-avatar analyses | `report.py`, `radial_baselines.py`, `bounded_trials.py`, `avatar_followup.py`, `bounded_explorer.py`, `interaction_overview.py` |

Edit the sources and render through `replay_web.py`. The generated HTML contains
its catalog and app scripts, with per-block samples in `recording-data/`. The
loopback server serves the current app scripts with each saved catalog and
flagged-window list. Rebuild the viewer to update its catalog or sample chunks,
or to update a standalone copy opened directly.
Keep raw sources read-only. Keep raw copies, metadata, generated artifacts and
QA captures in ignored `.local/` directories or an explicitly private location.

## Rebuild or extend the archive

1. For a new recording, run
   `./replay "$run_root"`.
   The pipeline builds the pose and analysis chunks and HTML index under
   `.local/kannadi-deeper/imports/`. Each run is published after all of its pose
   files, replay chunks and swarm descriptors are ready. The first publication
   opens the dashboard, and the current tab polls for new runs while preserving
   its selection and replay cursor. A failed import keeps any published runs.
   Add `--with-atlas` to build the PDF after the runs are ready. Browser uploads
   use the same builder after staging the files.
   Direct imports retain source paths in a private descriptor and share a pose
   cache under the import directory. A changed source identity, size or
   timestamp causes that CSV to be read again. Configuration annotations are
   read on each import. The server
   decodes the requested view and block on demand, at replay rate or analysis
   seconds, and atomically caches the response. The
   [install instructions](../../tools/kannadi_interactions/README.md#import-a-recording-folder)
   cover the import environment. Use `--analysis-python` if it lives elsewhere.
2. For bulk review, follow the [nested archive scan](../../tools/kannadi_interactions/README.md#include-build-archives-and-nested-run-folders).
   The scanner reads the main run folder and nested build `RunData` folders,
   checks matching loose and ZIP copies, and emits build provenance and the pose
   cache. Use archived config, phase stamps and build evidence to describe a
   condition. Build titles are search hints. Preserve run inventory entries that
   lack pose data. The [pose-copy workflow](../../tools/kannadi_interactions/README.md#copy-and-analyze)
   has a narrower scope covering per-rig pose and animal metadata, with separate
   configuration annotations. Count each class explicitly when reporting bytes.
3. Use the [viewer and PDF build steps](../../tools/kannadi_interactions/README.md#recording-viewer)
   with the selected archive cache. Preserve `--source` paths for original CSV
   access. Preserve `--events` if the archive has a precomputed window screen.
   Keep the PDF link base and server port aligned. The location fragment uses
   `run`, `block`, optional `span=trial`, and a time `t` relative to the selected
   block. An **Open whole trial** link from B02 should stay at B02 initially and
   let the reviewer scrub back to B01.
4. To add missing swarm frames from a remounted archive, use
   `recording_viewer.py --run-root "$archive_root"` with the normal build arguments,
   or reimport a complete run folder. Repeat `--swarm-run RUN_ID` to restrict the
   rebuild to selected runs. The migrator can read the original pose clock when
   an older cache lacks its offset. The swarm readers handle recorded shared
   and per-VR streams, including indexed MATPOP02. Recheck stream counts, time
   alignment, arena frame and the view selector after rebuilding.

## Preserve the interpretation

- Use **Kannadi** for the scene and peer-driven stimulus, alongside **Swarm**,
  **Swarm + Kannadi**, and **Blank** as supported by archived settings. Keep
  legacy values such as `Mirror` where needed to read archived configuration.
  A zero generated count in a Kannadi stage can still expose the rig to peer
  avatars. A recorded blank requires an explicitly empty swarm stage.
- Identify pose tracks, reconstructed peer copies, actual generated-swarm
  frames and configured previews in the UI. A manifest records expected streams.
  A config gives details such as size, direction and speed. Per-frame dot
  positions come from the streams. An illustrative config preview stays out of
  calculations, and archived peer visibility rules support a geometric proxy
  for what appeared near a focal rig.
- Preserve trial, step, phase and run-local block identifiers across the PDF,
  index and replay. Calculate trails in each block's recorded geometry and keep
  breaks at tracking gaps. Test a periodic crossing, a copy switch, and a
  transition between blocks. Pose timestamps and freshness matter even when
  both sides of a gap show plausible positions.
- In pooled references, verify matched effective configuration and phase, trial
  exclusions, preference for the same authored step where available, and grouping
  by the intended donor unit. The blank choices use the selected recorded blank
  stage. They include the focal trial's distinct blank stage for a non-blank
  focal. Use a same-stage reference to compare a selected Blank block with
  other trials of that Blank stage.
  Intact blanks keep within-trial group structure, while mixed trials assemble
  one trajectory per donor trial. Report effective group sizes and missing donor
  support. More draws refine the estimated mean without eliminating variation
  among reference groups.
- The trace and trial summaries share the target, focal, extent, rolling window
  and movement filter. Verify that a filtered second remains a gap after
  smoothing. Stage-level comparisons use one median per trial from the displayed
  time range. Check within-trial swaps for paired comparisons, and shuffle whole
  trial labels only for disjoint groups. Swarm proximity needs recorded agent
  positions. Archived flagged-window calculations retain their original settings.
- Keep the methods identifiable. The [steering models](../../tools/kannadi_interactions/README.md#attraction-independence-and-repulsion-references)
  condition on recorded starting position, direction and stride, then apply
  sampled turns with optional steering toward or away from the target. Their
  run and time-block bootstrap describes uncertainty in those estimates. The
  [bounded-block shifts](../../tools/kannadi_interactions/README.md#bounded-kannadi-trial-analysis)
  test synchrony given the recorded activity. The app's cross-trial groups and
  blank controls answer different comparison questions. Preserve raw overlays,
  donor lists, observed traces and sample counts so reviewers can assess a flag
  in its experimental context. Use the individual rig, window and block exports
  before interpreting differences by day or treatment.

## Validation for replay and reference changes

Use the [repository evidence rules](README.md#common-evidence-rules). Start with
`./replay --help` and `node --check`
on edited JavaScript. Then launch the generated viewer over loopback and use
recordings that cover these cases.

| Check | Expected evidence |
| --- | --- |
| Atlas and direct URL | Open a later block from the PDF. Verify both panel links, block-local time zero, and access to earlier blocks in the whole-trial view. |
| Replay | Scrub forward and backward across at least two blocks and a periodic seam. Toggle older trails, view copies, enlarge a focal panel and use full screen and zoom. |
| Block time and avatar visibility | Scrub **Block time** to both ends with the main scope set to whole run and to whole trial. Verify both clocks and check that focusing preserves the avatar checkbox, keeps peer copies visible, and makes the focal animal’s copies very faint. |
| Replay animal silhouettes | Verify that body length scales in arena centimeters across zoom levels, that archived `BodyLengthCm` or `trackedAnimalLengthCm` overrides the nominal 4 cm, and that heading and walking are driven by the 5 Hz pose samples. |
| Click-to-follow | Click a recorded animal in the arena, advance the replay, then pan and click empty space. Confirm the camera detaches before the highlight clears. Switch between periodic and unbounded blocks and verify the chosen coordinate mode returns. On a per-VR swarm block, click two animals and verify the recorded stream follows the selection. |
| Import and swarm | Drop a nested folder, verify date/run selection and retained data after reload. Inspect a recorded swarm view and a pose-only case with explicit missing-frame status. |
| Direct folder pipeline | Time `--import-folder ROOT --import-only` on a representative folder. Confirm no swarm cache is built during import, then compare the on-demand 5 Hz frames and corresponding 1 Hz positions against the eager reader. |
| Reference provenance | Compare a shuffled-stage recording with archived blank trials. Inspect exact donor block IDs, check that each mixed draw uses distinct trial units, and verify that the two blank modes use their intended sample structures. Also test a run without blanks. |
| Analysis and distributions | Verify avatar and swarm NN separately, time alignment, trial grouping, per-second counts, and that SD and CI disappear where fewer than two trials contribute. Check recorded and size-matched traces, rolling windows and distribution counts. |
| Shared interaction controls | Run `node tools/kannadi_interactions/test_interaction_metrics.cjs`. In replay, compare a focal Kannadi trace with Blank and resampled Kannadi, then switch to a matching-trial scope and confirm the paired test count. Change the movement cutoff and check both the trace and displayed summaries. |

### Time a folder import and its first recorded swarm

Run each source folder separately and keep the import log under `.local/`.
The log records when runs are published, bytes read, and files
reused. Use a new private `--import-dir` to measure a first import with an empty
pose cache, then repeat against the same directory to measure reuse. A custom
import directory needs the same `--import-dir` when starting the server.
Use a new import and leave its replay unopened until measuring the swarm cache
miss. Choose a bookmark for a populated swarm block. The example uses VR1 of
the 25 November long run.

```sh
/usr/bin/time -p ./replay "$run_root" --import-only --no-open
./replay --no-open
```

In another terminal, with Playwright available on Node's module path:

```sh
node tools/kannadi_interactions/time_replay_open.cjs \
  'http://127.0.0.1:8765/imports/DATASET_ID/kannadi_recordings.html#run=20261125_131654&block=2&t=1'
```

Set `CHROME_BIN` to an installed Chrome executable when using it in place of
Playwright's Chromium. Record the import's wall-clock `real` time, then the
browser's time from navigation to the first replay pose draw and from that draw
to the loaded swarm. Record the sampled channel, block and number of frames so
measurements on different folders can be compared in context.

For the first playable run and completion in a single Chrome session, use
the same Playwright setup. Pass a new private directory and a free loopback
port. The command starts its own replay server, opens the first published URL,
and verifies that later runs appear in the same page while the cursor stays put.

```sh
node tools/kannadi_interactions/time_progressive_import.cjs \
  "$run_root" "$new_private_import_dir" 8897
```

Record the data scope, URL or command, and observed outcomes. Re-run the
[archive screening workflow](../../tools/kannadi_interactions/README.md#archive-screen-and-clickable-windows)
if changing the metrics, eligibility or reference used by **Flagged windows**.
Keep a reference to the source recording and avoid publishing experimental input
or local datasets with the app.

## Validate peer interactions within a population run

```sh
"$analysis_python" tools/kannadi_interactions/interaction_validation.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" --publish
```

Use the matched 16-rig Kannadi and Blank trials. Each mixed group keeps one
recorded track per rig from distinct trials. Give both the Kannadi and Blank
focal paths the same Kannadi peers at the same elapsed time. Start at ten
seconds and use one-second samples. The main figures include only seconds
with the Blank focal in bounds over the surrounding three samples. Repeat
with the full projected domain as a sensitivity check.

Report proximity within one body length, continued proximity to the same
copy one second later, and agreement within 45° between the displacement
directions of a focal and its nearest peer when both are walking within two
body lengths. Also test whether a nearby peer's start or stop precedes the focal's
transition by one or two seconds and whether the focal turns toward the
entry bearing when a copy crosses within two body lengths. Keep opportunity
counts with each result. Pool trial-centered differences by their eligible
counts and calibrate with whole-run reassignments. Adjust the 12 main
comparisons together and the six distance-band checks together. These are
within-run tests against the stated controls. The dashboard opens at
`?virtual=1&view=direction` or `?virtual=1&view=validation`.

Add `--blank-peers` to compare live and mixed Kannadi with three controls
that keep the wrapped Blank focal tracks fixed and use same-trial Blank,
mixed Blank, or mixed Kannadi peers. Every donor scene uses the same avatar
placements, arena, elapsed seconds, and nearest-peer rule. Movement comes
from the original tracks so a wrap cannot create apparent walking. Both
animals must be walking for a nearby observation to qualify. A donor change
can therefore change the eligible count.

The plot at `?virtual=1&view=blankcontrols` shows the full wrapped domain.
The report also gives the shared in-bounds sensitivity. Each paired contrast
weights the trials equally. Calibrate Kannadi and Blank same-trial excesses
and their difference with the same whole-run regroupings in both stages.
The mixed-donor comparison uses a paired sign test and reuses donor tracks
across trials. Its p-value is exploratory. Adjust the four tests together
within each domain. Trial rates and test results are saved to the private
output directory.

For multiple populations in the same catalog, replace `--run "$run_id"`
with `--all-runs`. The command uses only 16-rig runs with enough matched
Kannadi and Blank trials to use distinct donor trials for all rigs. Report
each run on its own because a run's trials reuse animals. Under `--publish`,
**Interaction stats → Wrapped peer controls** loads the run's plot data on
demand. It offers the six behavioral checks and mean nearest-avatar distance
in cm. Verify that the population view shows the original walking-agreement
test and that each VR's panel keeps its trial values separate.

Use `animal_contributions.py CATALOG --run RUN --output DIR` to check how
the walking-agreement result is distributed across animals. Repeat `--run`
for each population. The command keeps the original mixed assignments and
reports the Blank-corrected contrast within each animal's supported trials.
It checks the population estimate after omitting one focal at a time and
recomputes nearest peers after removing the three animals with the largest estimates
as both focals and peers. Treat the removals as sensitivity checks.

Use `pooled_walking_agreement.py CATALOG --output DIR` for violin and swarm
plots with one point per animal within its run and one point per run. Each
16-animal virtual group takes one rig from each of 16 distinct trials. The
command skips runs with fewer than 16 complete Kannadi–Blank pairs. For
each rig, sum its walking distance over the matched one-second samples in
each stage and use the lesser total. Exclude rigs below the run’s fifth
percentile of those totals or walking in less than 5% of screened seconds
in either stage. The exclusions apply to focal observations, with all peer
tracks still available in recorded and virtual groups. The command records
the focal screen, run-level tests and omitted runs in its output JSON.

## Make a portable replay ZIP

```sh
"$analysis_python" tools/kannadi_interactions/import_recording.py \
  "$recording_root" "$private_output/import" index.html \
  --since "$first_day" --minimum-run-seconds 600
"$analysis_python" tools/kannadi_interactions/interaction_validation.py \
  "$private_output/import/catalog.json" --all-runs --blank-peers --output "$private_output/analysis"
"$analysis_python" tools/kannadi_interactions/export_replay_bundle.py \
  --source "$private_output/import" --analysis "$private_output/analysis" \
  --swarm-stage "$private_output/swarm" --output "$private_output/matrex-replay.zip"
```

`$first_day` is an inclusive `YYYY-MM-DD` date. The run-duration filter uses
the first and last recorded pose times across the rigs. The ZIP contains
the sampled replay positions and headings, portable recorded swarm chunks,
and the per-run test results. For an unfinished packed swarm stream the
portable export uses complete checksummed blocks when available. All matched runs in **Wrapped peer controls**
compares one value per run and keeps per-run tests separate. Unzip the whole
folder and open `index.html`. Verify replay, swarm loading, metrics, and run
links from the extracted files with the browser offline.

For adjustable pooled figures, run `pooled_walking_agreement.py CATALOG
--output PLOTS` and `focal_control_export.py CATALOG --output COUNTS` before
exporting the bundle. Pass `--pooled-plots PLOTS --focal-analysis COUNTS` to
the exporter. Changing the distance percentile or minimum walking fraction
filters the focal counts before averaging. The optional walking-seconds filter
scores only focal displacements at or above 1 cm/s, including the interval
used by staying near the same peer. Peer selection and the 16 distinct donor
trials are fixed. The direction tests are recomputed from compact per-focal
permutation counts in the ZIP.

Use `inventory_recording_locations.py DRIVE --since YYYY-MM-DD --output FILE`
to audit a mounted drive before importing from multiple copies. It checks
hidden folders, loose pose logs, ZIP indexes, and small Linux link files.
The report preserves the locations and pose coverage of duplicate run IDs.

## Compare recorded and virtual Kannadi groups

```sh
"$analysis_python" tools/kannadi_interactions/virtual_kannadi.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" --publish
```

Use the analysis Python with NumPy, pandas and Matplotlib. The saved viewer
shows **Virtual Kannadi**, also available at `?virtual=1`. Every virtual set
has the same number of groups as the recorded run and uses every rig-trial
track exactly once. Within each group, all rigs and all source trials are
distinct. The full tracks are aligned by elapsed stimulus time at 1 Hz.
Keep the recorded arena geometry and exclude an animal's own copies. The
individual time-series view matches each rig-trial trace to the pointwise
median of its virtual groups. Full-trace means and medians summarize these
plotted traces using identical supported seconds within each pair. The
violins show individuals and all trial traces pooled. The CSVs contain the
one-second values and one summary per trace. **Paired by trial** first takes
the median of each virtual group trace and then takes their median for the
same focal. Its CSV includes the nearest-center comparison and the middle
95% of virtual distances per focal. The run overview includes group medians
and sensitivity checks from ten seconds onward and at times when every
input track is fresh. Keep the donor assignment CSV with the output.

Both trace-summary plots show a paired signed-rank statistic, computed after
taking the median of each animal's paired trial differences. Hold the virtual
reference traces fixed and calibrate the statistic on 1,999 separate whole-run
track reassignments. This retains repeated rig identities and the shared
neighbors in each virtual group. Use two-sided Monte Carlo p-values and Holm
adjust across the two trace summaries. Repeat after excluding the first ten
seconds as a sensitivity check. Check the effect in centimeters and the
share of animal-seconds within 5 cm, where the virtual share comes from intact
reassigned groups. This inference is conditional on the track-reassignment
baseline and the recorded run. [Signed-rank statistic](https://docs.scipy.org/doc/scipy/reference/generated/scipy.stats.wilcoxon.html) ·
[Monte Carlo permutation p-values](https://arxiv.org/abs/1603.05766)

## Place recorded Blank tracks among Kannadi peers

```sh
"$analysis_python" tools/kannadi_interactions/blank_with_kannadi.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" --publish
```

Pair the Blank and Kannadi focal tracks by trial and rig. In each comparison,
reuse the exact same 15 recorded Kannadi peer trajectories for both focal
paths. Compare actual Kannadi peers from that trial and mixed groups whose
15 peer tracks come from 15 distinct other trials. Align by elapsed stage
time and apply the recorded Kannadi wrap and copy offsets in both cases.
Check sensitivity at the seconds when the Blank focal was already in bounds.

The paired tests rank one trial-median effect per animal and jointly
reassign intact Kannadi peers for both focal paths. Compare the peer-group
effect within each focal condition and the difference between the two effects,
adjusting across all six mean and median tests. The counterfactual holds the
recorded peer paths fixed. The local **Blank projection replay** opens with
`?virtual=1&view=blankreplay` and lists the source trial for each peer.

## Map peer locations around walking transitions

```sh
"$analysis_python" tools/kannadi_interactions/egocentric_peers.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" --publish
```

The dashboard opens at `?virtual=1&view=ego`. Use the recorded yaw for the
focal axes and the archived geometry for all copies from other rigs. Average
mixed occupancy using the exact co-membership frequencies across the saved
seed's virtual sets. The rate is copies per spatial bin per 100 focal-seconds.
The main maps pair available focal positions and headings. The shared-domain
filter also requires the recorded Blank focal to be inside the arena.

By default, a start has two one-second intervals below 0.5 cm/s followed by
two at or above 1 cm/s. A stop reverses the pattern. Include only transitions
with tracking across the full −2 to +2 s heatmap window. Check a rightward
and a forward synthetic position, compare one mixed per-frame map with an
explicit average over donor sets, and check individual, lag, in-bounds and
difference filters in the viewer. Keep the event and summary CSVs private.

## Test front occupancy at walking starts and stops

```sh
"$analysis_python" tools/kannadi_interactions/stop_front_test.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" \
  --event start --body-length-cm 3.5 --publish
```

The paired plot opens at `?virtual=1&view=starttest`. Use `--event stop`
with a separate output directory for `?virtual=1&view=stoptest`. Both count
avatar copies within 10 cm ahead and average events by animal and trial at five
lags. Test the excess over mixed peers at 0 s, and subtract the corresponding
Blank excess within animal and trial. Drop trial pairs missing required events.
For the pooled tests, average available animals within each trial before
ranking trial differences. Calibrate all signed ranks with whole-run
reassignments that retain the original focal paths and event times. Adjust the
two pooled tests and the 32 individual tests in their own families. The CSV
also records a check of the increase from −2 and −1 s to the transition and an
in-bounds sensitivity analysis.

The three-body-length heatmap opens at `?virtual=1&view=startmap` or
`?virtual=1&view=stopmap`. It clips
both source coordinates and displayed pixels to a circle and uses the paired
Blank-corrected contrast. For the 25 November 13:16 recording, the metadata
lists life stage 5 and has no individual length measurements. The nominal
3.5 cm is the midpoint of the reported 3–4 cm range for crowded-reared
fifth-instar desert locusts. [Primary locomotion study](https://journals.plos.org/plosone/article?id=10.1371%2Fjournal.pone.0101636)

## Compare Blank, Swarm and Kannadi stages

```sh
"$analysis_python" tools/kannadi_interactions/compare_stages.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" --publish
```

Use the analysis Python with NumPy, pandas and Matplotlib. The saved viewer
shows **Compare stages**, also available at `?stages=1`. Each trial contributes
one complete stimulus block per stage. At each second, use the rig channels
with tracking in all three stages. Compute one-second movement in each
stage's recorded coordinates and project it onto that trial's configured
Swarm direction. Compute spacing from tracked centers with a shared shortest
periodic distance. The CSV includes a mean-speed check and spacing checks
with unwrapped coordinates and with shared in-arena animals.

Add `--marching` to compare time spent walking, agreement among walkers,
and signed speed in the programmed Swarm direction. The plot still uses one
dot per trial. Walking starts at 1 cm/s. Agreement averages the cosine
between distinct walking animals' directions, using the same seconds with
at least two walkers in each of the three stages. Its expected value is
zero for independent random directions. Leave out `--publish` to keep the
plot in the output directory.

## Compare nearby moving bodies

```sh
"$analysis_python" tools/kannadi_interactions/compare_visual_density.py \
  "$replay_catalog" --swarm-stage "$private_output/swarm" \
  --run "$run_id" --output "$private_output/visual-density"
```

Use the Swarm chunks from `portable_swarm.py`. Repeat `--run` to pool
complete runs. The plot counts bodies within 20 cm and ±60° of focal heading.
The CSV also counts within 10 and 30 cm and for all bearings. Count Kannadi
copies in their rendered positions and exclude the focal's own copies. A
moving source counts once even when several of its copies are in the sector.
Swarm uses recorded positions and periodic displacement to determine which
agents move at least 1 cm/s. Each observation matches the focal and elapsed
second across scenes, with complete Swarm frames and continuous Kannadi
tracking. Add `--focal-walking-only` to require the focal to be walking in
both scenes. The sector estimates geometric exposure using body centers.

## Compare nearest-neighbor distance

```sh
"$analysis_python" tools/kannadi_interactions/nearest_distances.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" --publish
```

Use the analysis Python with NumPy, pandas and Matplotlib. The saved viewer
shows **Neighbor distance**, also available at `?neighbors=1`. Both stages of
each trial use the same available rig channels each second. Take the nearest
peer avatar distance for each animal and the median across all available
animal-seconds. Repeat with recorded centers only and with the same rigs
inside the arena in both stages. The output CSV includes the three measures
and paired block numbers.

## Measure one-second avatar encounters

Use the analysis Python with NumPy, pandas and Matplotlib. Pass an imported
catalog or saved viewer beside its `recording-data/` directory and keep the
outputs private.

```sh
"$analysis_python" tools/kannadi_interactions/avatar_encounters.py \
  "$replay_catalog" --run "$run_id" --output "$private_output" --publish
```

The saved viewer displays **Avatar encounters**, also available at
`?encounters=1`. Omit `--publish` to write the report without changing the saved
viewer. Run again with `--radius 5` and a separate output directory for a tighter
neighborhood. The output includes raw encounter rows, directional focal–source
occupancy counts, trial-level summaries, and plots. The comparison pairs each
Kannadi stage with the recorded Blank stage of the same trial, using the same
coordinate wrapping, copy offsets and distance rules. The Blank projection is
a geometry baseline. Actual Blank behavior ran without that display or wrap.

Select the closest newly entered peer copy per focal per second, excluding
relative position jumps above 30 cm at entry. Count up to five consecutive
in-range samples of the same copy. Compare headings one
second apart with the bearing held fixed at entry. The heading eligibility
checks include prior focal movement and a 30°–150° initial angular error.
Check robustness in `shared-domain`, which uses the same in-bounds rigs in
both conditions at each sampled time, and `shifted-400ms`, which offsets the
one-second grid by 0.4 s. Compare the three selected replay examples at entry and
one second later, and confirm the exact focal, source and copy. A complete run
is the replication unit when interpreting results across collections.

## Earlier directed response screen at 5 Hz

Use the import Python with NumPy and pass a saved full-run replay catalog.
Keep results and exact source bookmarks in private storage.

```sh
"$analysis_python" tools/kannadi_interactions/peer_responses.py \
  "$replay_catalog" --run "$run_id" --output "$private_output"
```

This screen keeps the focal's time and trajectory fixed and substitutes peer
scenes from other trials of the same Kannadi stage. It compares three outcomes
against the nearest reconstructed avatar within 10 cm. These are signed yaw
turning toward the avatar, change in movement toward it, and agreement with
the source rig's earlier turn. The 0.6 s response window starts 0.2 s after
the cue. The screen keeps paused samples and rejects windows crossing a
tracking gap or implausible jump. It averages by focal VR and trial and
permutes whole scene labels within the authored step. Holm adjustment covers
the three metrics. Per-rig contrasts are descriptive. Keep each new
population run intact for replication.

Repeat with `--start-seconds 10 --edge-margin 5` to check stage onset and arena
seams. Add `--blank-control` to evaluate reconstructed, unshown avatar
bearings in the matched Blank stages. That control uses only positions
inside the Kannadi coordinate domain and retains the original Blank motion
geometry. Treat the two conditions' shuffle tests as separate comparisons.
The nearest reconstructed copy is a geometric proxy for exposure.

Publish the main Kannadi screen to the local dashboard with NumPy, pandas and
Matplotlib available in the analysis environment. Use the catalog beside the
saved viewer and its `recording-data/` directory.

```sh
"$analysis_python" tools/kannadi_interactions/peer_response_review.py \
  "$replay_catalog" "$private_output"
```

This writes `peer-response-review.png` and `peer-response-review.json` beside
the saved viewer. Use **Turning responses** or add `?turning=1` to its URL.
The plot shows trial-level violins and individual observations. Examples favor
large recorded turns and require the same nearest source and copy throughout,
fresh positions, and a small change in the bearing of that copy. Example links
include `run`, `block`, `t`, and the one-based `turn` index. Verify that **Before
turn** and **After turn** reproduce the recorded angle change for the same VR
and avatar copy.
