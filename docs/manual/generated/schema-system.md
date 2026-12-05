# System schema fields

This atlas lists **106 emitted property paths** from the current `system` runtime/UI schema. It is generated from the actual bundled JSON rather than a second handwritten parameter list.

The schema default is a serialized type default, not a guarantee that it overrides an authored scene/prefab or a field retained by an in-place controller. Production loaders also enforce cross-field rules. A UI slider is a convenience range, not a runtime clamp. See [parameter semantics](../../configuration-reference.md) and [the exact emitted schema](schema-source.json).

Every field has a deep link and is indexed by the manual search. Array items use `[]` in their path. Nested pre/stimulus/post fields are listed where the schema emits them; repeated names in different phases are distinct paths.

## targetDisplay group

### `targetDisplay`

Zero-based physical display for stimulus cameras. 0 is the primary monitor. The top-level setting overrides legacy per-rig values.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `0` |
| `maximum` | `2147483647` |

## targetFrameRate group

### `targetFrameRate`

Positive FPS, or -1 for uncapped. vSync overrides this value.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `60` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |
| UI soft slider range | `{"min":30,"max":240,"step":1}`; display/edit convenience, not an extra runtime constraint. |

UI `enabledWhen`: `{"property":"vSyncCount","oneOf":[0]}`. This governs the form, not removal of stored values.

## vSyncCount group

### `vSyncCount`

0 uses the software FPS cap (60 by default). 1 presents on every refresh, 2 on every second refresh, up to 4. On a 60 Hz display, 1 targets 60 FPS and 2 targets 30 FPS. With VSync enabled, the display interval takes precedence over the FPS cap.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `0` |
| `maximum` | `4` |

## stimulusResolution group

### `stimulusResolution`

Fullscreen render size for a monitor rig on MATREX display 1. Setup uses native size. Calibrated LED viewports keep their pixel layout, and secondary displays use their system resolution.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "mode": "1920x1080",
  "width": 1920,
  "height": 1080
}
```

</details>

### `stimulusResolution.mode`

Fullscreen stimulus render resolution mode on Display 1 (Native monitor size, fixed preset, or Custom pixel dimensions).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"1920x1080"` |
| `enum` | `["native","1280x720","1600x900","1920x1080","2560x1440","3840x2160","custom"]` |

### `stimulusResolution.width`

Fraction of display width/height.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1920` |
| UI unit label | px |
| `minimum` | `1` |
| `maximum` | `8192` |

UI `visibleWhen`: `{"property":"mode","oneOf":["custom"]}`. This governs the form, not removal of stored values.

### `stimulusResolution.height`

Vertical height in scene units (for cylindrical zones or polar object elevation).

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1080` |
| UI unit label | px |
| `minimum` | `1` |
| `maximum` | `8192` |

UI `visibleWhen`: `{"property":"mode","oneOf":["custom"]}`. This governs the form, not removal of stored values.

## saveSwarmData group

### `saveSwarmData`

Save virtual population agents every frame for analysis and replay. Switch off to measure rendering performance or run without swarm data. Animal tracking and behavior are still recorded.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

## saveTrackerVideo group

### `saveTrackerVideo`

Permit automatic camera video for this experiment. Individual tracker video settings still apply. Turning this off leaves tracking and VR data recording active.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

## configs group

### `configs`

Array of per-rig entries. Use one entry for every rig that should render.

| Contract | Emitted value |
| --- | --- |
| Type | `array` |
| Required by parent schema | Yes |
| Default | No default emitted at this path. |
| `minItems` | `1` |

## configs[] group

### `configs[].monitorLayout`

Calibrated multi-monitor prism or cuboid enclosure geometry mapping each physical monitor face to a stimulus camera.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `configs[].monitorLayout.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `configs[].monitorLayout.shape`

box or cylinder (capsule collider).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"cuboid"` |

### `configs[].monitorLayout.faces`

