# Bogong acquisition lighting and forward-view movies

Use the private case catalog and capture packets from the [Bogong replay runbook](README.md). Keep packets, rendered frames, media and receipts in the ignored study directory. When the archived run belongs to a player package, `prepare_capture.py` reads lighting from that package's packed Unity scene. For loose ThumbDrive recordings, it requires a byte-identical rig CSV in a PartitionData player package before using that copy's scene. The capture receipt names the binary and records its SHA-256, the light values actually used, the clip planes and the color space.

## Render a forward-view excerpt

Use the same marked disposable Unity project and Python/FFmpeg environment as the replay atlas. Set `study`, `visual`, `unity`, and `capture_project` as in the main runbook. Use an existing case key or more than one from the private `cases.json`. `--seconds` overrides the catalog duration when corresponding excerpts should span equal recorded time.

```sh
python tools/bogong_replay/immersive.py prepare \
  --study "$study" --visual "$visual" --select "$control" "$stimulus" --seconds 6
cp tools/bogong_replay/BogongArchiveCapture.cs "$capture_project/Assets/Editor/"
"$unity" -batchmode -projectPath "$capture_project" \
  -executeMethod BogongArchiveCapture.Run \
  -bogong-jobs "$visual/work/cinema/capture-jobs.json" \
  -logFile "$visual/work/cinema/unity.log"
python tools/bogong_replay/immersive.py encode --visual "$visual"
```

The forward view keeps the center and 90° horizontal field of the front face and crops vertically to 16:9. Default playback is at quarter speed, 24 frames per second, in a 1920 × 1080 presentation raster. The `cinema` directory receives the silent MP4, full-resolution PNG poster and `cinema-media.json` with source and playback times.

## Update native atlas faces from existing packets

Annotate the existing job file when the earlier packets predate the packed-scene lighting receipt. Send frames to a fresh capture directory to keep the earlier images available for comparison. The following encoder step publishes the clips and poster PNGs in the existing atlas paths. Set `--captures` to the parent of the case frame subdirectories.

```sh
python tools/bogong_replay/lighting_serialized.py \
  --jobs "$visual/native-jobs-video.json" --out "$visual/work/packed-light-jobs.json" \
  --captures "$capture_directory"
"$unity" -batchmode -projectPath "$capture_project" \
  -executeMethod BogongArchiveCapture.Run \
  -bogong-jobs "$visual/work/packed-light-jobs.json" \
  -logFile "$visual/work/native-lighting.log"
python tools/bogong_replay/encode_native.py \
  --visual "$visual" --captures "$capture_directory" \
  --manifest "$visual/cinema/native-media-evidence.json"
```

Compare the receipt to the packed lighting data before repackaging embedded media. For a single acquisition scene, `lighting_serialized.py --level PATH` prints the decoded lighting and front-camera values. The supported binary layout is Unity 6000.3 version-22 standalone scene serialization without embedded type trees.

For a controlled older-versus-archived comparison, add `frameLimit` to probe the first frame and set `legacyLighting: true` to suppress the packed lighting override. `legacyCamera: true` independently reproduces the earlier clip settings. `lighting_evidence.py` summarizes the retained pilot frames and checks the archived sky PNG checksums.
