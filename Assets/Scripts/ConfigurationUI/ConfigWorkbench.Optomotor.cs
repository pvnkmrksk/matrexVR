using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    /// <summary>Pure psychophysical &amp; sweep calculations for Optomotor stimuli (host-testable without Unity runtime).</summary>
    public static class OptomotorStudioMath
    {
        public static readonly string[] WaveformChoices = { "Auto (classic)", "Sine", "Square", "Sawtooth", "Checkerboard", "RandomDots" };
        public static readonly string[] AxisChoices = { "Yaw", "Pitch", "Roll" };

        public static double SpatialWavelengthDeg(double cyclesPerRev) =>
            cyclesPerRev > 0 && !double.IsInfinity(cyclesPerRev) && !double.IsNaN(cyclesPerRev) ? 360.0 / cyclesPerRev : 0.0;

        public static double SpatialFrequencyCpd(double cyclesPerRev) =>
            cyclesPerRev > 0 && !double.IsInfinity(cyclesPerRev) && !double.IsNaN(cyclesPerRev) ? cyclesPerRev / 360.0 : 0.0;

        public static double TemporalFrequencyHz(double speedDegPerSec, double cyclesPerRev) =>
            cyclesPerRev > 0 && !double.IsInfinity(speedDegPerSec) && !double.IsNaN(speedDegPerSec)
                ? Math.Abs(speedDegPerSec) * cyclesPerRev / 360.0 : 0.0;

        public static string SelectedWaveformOption(JObject stim)
        {
            string raw = stim?["waveform"]?.ToString()?.Trim();
            if (string.IsNullOrEmpty(raw)) return WaveformChoices[0];
            foreach (string choice in WaveformChoices.Skip(1))
                if (string.Equals(raw, choice, StringComparison.OrdinalIgnoreCase)) return choice;
            return raw;
        }

        public static double[] SampleSweepValues(bool logScale, double startVal, double endVal, int steps)
        {
            int count = Math.Max(2, Math.Min(32, steps));
            var result = new double[count];
            bool canLog = logScale && startVal > 0 && endVal > 0;
            double logStart = canLog ? Math.Log(startVal) : 0;
            double logEnd = canLog ? Math.Log(endVal) : 0;
            for (int i = 0; i < count; i++)
            {
                double t = i / (double)(count - 1);
                double v = canLog ? Math.Exp(logStart + (logEnd - logStart) * t) : startVal + (endVal - startVal) * t;
                result[i] = Math.Round(v, 6);
            }
            return result;
        }

        private static JRaw RawNumber(double value) =>
            new JRaw(Math.Round(value, 6).ToString("0.######", CultureInfo.InvariantCulture));

        public static JArray GenerateSweepStimuli(
            string parameter,
            bool logScale,
            double startVal,
            double endVal,
            int steps,
            double fixedCycles,
            double fixedSpeed,
            double fixedContrast,
            double stimDuration,
            bool counterbalanceCwCcw,
            double baselinePauseSec,
            bool shuffle,
            int seed,
            string waveform,
            string axis,
            string color1,
            string color2,
            double dutyCycle)
        {
            double[] values = SampleSweepValues(logScale, startVal, endVal, steps);
            var trials = new List<JObject>();
            bool[] directions = counterbalanceCwCcw ? new[] { true, false } : new[] { true };

            foreach (double sampled in values)
            {
                double cycles = parameter == "frequency" ? Math.Max(0.25, sampled) : Math.Max(0.25, fixedCycles);
                double speed = parameter == "speed" ? sampled : fixedSpeed;
                double contrast = parameter == "contrast" ? Math.Max(0.0, Math.Min(1.0, sampled)) : Math.Max(0.0, Math.Min(1.0, fixedContrast));
                foreach (bool cw in directions)
                {
                    var item = new JObject
                    {
                        ["duration"] = RawNumber(Math.Max(0.1, stimDuration)),
                        ["speed"] = RawNumber(Math.Abs(speed)),
                        ["clockwise"] = cw,
                        ["rotationAxis"] = string.IsNullOrWhiteSpace(axis) ? "Yaw" : axis,
                        ["frequency"] = RawNumber(cycles),
                        ["contrast"] = RawNumber(contrast),
                        ["dutyCycle"] = RawNumber(Math.Max(0.01, Math.Min(0.99, dutyCycle))),
                        ["color1"] = string.IsNullOrWhiteSpace(color1) ? "#000000" : color1,
                        ["color2"] = string.IsNullOrWhiteSpace(color2) ? "#FFFFFF" : color2,
                        ["closedLoopOrientation"] = false,
                        ["closedLoopPosition"] = false
                    };
                    if (!string.IsNullOrWhiteSpace(waveform) && waveform != WaveformChoices[0])
                        item["waveform"] = waveform;
                    trials.Add(item);
                }
            }

            if (shuffle && trials.Count > 1)
            {
                var rng = seed < 0 ? new System.Random() : new System.Random(seed);
                for (int i = trials.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    var tmp = trials[i];
                    trials[i] = trials[j];
                    trials[j] = tmp;
                }
            }

            var output = new JArray();
            for (int i = 0; i < trials.Count; i++)
            {
                if (i > 0 && baselinePauseSec > 0)
                {
                    var pause = new JObject
                    {
                        ["duration"] = RawNumber(baselinePauseSec),
                        ["speed"] = RawNumber(0),
                        ["clockwise"] = true,
                        ["rotationAxis"] = string.IsNullOrWhiteSpace(axis) ? "Yaw" : axis,
                        ["frequency"] = RawNumber(Math.Max(1, fixedCycles)),
                        ["contrast"] = RawNumber(0),
                        ["dutyCycle"] = RawNumber(0.5),
                        ["color1"] = string.IsNullOrWhiteSpace(color1) ? "#000000" : color1,
                        ["color2"] = string.IsNullOrWhiteSpace(color2) ? "#FFFFFF" : color2,
                        ["closedLoopOrientation"] = false,
                        ["closedLoopPosition"] = false
                    };
                    output.Add(pause);
                }
                output.Add(trials[i]);
            }
            return output;
        }
    }

    public sealed partial class ConfigWorkbench
    {
        private void BuildOptomotorStudio(VisualElement parent, JObject payload, JObject schema, string[] prefix)
        {
            string[] stimuliPath = prefix.Concat(new[] { "stimuli" }).ToArray();
            var stimuliSchema = ConfigSchema.Child(schema, "stimuli");
            var itemSchema = ConfigSchema.Child(stimuliSchema, "", true);
            JArray Stimuli(JToken root) => ConfigDocument.At(root, stimuliPath) as JArray;

            var headerActions = Row();
            var sweepBtn = StudioButton("Sweep Builder…", "auto", () => ShowOptomotorSweepModal(prefix), "quiet");
            sweepBtn.name = "open-optomotor-sweep";
            sweepBtn.tooltip = "Generate logarithmic or linear spatial-frequency, speed, or contrast sweeps with optional CW/CCW counterbalancing and baseline pauses.";
            headerActions.Add(sweepBtn);

            var addBtn = StudioButton("+ Add Grating", "plus", () => StudioEdit(selected, root =>
            {
                if (!(ConfigDocument.At(root, stimuliPath) is JArray))
                    AssignAt(root, stimuliPath, new JArray());
                var created = ConfigSchema.NewValue(itemSchema) as JObject ?? new JObject();
                if (created["duration"] == null) created["duration"] = new JRaw("10");
                if (created["speed"] == null) created["speed"] = new JRaw("30");
                if (created["clockwise"] == null) created["clockwise"] = true;
                if (created["rotationAxis"] == null) created["rotationAxis"] = "Yaw";
                if (created["frequency"] == null) created["frequency"] = new JRaw("8");
                if (created["contrast"] == null) created["contrast"] = new JRaw("1");
                if (created["dutyCycle"] == null) created["dutyCycle"] = new JRaw("0.5");
                if (created["color1"] == null) created["color1"] = "#000000";
                if (created["color2"] == null) created["color2"] = "#FFFFFF";
                ((JArray)ConfigDocument.At(root, stimuliPath)).Add(created);
            }), "primary");
            addBtn.name = "add-optomotor-grating";
            addBtn.tooltip = "Append a new visual grating step to stimuli[].";
            headerActions.Add(addBtn);

            var card = PersistentSchemaCard(
                parent,
                "optomotor-drum",
                "Optomotor Drum Protocol",
                "stimuli[]",
                defaultExpanded: true,
                icon: "settings",
                headerActions: headerActions,
                name: "optomotor-studio");

            BindViewState(card.Root, () =>
            {
                var arr = Stimuli(selected.Root) ?? new JArray();
                double totalSec = arr.OfType<JObject>().Sum(s => ExperimentBlocks.Number(s["duration"], 5));
                card.SetSummary($"{arr.Count} {(arr.Count == 1 ? "grating" : "gratings")} · {ExperimentBlocks.Time(totalSec)}");
            });

            if (schema["properties"]?["loop"] != null || payload["loop"] != null)
            {
                string[] loopPath = prefix.Concat(new[] { "loop" }).ToArray();
                var loopSchema = ConfigSchema.Child(schema, "loop");
                var loopSwitch = StateSwitch(
                    ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(payload["loop"], loopSchema)),
                    v => StudioEdit(selected, r => AssignAt(r, loopPath, new JValue(v)), false),
                    "flag-optomotor-loop");
                card.Body.Add(WorkbenchComponents.FormRow(
                    "Loop drum stimuli",
                    loopSwitch,
                    "Repeat stimuli[] continuously until the outer sequence step duration ends.",
                    loopPath,
                    loopSchema));
            }

            if (schema["properties"]?["durationSeconds"] != null && ExperimentBlocks.Phased((JObject)selected.Root))
            {
                string[] durPath = prefix.Concat(new[] { "durationSeconds" }).ToArray();
                var durSchema = ConfigSchema.Child(schema, "durationSeconds");
                card.Body.Add(WorkbenchComponents.FormRow(
                    "Phase duration",
                    NumericInput(ConfigSchema.EffectiveValue(payload["durationSeconds"], durSchema) ?? new JRaw("30"), durSchema, "durationSeconds", "s",
                        v => StudioEdit(selected, r => AssignAt(r, durPath, v), false)),
                    "Total active duration of this phase.",
                    durPath,
                    durSchema));
            }

            var stimuli = payload["stimuli"] as JArray ?? new JArray();
            if (stimuli.Count == 0)
            {
                var empty = new Label("No grating stimuli configured yet. Choose + Add Grating or open Sweep Builder to create a protocol.");
                empty.AddToClassList("quiet-hint");
                card.Body.Add(empty);
                return;
            }

            bool expandAll = stimuli.Count <= 3;
            for (int index = 0; index < stimuli.Count; index++)
            {
                if (!(stimuli[index] is JObject stim)) continue;
                int slot = index;
                string[] itemPath = stimuliPath.Concat(new[] { slot.ToString(CultureInfo.InvariantCulture) }).ToArray();

                var itemHandle = PersistentAccordionItem(
                    card.Body,
                    "optomotor-grating-" + slot,
                    slot,
                    $"Grating {(slot + 1):00}",
                    "",
                    defaultExpanded: expandAll || slot == 0,
                    onMoveUp: slot > 0 ? (Action)(() => StudioEdit(selected, root =>
                    {
                        var arr = Stimuli(root);
                        if (arr == null || slot <= 0 || slot >= arr.Count) return;
                        var token = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot - 1, token);
                    })) : null,
                    onMoveDown: slot < stimuli.Count - 1 ? (Action)(() => StudioEdit(selected, root =>
                    {
                        var arr = Stimuli(root);
                        if (arr == null || slot < 0 || slot >= arr.Count - 1) return;
                        var token = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot + 1, token);
                    })) : null,
                    onDuplicate: () => StudioEdit(selected, root =>
                    {
                        var arr = Stimuli(root);
                        arr?.Insert(slot + 1, arr[slot].DeepClone());
                    }),
                    onRemove: stimuli.Count > 1 ? (Action)(() => StudioEdit(selected, root =>
                    {
                        var arr = Stimuli(root);
                        if (arr != null && arr.Count > 1) arr.RemoveAt(slot);
                    })) : null,
                    name: "optomotor-grating-" + slot);

                var metricsRow = Row("grating-metrics");
                itemHandle.Body.Add(metricsRow);
                var wavelengthPill = new Label(); wavelengthPill.AddToClassList("grating-metric-pill");
                wavelengthPill.tooltip = "Angular spatial period λ = 360° ÷ spatial cycles around the drum.";
                var cpdPill = new Label(); cpdPill.AddToClassList("grating-metric-pill");
                cpdPill.tooltip = "Spatial frequency = spatial cycles ÷ 360° (cycles per degree of visual angle).";
                var tfPill = new Label(); tfPill.AddToClassList("grating-metric-pill");
                tfPill.tooltip = "Temporal contrast frequency = |speed (°/s)| × spatial cycles ÷ 360° (cycles per second / Hz).";
                metricsRow.Add(wavelengthPill);
                metricsRow.Add(cpdPill);
                metricsRow.Add(tfPill);

                void RefreshGratingSummary()
                {
                    var current = ConfigDocument.At(selected.Root, itemPath) as JObject;
                    if (current == null) return;
                    double spd = ExperimentBlocks.Number(current["speed"], 20);
                    double cyc = ExperimentBlocks.Number(current["frequency"], 8);
                    double dur = ExperimentBlocks.Number(current["duration"], 5);
                    bool cw = ExperimentBlocks.Flag(current["clockwise"], true);
                    string ax = (string)current["rotationAxis"] ?? "Yaw";
                    string wf = OptomotorStudioMath.SelectedWaveformOption(current);
                    string wfShort = wf == OptomotorStudioMath.WaveformChoices[0]
                        ? (ExperimentBlocks.Number(current["contrast"], 1) >= 0.99 ? "Square" : "Sine")
                        : wf;
                    double wl = OptomotorStudioMath.SpatialWavelengthDeg(cyc);
                    double tf = OptomotorStudioMath.TemporalFrequencyHz(spd, cyc);

                    itemHandle.TitleLabel.text = $"{wfShort} · {ax} {(cw ? "CW" : "CCW")}";
                    itemHandle.SummaryLabel.text = $"{spd:0.##} °/s · {dur:0.##} s · λ={wl:0.#}° · TF={tf:0.##} Hz";
                    wavelengthPill.text = $"λ = {wl:0.##}°/cycle";
                    cpdPill.text = $"SF = {OptomotorStudioMath.SpatialFrequencyCpd(cyc):0.0000} cpd";
                    tfPill.text = $"TF = {tf:0.##} Hz";
                }
                BindViewState(itemHandle.Root, RefreshGratingSummary);

                // Row 1: Waveform + Rotation Axis + Direction
                var modeControls = Row();
                modeControls.style.flexWrap = Wrap.Wrap;

                var wfChoices = OptomotorStudioMath.WaveformChoices.ToList();
                string initialWf = OptomotorStudioMath.SelectedWaveformOption(stim);
                if (!wfChoices.Contains(initialWf)) wfChoices.Add(initialWf);
                var wfDropdown = new DropdownField("Waveform", wfChoices, wfChoices.IndexOf(initialWf))
                {
                    name = "optomotor-waveform-" + slot,
                    tooltip = ConfigParameterHelp.Description("waveform", itemPath.Concat(new[] { "waveform" }).ToArray(), ConfigSchema.Child(itemSchema, "waveform"))
                };
                wfDropdown.style.width = 276;
                wfDropdown.style.marginRight = 8;
                wfDropdown.labelElement.style.display = DisplayStyle.None;
                wfDropdown.RegisterValueChangedCallback(e => Guard(() =>
                {
                    RequireApplied();
                    StudioEdit(selected, root =>
                    {
                        var target = ConfigDocument.At(root, itemPath) as JObject;
                        if (target == null) return;
                        if (e.newValue == OptomotorStudioMath.WaveformChoices[0]) target.Remove("waveform");
                        else target["waveform"] = e.newValue;
                    }, false);
                }));
                modeControls.Add(wfDropdown);

                var axisBar = Row("segmented-bar");
                axisBar.style.marginRight = 8;
                foreach (string axisName in OptomotorStudioMath.AxisChoices)
                {
                    string chosenAxis = axisName;
                    var btn = Button(chosenAxis, () => StudioEdit(selected, root =>
                        AssignAt(root, itemPath.Concat(new[] { "rotationAxis" }).ToArray(), new JValue(chosenAxis)), false), "segment-button");
                    btn.name = $"optomotor-axis-{slot}-{chosenAxis}";
                    btn.tooltip = $"Rotate grating around the {chosenAxis} axis.";
                    BindViewState(btn, () => btn.EnableInClassList("is-selected",
                        string.Equals((string)ConfigDocument.At(selected.Root, itemPath)?["rotationAxis"] ?? "Yaw", chosenAxis, StringComparison.OrdinalIgnoreCase)));
                    axisBar.Add(btn);
                }
                modeControls.Add(axisBar);

                var dirBar = Row("segmented-bar");
                foreach (bool dirCw in new[] { true, false })
                {
                    bool isCw = dirCw;
                    var btn = Button(isCw ? "CW (+)" : "CCW (−)", () => StudioEdit(selected, root =>
                        AssignAt(root, itemPath.Concat(new[] { "clockwise" }).ToArray(), new JValue(isCw)), false), "segment-button");
                    btn.name = $"optomotor-dir-{slot}-{(isCw ? "cw" : "ccw")}";
                    btn.tooltip = isCw ? "Clockwise rotation (+ around axis)." : "Counter-clockwise rotation (− around axis).";
                    BindViewState(btn, () => btn.EnableInClassList("is-selected",
                        ExperimentBlocks.Flag(ConfigDocument.At(selected.Root, itemPath)?["clockwise"], true) == isCw));
                    dirBar.Add(btn);
                }
                modeControls.Add(dirBar);

                itemHandle.Body.Add(WorkbenchComponents.FormRow(
                    "Waveform, axis & direction",
                    modeControls,
                    "Spatial profile, drum rotation axis, and turning direction.",
                    itemPath.Concat(new[] { "waveform" }).ToArray(),
                    ConfigSchema.Child(itemSchema, "waveform")));

                // Row 2: Paired Duration & Angular Speed
                var durSchema = ConfigSchema.Child(itemSchema, "duration");
                var spdSchema = ConfigSchema.Child(itemSchema, "speed");
                var durCtrl = NumericInput(ConfigSchema.EffectiveValue(stim["duration"], durSchema) ?? new JRaw("10"), durSchema, "duration", "s",
                    v => StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "duration" }).ToArray(), v), false), 78f);
                var spdCtrl = NumericInput(ConfigSchema.EffectiveValue(stim["speed"], spdSchema) ?? new JRaw("30"), spdSchema, "speed", "°/s",
                    v => StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "speed" }).ToArray(), v), false), 78f);
                itemHandle.Body.Add(WorkbenchComponents.FormPairRow("Duration", durCtrl, "Angular speed", spdCtrl));

                // Row 3: Spatial Cycles (/ 360°)
                string[] freqPath = itemPath.Concat(new[] { "frequency" }).ToArray();
                var freqSchema = ConfigSchema.Child(itemSchema, "frequency");
                var freqCtrl = NumericInput(ConfigSchema.EffectiveValue(stim["frequency"], freqSchema) ?? new JRaw("8"), freqSchema, "frequency", "cycles / 360°",
                    v => StudioEdit(selected, r => AssignAt(r, freqPath, v), false), 84f);
                itemHandle.Body.Add(WorkbenchComponents.FormRow(
                    "Spatial cycles",
                    freqCtrl,
                    "Number of full grating periods around the 360° drum (λ = 360° ÷ cycles).",
                    freqPath,
                    freqSchema));

                // Row 4: Paired Contrast & Duty Cycle
                var conSchema = ConfigSchema.Child(itemSchema, "contrast");
                var dutySchema = ConfigSchema.Child(itemSchema, "dutyCycle");
                var conCtrl = SliderNumericInput(ConfigSchema.EffectiveValue(stim["contrast"], conSchema) ?? new JRaw("1"), conSchema, "contrast", 0, 1, 0.01, "",
                    v => StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "contrast" }).ToArray(), v), false), 68f);
                var dutyCtrl = SliderNumericInput(ConfigSchema.EffectiveValue(stim["dutyCycle"], dutySchema) ?? new JRaw("0.5"), dutySchema, "dutyCycle", 0.05, 0.95, 0.05, "",
                    v => StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "dutyCycle" }).ToArray(), v), false), 68f);
                itemHandle.Body.Add(WorkbenchComponents.FormPairRow("Contrast", conCtrl, "Bar duty cycle", dutyCtrl));

                // Row 5: Paired Color 1 & Color 2 on a single clean row
                var c1Ctrl = BuildInlineHexSwatchControl(selected, itemPath.Concat(new[] { "color1" }).ToArray(), "color1");
                var c2Ctrl = BuildInlineHexSwatchControl(selected, itemPath.Concat(new[] { "color2" }).ToArray(), "color2");
                itemHandle.Body.Add(WorkbenchComponents.FormPairRow("Color 1", c1Ctrl, "Color 2", c2Ctrl));

                // Progressive Disclosure: Step closed-loop & phase reset
                var extras = WorkbenchComponents.AdvancedDisclosure("Step closed-loop & phase reset", false, name: "optomotor-extras-" + slot);
                foreach (string clKey in new[] { "closedLoopOrientation", "closedLoopPosition" })
                {
                    extras.Add(BuildCleanSchemaPropertyRow(selected, itemPath.Concat(new[] { clKey }).ToArray(),
                        ConfigSchema.Child(itemSchema, clKey), stim, itemSchema));
                }

                var resetSwitch = StateSwitch(ExperimentBlocks.Flag(stim["resetPhase"]), on => StudioEdit(selected, root =>
                {
                    var target = ConfigDocument.At(root, itemPath) as JObject;
                    if (target == null) return;
                    if (on) target["resetPhase"] = true;
                    else target.Remove("resetPhase");
                }, false), $"optomotor-reset-phase-{slot}");
                extras.Add(WorkbenchComponents.FormRow(
                    "Reset drum phase on step start",
                    resetSwitch,
                    "Re-align drum azimuth to 0° when this grating step begins.",
                    itemPath.Concat(new[] { "resetPhase" }).ToArray(),
                    ConfigSchema.Child(itemSchema, "resetPhase"),
                    isLast: true));
                itemHandle.Body.Add(extras);
            }
        }

        private VisualElement BuildInlineHexSwatchControl(ConfigDocument doc, string[] parts, string key)
        {
            string CurrentHex() => ConfigDocument.At(doc.Root, parts)?.ToString() ?? (key == "color1" ? "#000000" : "#FFFFFF");
            Color CurrentColor() => ColorUtility.TryParseHtmlString(CurrentHex(), out var parsed) ? parsed : (key == "color1" ? Color.black : Color.white);

            var row = Row("color-control");
            var swatch = new Button(() => ShowRuntimeColorDialog(CurrentColor(), false, chosen =>
                StudioEdit(doc, r => AssignAt(r, parts, new JValue("#" + ColorUtility.ToHtmlStringRGB(chosen))), false)))
            {
                name = "hex-swatch-" + string.Join("-", parts),
                tooltip = ConfigParameterHelp.Description(key, parts, null)
            };
            swatch.AddToClassList("runtime-color-swatch");
            var icon = new WorkbenchIcon("palette");
            swatch.Add(icon);
            row.Add(swatch);

            var hexField = new TextField { value = CurrentHex(), isDelayed = true, name = "hex-input-" + string.Join("-", parts) };
            hexField.style.width = 88;
            hexField.style.marginLeft = 6;
            BindDelayedText(hexField, entered =>
            {
                string trimmed = (entered ?? "").Trim();
                if (!trimmed.StartsWith("#", StringComparison.Ordinal)) trimmed = "#" + trimmed;
                if (!ColorUtility.TryParseHtmlString(trimmed, out _))
                    throw new ArgumentException("Enter a valid #RRGGBB hex color.");
                StudioEdit(doc, r => AssignAt(r, parts, new JValue(trimmed.ToUpperInvariant())), false);
            });
            row.Add(hexField);

            BindViewState(row, () =>
            {
                Color c = CurrentColor();
                swatch.style.backgroundColor = c;
                icon.style.color = c.grayscale > 0.55f ? Color.black : Color.white;
                RefreshBoundText(hexField, CurrentHex());
            });
            return row;
        }

        private void ShowOptomotorSweepModal(string[] prefix)
        {
            RequireApplied();
            var dialog = OpenModal("Optomotor Parameter Sweep Builder",
                "Generate logarithmic or linear grating sweeps with optional CW/CCW counterbalancing and inter-trial baseline pauses.");
            dialog.name = "optomotor-sweep-dialog";

            var scroll = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.style.maxHeight = 460;
            dialog.Add(scroll);

            var paramLabels = new List<string> { "Spatial cycles (/360°)", "Angular speed (°/s)", "Contrast (0–1)" };
            var paramKeys = new[] { "frequency", "speed", "contrast" };
            var paramField = new DropdownField(paramLabels, 0) { name = "sweep-parameter" };
            paramField.style.width = 210;
            var scaleField = new DropdownField(new List<string> { "Logarithmic", "Linear" }, 0) { name = "sweep-scale" };
            scaleField.style.width = 160;
            scroll.Add(WorkbenchComponents.FormPairRow("Sweep parameter", paramField, "Spacing", scaleField));

            var startField = new TextField { name = "sweep-start", value = "2" }; startField.style.width = 96;
            var endField = new TextField { name = "sweep-end", value = "32" }; endField.style.width = 96;
            scroll.Add(WorkbenchComponents.FormPairRow("Start value", startField, "End value", endField));

            var stepsField = new IntegerField { name = "sweep-steps", value = 5 }; stepsField.style.width = 96;
            var waveformField = new DropdownField(OptomotorStudioMath.WaveformChoices.ToList(), 1) { name = "sweep-waveform" }; waveformField.style.width = 180;
            scroll.Add(WorkbenchComponents.FormPairRow("Steps (2–32)", stepsField, "Waveform", waveformField));

            var fixedCycles = new TextField { name = "sweep-fixed-cycles", value = "8" }; fixedCycles.style.width = 96;
            var fixedSpeed = new TextField { name = "sweep-fixed-speed", value = "30" }; fixedSpeed.style.width = 96;
            scroll.Add(WorkbenchComponents.FormPairRow("Fixed cycles (/360°)", fixedCycles, "Fixed speed (°/s)", fixedSpeed));

            var fixedContrast = new TextField { name = "sweep-fixed-contrast", value = "1" }; fixedContrast.style.width = 96;
            var axisField = new DropdownField(OptomotorStudioMath.AxisChoices.ToList(), 0) { name = "sweep-axis" }; axisField.style.width = 140;
            scroll.Add(WorkbenchComponents.FormPairRow("Fixed contrast (0–1)", fixedContrast, "Rotation axis", axisField));

            var durationField = new TextField { name = "sweep-duration", value = "8" }; durationField.style.width = 96;
            var pauseField = new TextField { name = "sweep-pause", value = "4" }; pauseField.style.width = 96;
            pauseField.tooltip = "Inserts a 0 °/s, 0-contrast uniform pause step between grating presentations (0 disables pauses).";
            scroll.Add(WorkbenchComponents.FormPairRow("Stimulus duration (s)", durationField, "Inter-trial pause (s)", pauseField));

            var previewLabel = new Label { name = "sweep-preview-summary" };
            previewLabel.AddToClassList("grating-metric-pill");
            previewLabel.style.alignSelf = Align.FlexStart;
            previewLabel.style.marginTop = 10;
            previewLabel.style.marginBottom = 8;

            Toggle counterbalance = null, shuffle = null;
            counterbalance = StateSwitch(true, _ => RefreshSweepPreview(), "sweep-counterbalance");
            shuffle = StateSwitch(false, _ => RefreshSweepPreview(), "sweep-shuffle");
            scroll.Add(WorkbenchComponents.FormPairRow("Counterbalance CW & CCW", counterbalance, "Shuffle trial order", shuffle, isLast: true));

            double ParseDouble(string text, double fallback) =>
                double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : fallback;

            JArray BuildDraft()
            {
                string key = paramKeys[Math.Max(0, paramLabels.IndexOf(paramField.value))];
                return OptomotorStudioMath.GenerateSweepStimuli(
                    parameter: key,
                    logScale: scaleField.value == "Logarithmic",
                    startVal: ParseDouble(startField.value, 2),
                    endVal: ParseDouble(endField.value, 32),
                    steps: stepsField.value,
                    fixedCycles: ParseDouble(fixedCycles.value, 8),
                    fixedSpeed: ParseDouble(fixedSpeed.value, 30),
                    fixedContrast: ParseDouble(fixedContrast.value, 1),
                    stimDuration: ParseDouble(durationField.value, 8),
                    counterbalanceCwCcw: counterbalance.value,
                    baselinePauseSec: ParseDouble(pauseField.value, 0),
                    shuffle: shuffle.value,
                    seed: 42,
                    waveform: waveformField.value,
                    axis: axisField.value,
                    color1: "#000000",
                    color2: "#FFFFFF",
                    dutyCycle: 0.5);
            }

            void RefreshSweepPreview()
            {
                string key = paramKeys[Math.Max(0, paramLabels.IndexOf(paramField.value))];
                fixedCycles.SetEnabled(key != "frequency");
                fixedSpeed.SetEnabled(key != "speed");
                fixedContrast.SetEnabled(key != "contrast");
                var generated = BuildDraft();
                double totalSeconds = generated.OfType<JObject>().Sum(s => ExperimentBlocks.Number(s["duration"]));
                var activeTrials = generated.OfType<JObject>().Where(s => ExperimentBlocks.Number(s["contrast"], 1) > 0 || ExperimentBlocks.Number(s["speed"]) > 0).ToList();
                double minTf = activeTrials.Count > 0 ? activeTrials.Min(s => OptomotorStudioMath.TemporalFrequencyHz(ExperimentBlocks.Number(s["speed"]), ExperimentBlocks.Number(s["frequency"], 1))) : 0;
                double maxTf = activeTrials.Count > 0 ? activeTrials.Max(s => OptomotorStudioMath.TemporalFrequencyHz(ExperimentBlocks.Number(s["speed"]), ExperimentBlocks.Number(s["frequency"], 1))) : 0;
                previewLabel.text = $"Generates {generated.Count} drum steps · Total duration: {ExperimentBlocks.Time(totalSeconds)} · Temporal freq: {minTf:0.##}–{maxTf:0.##} Hz";
            }

            paramField.RegisterValueChangedCallback(_ =>
            {
                string key = paramKeys[Math.Max(0, paramLabels.IndexOf(paramField.value))];
                if (key == "frequency") { startField.SetValueWithoutNotify("2"); endField.SetValueWithoutNotify("32"); scaleField.SetValueWithoutNotify("Logarithmic"); }
                else if (key == "speed") { startField.SetValueWithoutNotify("10"); endField.SetValueWithoutNotify("160"); scaleField.SetValueWithoutNotify("Logarithmic"); }
                else { startField.SetValueWithoutNotify("0.05"); endField.SetValueWithoutNotify("1"); scaleField.SetValueWithoutNotify("Logarithmic"); }
                RefreshSweepPreview();
            });
            foreach (var f in new VisualElement[] { scaleField, startField, endField, stepsField, fixedCycles, fixedSpeed, fixedContrast, waveformField, axisField, durationField, pauseField, counterbalance, shuffle })
            {
                if (f is TextField tf) tf.RegisterValueChangedCallback(_ => RefreshSweepPreview());
                else if (f is IntegerField inf) inf.RegisterValueChangedCallback(_ => RefreshSweepPreview());
                else if (f is DropdownField df) df.RegisterValueChangedCallback(_ => RefreshSweepPreview());
                else if (f is Toggle tg) tg.RegisterValueChangedCallback(_ => RefreshSweepPreview());
            }
            RefreshSweepPreview();

            var footer = Row();
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.marginTop = 8;
            footer.Add(previewLabel);

            var apply = StudioButton("Generate Gratings", "auto", () =>
            {
                var generated = BuildDraft();
                double totalSeconds = generated.OfType<JObject>().Sum(s => ExperimentBlocks.Number(s["duration"]));
                string[] stimuliPath = prefix.Concat(new[] { "stimuli" }).ToArray();
                StudioEdit(selected, root =>
                {
                    AssignAt(root, stimuliPath, generated);
                    if (prefix.Length > 0 && ConfigDocument.At(root, prefix) is JObject phaseObj && phaseObj["durationSeconds"] != null)
                        phaseObj["durationSeconds"] = new JRaw(Math.Round(totalSeconds, 3).ToString("0.###", CultureInfo.InvariantCulture));
                });
                CloseModal();
                UpdateStatus($"Generated {generated.Count} optomotor steps ({ExperimentBlocks.Time(totalSeconds)} total).");
            }, "primary");
            apply.name = "apply-optomotor-sweep";
            footer.Add(apply);
            dialog.Add(footer);
        }
    }
}
