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

            var card = new VisualElement { name = "optomotor-studio" };
            card.AddToClassList("property-card");
            parent.Add(card);

            var head = Row("property-card-header");
            card.Add(head);
            head.Add(new WorkbenchIcon("settings"));
            var title = new Label("Optomotor Grating Drum");
            title.AddToClassList("property-card-title");
            head.Add(title);

            var countBadge = Pill("", "accent");
            countBadge.name = "optomotor-stimuli-summary";
            head.Add(countBadge);
            BindViewState(countBadge, () =>
            {
                var arr = Stimuli(selected.Root) ?? new JArray();
                double totalSec = arr.OfType<JObject>().Sum(s => ExperimentBlocks.Number(s["duration"], 5));
                countBadge.text = arr.Count + (arr.Count == 1 ? " grating · " : " gratings · ") + ExperimentBlocks.Time(totalSec);
            });

            var sweepBtn = StudioButton("Sweep Builder…", "auto", () => ShowOptomotorSweepModal(prefix), "quiet");
            sweepBtn.name = "open-optomotor-sweep";
            sweepBtn.tooltip = "Generate logarithmic or linear spatial-frequency, speed, or contrast sweeps with optional CW/CCW counterbalancing and baseline pauses.";
            head.Add(sweepBtn);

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
                ((JArray)ConfigDocument.At(root, stimuliPath)).Add(created);
            }), "primary");
            addBtn.name = "add-optomotor-grating";
            addBtn.tooltip = "Append a new visual grating step to this optomotor sequence.";
            head.Add(addBtn);

            var globalRow = Row();
            globalRow.style.flexWrap = Wrap.Wrap;
            globalRow.style.marginBottom = 8;
            if (schema["properties"]?["loop"] != null || payload["loop"] != null)
                globalRow.Add(Setting(selected, prefix.Concat(new[] { "loop" }).ToArray(), ConfigSchema.Child(schema, "loop"), payload, schema));
            if (schema["properties"]?["durationSeconds"] != null && ExperimentBlocks.Phased((JObject)selected.Root))
                globalRow.Add(Setting(selected, prefix.Concat(new[] { "durationSeconds" }).ToArray(), ConfigSchema.Child(schema, "durationSeconds"), payload, schema));
            card.Add(globalRow);

            var stimuli = payload["stimuli"] as JArray ?? new JArray();
            if (stimuli.Count == 0)
            {
                var empty = new Label("No grating stimuli configured yet. Choose Add Grating or open Sweep Builder to create a protocol.");
                empty.AddToClassList("quiet-hint");
                card.Add(empty);
                return;
            }

            for (int index = 0; index < stimuli.Count; index++)
            {
                if (!(stimuli[index] is JObject stim)) continue;
                int slot = index;
                string[] itemPath = stimuliPath.Concat(new[] { slot.ToString(CultureInfo.InvariantCulture) }).ToArray();

                var itemCard = new VisualElement { name = "optomotor-grating-" + slot };
                itemCard.AddToClassList("grating-card");
                card.Add(itemCard);

                var itemHead = Row("grating-card-header");
                itemCard.Add(itemHead);
                var badge = new Label((slot + 1).ToString("00"));
                badge.AddToClassList("block-number");
                itemHead.Add(badge);

                var itemTitle = new Label();
                itemTitle.AddToClassList("object-name");
                itemHead.Add(itemTitle);

                var upBtn = IconButton("up", "Move grating up", () => StudioEdit(selected, root =>
                {
                    var arr = Stimuli(root);
                    if (arr == null || slot <= 0 || slot >= arr.Count) return;
                    var token = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot - 1, token);
                }));
                upBtn.SetEnabled(slot > 0);
                itemHead.Add(upBtn);

                var downBtn = IconButton("down", "Move grating down", () => StudioEdit(selected, root =>
                {
                    var arr = Stimuli(root);
                    if (arr == null || slot < 0 || slot >= arr.Count - 1) return;
                    var token = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot + 1, token);
                }));
                downBtn.SetEnabled(slot < stimuli.Count - 1);
                itemHead.Add(downBtn);

                itemHead.Add(IconButton("copy", "Duplicate grating", () => StudioEdit(selected, root =>
                {
                    var arr = Stimuli(root);
                    arr?.Insert(slot + 1, arr[slot].DeepClone());
                })));
                var trashBtn = IconButton("trash", "Remove grating", () => StudioEdit(selected, root =>
                {
                    var arr = Stimuli(root);
                    if (arr != null && arr.Count > 1) arr.RemoveAt(slot);
                }));
                trashBtn.SetEnabled(stimuli.Count > 1);
                itemHead.Add(trashBtn);

                var metricsRow = Row("grating-metrics");
                itemCard.Add(metricsRow);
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
                        ? (ExperimentBlocks.Number(current["contrast"], 1) >= 0.99 ? "Square (auto)" : "Sine (auto)")
                        : wf;
                    itemTitle.text = $"{ax} · {(cw ? "Clockwise" : "Counter-clockwise")} · {spd:0.##} °/s · {dur:0.##} s · {wfShort}";
                    wavelengthPill.text = $"λ = {OptomotorStudioMath.SpatialWavelengthDeg(cyc):0.##}°/cycle";
                    cpdPill.text = $"SF = {OptomotorStudioMath.SpatialFrequencyCpd(cyc):0.0000} cpd";
                    tfPill.text = $"TF = {OptomotorStudioMath.TemporalFrequencyHz(spd, cyc):0.##} Hz";
                }
                BindViewState(itemCard, RefreshGratingSummary);

                // Waveform + Axis + Direction quick bar
                var modeBar = Row();
                modeBar.style.flexWrap = Wrap.Wrap;
                modeBar.style.marginBottom = 6;
                itemCard.Add(modeBar);

                var wfChoices = OptomotorStudioMath.WaveformChoices.ToList();
                string initialWf = OptomotorStudioMath.SelectedWaveformOption(stim);
                if (!wfChoices.Contains(initialWf)) wfChoices.Add(initialWf);
                var wfDropdown = new DropdownField("Waveform", wfChoices, wfChoices.IndexOf(initialWf))
                {
                    name = "optomotor-waveform-" + slot,
                    tooltip = ConfigParameterHelp.Description("waveform", itemPath.Concat(new[] { "waveform" }).ToArray(), ConfigSchema.Child(itemSchema, "waveform"))
                };
                wfDropdown.style.width = 276;
                wfDropdown.style.marginRight = 10;
                wfDropdown.labelElement.style.minWidth = 72;
                wfDropdown.labelElement.style.width = 72;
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
                modeBar.Add(wfDropdown);

                // Segmented Rotation Axis bar (Yaw / Pitch / Roll)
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
                modeBar.Add(axisBar);

                // Segmented Direction bar (CW / CCW)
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
                modeBar.Add(dirBar);

                // Core numeric parameters + Hex color swatches
                var grid = new VisualElement();
                grid.AddToClassList("settings-grid");
                itemCard.Add(grid);

                foreach (string key in new[] { "duration", "speed", "frequency", "contrast", "dutyCycle" })
                    grid.Add(Setting(selected, itemPath.Concat(new[] { key }).ToArray(), ConfigSchema.Child(itemSchema, key), stim, itemSchema));

                foreach (string colorKey in new[] { "color1", "color2" })
                    grid.Add(BuildHexColorSetting(selected, itemPath.Concat(new[] { colorKey }).ToArray(), colorKey, ConfigSchema.Child(itemSchema, colorKey)));

                var extras = new Foldout { text = "Closed-loop & phase options", value = false };
                extras.AddToClassList("editor-disclosure");
                itemCard.Add(extras);
                var extraGrid = new VisualElement();
                extraGrid.AddToClassList("settings-grid");
                extras.Add(extraGrid);
                foreach (string key in new[] { "closedLoopOrientation", "closedLoopPosition" })
                    extraGrid.Add(Setting(selected, itemPath.Concat(new[] { key }).ToArray(), ConfigSchema.Child(itemSchema, key), stim, itemSchema));

                var resetSwitch = StateSwitch(ExperimentBlocks.Flag(stim["resetPhase"]), on => StudioEdit(selected, root =>
                {
                    var target = ConfigDocument.At(root, itemPath) as JObject;
                    if (target == null) return;
                    if (on) target["resetPhase"] = true;
                    else target.Remove("resetPhase");
                }, false), $"optomotor-reset-phase-{slot}");
                resetSwitch.text = "Reset phase on step start";
                resetSwitch.tooltip = ConfigParameterHelp.Description("resetPhase", itemPath.Concat(new[] { "resetPhase" }).ToArray(), null);
                extraGrid.Add(resetSwitch);
            }
        }

        private VisualElement BuildHexColorSetting(ConfigDocument doc, string[] parts, string key, JObject schema)
        {
            var setting = new VisualElement { name = "setting-" + string.Join("-", parts) };
            setting.AddToClassList("studio-setting");
            setting.AddToClassList("color-setting");
            var label = Row("setting-label");
            setting.Add(label);
            var caption = new Label(key == "color1" ? "Grating color 1" : key == "color2" ? "Grating color 2" : Pretty(key));
            caption.AddToClassList("setting-title");
            label.Add(caption);
            setting.tooltip = ConfigParameterHelp.Description(key, parts, schema);
            caption.tooltip = setting.tooltip;

            string CurrentHex() => ConfigDocument.At(doc.Root, parts)?.ToString() ?? (key == "color1" ? "#000000" : "#FFFFFF");
            Color CurrentColor() => ColorUtility.TryParseHtmlString(CurrentHex(), out var parsed) ? parsed : (key == "color1" ? Color.black : Color.white);

            var row = Row("color-control");
            var swatch = new Button(() => ShowRuntimeColorDialog(CurrentColor(), false, chosen =>
                StudioEdit(doc, r => AssignAt(r, parts, new JValue("#" + ColorUtility.ToHtmlStringRGB(chosen))), false)))
            {
                name = "hex-swatch-" + string.Join("-", parts),
                tooltip = "Choose grating endpoint color or enter #RRGGBB hex."
            };
            swatch.AddToClassList("runtime-color-swatch");
            var icon = new WorkbenchIcon("palette");
            swatch.Add(icon);
            row.Add(swatch);

            var hexField = new TextField { value = CurrentHex(), isDelayed = true, name = "hex-input-" + string.Join("-", parts) };
            hexField.style.width = 88;
            BindDelayedText(hexField, entered =>
            {
                string trimmed = (entered ?? "").Trim();
                if (!trimmed.StartsWith("#", StringComparison.Ordinal)) trimmed = "#" + trimmed;
                if (!ColorUtility.TryParseHtmlString(trimmed, out _))
                    throw new ArgumentException("Enter a valid #RRGGBB hex color.");
                StudioEdit(doc, r => AssignAt(r, parts, new JValue(trimmed.ToUpperInvariant())), false);
            });
            row.Add(hexField);
            setting.Add(row);

            BindViewState(row, () =>
            {
                Color c = CurrentColor();
                swatch.style.backgroundColor = c;
                icon.style.color = c.grayscale > 0.55f ? Color.black : Color.white;
                RefreshBoundText(hexField, CurrentHex());
            });
            return setting;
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

            void StyleModalField(VisualElement field, float minWidth = 180f)
            {
                field.style.flexDirection = FlexDirection.Column;
                field.style.alignItems = Align.Stretch;
                field.style.flexGrow = 1;
                field.style.flexBasis = minWidth;
                field.style.minWidth = minWidth;
                field.style.marginRight = 10;
                field.style.marginBottom = 8;
                var lbl = field.Q<Label>(className: "unity-base-field__label");
                if (lbl != null)
                {
                    lbl.style.minWidth = 0;
                    lbl.style.width = StyleKeyword.Auto;
                    lbl.style.marginBottom = 4;
                }
            }

            var topRow = Row(); topRow.style.flexWrap = Wrap.Wrap;
            var paramLabels = new List<string> { "Spatial cycles (/360°)", "Angular speed (°/s)", "Contrast (0–1)" };
            var paramKeys = new[] { "frequency", "speed", "contrast" };
            var paramField = new DropdownField("Sweep parameter", paramLabels, 0) { name = "sweep-parameter" };
            var scaleField = new DropdownField("Spacing", new List<string> { "Logarithmic", "Linear" }, 0) { name = "sweep-scale" };
            StyleModalField(paramField, 240f); StyleModalField(scaleField, 180f);
            topRow.Add(paramField); topRow.Add(scaleField);
            scroll.Add(topRow);

            var rangeRow = Row(); rangeRow.style.flexWrap = Wrap.Wrap;
            var startField = new TextField("Start value") { name = "sweep-start", value = "2" };
            var endField = new TextField("End value") { name = "sweep-end", value = "32" };
            var stepsField = new IntegerField("Steps (2–32)") { name = "sweep-steps", value = 5 };
            StyleModalField(startField, 150f); StyleModalField(endField, 150f); StyleModalField(stepsField, 150f);
            rangeRow.Add(startField); rangeRow.Add(endField); rangeRow.Add(stepsField);
            scroll.Add(rangeRow);

            var fixedRow = Row(); fixedRow.style.flexWrap = Wrap.Wrap;
            var fixedCycles = new TextField("Fixed cycles (/360°)") { name = "sweep-fixed-cycles", value = "8" };
            var fixedSpeed = new TextField("Fixed speed (°/s)") { name = "sweep-fixed-speed", value = "30" };
            var fixedContrast = new TextField("Fixed contrast (0–1)") { name = "sweep-fixed-contrast", value = "1" };
            StyleModalField(fixedCycles, 160f); StyleModalField(fixedSpeed, 160f); StyleModalField(fixedContrast, 160f);
            fixedRow.Add(fixedCycles); fixedRow.Add(fixedSpeed); fixedRow.Add(fixedContrast);
            scroll.Add(fixedRow);

            var visualRow = Row(); visualRow.style.flexWrap = Wrap.Wrap;
            var waveformField = new DropdownField("Waveform", OptomotorStudioMath.WaveformChoices.ToList(), 1) { name = "sweep-waveform" };
            var axisField = new DropdownField("Rotation axis", OptomotorStudioMath.AxisChoices.ToList(), 0) { name = "sweep-axis" };
            StyleModalField(waveformField, 220f); StyleModalField(axisField, 180f);
            visualRow.Add(waveformField); visualRow.Add(axisField);
            scroll.Add(visualRow);

            var timingRow = Row(); timingRow.style.flexWrap = Wrap.Wrap;
            var durationField = new TextField("Stimulus duration (s)") { name = "sweep-duration", value = "8" };
            var pauseField = new TextField("Inter-trial baseline (s)") { name = "sweep-pause", value = "4" };
            pauseField.tooltip = "Inserts a 0 °/s, 0-contrast uniform pause step between grating presentations (0 disables pauses).";
            StyleModalField(durationField, 200f); StyleModalField(pauseField, 200f);
            timingRow.Add(durationField); timingRow.Add(pauseField);
            scroll.Add(timingRow);

            var previewLabel = new Label { name = "sweep-preview-summary" };
            previewLabel.AddToClassList("grating-metric-pill");
            previewLabel.style.alignSelf = Align.FlexStart;
            previewLabel.style.marginTop = 8;
            previewLabel.style.marginBottom = 8;

            Toggle counterbalance = null, shuffle = null;
            var flagsRow = Row(); flagsRow.style.flexWrap = Wrap.Wrap; flagsRow.style.marginTop = 4; flagsRow.style.marginBottom = 4;
            counterbalance = StateSwitch(true, _ => RefreshSweepPreview(), "sweep-counterbalance");
            counterbalance.text = "Counterbalance CW & CCW";
            counterbalance.style.marginRight = 18;
            shuffle = StateSwitch(false, _ => RefreshSweepPreview(), "sweep-shuffle");
            shuffle.text = "Shuffle trial order";
            flagsRow.Add(counterbalance); flagsRow.Add(shuffle);
            scroll.Add(flagsRow);
            scroll.Add(previewLabel);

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

            var actions = Row();
            dialog.Add(actions);
            var apply = StudioButton("Generate gratings in this config", "auto", () =>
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
            actions.Add(apply);
        }
    }
}
