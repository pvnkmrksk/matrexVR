# Packaged world examples

Load these through **Load sequence → World examples**. The current apparatus and animal metadata are retained. Every example has a human-readable title, fixed seed 1, automatic startup off, and a single inspection block. World examples are editable copies of configurations, so changing one does not replace older recipes.

| Starter | Packaged scene | Ground and units |
| --- | --- | --- |
| Flat world · open base | Choice | Large flat textured grass/dirt plane; centimetres. A base for open/desert-style experiments, with no sand-artwork claim. |
| Forest floor | TerrainChoice_RoughLeft_SmoothRight | Authored mirrored forest floor and central runway. The eye starts 1.7 cm above the navigation surface. |
| Dense forest · grounded trees | Choice_Selwyn | Existing terrain plus 90 grounded stock trees at scale 1, 8 m spacing and an open corridor; metres. |
| Real-world terrain · Selwyn | Choice_Selwyn | Packaged terrain without extra objects; metres. |
| Optomotor · yaw drum | Optomotor | Procedural yaw drum, 30 seconds at 20 degrees/s and 50% contrast. |

Select **Load sequence** and choose **Terrain-following walk**, **Flat level walk**, **Level gaze over terrain** or **Terrain-following over flat ground** under Forest floor. Each experiment has four independent 30-second blocks in RR, RS, SR, SS order. R denotes rough and S denotes smooth, read left to right from the runway. The animal starts at its midpoint and faces between the two choice beacons. In Terrain-following over flat ground, the visible floor is level at the 1st percentile of the selected layout’s terrain heights. Contact, eye height and tilt follow the hidden terrain. Change a block’s experiment or layout using its layout button. Adjust eye height under **Motion → Terrain clearance**.

Run `python3 tools/build_forest_floor_presets.py --check` at the project root to verify the packaged recipes. Run the command without `--check` to regenerate the four sequences and sixteen row files.

The walking gain in the two metre-scale terrain examples is 0.01 to convert centimetre tracker displacement to metres. Autopilot is off, so the apparatus controls tracked/manual movement. These defaults are starting points, not hardware calibrations.

All five use scenes already included in the desktop build. There are no source-only scene dependencies. Kannadi remains the population/mirror example and can provide swarm or social paradigms; these world examples describe environmental geometry. Custom GLB objects, sky choices and the directional sun can be changed through the configuration editor.

`python3 tools/test_world_starters.py` checks catalog references, build-scene availability, object registration/scales and basic configuration contracts. It does not replace a native render or apparatus test.
