# Configuration studio

MATREX VR (**v0.5.0**) provides an integrated UI Toolkit **Configuration Studio** (`ConfigWorkbench`) in `ControlScene` styled in a **Universal Refined Dark** palette for laboratory rigs and desktop setups alike. Every control is backed by the same lossless JSON document model (`ConfigWorkspace` / `ConfigDocument` / `LosslessJson`) used by raw JSON files and the [29-tool MCP server](ai-control.md). Zero runtime UI polling or form binding remains active once an experiment starts: `ConfigWorkbench` tears down its `UIDocument` and `PanelSettings` on Start so rendering frame pacing belongs strictly to the stimulus.

---

## Four-destination shell & progressive experiment hierarchy

Use the left rail (or `Alt+1` Run, `Alt+2` Experiment · Sequence Steps, `Alt+3` Experiment · Presets, `Alt+4` Recordings, `Alt+5` Rig Setup; `Ctrl/Cmd+S` to save, `Ctrl/Cmd+Shift+J` for raw JSON, `F1` for keyboard help, and `Escape` to close a dialog or return to Run) to move cleanly across the four operator destinations:

1. **Run:** Hardware-free demo launcher on unconfigured desktop profiles (`Night sky` / `Forest`, flying or walking), active sequence summary with total duration and step count, `Save swarm data` and `Save tracker video` switches, and per-animal session metadata (`AnimalID`, `speciesName`, sex, age, experimenter, custom topic fields, and one-click animal ID increment across `VR1`–`VR16`).
2. **Experiment** — organized as a **3-level progressive-reveal hierarchy** (`① Experiment Presets → ② Sequence Steps → ③ Step Details`):
   - **① Experiment Presets** (`ExperimentStarterCatalog`): Featured gallery of all [nine canonical publication modalities](experimental-modalities.md) plus a searchable catalog of 29 ready-made sequences and templates. Loading a preset updates `sequence.json` and advances directly to its sequence steps.
   - **② Sequence Steps** (`sequence.json → sequences[]`): Reorderable step cards with human-readable scene selector, effective duration, `gain`, `autoTrim`, `reloadScene`, contiguous shuffle `group`, `loop` / `loopStartIndex`, deterministic `randomSeedMode` / `randomSeed`, and `preExperimentScene` live animal-placement mode. Selecting **Edit Step Details →** drills into the active step's `.experiment.json`.
   - **③ Step Details**: Progressive, collapsible `SchemaSectionCard` sections with schema-key badges, live header summary chips, contextual `(?)` scientific tooltips (`WorkbenchTooltips` + `field-help.json`), and clean progressive disclosure (inactive asset modes or sky branches stay hidden rather than disabled):
     - **Optomotor Studio & Sweep Builder:** Reorderable grating accordion items (`waveform`, `rotationAxis`, `CW/CCW`, `speed`, `frequency`, `contrast`, `dutyCycle`, `color1`/`color2`, `duration`) with live **Temporal Frequency (Hz)** and **Spatial Period (°/cycle)** readouts plus an interactive **Parameter Sweep Builder** ([optomotor guide](optomotor.md)).
     - **Choice 2D Arena Map & Portable `.glb` / Blender Import:** Live top-down `Painter2D` arena plot of `(0,0)`, animal heading, and all *N* objects; progressive `Built-in` vs `Custom .glb` asset switcher; **Import Blender…** (background `.blend` → validated embedded `.glb` under `Config/Models/Imported/`) and **Save to library…** (`Config/Models/Library/`); `Polar` vs `Cartesian` coordinates, `targetSizeMeters`, `visualAngleDegrees`, `groundOnTerrain`, `enableCollider`, texture variants, and dynamic rule triggers (`DynamicChoice`).
     - **Populations, Rugosity, Skies & Heading:** Mode-filtered `Swarm` / `Kannadi` (`Mirror`) / `Mixed` population cards, dynamic `N × N` peer `visibilityMatrix` (`+ 16×16` toggle), inline `Rugosity` surface/preset cards (`1 unit = 1 cm` vs `1 m`), exclusive 4-tile Sky Picker (`Scene Default` | `Uniform Color` | `360° Photosphere` | `Milky Way Night Sky` with Earth site presets and 360° preview), `preStimulus`/`stimulus`/`postStimulus` phases, `headingReference` (`saveAs` / `headingReferenceId`) selectors, and full lossless **JSON** / **Effective JSON** inspection.
3. **Recordings:** Searchable local recording library with external folder browser, three focused detail views—**Summary & Animals**, formatted **Dataset Guide (`README.md`)**, and **Files & Manifest**—and one-click launch into read-only [Same-Build Replay](replay.md).
4. **Rig Setup:** 3-mode hardware switcher (**Desktop Demo**, **LED Panel Arena**, **Multi-Monitor / Single-Screen**), interactive `ViewportSetter` display pixel map & 3-/4-/6-face monitor calibration, `[VR1]–[VR16]` rig pill tabs with focused per-rig endpoint & `sphereDiameter` setup, tracker preflight/calibration detection (`Rekkefly` / `HejjéTrac`), and LED-safe operator overlay placement (`$.statusOverlay`, `$.frameOverlay`, `$.desktopControls`, `$.overheadCamera`).

---

## Lossless JSON parity and conflict safety

- **Authoritative `JToken` DOM:** Edits mutate a lossless Newtonsoft `JToken` tree rather than round-tripping through lossy C# structs. Unknown extension properties, key order, and exact untouched numeric lexemes (including 64-bit integers and high-precision decimals) are preserved byte-for-byte.
- **Omission vs `null` vs `false` vs `0`:** Viewing inherited schema defaults (`ConfigSchema.EffectiveValue`) never injects default keys into your JSON file. Turning off an optional override restores clean omission or explicit `null` according to the schema contract without exposing raw parser jargon.
- **32-step Undo/Redo & `.bak` conflict protection:** Every GUI or MCP replacement is one atomic undoable transaction; invalid edits roll back cleanly without polluting undo history. Saving writes atomically with a recoverable `.bak` backup and blocks overwriting external disk edits until explicitly resolved.

---

## Schema generation and extension

`Assets/Resources/ConfigurationUI/schemas.json` ships JSON Schema Draft 2020-12 definitions across `system`, `sequence`, `choice`, `swarm`, `kannadi`, `optomotor`, `rugosity`, and `dynamic-choice`, generated by `Assets/Editor/ConfigurationSchemaBuilder.cs` (and indexed into the [Full Schema Field Atlas](manual/generated/schema-index.md) by `tools/build_docs_site.py`).

When adding new parameters or modalities, follow [Custom experiments & agent harness](agents/custom-experiments.md), regenerate schemas via **Tools → Experiment setup → Regenerate JSON schemas**, and verify with `python3 tools/validate_extension_contracts.py` and `python3 tools/test_config_compatibility.py` ([historical UI validation](gui-stability-validation-results.json) · [responsive validation](responsive-gui-validation-20261030.json) · [0.3 dashboard provenance](images/dashboard-v0.3/provenance.json) · [ecosystem provenance](images/dashboard-ecosystem/provenance.json)).