| Contract | Emitted value |
| --- | --- |
| Type | `array or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |

### `configs[].monitorLayout.faces[].face`

Stimulus camera direction assigned to this physical monitor face (Front, Right, Back, Left, Up, or Down).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"F"` |

### `configs[].monitorLayout.faces[].targetDisplay`

Zero-based physical display for stimulus cameras. 0 is the primary monitor. The top-level setting overrides legacy per-rig values.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `configs[].monitorLayout.faces[].width`

Fraction of display width/height.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1920` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `configs[].monitorLayout.faces[].height`

Vertical height in scene units (for cylindrical zones or polar object elevation).

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1080` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `configs[].monitorLayout.faces[].orientation`

Physical screen mounting rotation in degrees (Landscape 0°, Portrait 90°/270°, or Inverted 180°) for this monitor face.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"landscape"` |

### `configs[].monitorLayout.faces[].displayName`

Human-readable monitor label or OS display identifier recorded for this calibrated enclosure face.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].desktopPreview`

Desktop preview: render this rig’s front view across the native application window. Off keeps calibrated LED panel rectangles. Use apparatus setup for physical panel geometry.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `configs[].closedLoopMode`

Tracker backend: Hejjetrac (3) for HejjéTrac walking, Rekkefly (4) for flight, or Tirbala (2). Legacy FicTrac (0) and Kinefly (1) remain accepted without rewriting saved files. HejjéTrac and hejjetrak name aliases are also accepted. Native FT rows select sphere-radian walking interpretation; legacy JSON retains its gain behavior.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"FicTrac"` |
| `enum` | `["FicTrac","Kinefly","Tirbala","Hejjetrac","Rekkefly",0,1,2,3,4,"HejjéTrac","hejjetrak"]` |

### `configs[].manualControls`

Optional per-rig operator movement settings below. Omission preserves prefab tuning.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `configs[].manualControls.enabled`

Enable this feature. Its saved parameters remain in the JSON when disabled.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `configs[].manualControls.translateSpeed`

World units/s for full arrow-key/stick input: cm/s walking, m/s terrain.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `10.0` |
| UI unit label | scene units / s |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":100.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `configs[].manualControls.rotateSpeed`

Manual operator yaw rotation speed in degrees/s at full keyboard or gamepad input.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `50.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":0.0,"max":300.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `configs[].manualControls.maxTranslateSpeed`

World units/s cap for operator speed adjustment.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `100.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `configs[].manualControls.maxRotateSpeed`

Maximum manual yaw speed cap in degrees/s when adjusting operator movement speed.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `300.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `configs[].manualControls.allowVerticalTranslation`

Allow manual C / Z keyboard vertical motion during operator preview or calibration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `configs[].manualControls.allowPitchAndRoll`

Allow manual W / S pitch and Q / E roll during operator preview or calibration.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `configs[].sphereDiameter`

Walking ball diameter in centimetres. Hidden in wing-angle flight mode.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

UI `visibleWhen`: `{"property":"closedLoopMode","oneOf":["FicTrac","Hejjetrac","HejjéTrac","hejjetrak",0,3]}`. This governs the form, not removal of stored values.

### `configs[].ledPanelWidth`

Width of each stimulus camera viewport in pixels. For a 64 × 64 panel, use 64. Independent of the physical monitor resolution.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `configs[].ledPanelHeight`

Height of each stimulus camera viewport in pixels. For a 64 × 64 panel, use 64.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `128` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `configs[].startRow`

Zero-based LED panel row offset from the top-left of the output display (pixel Y = startRow × ledPanelHeight).

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `configs[].startCol`

Zero-based LED panel column offset from the top-left of the output display (pixel X = startCol × ledPanelWidth).

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `configs[].horizontal`

Pack rendered camera faces left-to-right across columns when true, or top-to-bottom down rows when false.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `configs[].zmqAddress`

