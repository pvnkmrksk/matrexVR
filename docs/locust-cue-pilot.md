# When does a walking neighbor become worth following?

## The one-hour pilot

Present two gregarious juvenile locust models to one focal animal. Both neighbors follow the same stop–go trajectory in their own lane. Each advances for three seconds, pauses for three seconds, and completes two leg cycles per six seconds. One moves its legs during travel. The other glides during travel and moves its legs during the pause. The difference is the timing of articulation relative to body translation. Texture, mesh, number of neighbors, total gait time, speed profile and path length are shared.

The test is a change of partner preference *during a presentation*. After the focal animal has seen both neighbors for 24 or 36 seconds, the gait schedules either exchange sides or continue. Both animations reach the same reference pose at that instant. The models stay present, the trajectories continue, and the focal animal keeps its heading. A locust that follows a previously preferred side and a locust that uses the current cue now make different predictions. An attraction rule using only position, speed and neighbor count predicts the same signed steering change on exchange and sham trials. The matched path is the trajectory of the body mount. The projected pixel centroid, leg visibility and instantaneous edge energy can vary with posture. A response to those signals is a competing explanation.

| Part | Trials per animal | Purpose |
| --- | ---: | --- |
| Settling | One 4-minute blank | Establish input continuity and spontaneous turning. |
| Exchange or sham | 24 | Three repeats of each combination of initial coupled side, exchange/hold and early/late event. |
| Positive reference | 4 | Textured, coupled neighbor versus an all-black neighbor with frozen legs on the same moving path. This compound contrast checks engagement under the new two-neighbor geometry. |
| Identical pair | 4 | Two textured, coupled neighbors. Assign nominal left/right reference labels in advance to check directional bias. |

Each of four quarters contains six main trials and one of each reference. Within each quarter the main trials balance event time, initial side and exchange/sham. Every trial lasts 60 s and has a 45 s blank afterwards, including the last trial. **240 + 32 × (60 + 45) = 3,600 scheduled seconds.** Record actual onset and end frames. Player startup, transitions and saving can add wall-clock time.

## Run in MATREX

From the checkout, build the preview into a fresh directory. Python 3.9+ and the project’s bundled locust source are required to build it. Generated files and recordings can stay under the ignored `.local/` directory.

```sh
python3 tools/build_locust_cue_pilot.py --out .local/locust-cue-preview --seed 1601
```

The output contains `config/sequenceConfig.json`, the distinct `config/Examples/LocustCues/*.json` scene configurations, one embedded `config/Models/LocustCues/locust-cues.glb`, and `trial_manifest.csv`. The default `system_config.json` is an uncalibrated preview with sixteen loopback HejjéTrac walking inputs and four 128 × 128 views per rig. For data collection, build a **new folder** with the correct walking apparatus preset copied from your own installation. Keep its tracker resources and relative file dependencies accessible under the same relative paths. For independent single-rig players, supply each apparatus’s one-rig preset and assign different orders. For the shared 16-rig player, supply the calibrated 16-rig preset as one file.

```sh
python3 tools/build_locust_cue_pilot.py --out .local/locust-cue-cohort02 --seed 1602 \
  --system "/absolute/path/to/calibrated/system_config.json"
```

Open the new profile with the project's desktop player. This example starts at setup on macOS. Use the same arguments with the MATREX executable on Windows or Linux.

```sh
"Preview/MATREX VR.app/Contents/MacOS/MATREX VR" -configure \
  --config-dir "$PWD/.local/locust-cue-cohort02/config" \
  --data-dir "$PWD/.local/locust-cue-cohort02/RunData"
```

Confirm the sequence title and total duration in the workbench, enter the animal IDs and their rig mapping, and start the sequence. Each real locust controls the yaw of its own view with unit walking gain. Translation feedback is off, so approaching a lane leaves it visible. No animal controls a displayed neighbor. The 16 rigs share the programmed stimulus clock and order. Randomize the assignment of animals to rigs on each date, preassign a different seed to each cohort and retain the generated manifest beside its recording. The same animal returning for a second hour retains its ID.

The stock `Choice` scene supplies the floor. The two lane centers are at world x = ±11 cm, z = 0. Eye height is 1 cm. Each target travels on a 4.77 cm radius circle at 2 cm/s during each moving interval. The two mounts differ by a proper 180° rotation, so the trajectories remain opposite and have equal distance from the central observer at every instant. Body viewing angle and distance vary during a circuit. The sky is gray, the light is overhead, and the stock floor has texture. There is one pose reset at the start of settling. Blanks, trial onsets and cue exchanges preserve the animal’s integrated yaw.

