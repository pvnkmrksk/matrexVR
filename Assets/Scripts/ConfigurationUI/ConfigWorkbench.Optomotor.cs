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
        private int focusedOptomotorIndex;
        private int? pendingScrollToOptomotorIndex;
        private Action refreshOptomotorVisualStage;

        private void FocusOptomotorGrating(int index, bool expandAndScroll = false)
        {
            focusedOptomotorIndex = Math.Max(0, index);
            if (expandAndScroll && selected != null)
            {
                expandedSections.Remove(selected.Path + "|card|optomotor-drum:closed");
                expandedSections.Add(selected.Path + "|card|optomotor-drum");
                expandedSections.Remove(selected.Path + "|item|optomotor-grating-" + focusedOptomotorIndex + ":closed");
                expandedSections.Add(selected.Path + "|item|optomotor-grating-" + focusedOptomotorIndex);
                pendingScrollToOptomotorIndex = focusedOptomotorIndex;
                BuildContent();
                return;
            }
            refreshOptomotorVisualStage?.Invoke();
        }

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

            var addBtn = StudioButton("Add Grating", "plus", () => StudioEdit(selected, root =>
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
                var arr = (JArray)ConfigDocument.At(root, stimuliPath);
                arr.Add(created);
                focusedOptomotorIndex = arr.Count - 1;
            }), "primary");
            addBtn.name = "add-optomotor-grating";
            addBtn.tooltip = "Append a new visual grating step.";
            headerActions.Add(addBtn);

            var card = PersistentSchemaCard(
                parent,
                "optomotor-drum",
                "Optomotor Gratings",
                "stimuli[]",
                defaultExpanded: true,
                icon: "settings",
                headerActions: headerActions,
                wide: true,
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
                    "Loop gratings",
                    loopSwitch,
                    null,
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
                    null,
                    durPath,
                    durSchema));
            }

            var stimuli = payload["stimuli"] as JArray ?? new JArray();
            if (stimuli.Count == 0)
            {
                var empty = new Label("No gratings configured yet. Choose Add Grating or Sweep Builder to create a protocol.");
                empty.AddToClassList("quiet-hint");
                card.Body.Add(empty);
                return;
            }

            focusedOptomotorIndex = Mathf.Clamp(focusedOptomotorIndex, 0, stimuli.Count - 1);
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
                    defaultExpanded: expandAll || slot == 0 || pendingScrollToOptomotorIndex == slot,
                    onMoveUp: slot > 0 ? (Action)(() =>
                    {
                        focusedOptomotorIndex = slot - 1;
                        StudioEdit(selected, root =>
                        {
                            var arr = Stimuli(root);
                            if (arr == null || slot <= 0 || slot >= arr.Count) return;
                            var token = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot - 1, token);
                        });
                    }) : null,
                    onMoveDown: slot < stimuli.Count - 1 ? (Action)(() =>
                    {
                        focusedOptomotorIndex = slot + 1;
                        StudioEdit(selected, root =>
                        {
                            var arr = Stimuli(root);
                            if (arr == null || slot < 0 || slot >= arr.Count - 1) return;
                            var token = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot + 1, token);
                        });
                    }) : null,
                    onDuplicate: () =>
                    {
                        focusedOptomotorIndex = slot + 1;
                        StudioEdit(selected, root =>
                        {
                            var arr = Stimuli(root);
                            arr?.Insert(slot + 1, arr[slot].DeepClone());
                        });
                    },
                    onRemove: stimuli.Count > 1 ? (Action)(() =>
                    {
                        focusedOptomotorIndex = Math.Max(0, slot - 1);
                        StudioEdit(selected, root =>
                        {
                            var arr = Stimuli(root);
                            if (arr != null && arr.Count > 1) arr.RemoveAt(slot);
                        });
                    }) : null,
                    name: "optomotor-grating-" + slot);

                itemHandle.Root.RegisterCallback<PointerDownEvent>(_ =>
                {
                    if (focusedOptomotorIndex != slot)
                    {
                        focusedOptomotorIndex = slot;
                        refreshOptomotorVisualStage?.Invoke();
                    }
                }, TrickleDown.TrickleDown);

                var metricsRow = Row("grating-metrics");
                itemHandle.Body.Add(metricsRow);
                var wavelengthPill = new Label(); wavelengthPill.AddToClassList("grating-metric-pill");
                wavelengthPill.tooltip = "Angular spatial period λ = 360° ÷ spatial cycles around the drum.";
                var cpdPill = new Label(); cpdPill.AddToClassList("grating-metric-pill");
                cpdPill.tooltip = "Spatial frequency = spatial cycles ÷ 360° (cycles per degree of visual angle).";
                var tfPill = new Label(); tfPill.AddToClassList("grating-metric-pill");
                tfPill.tooltip = "Temporal contrast frequency = |speed (°/s)| × spatial cycles ÷ 360° (Hz).";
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
                        ? (string.Equals((string)current["contrastCurve"], "legacy", StringComparison.OrdinalIgnoreCase) && ExperimentBlocks.Number(current["contrast"], 1) >= 0.99 ? "Square" : "Sine")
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

                // Row 1: Waveform
                var wfChoices = OptomotorStudioMath.WaveformChoices.ToList();
                string initialWf = OptomotorStudioMath.SelectedWaveformOption(stim);
                if (!wfChoices.Contains(initialWf)) wfChoices.Add(initialWf);
                var wfDropdown = new DropdownField("Waveform", wfChoices, wfChoices.IndexOf(initialWf))
                {
                    name = "optomotor-waveform-" + slot,
                    tooltip = ConfigParameterHelp.Description("waveform", itemPath.Concat(new[] { "waveform" }).ToArray(), ConfigSchema.Child(itemSchema, "waveform"))
                };
                wfDropdown.style.width = 220;
                wfDropdown.labelElement.style.display = DisplayStyle.None;
                wfDropdown.RegisterValueChangedCallback(e => Guard(() =>
                {
                    RequireApplied();
                    focusedOptomotorIndex = slot;
                    StudioEdit(selected, root =>
                    {
                        var target = ConfigDocument.At(root, itemPath) as JObject;
                        if (target == null) return;
                        if (e.newValue == OptomotorStudioMath.WaveformChoices[0]) target.Remove("waveform");
                        else target["waveform"] = e.newValue;
                    }, false);
                }));
                itemHandle.Body.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "Waveform",
                    wfDropdown,
                    null,
                    itemPath.Concat(new[] { "waveform" }).ToArray(),
                    ConfigSchema.Child(itemSchema, "waveform"))));

                // Row 2: Rotation Axis & Direction
                var axisDirRow = Row();
                axisDirRow.style.flexWrap = Wrap.Wrap;

                var axisBar = Row("segmented-bar");
                axisBar.style.marginRight = 8;
                foreach (string axisName in OptomotorStudioMath.AxisChoices)
                {
                    string chosenAxis = axisName;
                    var btn = Button(chosenAxis, () =>
                    {
                        focusedOptomotorIndex = slot;
                        StudioEdit(selected, root =>
                            AssignAt(root, itemPath.Concat(new[] { "rotationAxis" }).ToArray(), new JValue(chosenAxis)), false);
                    }, "segment-button");
                    btn.name = $"optomotor-axis-{slot}-{chosenAxis}";
                    btn.tooltip = $"Rotate grating around the {chosenAxis} axis.";
                    BindViewState(btn, () => btn.EnableInClassList("is-selected",
                        string.Equals((string)ConfigDocument.At(selected.Root, itemPath)?["rotationAxis"] ?? "Yaw", chosenAxis, StringComparison.OrdinalIgnoreCase)));
                    axisBar.Add(btn);
                }
                axisDirRow.Add(axisBar);

                var dirBar = Row("segmented-bar");
                foreach (bool dirCw in new[] { true, false })
                {
                    bool isCw = dirCw;
                    var btn = Button(isCw ? "CW (+)" : "CCW (−)", () =>
                    {
                        focusedOptomotorIndex = slot;
                        StudioEdit(selected, root =>
                            AssignAt(root, itemPath.Concat(new[] { "clockwise" }).ToArray(), new JValue(isCw)), false);
                    }, "segment-button");
                    btn.name = $"optomotor-dir-{slot}-{(isCw ? "cw" : "ccw")}";
                    btn.tooltip = isCw ? "Clockwise rotation (+ around axis)." : "Counter-clockwise rotation (− around axis).";
                    BindViewState(btn, () => btn.EnableInClassList("is-selected",
                        ExperimentBlocks.Flag(ConfigDocument.At(selected.Root, itemPath)?["clockwise"], true) == isCw));
                    dirBar.Add(btn);
                }
                axisDirRow.Add(dirBar);

                itemHandle.Body.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "Axis & direction",
                    axisDirRow,
                    "CW (+) / CCW (−) around drum axis",
                    itemPath.Concat(new[] { "rotationAxis" }).ToArray(),
                    ConfigSchema.Child(itemSchema, "rotationAxis"))));

                // Row 3: Paired Duration & Angular Speed
                var durSchema = ConfigSchema.Child(itemSchema, "duration");
                var spdSchema = ConfigSchema.Child(itemSchema, "speed");
                var durCtrl = NumericInput(ConfigSchema.EffectiveValue(stim["duration"], durSchema) ?? new JRaw("10"), durSchema, "duration", "s",
                    v => { focusedOptomotorIndex = slot; StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "duration" }).ToArray(), v), false); }, 76f);
                var spdCtrl = NumericInput(ConfigSchema.EffectiveValue(stim["speed"], spdSchema) ?? new JRaw("30"), spdSchema, "speed", "°/s",
                    v => { focusedOptomotorIndex = slot; StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "speed" }).ToArray(), v), false); }, 76f);
                itemHandle.Body.Add(WorkbenchComponents.FormPairRow("Duration", durCtrl, "Angular speed", spdCtrl));

                // Row 4: Spatial Cycles (/ 360°)
                string[] freqPath = itemPath.Concat(new[] { "frequency" }).ToArray();
                var freqSchema = ConfigSchema.Child(itemSchema, "frequency");
                var freqCtrl = NumericInput(ConfigSchema.EffectiveValue(stim["frequency"], freqSchema) ?? new JRaw("8"), freqSchema, "frequency", "cycles / 360°",
                    v => { focusedOptomotorIndex = slot; StudioEdit(selected, r => AssignAt(r, freqPath, v), false); }, 82f);
                itemHandle.Body.Add(WorkbenchComponents.FormRow(
                    "Spatial cycles",
                    freqCtrl,
                    "Full periods around 360° (λ = 360° ÷ cycles)",
                    freqPath,
                    freqSchema));

                // Row 5: Paired Contrast & Duty Cycle
                var conSchema = ConfigSchema.Child(itemSchema, "contrast");
                var dutySchema = ConfigSchema.Child(itemSchema, "dutyCycle");
                var conCtrl = SliderNumericInput(ConfigSchema.EffectiveValue(stim["contrast"], conSchema) ?? new JRaw("1"), conSchema, "contrast", 0, 1, 0.01, "",
                    v => { focusedOptomotorIndex = slot; StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "contrast" }).ToArray(), v), false); }, 66f);
                var dutyCtrl = SliderNumericInput(ConfigSchema.EffectiveValue(stim["dutyCycle"], dutySchema) ?? new JRaw("0.5"), dutySchema, "dutyCycle", 0.05, 0.95, 0.05, "",
                    v => { focusedOptomotorIndex = slot; StudioEdit(selected, r => AssignAt(r, itemPath.Concat(new[] { "dutyCycle" }).ToArray(), v), false); }, 66f);
                itemHandle.Body.Add(WorkbenchComponents.FormPairRow("Contrast", conCtrl, "Duty cycle", dutyCtrl));

                // Row 6: Paired Color 1 & Color 2
                var c1Ctrl = BuildInlineHexSwatchControl(selected, itemPath.Concat(new[] { "color1" }).ToArray(), "color1", () => focusedOptomotorIndex = slot);
                var c2Ctrl = BuildInlineHexSwatchControl(selected, itemPath.Concat(new[] { "color2" }).ToArray(), "color2", () => focusedOptomotorIndex = slot);
                itemHandle.Body.Add(WorkbenchComponents.FormPairRow("Color 1", c1Ctrl, "Color 2", c2Ctrl));

                // Progressive Disclosure: Step closed-loop & phase reset
                var extras = WorkbenchComponents.AdvancedDisclosure("Closed-loop & phase reset", false, name: "optomotor-extras-" + slot);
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
                    "Reset phase on start",
                    resetSwitch,
                    null,
                    itemPath.Concat(new[] { "resetPhase" }).ToArray(),
                    ConfigSchema.Child(itemSchema, "resetPhase"),
                    isLast: true));
                itemHandle.Body.Add(extras);

                if (pendingScrollToOptomotorIndex == slot)
                {
                    pendingScrollToOptomotorIndex = null;
                    itemHandle.Root.schedule.Execute(() => itemHandle.Root.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(itemHandle.Root)).StartingIn(30);
                }
            }
        }

        internal void BuildOptomotorVisualStage(VisualElement stageParent, JObject payload, string[] prefix)
        {
            string[] stimuliPath = prefix.Concat(new[] { "stimuli" }).ToArray();
            JArray CurrentStimuli() => ConfigDocument.At(selected.Root, stimuliPath) as JArray ?? new JArray();
            JObject CurrentPayload() => prefix.Length == 0
                ? ExperimentBlocks.Payload((JObject)selected.Root)
                : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;

            var stageCard = new VisualElement { name = "optomotor-visual-stage-card" };
            stageCard.AddToClassList("visual-stage-card");
            stageParent.Add(stageCard);

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 10;
            var titleLbl = new Label("360° Drum & Grating");
            titleLbl.AddToClassList("ui-card-title");
            header.Add(titleLbl);

            var activeBadge = Pill("Grating 01", "accent");
            activeBadge.name = "optomotor-stage-active-pill";
            header.Add(activeBadge);
            stageCard.Add(header);

            // Live Painter2D Canvas (224px tall)
            var canvas = new VisualElement { name = "optomotor-drum-canvas" };
            canvas.AddToClassList("visual-stage-canvas");
            canvas.style.width = Length.Percent(100);
            canvas.style.height = 224;
            canvas.style.minHeight = 224;
            canvas.style.position = UnityEngine.UIElements.Position.Relative;
            canvas.tooltip = "Unwrapped 360° panoramic grating pattern (top) and top-down spherical drum velocity vector (bottom).";
            stageCard.Add(canvas);

            // Azimuth markers along bottom of unwrapped strip
            Label MakeAzimuthTag(string text, float leftPct, TextAnchor align)
            {
                var l = new Label(text) { pickingMode = PickingMode.Ignore };
                l.style.position = UnityEngine.UIElements.Position.Absolute;
                l.style.top = 98;
                l.style.fontSize = 10;
                l.style.color = new Color(0.61f, 0.68f, 0.76f);
                l.style.unityTextAlign = align;
                if (leftPct <= 0.01f) l.style.left = 10;
                else if (leftPct >= 0.99f) l.style.right = 10;
                else { l.style.left = Length.Percent(leftPct * 100f); l.style.translate = new Translate(Length.Percent(-50), 0); }
                return l;
            }
            canvas.Add(MakeAzimuthTag("−180°", 0f, TextAnchor.MiddleLeft));
            canvas.Add(MakeAzimuthTag("−90° W", 0.27f, TextAnchor.MiddleCenter));
            canvas.Add(MakeAzimuthTag("0° N", 0.50f, TextAnchor.MiddleCenter));
            canvas.Add(MakeAzimuthTag("+90° E", 0.73f, TextAnchor.MiddleCenter));
            canvas.Add(MakeAzimuthTag("+180°", 1f, TextAnchor.MiddleRight));

            // Right-side drum readout overlay in bottom half of canvas
            var readoutBox = new VisualElement { pickingMode = PickingMode.Ignore };
            readoutBox.style.position = UnityEngine.UIElements.Position.Absolute;
            readoutBox.style.left = 128;
            readoutBox.style.right = 12;
            readoutBox.style.top = 126;
            var readoutPrimary = new Label { pickingMode = PickingMode.Ignore };
            readoutPrimary.style.fontSize = 13;
            readoutPrimary.style.unityFontStyleAndWeight = FontStyle.Bold;
            readoutPrimary.style.color = new Color(0.95f, 0.96f, 0.98f);
            readoutPrimary.style.marginBottom = 3;
            readoutBox.Add(readoutPrimary);

            var readoutSecondary = new Label { pickingMode = PickingMode.Ignore };
            readoutSecondary.style.fontSize = 11;
            readoutSecondary.style.color = new Color(0.61f, 0.68f, 0.76f);
            readoutSecondary.style.whiteSpace = WhiteSpace.Normal;
            readoutSecondary.style.marginBottom = 4;
            readoutBox.Add(readoutSecondary);

            var readoutTertiary = new Label { pickingMode = PickingMode.Ignore };
            readoutTertiary.style.fontSize = 11;
            readoutTertiary.style.color = new Color(0.60f, 0.96f, 0.89f);
            readoutBox.Add(readoutTertiary);
            canvas.Add(readoutBox);

            static Color ParseStimColor(JToken tok, Color fallback)
            {
                string raw = tok?.ToString()?.Trim();
                if (string.IsNullOrEmpty(raw)) return fallback;
                if (!raw.StartsWith("#", StringComparison.Ordinal)) raw = "#" + raw;
                return ColorUtility.TryParseHtmlString(raw, out var c) ? c : fallback;
            }

            canvas.generateVisualContent += ctx =>
            {
                float w = canvas.contentRect.width;
                float h = canvas.contentRect.height;
                if (w <= 20f || h <= 20f) return;

                var painter = ctx.painter2D;
                var arr = CurrentStimuli();
                int idx = arr.Count > 0 ? Mathf.Clamp(focusedOptomotorIndex, 0, arr.Count - 1) : -1;
                var stim = idx >= 0 ? arr[idx] as JObject : null;

                float freq = stim != null ? Mathf.Max(0f, (float)ExperimentBlocks.Number(stim["frequency"], 8)) : 8f;
                float contrast = stim != null ? Mathf.Clamp01((float)ExperimentBlocks.Number(stim["contrast"], 1)) : 0f;
                float duty = stim != null ? Mathf.Clamp01((float)ExperimentBlocks.Number(stim["dutyCycle"], 0.5)) : 0.5f;
                float speed = stim != null ? (float)ExperimentBlocks.Number(stim["speed"], 30) : 0f;
                bool cw = stim == null || ExperimentBlocks.Flag(stim["clockwise"], true);
                string axis = stim != null ? ((string)stim["rotationAxis"] ?? "Yaw") : "Yaw";
                string wf = SinusoidalGrating.NormalizeWaveform((string)stim?["waveform"]);
                string curve = SinusoidalGrating.NormalizeContrastCurve((string)stim?["contrastCurve"]);
                Color c1 = ParseStimColor(stim?["color1"], Color.black);
                Color c2 = ParseStimColor(stim?["color2"], Color.white);
                c1.a = 1f; c2.a = 1f;

                // 1. Panoramic unwrapped 360° grating strip (top half)
                float padX = 10f, stripTop = 10f, stripH = 84f;
                float stripW = Mathf.Max(40f, w - padX * 2f);
                float displayFreq = Mathf.Min(freq, 36f); // prevent sub-pixel moire at extreme cpr while showing dense grating

                if (wf == "Checkerboard")
                {
                    int cols = Mathf.Clamp(Mathf.RoundToInt(displayFreq * 2f), 8, 96);
                    int rows = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(2f, displayFreq * 0.5f)), 2, 8);
                    float cwPx = stripW / cols;
                    float rhPx = stripH / rows;
                    for (int r = 0; r < rows; r++)
                    {
                        float v = (r + 0.5f) / rows;
                        for (int c = 0; c < cols; c++)
                        {
                            float u = (c + 0.5f) / cols;
                            float s = SinusoidalGrating.EvaluateGratingSample(u, v, displayFreq, contrast, duty, wf, curve);
                            painter.fillColor = Color.Lerp(c1, c2, s);
                            painter.BeginPath();
                            painter.MoveTo(new Vector2(padX + c * cwPx, stripTop + r * rhPx));
                            painter.LineTo(new Vector2(padX + (c + 1) * cwPx + 0.4f, stripTop + r * rhPx));
                            painter.LineTo(new Vector2(padX + (c + 1) * cwPx + 0.4f, stripTop + (r + 1) * rhPx + 0.4f));
                            painter.LineTo(new Vector2(padX + c * cwPx, stripTop + (r + 1) * rhPx + 0.4f));
                            painter.ClosePath();
                            painter.Fill();
                        }
                    }
                }
                else if (wf == "RandomDots")
                {
                    Color meanBg = Color.Lerp(c1, c2, 0.5f - 0.5f * contrast);
                    painter.fillColor = meanBg;
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(padX, stripTop));
                    painter.LineTo(new Vector2(padX + stripW, stripTop));
                    painter.LineTo(new Vector2(padX + stripW, stripTop + stripH));
                    painter.LineTo(new Vector2(padX, stripTop + stripH));
                    painter.ClosePath();
                    painter.Fill();

                    int dotCols = Mathf.Clamp(Mathf.RoundToInt(Mathf.Max(4f, displayFreq) * 2.2f), 10, 44);
                    int dotRows = 5;
                    Color dotCol = Color.Lerp(c1, c2, 0.5f + 0.5f * contrast);
                    float cellW = stripW / dotCols;
                    float cellH = stripH / dotRows;
                    float dotR = Mathf.Clamp(Mathf.Min(cellW, cellH) * Mathf.Lerp(0.14f, 0.42f, duty), 1.4f, 6.5f);
                    painter.fillColor = dotCol;
                    for (int r = 0; r < dotRows; r++)
                    {
                        for (int c = 0; c < dotCols; c++)
                        {
                            float hx = Mathf.Repeat(Mathf.Sin(c * 12.9898f + r * 78.233f) * 43758.5453f, 1f);
                            float hy = Mathf.Repeat(Mathf.Sin(c * 39.3468f + r * 11.135f) * 24634.6345f, 1f);
                            Vector2 pt = new Vector2(
                                padX + (c + 0.2f + 0.6f * hx) * cellW,
                                stripTop + (r + 0.2f + 0.6f * hy) * cellH);
                            painter.BeginPath();
                            painter.Arc(pt, dotR, 0f, 360f);
                            painter.Fill();
                        }
                    }
                }
                else
                {
                    int samples = Mathf.Clamp(Mathf.RoundToInt(stripW * 0.65f), 96, 220);
                    float colW = stripW / samples;
                    for (int i = 0; i < samples; i++)
                    {
                        float u = (i + 0.5f) / samples;
                        float s = SinusoidalGrating.EvaluateGratingSample(u, 0.5f, displayFreq, contrast, duty, wf, curve);
                        painter.fillColor = Color.Lerp(c1, c2, s);
                        painter.BeginPath();
                        painter.MoveTo(new Vector2(padX + i * colW, stripTop));
                        painter.LineTo(new Vector2(padX + (i + 1) * colW + 0.5f, stripTop));
                        painter.LineTo(new Vector2(padX + (i + 1) * colW + 0.5f, stripTop + stripH));
                        painter.LineTo(new Vector2(padX + i * colW, stripTop + stripH));
                        painter.ClosePath();
                        painter.Fill();
                    }
                }

                // Subtle frame + 0° North center hairline on panoramic strip
                painter.strokeColor = new Color(0.24f, 0.34f, 0.45f, 0.9f);
                painter.lineWidth = 1f;
                painter.BeginPath();
                painter.MoveTo(new Vector2(padX, stripTop));
                painter.LineTo(new Vector2(padX + stripW, stripTop));
                painter.LineTo(new Vector2(padX + stripW, stripTop + stripH));
                painter.LineTo(new Vector2(padX, stripTop + stripH));
                painter.ClosePath();
                painter.Stroke();

                float midX = padX + stripW * 0.5f;
                painter.strokeColor = new Color(0.18f, 0.83f, 0.75f, 0.75f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(midX, stripTop));
                painter.LineTo(new Vector2(midX, stripTop + stripH));
                painter.Stroke();

                // Divider line between panoramic strip and drum ring section
                painter.strokeColor = new Color(0.18f, 0.25f, 0.33f, 0.75f);
                painter.BeginPath();
                painter.MoveTo(new Vector2(padX, 115f));
                painter.LineTo(new Vector2(w - padX, 115f));
                painter.Stroke();

                // 2. Top-down 360° Drum Ring & Animal Heading + Velocity Arrow (bottom-left)
                Vector2 drumCenter = new Vector2(64f, 169f);
                float drumR = 40f;
                int segs = 48;
                painter.lineWidth = 6.5f;
                float ringCycles = Mathf.Clamp(displayFreq, 1f, 20f);
                for (int s = 0; s < segs; s++)
                {
                    float a0 = s * 360f / segs;
                    float a1 = (s + 1) * 360f / segs + 0.6f;
                    float sample = SinusoidalGrating.EvaluateGratingSample((s + 0.5f) / segs, 0.5f, ringCycles, contrast, duty, wf == "RandomDots" ? "Square" : wf, curve);
                    painter.strokeColor = Color.Lerp(c1, c2, sample);
                    painter.BeginPath();
                    painter.Arc(drumCenter, drumR, a0, a1);
                    painter.Stroke();
                }

                // Drum ring outline
                painter.lineWidth = 1f;
                painter.strokeColor = new Color(0.32f, 0.45f, 0.58f, 0.9f);
                painter.BeginPath();
                painter.Arc(drumCenter, drumR + 3.5f, 0f, 360f);
                painter.Stroke();

                // Animal heading indicator at origin (pointing +Z North = up)
                painter.strokeColor = new Color(0.18f, 0.83f, 0.75f, 0.95f);
                painter.lineWidth = 2f;
                painter.BeginPath();
                painter.MoveTo(drumCenter + new Vector2(0f, 6f));
                painter.LineTo(drumCenter + new Vector2(0f, -15f));
                painter.MoveTo(drumCenter + new Vector2(-4f, -10f));
                painter.LineTo(drumCenter + new Vector2(0f, -15f));
                painter.LineTo(drumCenter + new Vector2(4f, -10f));
                painter.Stroke();

                painter.fillColor = new Color(0.95f, 0.97f, 1f, 1f);
                painter.BeginPath();
                painter.Arc(drumCenter, 3.2f, 0f, 360f);
                painter.Fill();

                // Rotation velocity arc inside drum
                if (Mathf.Abs(speed) > 0.01f)
                {
                    float arcR = drumR - 11f;
                    painter.strokeColor = new Color(0.37f, 0.92f, 0.83f, 0.95f);
                    painter.lineWidth = 2f;
                    // UI Toolkit Painter2D Arc angles: 0° = +X right, +90° = +Y down (clockwise on screen!)
                    float startDeg = -135f;
                    float endDeg = -45f;
                    painter.BeginPath();
                    painter.Arc(drumCenter, arcR, startDeg, endDeg);
                    painter.Stroke();

                    float tipDeg = cw ? endDeg : startDeg;
                    float tipRad = tipDeg * Mathf.Deg2Rad;
                    Vector2 tip = drumCenter + new Vector2(Mathf.Cos(tipRad), Mathf.Sin(tipRad)) * arcR;
                    Vector2 tangent = cw
                        ? new Vector2(-Mathf.Sin(tipRad), Mathf.Cos(tipRad))
                        : new Vector2(Mathf.Sin(tipRad), -Mathf.Cos(tipRad));
                    Vector2 normal = new Vector2(-tangent.y, tangent.x);
                    painter.BeginPath();
                    painter.MoveTo(tip - tangent * 6f + normal * 3.5f);
                    painter.LineTo(tip);
                    painter.LineTo(tip - tangent * 6f - normal * 3.5f);
                    painter.Stroke();
                }
            };

            // 4 Metric Tiles below canvas
            var metricsGrid = new VisualElement();
            metricsGrid.style.flexDirection = FlexDirection.Row;
            metricsGrid.style.flexWrap = Wrap.Wrap;
            metricsGrid.style.marginTop = 10;
            stageCard.Add(metricsGrid);

            (VisualElement cell, Label valueLbl) MakeMetricTile(string caption, bool lastInRow = false)
            {
                var box = new VisualElement();
                box.style.flexGrow = 1;
                box.style.flexBasis = 92;
                box.style.minWidth = 82;
                box.style.paddingTop = 7;
                box.style.paddingBottom = 7;
                box.style.paddingLeft = 9;
                box.style.paddingRight = 9;
                box.style.marginRight = lastInRow ? 0 : 6;
                box.style.marginBottom = 6;
                box.style.backgroundColor = new Color(0.055f, 0.078f, 0.11f, 1f);
                box.style.borderTopWidth = 1; box.style.borderBottomWidth = 1;
                box.style.borderLeftWidth = 1; box.style.borderRightWidth = 1;
                box.style.borderTopColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                box.style.borderBottomColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                box.style.borderLeftColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                box.style.borderRightColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                box.style.borderTopLeftRadius = 7; box.style.borderTopRightRadius = 7;
                box.style.borderBottomLeftRadius = 7; box.style.borderBottomRightRadius = 7;

                var capLbl = new Label(caption);
                capLbl.style.fontSize = 10;
                capLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                capLbl.style.color = new Color(0.61f, 0.68f, 0.76f);
                capLbl.style.marginBottom = 2;
                box.Add(capLbl);

                var valLbl = new Label("—");
                valLbl.style.fontSize = 13;
                valLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                valLbl.style.color = new Color(0.95f, 0.96f, 0.98f);
                box.Add(valLbl);
                return (box, valLbl);
            }

            var tileWl = MakeMetricTile("WAVELENGTH λ");
            var tileSf = MakeMetricTile("SPATIAL FREQ");
            var tileTf = MakeMetricTile("TEMPORAL FREQ");
            var tileTotal = MakeMetricTile("PROTOCOL", lastInRow: true);
            metricsGrid.Add(tileWl.cell);
            metricsGrid.Add(tileSf.cell);
            metricsGrid.Add(tileTf.cell);
            metricsGrid.Add(tileTotal.cell);

            // Interactive Timeline Strip of all gratings in stimuli[]
            var timelineHeader = Row();
            timelineHeader.style.justifyContent = Justify.SpaceBetween;
            timelineHeader.style.marginTop = 6;
            timelineHeader.style.marginBottom = 4;
            var timelineEyebrow = WorkbenchComponents.GroupEyebrow("Stimulus Timeline");
            timelineEyebrow.style.marginTop = 0;
            timelineEyebrow.style.marginBottom = 0;
            timelineHeader.Add(timelineEyebrow);

            var loopBadge = Pill("Single pass", "muted-pill");
            timelineHeader.Add(loopBadge);
            stageCard.Add(timelineHeader);

            var timelineStrip = new VisualElement { name = "optomotor-timeline-strip" };
            timelineStrip.style.flexDirection = FlexDirection.Row;
            timelineStrip.style.alignItems = Align.Stretch;
            timelineStrip.style.height = 30;
            timelineStrip.style.width = Length.Percent(100);
            stageCard.Add(timelineStrip);

            void RefreshVisualStage()
            {
                var arr = CurrentStimuli();
                var curP = CurrentPayload();
                bool loops = ExperimentBlocks.Flag(curP?["loop"]);
                loopBadge.text = loops ? "Loops" : "Single pass";

                if (arr.Count == 0)
                {
                    activeBadge.text = "0 gratings";
                    readoutPrimary.text = "No grating configured";
                    readoutSecondary.text = "Add a grating or generate a parameter sweep.";
                    readoutTertiary.text = "";
                    tileWl.valueLbl.text = "—";
                    tileSf.valueLbl.text = "—";
                    tileTf.valueLbl.text = "—";
                    tileTotal.valueLbl.text = "0 steps";
                    timelineStrip.Clear();
                    canvas.MarkDirtyRepaint();
                    return;
                }

                int idx = Mathf.Clamp(focusedOptomotorIndex, 0, arr.Count - 1);
                focusedOptomotorIndex = idx;
                var stim = arr[idx] as JObject ?? new JObject();

                double spd = ExperimentBlocks.Number(stim["speed"], 20);
                double cyc = ExperimentBlocks.Number(stim["frequency"], 8);
                double dur = ExperimentBlocks.Number(stim["duration"], 5);
                double con = ExperimentBlocks.Number(stim["contrast"], 1);
                double duty = ExperimentBlocks.Number(stim["dutyCycle"], 0.5);
                bool cw = ExperimentBlocks.Flag(stim["clockwise"], true);
                string axis = (string)stim["rotationAxis"] ?? "Yaw";
                string wf = SinusoidalGrating.NormalizeWaveform((string)stim["waveform"]);
                double wl = OptomotorStudioMath.SpatialWavelengthDeg(cyc);
                double sf = OptomotorStudioMath.SpatialFrequencyCpd(cyc);
                double tf = OptomotorStudioMath.TemporalFrequencyHz(spd, cyc);
                double totalSec = arr.OfType<JObject>().Sum(s => Math.Max(0.1, ExperimentBlocks.Number(s["duration"], 5)));

                activeBadge.text = $"Grating {(idx + 1):00} / {arr.Count:00}";
                bool isPause = Math.Abs(spd) < 1e-4 && con < 1e-4;
                readoutPrimary.text = isPause
                    ? $"Baseline Pause · {dur:0.##} s"
                    : $"{wf} · {axis} {(cw ? "CW" : "CCW")} ({(cw ? "+" : "−")}{Math.Abs(spd):0.##} °/s)";
                readoutSecondary.text = $"{cyc:0.##} cycles/360° · Contrast {con * 100:0}% · Duty {duty * 100:0}%";

                bool clYaw = ExperimentBlocks.Flag(stim["closedLoopOrientation"]);
                bool clPos = ExperimentBlocks.Flag(stim["closedLoopPosition"]);
                string c1Hex = ((string)stim["color1"] ?? "#000000").ToUpperInvariant();
                string c2Hex = ((string)stim["color2"] ?? "#FFFFFF").ToUpperInvariant();
                readoutTertiary.text = $"{c1Hex} / {c2Hex} · {(clYaw || clPos ? "Closed-loop" : "Open-loop drum")}";

                tileWl.valueLbl.text = $"{wl:0.#}°";
                tileSf.valueLbl.text = $"{sf:0.000} cpd";
                tileTf.valueLbl.text = $"{tf:0.##} Hz";
                tileTotal.valueLbl.text = $"{arr.Count} · {ExperimentBlocks.Time(totalSec)}";

                timelineStrip.Clear();
                int segLimit = Math.Min(arr.Count, 24);
                for (int i = 0; i < segLimit; i++)
                {
                    if (!(arr[i] is JObject sObj)) continue;
                    int segIdx = i;
                    double sDur = Math.Max(0.2, ExperimentBlocks.Number(sObj["duration"], 5));
                    double sSpd = ExperimentBlocks.Number(sObj["speed"], 20);
                    double sCon = ExperimentBlocks.Number(sObj["contrast"], 1);
                    bool sCw = ExperimentBlocks.Flag(sObj["clockwise"], true);
                    bool sPause = Math.Abs(sSpd) < 1e-4 && sCon < 1e-4;
                    bool isSel = segIdx == idx;

                    var segBtn = new Button(() => FocusOptomotorGrating(segIdx, expandAndScroll: true))
                    {
                        name = "optomotor-timeline-seg-" + segIdx,
                        text = arr.Count <= 10 ? (sPause ? "·" : (segIdx + 1).ToString("00", CultureInfo.InvariantCulture)) : "",
                        tooltip = $"Grating {(segIdx + 1):00}: {(sPause ? "Pause" : $"{SinusoidalGrating.NormalizeWaveform((string)sObj["waveform"])} {(sCw ? "CW" : "CCW")} {sSpd:0.#} °/s")} ({sDur:0.#} s) — click to inspect"
                    };
                    segBtn.style.flexGrow = Mathf.Clamp((float)(sDur / Math.Max(0.2, totalSec)) * segLimit, 0.45f, 4f);
                    segBtn.style.flexBasis = 0;
                    segBtn.style.minWidth = 10;
                    segBtn.style.height = 28;
                    segBtn.style.minHeight = 28;
                    segBtn.style.marginLeft = i == 0 ? 0 : 2;
                    segBtn.style.marginRight = 0;
                    segBtn.style.marginTop = 0;
                    segBtn.style.marginBottom = 0;
                    segBtn.style.paddingLeft = 2;
                    segBtn.style.paddingRight = 2;
                    segBtn.style.paddingTop = 0;
                    segBtn.style.paddingBottom = 0;
                    segBtn.style.fontSize = 10;
                    segBtn.style.borderTopLeftRadius = 5; segBtn.style.borderTopRightRadius = 5;
                    segBtn.style.borderBottomLeftRadius = 5; segBtn.style.borderBottomRightRadius = 5;

                    if (isSel)
                    {
                        segBtn.style.backgroundColor = new Color(0.06f, 0.46f, 0.43f, 1f);
                        segBtn.style.borderTopColor = new Color(0.18f, 0.83f, 0.75f, 1f);
                        segBtn.style.borderBottomColor = new Color(0.18f, 0.83f, 0.75f, 1f);
                        segBtn.style.borderLeftColor = new Color(0.18f, 0.83f, 0.75f, 1f);
                        segBtn.style.borderRightColor = new Color(0.18f, 0.83f, 0.75f, 1f);
                        segBtn.style.borderTopWidth = 2; segBtn.style.borderBottomWidth = 2;
                        segBtn.style.borderLeftWidth = 2; segBtn.style.borderRightWidth = 2;
                    }
                    else if (sPause)
                    {
                        segBtn.style.backgroundColor = new Color(0.09f, 0.12f, 0.16f, 1f);
                        segBtn.style.borderTopColor = new Color(0.18f, 0.24f, 0.31f, 1f);
                        segBtn.style.borderBottomColor = new Color(0.18f, 0.24f, 0.31f, 1f);
                        segBtn.style.borderLeftColor = new Color(0.18f, 0.24f, 0.31f, 1f);
                        segBtn.style.borderRightColor = new Color(0.18f, 0.24f, 0.31f, 1f);
                    }
                    else
                    {
                        segBtn.style.backgroundColor = sCw ? new Color(0.11f, 0.20f, 0.27f, 1f) : new Color(0.14f, 0.18f, 0.29f, 1f);
                        segBtn.style.borderTopColor = new Color(0.22f, 0.34f, 0.45f, 1f);
                        segBtn.style.borderBottomColor = new Color(0.22f, 0.34f, 0.45f, 1f);
                        segBtn.style.borderLeftColor = new Color(0.22f, 0.34f, 0.45f, 1f);
                        segBtn.style.borderRightColor = new Color(0.22f, 0.34f, 0.45f, 1f);
                    }
                    timelineStrip.Add(segBtn);
                }

                canvas.MarkDirtyRepaint();
            }

            refreshOptomotorVisualStage = RefreshVisualStage;
            stageCard.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (refreshOptomotorVisualStage == RefreshVisualStage)
                    refreshOptomotorVisualStage = null;
            });
            BindViewState(stageCard, RefreshVisualStage);
            RefreshVisualStage();
        }

        private VisualElement BuildInlineHexSwatchControl(ConfigDocument doc, string[] parts, string key, Action onTouch = null)
        {
            string CurrentHex() => ConfigDocument.At(doc.Root, parts)?.ToString() ?? (key == "color1" ? "#000000" : "#FFFFFF");
            Color CurrentColor() => ColorUtility.TryParseHtmlString(CurrentHex(), out var parsed) ? parsed : (key == "color1" ? Color.black : Color.white);

            var row = Row("color-control");
            var swatch = new Button(() =>
            {
                onTouch?.Invoke();
                ShowRuntimeColorDialog(CurrentColor(), false, chosen =>
                    StudioEdit(doc, r => AssignAt(r, parts, new JValue("#" + ColorUtility.ToHtmlStringRGB(chosen))), false));
            })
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
                onTouch?.Invoke();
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
            var dialog = OpenModal("Optomotor Sweep Builder",
                "Generate logarithmic or linear grating sweeps with optional CW/CCW counterbalancing and baseline pauses.");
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
                previewLabel.text = $"Generates {generated.Count} gratings · {ExperimentBlocks.Time(totalSeconds)} · TF {minTf:0.##}–{maxTf:0.##} Hz";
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
                focusedOptomotorIndex = 0;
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
