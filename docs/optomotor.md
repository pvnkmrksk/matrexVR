# Optomotor stimuli & parameter sweeps

The `Optomotor` environment presents full-field 360° rotational motion cues around up to 16 independent tracked rigs (`VR1`–`VR16`) to measure optomotor stabilization, temporal- and spatial-frequency tuning, Michelson contrast sensitivity, directional asymmetries, and three-axis rotational reflexes (`Yaw`, `Pitch`, `Roll`).

---

## 1. Enclosure geometry and coordinate convention

- **Full-field 360° × 180° spherical enclosure:** `OptomotorSceneController` surrounds each rig with a closed 360° azimuthal × 180° elevation stimulus enclosure (`Optomotor/OptomotorGrating.shader`) so all six cube-map viewport faces (`D`, `R`, `B`, `L`, `F`, `U`) view a continuous, alias-free pattern without open top or bottom cylinder edges.
- **Autopilot safety interlock:** `OptomotorSceneController` automatically disables keyboard forward autopilot (`Keyboard.SetAutopilotMode(false)`) so stimulus angular velocity is owned strictly by the configured `stimuli[]` schedule and per-step closed-loop flags.
- **Three orthogonal rotation axes (`DrumRotator`):**
  - `"Yaw"` — rotation about world `+Y` (vertical axis; horizontal azimuthal drift). `clockwise: true` rotates `+Y` clockwise when viewed from above (`+ω`); `clockwise: false` rotates counter-clockwise (`−ω`).
  - `"Pitch"` — rotation about animal lateral axis `+X` (`Euler(0, 0, -90)` enclosure orientation; vertical pitch optic flow).
  - `"Roll"` — rotation about animal longitudinal axis `+Z` (`Euler(90, 0, 0)` enclosure orientation; roll optic flow).
- **Phase continuity across steps:** By default (`resetPhase: false`), transitioning to a `speed: 0` baseline pause holds the instantaneous grating phase `φ(t)` stationary rather than snapping grating edges back to `0°`. Set `resetPhase: true` on a stimulus step when an explicit phase reset at step onset is desired.

---

## 2. Exact psychophysical parameter quantification

Every parameter in `OptomotorStimulus` maps to an exact physical quantity at the animal's eye:

| JSON field | Symbol | Unit | Exact physical definition & formula |
| --- | --- | --- | --- |
| `frequency` | `f` | cycles / rev (`cpr`) | Number of complete spatial periods around 360°.<br>**Spatial wavelength:** `λ_θ = 360° / f`<br>**Angular spatial frequency:** `f_s = f / 360` cycles/deg (`cpd`) |
| `speed` | `|ω|` | deg / s (`°/s`) | Nonnegative angular speed of the enclosure.<br>**Signed velocity:** `ω_drum = +|ω|` (`clockwise: true`) or `−|ω|` (`clockwise: false`).<br>**Temporal frequency (open-loop):** `f_t = |ω| / λ_θ = (|ω| · f) / 360` Hz |
| `contrast` | `c` | dimensionless `[0, 1]` | **Michelson contrast** (`contrastCurve: "linear"`, default):<br>`I(θ, t) = I_mean · [1 + c · W(f · θ − φ(t))]`, where `I_mean = 0.5 · (C_1 + C_2)` and `c = (I_max − I_min) / (I_max + I_min)`.<br>*(Optional `"legacy"` curve retains the pre-0.5 algebraic sigmoid for historical replication.)* |
| `waveform` | `W` | enum | `"Sine"` (`sin(2πu)`), `"Square"` (hard duty-cycle grating), `"Sawtooth"` (linear directional ramp), `"Checkerboard"` (2D azimuth × elevation checks), or `"RandomDots"` (coherent rigid-sphere dot field). |
| `dutyCycle` | `d` | fraction `[0, 1]` | Light-phase fraction of each spatial period for `"Square"` gratings (or when `contrast >= 0.99` in legacy mode): `W = +1` for `(u · f) mod 1 < d`, else `−1`.<br>**Single vertical bar recipe:** `frequency = 1`, `waveform: "Square"`, `dutyCycle = Δθ / 360°` produces a single bar of angular width `Δθ°`. |
| `color1`, `color2` | `C_1, C_2` | Hex RGB (`#RRGGBB`) | Trough (`C_1`, default `#000000`) and peak (`C_2`, default `#FFFFFF`) chromatic endpoints interpolated in linear contrast space. Use narrow-band hex values (e.g. `#000000` / `#00FF00` or `#0000FF`) for single-channel LED panels. |
| `duration` | `T` | seconds (`> 0`) | Exact step hold time before advancing to the next entry in `stimuli[]`. |
| `closedLoopOrientation` | — | boolean | `false`: open-loop retinal velocity equals `ω_drum` (classic tethered torque/wingbeat/walking optomotor assay).<br>`true`: animal yaw velocity `ω_animal` counter-rotates the rig inside the drifting world; **retinal slip** is `ω_slip = ω_drum − ω_animal`. |
| `closedLoopPosition` | — | boolean | `false` keeps the animal centered at the sphere origin `(0, 0, 0)` so angular spatial frequency `f_s` stays spatially uniform across all azimuths. |