Before allocating a cohort, run an empty-rig pilot with the experiment's actual display settings. Inspect a moving and a stationary half-bout on both faces at animal-eye height, including the most distant part of the track. Verify the gregarious pattern, leg excursion and foot visibility on the physical pixels. Measure frame intervals on the populated player and check projected left/right area, contrast, edge motion and display timing. Use the archived clip clock and applied tracker samples to check event alignment. Record any missing input or occlusion. Size the recording disk from a timed sample saved with the actual number of rigs, tracker video setting and intended frame rate, including temporary space for finalization. A software preview cannot establish LED scanout or optical visibility to a locust.

## What to score

Fix the primary endpoint before looking at outcomes. On each rendered frame take the sine of the focal animal’s world yaw, with 0° along +z. Multiply by +1 if the *initially uncoupled* lane was on the right, or −1 if on the left. This gives +1 for heading directly toward that lane’s center, −1 toward its opposite, and 0 for an orthogonal heading. Use the same preassigned sign on exchange and sham trials. Include stationary animals with valid tracking. This endpoint measures orientation and can change when a stationary animal turns. Retain the ball translation signal for a separate measure of walking.

For each main trial, calculate the time-weighted average in the 12 seconds before the event and in seconds 6–18 after it. Their difference is the trial’s sustained change. Score seconds 0–6 separately because a handoff produces one unusually long moving-leg or still-leg bout. Within each animal, subtract the mean sham change from the mean exchange change for the same initial side and event time. Average the four matched contrasts with equal weight. A positive estimate means the animal oriented more toward the previously uncoupled side after actual reassignment than it did on the matched sham. A negative estimate and consistent control behavior would be evidence in the other direction.

Plot the animal-level estimates with individual points over a violin and show signed event-aligned traces separately for exchange and sham. Report counts for animals assigned, animals with usable contrasts, trials, missing tracker time, and walking/pausing. A frame or a bout is a repeated observation. One 16-animal hour estimates feasibility and within-animal variation. Shared order, date and display make the session a common exposure. Use independently ordered cohorts to estimate between-cohort variation and plan confirmatory sample size around a prespecified biologically meaningful effect. Estimate uncertainty by resampling cohorts and then animals, or with a hierarchical model that accounts for cohort and animal. Counterbalance rig and test day. Retain batches, instar, sex if known, rearing group, time of day and apparatus identity.

To score a finalized run, keep the manifest from its own cohort and provide a CSV of occupied rigs with the header `rig,animal`. Give each animal its laboratory ID. The output path must be outside the acquisition folder. Python’s standard library handles the archive and tables. The optional plots use Matplotlib.

```sh
python3 tools/score_locust_cue_pilot.py "/path/to/RunData/timestamp" \
  .local/locust-cue-cohort02/trial_manifest.csv \
  --subjects "/path/to/occupied-rigs.csv" --out .local/locust-cue-analysis02 --plot
```

The scorer aligns the recorded animation clocks from the world-state journal to each rig’s walking poses by presentation and frame. Defaults require 90% valid duration per window and break integration across missing frames, tracker changes and gaps longer than 250 ms. Raw ball path is an activity measure in tracker coordinates. Use animal-specific sphere calibration to convert it to physical distance. The output includes trial scores, one estimate per animal with all four matched strata, and one-second trajectories for exchange and sham. Unoccupied rigs must be omitted through the rig map. Use `--partial` for explicitly interrupted recordings.

A prespecified descriptive check asks whether an **already oriented animal** redirects. Mark a trial eligible if its pre-event mean signed heading was ≤ −0.5, toward the initially coupled lane. Count an observation as crossing to the other lane if its delayed mean reaches ≥ +0.5. Report crossings over eligible trials for exchange and sham, including the number with missing post-event coverage. The primary estimate still uses all eligible recording windows. This separates reorientation from delayed initial orientation and handles spontaneous reversals via the sham comparison.

Read the pattern of outcomes together.

