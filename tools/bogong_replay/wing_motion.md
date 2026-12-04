# Rebuild the Bogong wingbeat comparison

This teaching figure uses the acquisition-era moth mesh and vertex shader from revision `78c7ee0e`. The preparation command verifies the consumed configuration snapshots by SHA-256 and compares all swarm fields. The selected left and right columns share body length 3 cm, body diameter 1 cm, wing span 6 cm, nominal agent speed and all other swarm settings. The shader receives the archived 30 and 0 Hz frequencies and wing-opacity value. The model uses a common illustrative initial wing phase. A recorded 0 Hz agent has a fixed angle from its assigned phase, and flight through the scene continues at 0 Hz.

Set `visual`, `capture_project` and `unity` as in the [replay runbook](README.md), and select paired same-direction `flapping_case` and `static_case` keys. These keys refer to existing private reconstruction packets. The renderer imports the archived source into the disposable project under unique names. Use Python with NumPy and Pillow, and FFmpeg with H.264. On platforms without the default fonts, pass the desired STIX Two Text and Helvetica Neue font files to `finish`.

```sh
python tools/bogong_replay/wing_motion.py prepare \
  --visual "$visual" --project "$capture_project" \
  --flapping "$flapping_case" --static "$static_case"
"$unity" -batchmode -projectPath "$capture_project" \
  -executeMethod WingMotionCapture.Run \
  -wing-motion-job "$visual/cinema/work/wing-motion/job.json" \
  -logFile "$visual/cinema/work/wing-motion/unity.log"
python tools/bogong_replay/wing_motion.py finish --visual "$visual"
```

The shader sets the wing angle to `1.05 × sin(2π × (frequency × time + phase))` radians and deforms both wings about their roots. Fixed-body probes at three times verify that the flapping silhouettes change while the static silhouette stays pixel-identical. A separate one-wingbeat comparison measures forward displacement on both halves of the moving footage. `finish` publishes the silent MP4, PNG poster and JSON receipt only after these checks and H.264 frame verification pass.

The oblique orthographic projection and matte colors make the stimulus geometry visible. The wing animation is slowed 120×, and translation is independently slowed equally in both columns to stay inside the frame. The stated 150-agent, 4 m cube and 6.17 m/s mean speed belong to the acquisition conditions. The clip depicts selected individual render templates at an illustrative phase. [Original mesh](https://github.com/pvnkmrksk/matrexVR/blob/78c7ee0e/Assets/Scripts/Swarm/BogongMothMesh.cs) · [Original shader](https://github.com/pvnkmrksk/matrexVR/blob/78c7ee0e/Assets/Resources/Bogong/BatchedMoth.shader)