Hostname or IP address of the tracking pose publisher (e.g. localhost or 127.0.0.1; omit tcp://).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"localhost"` |

### `configs[].zmqPort`

TCP port of the ZeroMQ tracking publisher for this rig (standard local ports: 9871–9874; each rig needs a unique port).

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `9872` |
| `minimum` | `1` |
| `maximum` | `65535` |

### `configs[].vrId`

Exact unique positive VR identifier, such as VR1 or VR10. Duplicate IDs are rejected; a rig is separate from its animal ID/species.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | Yes |
| Default | `"VR1"` |

### `configs[].speciesName`

Common or scientific name of the real animal controlling this rig. Saved with its AnimalID in run metadata.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].tracker`

Installed tracker app settings for a local rig. You can launch a tracker explicitly or enable launch with Start in Configure. The tracker stays open after MATREX closes. Save calibration before stopping the tracker or switching its input.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | `null` |
| `additionalProperties` | `true` |

### `configs[].tracker.executablePath`

Absolute installed native executable. On macOS choose Contents/MacOS inside the app. Nothing launches automatically.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].tracker.configFile`

Existing tracker calibration file. Relative paths resolve inside the MATREX config folder; MATREX never rewrites this file.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].tracker.device`

Optional Rekkefly device override. HejjéTrac source selection stays in its calibration config.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].tracker.headless`

Optional headless Rekkefly launch. HejjéTrac uses its native desktop window.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `configs[].tracker.strictCameraFallback`

Optional headless Rekkefly launch. HejjéTrac uses its native desktop window.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `configs[].tracker.saveVideo`

Save supported bundled tracker camera footage for replay; enabled when omitted. Explicit false disables it. Close an already open tracker normally before changing this option, then restart it. Footage remains pending until the independent recorder finishes saving.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `configs[].tracker.recordingControl`

Optional headless Rekkefly launch. HejjéTrac uses its native desktop window.

| Contract | Emitted value |
| --- | --- |
| Type | `string or integer` |
| Required by parent schema | No |
| Default | `"Experiment"` |
| `enum` | `["Experiment","Manual",0,1]` |

### `configs[].tracker.recordingDirectory`

Optional headless Rekkefly launch. HejjéTrac uses its native desktop window.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].tracker.recordingPrefix`

Optional headless Rekkefly launch. HejjéTrac uses its native desktop window.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].displayOrder`

Ordered camera allow-list. R=Right, B=Back, L=Left, F=Front, U=Up, D=Down. RBLF draws those four views in that order. Omitted letters disable their cameras; an empty order renders no stimulus cameras.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `""` |

### `configs[].targetDisplay`

An explicit rig display takes precedence. Omission inherits the top-level or command-line display; effective JSON preserves that inheritance.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

UI `readOnly`: `true`. This governs the form, not removal of stored values.

## telemetry group

### `telemetry`

Publish live experiment state and frame timing over a ZeroMQ PUB output. Independent of the incoming closed loop data. Enabled by default.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "enabled": true,
  "bindAddress": "127.0.0.1",
  "port": 9880,
  "rateHz": 20.0,
  "topic": "matrex.telemetry.v2",
  "contextIntervalSeconds": 2.0
}
```

</details>

### `telemetry.enabled`

Publish live state and frame timing. Default ON; this output is separate from the closed loop input.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `telemetry.bindAddress`

Local interface used by the telemetry publisher. 127.0.0.1 allows local subscribers; 0.0.0.0 allows network subscribers.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"127.0.0.1"` |

### `telemetry.port`

TCP port for telemetry output. Default 9880. Choose a free port, distinct from all closed loop input ports.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `9880` |
| `minimum` | `1` |
| `maximum` | `65535` |

### `telemetry.rateHz`

Maximum telemetry snapshots per second. Default 20 Hz; captured on the main thread and serialized/published on a worker.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `20.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |
| UI soft slider range | `{"min":1.0,"max":120.0,"step":1.0}`; display/edit convenience, not an extra runtime constraint. |

### `telemetry.topic`

ZeroMQ topic prefix for experiment telemetry. Default matrex.telemetry.v2.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"matrex.telemetry.v2"` |