| Pattern | Interpretation |
| --- | --- |
| The positive reference works, the two identical neighbors give little systematic side preference, and a delayed shift follows exchange in both directions | Animals updated orientation using the changed cue. This challenges a centroid-only account under this geometry. |
| Steering changes only during the first six seconds | An unexpectedly long or short bout, or a motion transient, could elicit the turn. |
| Initial choice favors the coupled gait, but exchange and sham subsequently agree | The cue can affect acquisition. Persistence, weak reweighting, or limited precision remain possible for the later period. |
| The contrast is near zero and controls work | The interval around the effect determines which sizes of updating this assay can exclude. |
| Controls fail, tracking drops or leg motion is unresolved | Repeat the stimulus and acquisition check before interpreting a null. A positive compound control alone does not establish visibility of small gait differences. |

## Three rounds of review

1. **Would inversion or backwards walking answer the question?** An inverted locust simultaneously moves its feet above its body, changes the outline against the floor and exposes different surfaces to light. A model facing backward during travel also changes which end the observer sees. The reviewer asked for a manipulation on the same forward-facing body with both conditions animated. That led to the stop–go coupling test.
2. **Could the animal simply choose at onset or follow whichever side flickered?** An exchange implemented by blanking and redrawing the pair would create a second onset. The agreed stimulus exchanges the timing of future gait cycles inside the same playing animation. A sham has the same pre-exposure and a matched clock time. A low-level detector could still exploit when edge energy is strongest or most visible.
3. **Could one change-detection turn look like ongoing assessment?** The handoff can extend one bout even with a seamless pose. The agreed primary window begins one full cycle later. Two event times, side reversal, identical trials, a compound positive control, raw motion checks and independent cohort orders bound the interpretation. A sustained response is evidence that the cue was sampled again. The experiment leaves open how often it was sampled and whether the locust recognized a conspecific.

## Which experiment earns the next cohort?

| Priority | Candidate | Critical comparison and what it resolves |
| --- | --- | --- |
| 1 | Leg–body timing with exchange | The built pilot tests whether a previously available cue is used again under matched centroid kinematics. |
| 2 | Intact point-light walker versus a spatial scramble | Track the same joints of the same gait. Render identical points with the same individual excursions and speed traces. Reassign their relative spatial origins in the scramble, recenter each frame and match the projected envelope, point count, brightness and visibility. Compare the coupling effect across intact and scrambled layouts. A configuration × coupling interaction would strengthen the case for sensitivity to articulated form. Check that the intact display is detectable against a blank, and use multiple scrambles. |
| 3 | Transfer to a new juvenile body and gait exemplar | Preserve each neighbor’s movement statistics and test whether the same preference persists for a held-out mesh, texture and walk cycle. A result confined to the trained-on display supports a narrower feature-based account. |
| 4 | A neighbor that responds versus a yoked replay | Make one virtual neighbor respond to a focal turn or pause. Play its recorded response to another animal with matched stimulus statistics and swap which option responds. This tests sensitivity to contingency after the perceptual comparison works. |
| 5 | Body heading versus direction of travel | Fully cross forward/backward body orientation with direction of translation, balance views and equalize the apparent speed. A single head-first/tail-first contrast leaves front/rear appearance confounded. |
| 6 | Upright versus upside down | Retain as a conspicuous configuration violation. Add matched silhouette and floor/contact controls if used. |
| Benchmark | Textured locust versus a single disk or elongated particle | Match count, centroid path, apparent area, mean luminance and contrast over the rendered path. Quantify residual edge differences. Attraction to the disk alone tests sufficiency in isolation. Simultaneous competition and reassignment test selection when another partner is available. |

Marching locust experiments already distinguish collective neighbor following from the response to wide-field moving dots. Controlled dot displays also show effects of number and moving edges. A disk is therefore an informative benchmark, and a stronger discrimination test preserves the local motion signals while varying how they form a body. [Sayin et al., Science, 2025](https://doi.org/10.1126/science.adq7832) · [Bleichman et al., PNAS Nexus, 2024](https://doi.org/10.1093/pnasnexus/pgae537)

The focal animal’s own pause state deserves separate analysis. A semi-closed-loop experiment found that locusts were more likely to join visual motion presented during their pauses. Here the manipulated timing belongs to the *virtual neighbor*. Pre-event focal walking state can identify when the focal animal was able to use that cue. Geometric choice studies give a precedent for analyzing the whole course of steering. [Bleichman et al., Proceedings B, 2024](https://pmc.ncbi.nlm.nih.gov/articles/PMC10878801/) · [Sridhar et al., PNAS, 2021](https://pmc.ncbi.nlm.nih.gov/articles/PMC8685676/)
