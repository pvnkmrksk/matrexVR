# Kannadi interaction analysis

Use this workflow for multi-rig Kannadi recordings that include the per-rig pose
CSVs, advancing tracker receive sequences, phase names and archived configuration
files. It produces run and rig-pair comparisons across recording days and around
observed Swarm-to-Kannadi switches.

Start with the [operator guide](QUICKSTART.md) to find and replay a trial. The
[maintainer guide](../../docs/agents/kannadi-replay.md) maps the source, archive
build and validation steps.

## Launch the local replay

From the MATREX VR checkout, run:

```sh
./replay
```

The command opens the browser and prints the replay and atlas links. It uses
the existing November archive and replay cache under `.local/` when available.
Use `--no-open` to print the URLs
without opening a tab, or `--viewer` and `--atlas` to use another generated
dataset. To create those files from an archive, follow the
[archive scan](#include-build-archives-and-nested-run-folders) and
[recording viewer build](#recording-viewer). The replay and PDF use the same
loopback server. Stop it with Ctrl+C in the terminal that started it.

### Import a recording folder

Use the direct local import for large recordings or folders of dated runs:

```sh
./replay "/path/to/RunData"
```

This command discovers runs by their pose CSVs and opens the dashboard as soon
as it can replay the first run. The remaining runs appear without reloading
the dashboard or moving the replay cursor. It keeps original files read-only
and records their locations for on-demand swarm decoding. Keep the source available for
uncached frames. Repeat direct imports reuse sampled poses for unchanged CSVs
and read any new or changed files. Add `--with-atlas` for the clickable PDF, or `--import-only`
to prepare the dataset and exit. Use the same `--port` when you later open a
PDF created with `--import-only`.

Drag and drop and **Import folder** send selected files over loopback before
publishing completed runs. The app retains the raw `SimulatedLocustData` files
needed for on-demand swarm decoding and clears staged poses after conversion. The importer supports MATPOP01,
MATPOP02, CSV and CSV.GZ swarm streams. Both import paths save finished datasets
under `.local/kannadi-deeper/imports/`. Use **Dataset** to reopen them.
Include runs from the same experiment in one import for cross-run comparisons.
Recordings that lack freshness fields still show logged positions. Their
interaction metrics require samples with known tracker freshness.

For a fresh checkout, install the import dependencies once with Python 3.10+:

```sh
python3 -m venv .local/kannadi-deeper/import-venv
.local/kannadi-deeper/import-venv/bin/python -m pip install -r tools/kannadi_interactions/requirements-import.txt
./replay
```

In **Replay**, **Recorded swarm** draws faint dots where the
generated swarm log includes positions at the current replay time. The
stimulus controls are beside the plot. Click an animal to select its
recorded stream. Shared streams apply to all animals. **Fit swarm view**
centers and zooms to the swarm at the cursor. The recorded agents follow
the selected coordinate view independently of **Kannadi avatars**. The
recorded swarm option is unavailable for pose-only recordings.
For supported generated swarms with missing frames, **Config-only swarm
preview** draws an illustrative population in gold. The preview stays
separate from the recorded swarm and all statistics.
**Configured swarm heading** shows the archived mean direction and speed
for supported directional swarms. The arrow remains available when the
recorded swarm frames are missing. In the X/Z view, μ = 0° points along +Z
and μ = 90° points along +X.
When the manifest lists generated-swarm files and the local replay cache lacks
them, import the original run folder with those files. A seed and configuration
describe the stimulus setup and cannot recover the recorded frame positions
on their own.

### Pooled interaction statistics

**Interaction stats** shares one set of settings for individual, pooled, and
trial-level results. Pick the focal VR or pool the metric across eligible VRs.
For local order, the analysis calculates unit-vector polarization of a focal
and the eligible neighbors within the selected distance or cumulative Voronoi
rings. Heading order uses recorded yaw, whereas movement order uses screened
position changes. Recorded swarm X/Z positions support distances, counts and
the focal animal’s movement toward the nearest agent. The configured-heading
metrics use the selected stage’s archived heading, including as the comparison
heading when reviewing Blank.

Speed is the magnitude of the minimum-image change between adjacent screened
1 Hz positions, in cm/s. Jumps above 100 cm/s and unavailable adjacent poses
have no speed estimate. The movement cutoff defaults to 0.5 cm/s. Set a
sample-level filter for moving focals or for moving focals and tracked neighbors,
or a minimum fraction of speed-estimable samples that must be moving in each
VR’s block. The same filter applies to observed cases and references. Position
filters and movement-filtered series preserve unsupported seconds.

In the selected-block view, the **Reference** selector offers intact recorded
Blank groups, or intact or resampled matching trials. A recorded stage can also
be selected explicitly. Resampling matches treatment and phase, prefers the
same authored step when present, and gives each contributing VR a trajectory
from a distinct donor trial. The resampled reference uses 99 draws. The Blank
target is the recorded peer center. Agent distances require recorded swarm
positions. **Recorded band** shows SD across focal curves for a pooled block.
The reference ribbon shows the middle 95% of contributing reference values.

For a **Same stage** time series, multiple matching blocks within one trial are
averaged at each second. Choose a recorded comparison stage to see its mean and
reference band with the same analysis settings. The observed SD and the
pointwise 95% Student t interval use the recorded trial curves. Each dot in the
distribution is one trial’s median from its displayed time range, with a minimum
of five supported seconds. The displayed trace summaries use the supported
values of the selected line, including the same smoothing and filters.

The trial permutation test uses the two-sample Kolmogorov–Smirnov distance
between the distributions of trial medians. When trial IDs overlap, the test
uses matched trials and exchanges the two labels within each trial. Otherwise,
it shuffles labels across disjoint trial groups. It uses exact paired
assignments through ten pairs and 1,999 randomized permutations otherwise, with
a plus-one adjustment for the randomized p-value. Interpret the result under the
chosen exchangeability assumption, particularly if animals recur across trials.
P-values are exploratory across metrics and settings. The chart’s resampled
comparison groups stay separate from the recorded trial test.
[SciPy permutation test methods](https://docs.scipy.org/doc/scipy/reference/generated/scipy.stats.permutation_test.html).

## Copy and analyze

Run from the project root using a Python 3.10+ environment with NumPy, pandas,
PyArrow and Matplotlib. Use a fresh ignored work directory for each source
snapshot. Keep the source, local copy and plots private.

```sh
run_source='/path/to/MATREX VR RunData'
run_work='.local/kannadi-interactions'
run_python=python3

mkdir -p "$run_work/data" "$run_work/annotations"
rsync -rlt --partial --stats \
  --include='/*/' \
  --include='/*/*_Kannadi_VR[1-9] Kannadi_.csv' \
  --include='/*/*_Kannadi_VR1[0-6] Kannadi_.csv' \
  --include='/*/AnimalMetadata.json' --include='/*/FlyMetaData.json' \
  --exclude='*' "$run_source/" "$run_work/data/"

rsync -rlt --partial --stats \
  --include='/*/' --include='/*/sequenceConfig.json' \
  --include='/*/experiment_phases.jsonl' --include='/*/recording_manifest.json' \
  --include='/*/Configs/' --include='/*/Configs/Files/' \
  --include='/*/Configs/Files/**/' --include='/*/Configs/Files/**/*.json' \
  --include='/*/Configs/Files/*.json' \
  --exclude='*' "$run_source/" "$run_work/annotations/"

PYTHONDONTWRITEBYTECODE=1 "$run_python" tools/kannadi_interactions/extract.py \
  --data "$run_work/data" --cache "$run_work/cache" --source "$run_source"

PYTHONDONTWRITEBYTECODE=1 MPLCONFIGDIR="$run_work/mpl" OPENBLAS_NUM_THREADS=1 \
  "$run_python" tools/kannadi_interactions/analyze.py \
  --cache "$run_work/cache" --annotations "$run_work/annotations" \
  --output "$run_work/results"
```

The copy includes the per-rig pose CSVs and animal metadata. The annotations
supply configuration evidence for the exposures. Population positions, replay
streams and video are outside this workflow. The extractor verifies the selected
paths and byte sizes, skips short malformed records with counts in the audit,
and caches the pose columns at 5 Hz. Reuse the cache to check sensitivity by
passing `--speed-cm-s 1.0` and a different output directory to `analyze.py`.

## Measurements and controls

- A rig must have an advancing tracker receive sequence and applied tracking in
  the sampled bin. Kinematics use a centered 0.8 s displacement sampled at 1 Hz
  within each unchanged phase, trial and configuration. Heading, velocity,
  polarization and nearest-neighbor measures use rigs moving at least 0.5 cm/s.
  Speed and turning synchrony use standardized kinematics from tracked rigs,
  including pauses. The default 100 cm/s discontinuity screen masks velocity
  windows that span rapid jumps. A jump on three or more rigs in one 5 Hz
  sample masks all rigs within one second. The epoch audit records the
  masked rig-seconds and simultaneous-jump seconds.
- Each Swarm rig sees generated stimuli. Mirror uses peer-driven avatars. The
  analysis labels these exposures from the archived config and recorded CSV
  context. The nearest-neighbor calculation uses one tracked center per rig
  and minimum-image distances in periodic Mirror arenas. Distances describe
  tracked centers in model coordinates.
- The within-phase null independently circularly shifts each rig's complete
  trajectory, including its activity mask, by at least five seconds. The
  cross-trial control compares different rigs at the same time from phase
  onset using other epochs from the same day and archived configuration.
  It prefers different run folders where available. Nonstationary behavior
  and shared stimulus timing can affect the time-shift comparison.
- A matched switch compares symmetric windows of up to 60 s on both sides
  with a 2 s gap. It requires at least 10 usable seconds per outcome on each
  side. The switch curves also expose the available recordings with short
  lead-ins in the output table. The bootstrap resamples runs within sampled
  recording days and weights days equally in pooled summaries. Repeated
  trials within a run stay together. The plotted bands show pointwise
  surrogates. Bootstrap intervals, randomization p-values and false
  discovery rate adjusted q-values appear in the tables. The defaults use 199
  within-phase shifts, 49 cross-trial replacements and 2,000 day/run bootstrap
  replicates.
- A recorded condition change can move rig origins, alter arena geometry and
  remove the common generated stimulus. Interpret a change at the switch
  with those changes in view. Blank animal IDs prevent matching subjects
  across runs or identifying physical animal or hardware swaps.

## Outputs

| File | Contents |
| --- | --- |
| `input_audit.csv`, `epochs.csv` | CSV parsing, tracking coverage and condition assignment |
| `bootstrap_comparisons.csv` | Group estimates against null and matched-trial controls by day and pooled |
| `interaction_matrix.csv`, `interaction_matrix.png` | Every rig pair's cosine and motion synchrony by condition and paired switch |
| `timeline.csv`, `by_day.png` | Tracking coverage and 10 s metric trajectories in recorded order by day |
| `switch_timeline.csv`, `switch_aligned.png` | Time courses aligned to the recorded condition change |

## Attraction, independence and repulsion references

Use the same cache and configuration annotations.

```sh
PYTHONDONTWRITEBYTECODE=1 MPLCONFIGDIR="$run_work/mpl" OPENBLAS_NUM_THREADS=1 \
  "$run_python" tools/kannadi_interactions/radial_baselines.py \
  --cache "$run_work/cache" --annotations "$run_work/annotations" \
  --output "$run_work/radial"
```

The unit of analysis is a continuing one-second step by a freshly tracked rig.
Mirror targets use the nearest eligible avatar reconstructed from the archived
visibility rules, hex offsets and arena wrapping. The geometry is planar, so
screen clipping and occlusion remain unverified. Swarm targets use the nearest
tracked rig center as an unseen-peer control. Periodic cases require every
candidate focal step to fit inside the displayed arena and the avatar to remain
on the same side of each wrap seam during the step.

The three models hold observed starting positions, incoming movement direction,
stride length and the peer's recorded next position fixed. The independent
model adds turns drawn from the same rig and phase by circularly shifting the
sequence of eligible turns by at least five samples. Attraction and repulsion
add a correction toward or away from the starting target bearing. The
correction is 35% of the remaining angle and is capped at 30° per second.
These are illustrative one-step forecasts conditional on the observed
encounters. To try weaker steering, use `--gain 0.1 --max-steer-deg 10`; use
`--center-only` to check sensitivity to the avatar offsets. Each variant should
have its own output directory.

Approach cosine ranges from −1 for walking directly away to +1 for walking
directly toward the starting target. Gap closure measures how the distance
to the same moving avatar changes in the following second, with positive
values for closing. The directional response and gap closure can differ
when the peer also moves. Distributions resample runs and 10 s blocks within
runs. Each run has equal weight within a day and comparison. Plots by
experiment keep distinct archived settings and nominal Mirror lead-in lengths
separate. Groups require at least 30 focal rig-seconds. The plotting code
uses Matplotlib 3.10+.

| File | Contents |
| --- | --- |
| `approach_by_day.png`, `closing_by_day.png` | Observed and modeled mean distributions by day and mode |
| `mirror_by_experiment.png`, `mirror_closing_by_experiment.png`, `swarm_by_experiment.png` | Distributions by archived experiment setting within day |
| `mirror_by_distance.png` | Approach distributions in starting avatar distance bands |
| `directed_matrix.png`, `directed_pairs_by_experiment.csv`, `directed_pairs_by_day.csv` | Focal rig-to-peer estimates, model references and coverage |
| `baseline_summary.csv`, `bootstrap_distributions.csv`, `coverage.csv` | Model and observed intervals, bootstrap draws, config provenance and eligibility |

## Trial movement atlas

Use the same cache and local run copy in a Python environment that also has
ReportLab and Pillow.

```sh
PYTHONDONTWRITEBYTECODE=1 MPLCONFIGDIR="$run_work/mpl" OPENBLAS_NUM_THREADS=1 \
  "$run_python" tools/kannadi_interactions/trial_atlas.py \
  --cache "$run_work/cache" --annotations "$run_work/annotations" \
  --data "$run_work/data" --output "$run_work/atlas"
```

`kannadi_trial_atlas.pdf` contains a linked date index and one card per
recorded block. Each card overlays the rig paths in world coordinates
and shows a speed and turn time series for each of the 16 rig channels.
The speed display uses a centered 0.8 s window at 5 Hz. The movement
screen counts at least 1 s of fresh, screened samples at 0.5 cm/s or
more with at least 1 cm of travel, or at 10 degrees/s or more with at
least 15 degrees of turning. No clear movement requires at least one
rig with 2 s of assessable data and zero rigs meeting either movement
rule. Short blocks, limited tracking and absent fresh input have
separate markers. Marker counts describe the recording quality and
observed motion. Animal identity and the purpose of a run require
independent records.

`block_review_index.csv` lists the page, run, recorded trial and step,
condition, duration, motion flag, and IDs of moving and assessable rigs.
`folders_without_pose_csv.csv` lists dated run directories with no pose CSVs.

**B01, B02, …** count chronological atlas blocks within a run. A block
ends when the recorded trial, step, cumulative step, configuration, or
phase changes, or when there is a logging gap over five seconds. The
recorded **Trial** and **Step** labels are shown separately. A lead-in
and stimulus can have the same trial and step with different B numbers.

After building the [recording viewer](#recording-viewer), use the
[local atlas server](#clickable-pdf-atlas) to link the PDF panels to replay.
**Open block** and the plots open the exact block at its start.
**Open whole trial** starts at that same block with the trial-wide scrubber.

### Include build archives and nested run folders

`scan_archive.py` discovers dated run folders below an archive root, including
both `RunData` and `MATREX VR RunData` under build folders. It reads pose CSVs
from the mounted share and saves a compact local pose cache. Selected
configuration and build provenance files go to a local annotations folder.
Pose CSVs present both loose and in a matching ZIP are compared by size and
CRC-32 and plotted once. Use `--reuse-cache` to reuse the existing cache for a
previously processed main RunData folder.

```sh
archive_root='/path/to/MatrexVR04'
archive_work='.local/matrexvr04-review'
export PYTHONDONTWRITEBYTECODE=1 OPENBLAS_NUM_THREADS=1
export MPLCONFIGDIR="$archive_work/mpl"

"$run_python" tools/kannadi_interactions/scan_archive.py \
  --root "$archive_root" --output "$archive_work" --reuse-cache "$run_work/cache"

"$run_python" tools/kannadi_interactions/trial_atlas.py \
  --cache "$archive_work/cache" --annotations "$archive_work/annotations" \
  --run-inventory "$archive_work/run_inventory.csv" --output "$archive_work/atlas"

"$run_python" tools/kannadi_interactions/build_evidence.py \
  --root "$archive_root" --work "$archive_work"
```

The expanded atlas labels the build for each block. It uses the actual CSV
trial and step to recover the archived config, including Mixed shared-swarm
counts, extra avatar copies and walking-only flags. The run/build tables
separately record the sequence that was configured and the player identity
reported by the recording. Run `build_evidence.py --font /path/to/DejaVuSans.ttf`
with the same other arguments to add a contact sheet of saved thumbnails.

## Bounded Kannadi trial analysis

Use the multi-folder archive cache and run inventory. This stage uses NumPy,
pandas, Matplotlib and Plotly.

```sh
analysis_work='.local/kannadi-deeper/analysis'
"$run_python" tools/kannadi_interactions/bounded_trials.py \
  --archive "$archive_work" --output "$analysis_work"
"$run_python" tools/kannadi_interactions/avatar_followup.py \
  --archive "$archive_work" --analysis "$analysis_work"
"$run_python" tools/kannadi_interactions/bounded_explorer.py --analysis "$analysis_work"
"$run_python" tools/kannadi_interactions/plot_bounded_trials.py --analysis "$analysis_work"
```

By default the analysis covers the bounded shared-swarm Kannadi blocks from
16 November 2026 onward. It keeps short and untracked blocks in the coverage
table and only calculates swap baselines when the block has at least 30 s
of data and at least 20 s with two simultaneous walkers. Movement is estimated
from consecutive screened positions at 1 Hz with a 0.5 cm/s threshold.
The order parameter uses unit displacement directions. Nearest-neighbor
distance is measured from each walking focal rig to the nearest other
tracked center using the minimum-image distance. The directed measures use a
45-degree cone for approach or retreat. The swarm measure uses the archived
mean yaw `mu`, with 0 degrees pointing toward +Z in the Unity horizontal
plane. Zero-population blocks use the same angle as a reference direction.

The null independently rolls the walking and paused pose sequences of each
rig within the block. The same rigs remain tracked and walking at each second.
The two references permit shifts over the whole block or within 60 s portions.
The figures display pointwise 95% swap intervals. The trial CSV also gives
10 s block-bootstrap intervals for excess over the reference and q-values
across the primary trial measures within each date. The pair matrix is
descriptive and requires 20 s of pair overlap. Conditioning on activity
focuses these tests on synchrony and geometry given the recorded activity.

On 20 November the supplementary avatar estimates reconstruct eligible peer
positions from recorded rig centers and the configured copy offsets. The
walking-only reconstruction treats the measured walking mask as a visibility
proxy. Camera clipping, occlusion and individual generated-swarm positions
require separate rendering or population evidence. Swarm direction in the
explorer is the configured heading.

Open `kannadi_trial_explorer.html` in a browser. Its time cursor connects the
within-trial plots to the arena positions. The across-trial panel supports
the recorded run clock and block order. The analysis also writes
`trial_metrics.csv`, `within_trial_metrics.csv` and `trial_coverage.csv`.

The avatar follow-up defaults to 20 November (`--date YYYYMMDD`). It
selects blocks whose observed mean avatar gap falls below both lower
95% swap limits. For each walking focal rig at 1 Hz it records the
nearest eligible copy, the source cube and the shortest applicable
displacement on the arena. The same assignment and distance cutoff
(default 5 cm, adjustable with `--close-cm`) apply to every swap draw.
The pair tables report close seconds and direction within a 45-degree
cone of the avatar bearing, with direction fractions pooled over close
samples in each reference. These are exploratory comparisons of selected
blocks, pairs and windows. Keep the archived inputs and generated reports
under the ignored work directories.

The explorer's **Close-avatar blocks** menu opens the relevant block and a
10-second episode ranked by excess close time over both swap means. Filter
by cube pair or by closest approach across a periodic seam. The focal
view marks the source center and the nearest copy separately. The pinned
copy view follows one chosen image through time, including seconds when
another copy becomes nearer. `avatar_encounters_1s.csv` records each scored
sample. `close_avatar_pairs.csv` and `close_avatar_windows.csv` give the
block and 10-second comparisons.

## Static interaction overview

Use the multi-folder atlas and its archived pose cache to screen all Kannadi
blocks, including the earlier avatar-only runs.

```sh
overview_work='.local/kannadi-deeper/interaction-overview'
"$run_python" tools/kannadi_interactions/interaction_overview.py \
  --archive "$archive_work" --output "$overview_work"
"$run_python" tools/kannadi_interactions/plot_interaction_overview.py \
  --analysis "$overview_work"
```

`kannadi_interaction_overview.png` counts daily departures from the whole-block
and 60-second swap bands. The lower panel shows each block of the selected run
(`--run`, default `20261120_145547`). The CSV preserves per-block observed
values, limits and coverage. The NPZ holds the swap draws in CSV row order
for scored blocks, with metric columns `gap_cm`, `steering_pp` and `toward_pp`.

The steering score subtracts the fraction walking away from the fraction
walking toward the nearest eligible peer avatar, using 45-degree cones.
Positive values indicate a bias toward the avatar. A block gets a direction
label when the observed score falls past both pointwise swap limits on the
same side. Closest-copy selection, periodic treatment and walking gates apply
equally to recorded and swapped tracks. Counts are exploratory and camera
frustum, occlusion and actual screen visibility require separate evidence.

## Recording viewer

Build the recording-first dashboard from the cached archive. Add
`--source /path/to/pose-folders` for each locally available directory
containing original run folders.

```sh
viewer_work='.local/kannadi-deeper/recordings'
"$run_python" tools/kannadi_interactions/recording_viewer.py \
  --archive "$archive_work" --source .local/run-interaction/data \
  --output "$viewer_work/kannadi_recordings.html"
```

Open `kannadi_recordings.html` in a browser and keep its `recording-data`
folder beside it. The viewer reads each block's samples from that folder as
you open it. Open `kannadi_atlas_index.html` to filter by date, run, and trial
or search by run ID or block. Each row links to its exact replay block
and PDF atlas page. Both pages stay under the ignored work directory.

In **Browse recordings**, select a **Date**, **Run**, **Trial**, and
**Block / phase**. **Open block** starts at the selected recording.
**Open whole trial** starts at its first phase and keeps all phases of
that trial on one scrubber. Runs without pose CSVs remain listed with
their availability. Expand **Pose files for the selected run** for
locally available original per-rig CSVs and a separate export of all
cached trial samples at 5 Hz. The original CSV links require the local
source files. Atlas links use the run ID and block number in the replay
URL fragment, so a link opens the same block after a reload.

To add population frames from a remounted archive to the existing viewer,
rerun the build command with `--run-root "$archive_root"` and, for selected
runs only, repeat `--swarm-run RUN_ID`. The build reads the original pose
clock for synchronization when an older cache lacks its clock offset.

### Clickable PDF atlas

Start the [local replay](#launch-the-local-replay). For a different generated
viewer and multi-folder atlas, supply their paths:

```sh
python3 tools/kannadi_interactions/serve_recordings.py \
  --viewer "$viewer_work/kannadi_recordings.html" \
  --atlas "$archive_work/atlas/kannadi_trial_atlas.pdf" --no-open
```

In another terminal, pass the printed Replay URL to the atlas generator.
Open the printed Atlas URL in the browser when the build finishes.

```sh
"$run_python" tools/kannadi_interactions/trial_atlas.py \
  --cache "$archive_work/cache" --annotations "$archive_work/annotations" \
  --run-inventory "$archive_work/run_inventory.csv" --output "$archive_work/atlas" \
  --replay-url 'http://127.0.0.1:8765/kannadi-deeper/recordings/kannadi_recordings.html'
```

The server binds to loopback and serves the PDF, viewer, index, and cached
recording chunks. Regenerate the PDF links if you change the server port
or the replay URL. In a PDF reader that supports local file links, you can
also generate an offline atlas with `--replay "$viewer_work/kannadi_recordings.html"`.

### Replay controls

The default **Replay** view overlays all recorded cubes in one X/Z
plane. Use **View options → Timeline** to inspect **This block**, **This trial**,
or **Whole run**. The trial and run scrubbers mark each block's start.
Click a block label to jump there. The current block is highlighted, and
long lists of short blocks scroll horizontally. The separate **Block time**
slider counts from the start of the displayed block and stays within that
block, even when the main scrubber spans a trial or a run.

Choose **View options → Trails → Whole trial** to see every recorded cube's
path from trial start up to the cursor. Earlier blocks are faded, and avatar
copies use the current block's settings. Periodic trails use each block's
recorded boundary. A cross-block line requires matching geometry and adjacent
fresh samples within the movement limit. Tracking gaps remain breaks.

**Full screen** expands the arena and scrubber together. In an embedded
browser that disallows fullscreen, it fills the browser pane. **Hide controls**
clears the playback strip and view settings. Drag the arena to pan, scroll
over a point to zoom around it, or use **+**, **−** and **Fit view**. The
camera keeps its position across blocks in the same run with matching
arena geometry. Click an animal marker or its label to follow it. Its
recorded trail becomes brighter and its own avatar copies become very faint.
Other animals and their copies are slightly dimmed. The selected animal’s
recorded swarm stream opens when available. The VR buttons in **View
options** also select animals. Drag, zoom, or fit the arena to stop
following and keep the highlight. Click the animal again to resume, or
click empty arena space to clear the highlight. **Kannadi avatars** starts
checked and keeps its current setting when you focus or change blocks.

**Across arena edges** draws a rectangular periodic arena with faint
adjacent strips, where marks and trails continue through the seams.
**Unwrapped tracks** uses a continuous lift of each track starting at its
recorded starting position. **Recorded X/Z** shows the coordinates as
recorded, with breaks at coordinate jumps. The viewer remembers this
choice and uses recorded positions while a block has no tracked arena
boundary. Trails break at missing or discontinuous tracking samples.
During playback, positions interpolate between adjacent valid 5 Hz
samples. Scrubbing lands on a recorded sample.

Filled locust silhouettes are recorded animals. Outlined silhouettes are
Kannadi copies derived from the archived offsets and walking gate. The body
is drawn in arena centimeters, using the animal’s archived `BodyLengthCm`
in `AnimalMetadata.json` when supplied, then `trackedAnimalLengthCm` in the
experiment config, then a nominal 4 cm. The silhouette uses recorded yaw.
Its leg motion is illustrative and advances with recorded walking distance.
The replay includes animal
tracks from generated-swarm phases. The original population streams
are separate from the local pose cache, so the replay marks their
positions unavailable when only the cache is present. Periodic settings
for a generated-only swarm do not establish wrap for the tracked cubes.

In **Pair detail**, use **Change pair** to pick two
cubes and either a fixed copy or the nearest copy of that source. The arena
camera stays fixed within the current playback interval, with labels on
the recorded positions and on the reconstructed copy. The distance at the
cursor, the focal movement direction, and the change in distance over the
previous second update separately. The arena view, distance plot and sample
table follow the same 0.2 s cursor.
Download exports the selected pair's cached Unity X/Z, yaw and recording
time alongside the calculated copy gap and steering cosine. Original CSV
links appear in local-file mode when a copy matches the cached source size.
The dashboard distinguishes repeated tracker state and missing rows from
fresh measurements. Copy locations are reconstructed from archived offsets
and periodic geometry.

**Plot options** switches between distance and movement direction and adds
either swap reference. The optional swap view shows the selected pair at 1 Hz with the existing
movement screen. Each of 199 independent shifts preserves when each cube
was walking or paused. The central 95% of the draws is shaded, and the dashed
example lists the two sampled times used at the cursor. The default timeline
shows the recorded samples with the 5 Hz derived comparisons.

### Sixteen focal trajectories and neighborhood metrics

Open **16 focal views** for a per-cube view. Each panel draws the
focal trajectory in white and one color-coded trace per other cube.
It chooses the nearest eligible copy separately for each peer and each
sample. A square marks the recorded center when an eligible copy is
unavailable. The focal path is unwrapped at periodic seams, and peers
are placed relative to the focal position at each sample. History is
shown relative to the focal position at the cursor. **Focal heading up**
rotates this view by the recorded yaw at the cursor. The viewer breaks
trails at copy switches and gaps in fresh tracking.

Click a focal panel to enlarge the trajectory. The large panel has physical
zoom presets, and **Back to all 16** restores the grid. **Interaction stats
for VR…** opens the same [analysis controls](#pooled-interaction-statistics)
as the replay toolbar, with the selected VR as the focal. Live analysis uses
screened 1 Hz positions while playback uses the archived 5 Hz rows.

### Archive screen and clickable windows

Build the recording viewer once to generate the screened metric chunks.
Run the archive screen, then supply its output on the next viewer build.

```sh
screen_work='.local/kannadi-deeper/collective-screen'
node tools/kannadi_interactions/screen_collective.cjs \
  "$viewer_work/kannadi_recordings.html" "$screen_work"
"$run_python" tools/kannadi_interactions/recording_viewer.py \
  --archive "$archive_work" --source .local/run-interaction/data \
  --events "$screen_work/collective_events.json" \
  --output "$viewer_work/kannadi_recordings.html"
```

**Flagged windows** lists candidate departures and per-block coverage.
Clicking a window opens its midpoint and an enlarged focal trajectory.
The row shows the group-level screening estimates. The archived neighborhood plots below show the selected focal cube's time
series using the screen-era controls. The screen matches donor
trials by archived treatment, takes one channel per donor trial in an
assembly, and excludes the selected trial. It screens 30 s windows
using every third screened second and group means of nearest gap,
movement polarization within 20 cm, and yaw alignment within 20 cm.
The joint screen looks for closer gap and higher ordering together,
or farther gap and lower ordering together. A 40-draw fit standardizes
the three metrics. The remaining 79 draws calibrate maximum scores
across windows and directions within each block. Single-metric flags
have a separate within-block calibration. Use these flags for inspection.
The screen has no archive-wide adjustment or direct camera evidence.
CSV exports identify the window, focal cube, observed and reference
measurements, donor support, and coverage status.