### Worked tuning reference table

| `frequency` (`f`, cpr) | Spatial period `λ_θ` (°/cycle) | Spatial freq `f_s` (cpd) | `speed` (`|ω|`, °/s) | Temporal freq `f_t` (Hz) | Typical insect assay regime |
| ---: | ---: | ---: | ---: | ---: | --- |
| `4` | `90.0°` | `0.0111` | `36.0` | `0.40 Hz` | Wide-field coarse grating |
| `8` | `45.0°` | `0.0222` | `60.0` | `1.33 Hz` | Standard walking optomotor peak (*Drosophila* / locust / ant) |
| `16` | `22.5°` | `0.0444` | `36.0` | `1.60 Hz` | Intermediate acuity / tethered flight stabilization |
| `16` | `22.5°` | `0.0444` | `144.0` | `6.40 Hz` | Fast temporal frequency flight regime (hawkmoth / Bogong / bee) |
| `32` | `11.25°` | `0.0889` | `72.0` | `6.40 Hz` | Fine spatial acuity limit test (verify LED pixel Nyquist ≥ 2 px/half-cycle) |

> **LED Nyquist reminder:** If a rig's horizontal ring spans `N_px` pixels over 360° (for example, `4 × 128 = 512 px` → `0.703°/px`), the physical display Nyquist limit is `f_max = N_px / 2 = 256 cpr` (`λ_min = 1.41°`). Keep `λ_θ >= 4 × pixel pitch` for smooth sinusoidal luminance profiles.

---

## 3. Canonical parameter sweep designs

MATREX VR ships ready-to-run parameter sweep configurations under `Assets/StreamingAssets/Examples/Optomotor/` (and a live **Optomotor Parameter Sweep Builder** inside the `Stimulus Studio` GUI):

1. **Temporal / Angular Speed Sweep (`Examples/Optomotor/temporal-frequency-sweep.example.json` & `frequency-speed-sweep.example.json`):**
   - Holds spatial frequency constant (`f = 16 cpr`, `λ_θ = 22.5°`) while sweeping `|ω| = 36 · 2^k deg/s` for `k ∈ {−3, −2, −1, 0, 1, 2, 3}` (`4.5, 9, 18, 36, 72, 144, 288 °/s`, spanning `f_t = 0.2–12.8 Hz`).
   - Each speed is presented in counterbalanced **CW → stationary pause (`speed: 0`) → CCW → stationary pause** blocks so optomotor turning/wing-stroke syndirectionality and post-stimulus motion aftereffects are cleanly separated.
2. **Spatial Frequency Sweep (`Examples/Optomotor/spatial-frequency-sweep.example.json`):**
   - Holds angular velocity constant (`|ω| = 36 °/s`) while sweeping `f = 16 · 2^k cpr` for `k ∈ {−3 … 3}` (`2, 4, 8, 16, 32, 64, 128 cpr`, spanning `λ_θ = 180° → 2.8125°`) with counterbalanced CW/CCW pairs and inter-trial stationary baselines.
3. **Michelson Contrast Sensitivity Sweep (`Examples/Optomotor/contrast-sensitivity-sweep.example.json`):**
   - Holds optimal `f` and `|ω|` fixed (`waveform: "Sine"`, `contrastCurve: "linear"`) while stepping Michelson contrast `c ∈ {0.02, 0.05, 0.10, 0.20, 0.40, 0.80, 1.00}` in both CW and CCW directions around a constant mean luminance `I_mean`.
