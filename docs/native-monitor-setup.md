# Native monitor calibration

This separate development branch adds one-time calibration for three screens around a triangular prism or four screens around a cuboid. Existing LED and single-view modes remain available. It does not change the primary polish checkout or the published downloads.

Open **Configure → Output → Monitors**, expand a rig and **Monitor calibration**. Choose the arrangement, then explicitly map Front, Left, Right and (for a cuboid) Back to output numbers. GUI display numbers start at 1; JSON indices start at 0. The unused Back row stays disabled in place in triangle mode and its calibration is retained.

Set each screen's resolution and landscape/portrait rotation in the OS first. **Use connected display** copies that Unity output's reported dimensions and expected orientation. Manual pixel entry permits planning before screens are connected. Save configuration persists the mappings in the ordinary reversible system JSON. Undo and existing JSON editing remain available. Switch back to LED mode to restore the calibrated LED order, geometry and tracker references.

![Monitor calibration editor](images/monitor-setup/calibration.png)

## Projection and routing

Each face fills one native output. Centered regular triangular geometry uses three 120-degree horizontal views; cuboid geometry uses four 90-degree horizontal views. Vertical field of view follows each saved output aspect ratio. The OS rotates portrait outputs; the application does not rotate OS screens. Physical screen dimensions, viewing position, bezels and non-regular arrangements need apparatus calibration; this setup is not an arbitrary off-axis projection solver.

Missing outputs and mismatched dimensions disable the affected view rather than redirecting it. Configure can save a planned mapping; Start checks the attached outputs. The runtime also rechecks monitor availability once per second. Output names are advisory: Unity's window-layout names do not provide a verified identity mapping to native camera output indices. Verify actual physical assignments after reconnecting or reordering displays. Matching dimensions alone cannot detect two identical screens being swapped.

The application window uses the primary output when selecting monitor mode. Keep that OS arrangement stable. Operator widgets reserve no space over a full monitor stimulus. A separate operator screen is recommended when every stimulus output is occupied; keyboard Stop/Tab controls remain available. Unity supports at most eight native outputs, including an operator output. It cannot deactivate an activated output during the process lifetime, so abandoned stimulus outputs are cleared during mode changes. These platform boundaries follow the [Unity 6.3 multi-display documentation](https://docs.unity.com/en-us/engine/6000.3/manual/cameras/multiple/multi-display).

Replay uses the archived Front calibration to reconstruct the animal view and aspect, without activating physical monitor outputs. Run evidence retains the system JSON alongside the existing experiment recording.

## Saved form

The additional per-rig field is additive; original LED values remain in the same rig:

```json
"monitorLayout": {
  "enabled": true,
  "shape": "triangle",
  "faces": [
    {"face":"F","targetDisplay":0,"width":1920,"height":1080,"orientation":"landscape"},
    {"face":"L","targetDisplay":1,"width":1920,"height":1080,"orientation":"landscape"},
    {"face":"R","targetDisplay":2,"width":1920,"height":1080,"orientation":"landscape"}
  ]
}
```

The apparatus marker's `presentation` is `monitors`. `monitorCount` includes the highest assigned output and any operator screen. Duplicate native outputs across rigs are invalid. General LED rig capacity remains unchanged; monitor configurations cannot exceed the eight-output platform limit.

## Validation

Unity 6000.3.16f1 compiled the full source. [80 actual camera checks](native-monitor-validation-results.json) cover three/four views, landscape/portrait, explicit routing, projection, repeated application without accumulated rotations, missing outputs, resolution mismatch, reconnect, JSON round trip and restoration of LED settings. The Editor-only simulated inventory is unavailable in players. Actual Camera.Render calls execute against an offscreen texture.

[13 actual UI Toolkit checks](native-monitor-ui-validation-results.json) cover shape selection, stable row geometry, disabled Back controls, portrait dimensions, Save, unchanged LED/extension data and Undo. A rendered 1600×1000 screen was inspected. Existing production helper regressions passed 58 apparatus and 13 display parsing checks.

These are software and simulated-display results. Physical three/four-monitor scanout, bezel/eye alignment, native pointer input, cross-platform player behavior, and stimulus timing are not validated here. The Editor emitted its existing SearchDatabase startup indexing exception separately from the passing monitor suites. No release has been published from this branch.

To reproduce, prepare an isolated project with `tools/build_local_desktop.py --prepare-only`, then run the Unity Editor entry points `NativeMonitorValidation.Run` and `MonitorSetupUiValidation.Run` against that marked copy, in sequence. Their reports land in `monitor-validation/` and `monitor-ui-validation/` inside that copy. The two helper scripts are `tools/test_apparatus_profile.py` and `tools/test_system_display_routing.py`. No test should run against an operator’s source configuration folder.

The separate local Mac preview is `.local/monitor-preview/MATREX Monitor Preview.app`; launch using `Open Monitor Preview.command` beside it. Its Config and RunData folders are isolated from the polish app. The native companion payload is copied unchanged from the existing validated 0.5.1 preview, then the outer app is ad-hoc signed and strictly verified. Monitor routing was tested in Unity with simulated displays; this standalone package was built and signature-checked, not physically exercised across several screens.
