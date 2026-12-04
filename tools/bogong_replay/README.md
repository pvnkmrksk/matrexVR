# Bogong flight reconstruction

Open **Flight visualization** from the private study index for the narrated film, editable PowerPoint, acquisition lighting evidence and 20 treatment replays. The presentation follows ID261 through a sky control, a rightward swarm, the virtual course and five exposures. The population comparison and a conditional model follow.

## Rebuild the current presentation

Set `study` to the private Bogong study root, `runtime` to the bundled workspace dependencies, and `skill` to the installed presentations skill directory. The private root holds `Raw recordings`, the analysis under `results`, and the case packets under `Flight visualization/work`. For a new capture, follow the [packed-player lighting and forward-view procedure](lighting.md). Use `sky-matched` and `flap-right`, each for six seconds at source time 162 s. Older player packages have their own lighting settings. Render the [magnified wingbeat control](wing_motion.md) once for the design chapter.

The optional local narrator uses `kokoro-onnx==0.4.9`, `soundfile` and the public [Kokoro 1.0 ONNX and voice files](https://github.com/thewh1teagle/kokoro-onnx/releases/tag/model-files-v1.0). Place `kokoro-v1.0.onnx` and `voices-v1.0.bin` under `Flight visualization/cinema/work` and supply the Python environment with `--speech-python`. Narration is generated on-device. The scientific extractors and renderers use a separate Python environment with NumPy, pandas, Pillow and Matplotlib, and require FFmpeg and ffprobe on PATH. The only other downloaded assets are the two licensed CSIRO photographs, credited in the slide notes.

```sh
python tools/bogong_replay/story_build.py --study "$study" --runtime "$runtime" --skill "$skill"
```

Use `--stage data`, `film`, `deck` or `atlas` to repeat just one part. The data stage reads the individual records with `story_evidence.py` and model results with `story_model.py`, regenerates appendix inputs, and draws the recorded overhead and cue-weighting movies. The film and deck share the narrative and editable scene definitions. The deck stage renders the slides, embeds five local videos, verifies the package and replaces the study’s canonical PPTX. The atlas stage verifies the published case films, captions and slide count before updating its index. The earlier atlas sources are retained for the case-specific analytical views.

## Evidence

### Animated chronology and recorded paths

The study index and replay atlas link to **Animated experiment chronology and flight paths** in `Flight visualization/trajectory-study/`. The offline viewer offers a narrated film and a keyboard-operated slideshow. The PowerPoint embeds the movies. Its accompanying tables contain every phase of the focal animal, every qualifying paired exposure and one lateral endpoint per moth and condition.

```sh
python tools/bogong_replay/chronology_build.py --study "$study" --runtime "$runtime" --skill "$skill"
```

Use the scientific Python environment with pandas, NumPy, Pillow and PyArrow, the existing capture and report outputs, the local voice runtime described above, and ffmpeg on PATH. The `data` stage reads the original rig files from the mounted archive. The `film`, `deck` and `publish` stages can be rerun separately with `--stage`. The presentation uses logged virtual X/Z, each phase's origin, and the archived circular mean of the preceding sky phase. Repeats average within a moth before the cohort average. The supplementary tables distinguish phases, rig recordings and identified moths.

### Acquisition sources

- Rig yaw, position and timing come from the original rig CSV. The archived sky image is selected by the logged sky ID.
- For generated snapshots, the archived positions, velocities, boundary orientation and moving centre drive the periodic reconstruction. The implementation uses the same wrapping rule as `LocustMover.Advance`. Wing phases are illustrative because the historical stream did not log them.
- Full population logs supply the nearest recorded frame where available. Fixed-angular examples without a population log are configuration illustrations. The optional reconstruction from the field trajectory file covers the first 12 seconds of the observer-anchored playback.
- The archived ABCD player is x86-64 Linux, Unity 6000.3.25f1. The capture uses an isolated macOS Unity project with the Selwyn scene and Bogong mesh renderer. Its native-size output uses the recorded panel grid and is a reconstruction of virtual stimulus.
- The field-replay videos, animal-pose examples and synthetic configuration previews have separate labels. Selected turns describe individual bouts. Group figures and configuration results describe the study cohorts.

The archived rig files and asset tree are read-only inputs. Keep the case catalog, capture packets, raw extracts, clips and slide exports in an ignored study directory. The working tree does not need to be switched to another branch.

## Regenerate a case or the atlas

Set `study` to the private folder that holds `Raw recordings` and `results/experiment-report`. Set `visual` to a new output directory inside it. The private case catalog holds presentation IDs, named bouts, time windows and rendering modes. Put a copy in the output directory as `cases.json`. Use a Python environment with NumPy, pandas, Pillow and Matplotlib, and an FFmpeg build with H.264.

```sh
python tools/bogong_replay/batch.py --study "$study" --out "$visual" --cases "$visual/cases.json"
python tools/bogong_replay/batch.py --study "$study" --out "$visual" --cases "$visual/cases.json" --reuse-packets --video
```

Add `--select case-key` to rebuild one example. A single packet can also be generated with `prepare_capture.py --id PRESENTATION --start SECONDS --seconds SECONDS --study ROOT --out PACKET`. Use `evidence.py --study ROOT --id PRESENTATION` to trace a candidate back to its saved setup. Set `PYTHONDONTWRITEBYTECODE=1` to keep interpreter caches out of the tools directory.

For native capture, prepare a **separate marked Unity project** with the Selwyn scene and the current Bogong renderer. Copy the capture helper into that disposable project's `Assets/Editor`. Its command-line entry point reads only the batch packets and writes the PNG frames to the directories in the job file.

```sh
cp tools/bogong_replay/BogongArchiveCapture.cs "$capture_project/Assets/Editor/"
"$unity" -batchmode -projectPath "$capture_project" \
  -executeMethod BogongArchiveCapture.Run \
  -bogong-jobs "$visual/native-jobs-stills.json" \
  -logFile "$visual/work/native-capture.log"
python tools/bogong_replay/encode_native.py --visual "$visual"
```

Use `-bogong-packet` and `-bogong-output` in place of the batch file to isolate a Unity diagnostic. Native render completion is one `BOGONG_ARCHIVE_CAPTURE completed` line per case and the expected PNG frame count per job. Check that the input exhibit's rig metadata is resolved before calling its six-panel output native-size.

The source-figure command prepares the historical reference, panel crops and 38-configuration ledger used by the current presentation. Point `reference` to the experimenter’s four-panel figure. Then run the presentation build above.

```sh
python tools/bogong_replay/science_panels.py --study "$study" --visual "$visual" --reference "$reference"
```

All raw recordings, case extracts, study estimates, movies and presentation exports live in the ignored study folder. The CLI entry points and their source contain no acquired moth records.