4. **Waveforms & Three-Axis Rotational Sweeps (`Examples/Optomotor/waveforms-and-3d-axes.example.json`, `Examples/Sequences/optomotor-axes.example.json`, `yaw.example.json`, `pitch.example.json`, `roll.example.json`, `phased-static-motion-static.example.json`):**
   - Tests `Sine`, `Square`, `Sawtooth`, `Checkerboard`, and `RandomDots` waveforms plus `Yaw` (`+Y`), `Pitch` (`Euler(0, 0, -90)` → `+X`), and `Roll` (`Euler(90, 0, 0)` → `+Z`) rotational optic flow without scene reloads.

### Copyable sweep configuration example

```json
{
  "title": "Optomotor · Log2 Temporal/Speed Sweep (CW/Pause/CCW)",
  "comments": "Fixed f=16 cpr (lambda=22.5 deg), linear Michelson contrast c=1.0, counterbalanced CW/CCW with stationary baseline holds.",
  "loop": false,
  "resetPositionOnStart": true,
  "resetRotationOnStart": true,
  "stimuli": [
    {
      "duration": 10.0,
      "waveform": "Sine",
      "contrastCurve": "linear",
      "frequency": 16.0,
      "contrast": 1.0,
      "dutyCycle": 0.5,
      "speed": 18.0,
      "clockwise": true,
      "rotationAxis": "Yaw",
      "resetPhase": false,
      "color1": "#000000",
      "color2": "#FFFFFF",
      "closedLoopOrientation": false,
      "closedLoopPosition": false
    },
    {
      "duration": 5.0,
      "waveform": "Sine",
      "contrastCurve": "linear",
      "frequency": 16.0,
      "contrast": 1.0,
      "dutyCycle": 0.5,
      "speed": 0.0,
      "clockwise": true,
      "rotationAxis": "Yaw",
      "resetPhase": false,
      "color1": "#000000",
      "color2": "#FFFFFF",
      "closedLoopOrientation": false,
      "closedLoopPosition": false
    },
    {
      "duration": 10.0,
      "waveform": "Sine",
      "contrastCurve": "linear",
      "frequency": 16.0,
      "contrast": 1.0,
      "dutyCycle": 0.5,
      "speed": 18.0,
      "clockwise": false,
      "rotationAxis": "Yaw",
      "resetPhase": false,
      "color1": "#000000",
      "color2": "#FFFFFF",
      "closedLoopOrientation": false,
      "closedLoopPosition": false
    }
  ]
}
```

Reference this file from any sequence block with `"sceneName": "Optomotor"` and `"duration"` equal to the total sweep duration (`sum(stimulus.duration)`).

---

## 4. Recorded data columns and optomotor response quantification

`OptomotorDataLogger` writes stimulus state alongside per-frame rig kinematics, and `DatasetReadmeGenerator` documents the exact columns inside every finalized `<run>/README.md`:

- **Stimulus CSV (`*_Optomotor_*.csv`) & `world_state.jsonl`:**
  - `StimulusIndex`, `Waveform`, `Frequency` (`f`, cpr), `SpatialWavelengthDeg` (`λ_θ`), `SpatialFrequencyCpd` (`f_s`), `Contrast` (`c`), `DutyCycle` (`d`), `Speed` (`|ω|`, °/s), `ClockwiseRotation`, `RotationAxis`, `DrumAngleDeg` (`φ`), `DrumVelocityDegPerSec` (`ω_drum`), `TemporalFrequencyHz` (`f_t`), `ClosedLoopOrientation`, `ClosedLoopPosition`.
- **Animal Rig CSV (`*_<VR>_.csv`):**
  - `monotonicTime`, `unityFrame`, `presentationId`, `GameObjectRotY` (cumulative virtual heading, deg), `yawOutputDegPerSecond` (flight turning rate, deg/s), `SensRot*` / `SensPos*` (raw tracker ball or wing-stroke measurements), and `RetinalSlipDegPerSec` (`ω_drum − ω_animal` when closed-loop orientation is active).
- **Standard syndirectional optomotor gain:**
  `Gain(f, ω, c) = (mean_rate_CW − mean_rate_CCW) / (2 · |ω_drum|)`
  Comparing CW minus CCW turning rates cancels static animal handedness/trim bias while isolating visual motion response across your swept `(f, ω, c)` grid.
