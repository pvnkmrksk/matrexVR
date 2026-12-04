# Kannadi replay quick guide

## Launch

Run this from the MATREX VR checkout:

```sh
./replay
```

It opens the dashboard at [127.0.0.1:8765](http://127.0.0.1:8765/) or reuses
the server already running there. Keep the terminal that started the server
open. Press **Ctrl+C** in that terminal to stop it. Use the localhost link in
your browser. The source file `recording_viewer.html` is the dashboard template.

## Find and play a recording

1. Open **Browse recordings** and pick the **Dataset**, **Date**, **Run**,
   **Trial**, and **Block / phase**. B01, B02 and so on count blocks within a
   run. Check the treatment and phase because trial order can vary.
2. Choose **Open block** for one block or **Open whole trial** for the full
   trial timeline. Press **Play** or drag the main scrubber. **Block time**
   scrubs only within the block on screen. Switch to **Trails → Whole trial**
   to see earlier tracks.
3. In **Replay**, click an animal to follow it and emphasize its track. When
   **Kannadi avatars** is checked, the selected animal’s copies are very faint
   and peer copies remain visible. Focusing also opens its recorded swarm when
   available. The avatar checkbox starts on. Drag or zoom
   to stop following while keeping the highlight. Click empty arena space
   to clear the highlight. **View options → Coordinates** remembers the last
   choice of periodic, unwrapped, or recorded positions. Use **16 focal
   views** for one animal’s neighborhood or **Pair detail** for a specific pair.
4. The replay draws tracked animals at their archived body length or a
   nominal 4 cm. Filled silhouettes are tracked animals and outlines are
   Kannadi avatars. Leg movement follows the recorded walking motion.

## Compare traces and trials

1. Open **Interaction stats**. Select a focal VR or **All eligible VRs**.
   Choose a metric such as **Nearest neighbor distance** or **Local movement
   order**, then set the **Neighbor target** and neighborhood extent.
2. For one block, choose **Blank · recorded trials** or **Same stage ·
   resampled other trials**. Agent metrics use recorded swarm stages or
   trials as references. Blank uses recorded peer centers.
3. Open **Movement filter** to keep moving focals, require moving tracked
   peers, or set a minimum moving-time percentage per VR. The default speed
   threshold is **0.5 cm/s**. The default includes all screened samples.
4. Choose a **Same stage** time-series scope to see multiple trials and
   use **Recorded band** for SD or a 95% confidence interval. Select a
   recorded comparison stage to run the permutation test on one median per
   trial. The trace, summaries, and distribution use the same settings.

## Compare recorded and virtual Kannadi groups

Open **Virtual Kannadi** on a dataset with a published comparison. Every
virtual group uses one track per rig, each from a distinct Kannadi trial.
**Individual time series** shows all trial traces for each animal. Green
lines are recorded distances. Each blue line fixes the same focal track
and takes the median across its virtual groups at each second. Use
**Full-trace medians** or **Full-trace means** to turn each plotted trace
into one point. The violins show the points per animal and pooled across
all animals and trials. Their paired test gives each animal one summary
across its trials and calculates p-values from whole virtual reassignments.
**Paired by trial** links individual points directly.

For a Blank projection, choose **Blank among Kannadi peers** in the same
menu. Each recorded Blank path is evaluated among the same Kannadi peers as
its matched Kannadi path. **Blank focal time series** shows all animals and
trials. **Blank projection replay** shows one matched pair side by side with
identical peers. The avatars in the Blank panel are reconstructed.

**Egocentric peer heatmaps** uses the focal animal's recorded heading as up.
Choose all animals or a single VR, then all seconds, walking starts, or
walking stops. For transitions, choose a second from −2 to +2. Use **Same
trial minus mixed** to highlight spatial differences and **Shared in-bounds
samples** to limit the comparison to seconds when the Blank focal was already
inside the Kannadi arena. The transition links open recorded examples.

**Paired front excess at stops** shows all 16 animals with paired trial tests
at the stop. **Stop heatmap within three body lengths** shows the pooled
Kannadi excess after subtracting the Blank projection's excess. The crop
uses the body length shown on the figure.

**Paired front excess at starts** and **Start heatmap within three body
lengths** show the same comparisons centered on walking onset.

**Nearby walking agreement** shows how often two nearby walking animals
moved in the same direction. **Six behavioral checks** includes that result,
proximity, continued proximity, and tests for starting, stopping, and turning.
**Walking agreement with Blank controls** compares live and mixed Kannadi
alongside the same wrapped Blank focal tracks with same-trial Blank, mixed
Blank, and mixed Kannadi peers. Dots show trial rates and the paired tests
appear below the distributions.

For interactive plots open **Interaction stats → Wrapped peer controls**.
Choose a population run and y-axis metric. **Population** gives one dot per
paired trial, pooling eligible seconds over its animals. **Individual animals**
gives each VR its own panel. Use **Arena samples** to compare all wrapped
positions with originally in-bounds Blank positions.

To publish the comparisons for all eligible 16-animal runs in an imported catalog:

```sh
python3 tools/kannadi_interactions/interaction_validation.py "$replay_catalog" \
  --all-runs --blank-peers --publish --output "$private_output"
```

Use the analysis Python with NumPy and Matplotlib. The command keeps outputs
for each run in a separate subdirectory and loads the comparison data only
when you open its stats view.

## Compare Blank, Swarm and Kannadi

Open **Compare stages** on a dataset with a published comparison. It shows
typical speed, movement in the programmed swarm direction, and distance to
the nearest tracked animal. Each dot is one stage from a paired trial.

## Review neighbor distance

Open **Neighbor distance** on a dataset with a published comparison. The
left plot uses each animal’s nearest peer avatar, including identical avatar
placements calculated from the recorded Blank tracks. The right plot uses
the nearest recorded center with the same arena wrapping. Each dot is one
trial’s median from one-second samples.

## Review avatar encounters

Open **Avatar encounters** on a dataset with a published encounter analysis.
Each point is a trial. The plots compare one-second changes in heading and
how long the two stayed close, using recorded Blank trajectories with the
same projected avatar geometry as the comparison. The Blank copies were unshown.

Open a replay example to jump to the focal VR, the source VR’s exact avatar
copy, and the start of an encounter. In **Pair detail**, the mint arrow shows
recorded heading, the amber marker locates the avatar, and the dashed line
shows its bearing at entry. Use **Before turn** and **After turn** to move
from entry to one second later. Times are relative to stimulus onset.

## Import your own recordings

```sh
./replay "/path/to/RunData"
```

Use a run folder or a parent folder of runs. The dashboard opens as soon as the
first run is ready and adds the rest in the background. Keep the source drive
mounted for uncached swarm frames. The **Import folder** button also accepts
folders and copies selected files locally. Reopen saved imports from **Dataset**.

[One-time import setup](README.md#import-a-recording-folder) ·
[Replay and analysis methods](README.md) ·
[Maintainer runbook](../../docs/agents/kannadi-replay.md)