### `telemetry.contextIntervalSeconds`

Compact session context heartbeat for late-joining dashboards. Topic matrex.telemetry.v2.context uses schema 1/kind matrex.context; normal frame snapshots retain schema 2.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `2` |
| UI unit label | seconds |
| `minimum` | `0.25` |
| `maximum` | `60` |

## statusOverlay group

### `statusOverlay`

Operator status panel showing flight state, run progress and diagnostics. Visible by default. Tab shows or hides it during the experiment.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "visible": true,
  "targetDisplay": 0,
  "automaticPlacement": true,
  "x": 12.0,
  "y": 12.0
}
```

</details>

### `statusOverlay.visible`

Show the operator status panel when the experiment starts. Default ON. Tab toggles it during the run.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `statusOverlay.targetDisplay`

Zero-based monitor for the operator status panel. Default 0 is the primary monitor; separate from stimulus camera output.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `statusOverlay.automaticPlacement`

Automatically place this operator overlay outside calibrated LED panel viewports so physical animal stimulus pixels are never covered.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `statusOverlay.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `12.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `statusOverlay.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `12.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## overheadCamera group

### `overheadCamera`

Operator overview in Swarm/Kannadi; independent of animal camera letter order.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "enabled": true,
  "targetDisplay": -1,
  "x": 0.58,
  "y": 0.02,
  "width": 0.4,
  "height": 0.4,
  "resolution": 512,
  "markerSizePixels": 14.0,
  "trailDurationSeconds": 60.0,
  "trailSampleInterval": 0.1,
  "trailWidthPixels": 1.5,
  "trailBreakDistance": 50.0
}
```

</details>

### `overheadCamera.enabled`

Render an operator top-down arena overview panel (independent of animal stimulus cameras).

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `overheadCamera.targetDisplay`

Zero-based monitor for the overview. -1 follows the stimulus display. Default -1.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `-1` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `overheadCamera.x`

Normalized left edge (0–1) of the operator overview viewport on its target display.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.58` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.y`

Normalized bottom edge (0–1) of the operator overview viewport on its target display.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.02` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.width`

Normalized width (0–1 fraction of display width) of the operator overview viewport.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.4` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.height`

Normalized height (0–1 fraction of display height) of the operator overview viewport.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.4` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.resolution`

Square render texture pixels; 512 is a practical starting point.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `512` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `overheadCamera.markerSizePixels`

Fixed screen-size arrow, visible while zooming out.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `14.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.trailDurationSeconds`

Fading history; use 30 for shorter trails.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `60.0` |
| UI unit label | seconds |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.trailSampleInterval`

Seconds between samples.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `0.1` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.trailWidthPixels`

Screen-space trail width.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `1.5` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `overheadCamera.trailBreakDistance`

World-unit jump that breaks a trail at reset/wrap.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `50.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## frameOverlay group

### `frameOverlay`

Compact frame-timing and synchronization diagnostic overlay for operator displays (never drawn over LED panel pixels).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "visible": true,
  "targetDisplay": 0,
  "automaticPlacement": true,
  "x": 12.0,
  "y": 12.0
}
```

</details>

### `frameOverlay.visible`

Show this feature. Hidden operator views skip rendering; the experiment’s independent logging/telemetry continues.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `frameOverlay.targetDisplay`

Zero-based physical display for stimulus cameras. 0 is the primary monitor. The top-level setting overrides legacy per-rig values.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `0` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `frameOverlay.automaticPlacement`

Automatically place this operator overlay outside calibrated LED panel viewports so physical animal stimulus pixels are never covered.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `frameOverlay.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `12.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `frameOverlay.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `12.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## desktopControls group

### `desktopControls`

On-screen desktop keyboard/mouse simulation HUD shown during hardware-free demo runs.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| `additionalProperties` | `true` |

<details><summary>Exact emitted default JSON</summary>

```json
{
  "visible": true,
  "targetDisplay": -1,
  "automaticPlacement": true,
  "x": 12.0,
  "y": 12.0
}
```

</details>

### `desktopControls.visible`

Show this feature. Hidden operator views skip rendering; the experiment’s independent logging/telemetry continues.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `desktopControls.targetDisplay`

Zero-based physical display for stimulus cameras. 0 is the primary monitor. The top-level setting overrides legacy per-rig values.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `-1` |
| `minimum` | `-2147483648` |
| `maximum` | `2147483647` |

### `desktopControls.automaticPlacement`

Automatically place this operator overlay outside calibrated LED panel viewports so physical animal stimulus pixels are never covered.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

### `desktopControls.x`

X component. Unity +X points right/east. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `12.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

### `desktopControls.y`

Y component. Unity +Y points up. Distances use scene units: metres on terrain, centimetres for walking.

| Contract | Emitted value |
| --- | --- |
| Type | `number` |
| Required by parent schema | No |
| Default | `12.0` |
| `minimum` | `-3.40282347e+38` |
| `maximum` | `3.40282347e+38` |

## apparatusConfiguration group

### `apparatusConfiguration`

Hardware and display profile marker saved by Apparatus setup (version=1, configured=true).

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `apparatusConfiguration.version`

Schema version of the saved apparatus configuration marker (currently 1).

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `1` |

### `apparatusConfiguration.configured`

True once the apparatus hardware, display presentation, and tracker ports have been explicitly configured for acquisition.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

### `apparatusConfiguration.presentation`

Active physical stimulus output mode: led (LED panel array), desktop (single-window preview), or monitors (calibrated 3- or 4-monitor enclosure).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"desktop"` |
| `enum` | `["led","desktop","monitors",null]` |

### `apparatusConfiguration.monitorCount`

Total number of connected display outputs covered by this apparatus profile, including any dedicated operator screen.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `1` |

### `apparatusConfiguration.launchInstalledTrackers`

Automatically launch configured local Rekkefly or HejjéTrac companion processes when starting or initializing tracking.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `false` |

## desktopQuickStart group

### `desktopQuickStart`

Hardware-free quick-start profile metadata managed by the demo launcher.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `desktopQuickStart.version`

Schema format version integer for configuration profile compatibility.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `1` |

### `desktopQuickStart.mode`

Legacy locomotion input preset for desktop demo mode (Flying or Walking).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"flying"` |

### `desktopQuickStart.scene`

Legacy default Unity world scene associated with this quick-start demo profile.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"night-sky"` |

### `desktopQuickStart.demo`

Legacy flag indicating a hardware-free desktop demo profile.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

## quickStart group

### `quickStart`

Hardware-free quick-start profile metadata managed by the demo launcher.

| Contract | Emitted value |
| --- | --- |
| Type | `object or null` |
| Required by parent schema | No |
| Default | No default emitted at this path. |
| `additionalProperties` | `true` |

### `quickStart.version`

Schema format version integer for configuration profile compatibility.

| Contract | Emitted value |
| --- | --- |
| Type | `integer` |
| Required by parent schema | No |
| Default | `1` |
| `minimum` | `1` |

### `quickStart.mode`

Locomotion input preset for desktop demo mode (Flying or Walking).

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"flying"` |

### `quickStart.scene`

Default Unity world scene associated with this quick-start demo profile.

| Contract | Emitted value |
| --- | --- |
| Type | `string or null` |
| Required by parent schema | No |
| Default | `"night-sky"` |

### `quickStart.demo`

Indicates that this system configuration is a hardware-free desktop demo profile rather than a physical acquisition rig.

| Contract | Emitted value |
| --- | --- |
| Type | `boolean` |
| Required by parent schema | No |
| Default | `true` |

## Source

[Bundled schema source](https://github.com/pvnkmrksk/matrexVR/blob/main/Assets/Resources/ConfigurationUI/schemas.json) · [Schema generator](https://github.com/pvnkmrksk/matrexVR/blob/main/Assets/Editor/ConfigurationSchemaBuilder.cs)
