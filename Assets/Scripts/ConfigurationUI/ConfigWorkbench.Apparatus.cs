using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private string unconfiguredSystem, unconfiguredSequence;
        private int selectedApparatusRigIndex;

        private static readonly string[] InputLabels =
        {
            "Flying · Rekkefly",
            "Walking · HejjéTrac",
            "Flying · Kinefly (legacy)",
            "Walking · FicTrac (legacy)",
            "Playback · Tirbala"
        };
        private static readonly string[] InputValues = { "Rekkefly", "Hejjetrac", "Kinefly", "FicTrac", "Tirbala" };

        internal int SelectedApparatusRigIndex =>
            Mathf.Clamp(selectedApparatusRigIndex, 0, Math.Max(0, DesktopApparatusProfile.Rigs(Workspace.System.Root).Count() - 1));

        internal void SelectApparatusRig(int index)
        {
            selectedApparatusRigIndex = Mathf.Clamp(index, 0, Math.Max(0, DesktopApparatusProfile.Rigs(Workspace.System.Root).Count() - 1));
            BuildContent();
        }

        private void UseApparatusStyles()
        {
            var sheet = Resources.Load<StyleSheet>("ConfigurationUI/apparatus");
            if (sheet != null && !root.styleSheets.Contains(sheet))
                root.styleSheets.Add(sheet);
        }

        private int ApparatusDisplayFallback =>
            MainController.DefaultTargetDisplay(
                (JObject)ConfigSchema.EffectiveValue(Workspace.System.Root, Workspace.Schemas.Get("system"), true),
                Environment.GetCommandLineArgs());

        private int ApparatusOutputDisplay(JObject rig) =>
            DesktopApparatusProfile.OutputDisplay(Workspace.System.Root, rig, ApparatusDisplayFallback);

        private bool ApparatusConfigured => DesktopApparatusProfile.IsConfigured(Workspace.System.Root);

        private void EnsureDailyWorkspace()
        {
            if (ApparatusConfigured) return;
            if (DesktopQuickStart.IsQuickStart(Workspace)) return;
            unconfiguredSystem = Workspace.System.Path;
            unconfiguredSequence = Workspace.Sequence.Path;
            DesktopQuickStart.ApplyToWorkspace(Workspace, "flying", "night-sky", true);
            selected = Workspace.Sequence;
            path.Clear();
        }

        private string OwnedApparatusPath => Path.Combine(RuntimePaths.ConfigRoot, "Apparatus", "system.json");

        private void OpenApparatusConfiguration() => Select(Workspace.System);

        private void SwitchPhysicalHardwareMode(string targetPresentation)
        {
            RequireApplied();
            bool demo = DesktopQuickStart.IsQuickStart(Workspace) && DesktopQuickStart.IsDemo(Workspace);
            if (demo)
            {
                if (File.Exists(OwnedApparatusPath))
                {
                    ReviewExistingApparatus(OwnedApparatusPath, Path.Combine(RuntimePaths.ConfigRoot, "Apparatus", "sequence.json"));
                    if (DesktopApparatusProfile.Presentation(Workspace.System.Root) != targetPresentation)
                    {
                        if (targetPresentation == "monitors" && DesktopDisplay.SelectedDisplay != 0)
                            DesktopDisplay.SelectDisplay(0);
                        StudioEdit(Workspace.System, r => DesktopApparatusProfile.SetPresentation((JObject)r, targetPresentation), rebuild: true);
                    }
                }
                else
                {
                    BeginOwnedApparatus(targetPresentation);
                }
                return;
            }

            if (targetPresentation == "monitors" && DesktopDisplay.SelectedDisplay != 0)
                DesktopDisplay.SelectDisplay(0);
            StudioEdit(Workspace.System, r => DesktopApparatusProfile.SetPresentation((JObject)r, targetPresentation), rebuild: true);
        }

        private void BeginOwnedApparatus(string presentation)
        {
            RequireApplied();
            string destination = OwnedApparatusPath;
            if (!File.Exists(destination))
            {
                string mode = CurrentMovement, world = CurrentWorld;
                var sourceSystem = Workspace.System;
                var sourceSequence = Workspace.Sequence;
                var system = (JObject)sourceSystem.Root.DeepClone();
                DesktopApparatusProfile.Begin(system, presentation, true, ApparatusDisplayFallback);
                var fork = ApparatusStarterFiles.Fork(
                    (JObject)sourceSequence.Root,
                    RuntimePaths.ConfigRoot,
                    (reference, scene) => (JObject)Workspace.Open(reference, ConfigSchema.ForScene(scene)).Root,
                    DesktopQuickStart.SequenceDefaults(mode, world, true),
                    DesktopQuickStart.EnvironmentDefaults(mode, world));
                var marker = DesktopApparatusProfile.Marker(system);
                marker["createdFromDemo"] = true;
                marker["starterWorld"] = world;
                marker["starterSequence"] = Path.GetRelativePath(RuntimePaths.ConfigRoot, fork.SequencePath).Replace('\\', '/');
                marker["starterSequenceFingerprint"] = fork.SequenceFingerprint;
                marker["starterExperiment"] = fork.ExperimentReference;
                marker["starterExperimentFingerprint"] = fork.ExperimentFingerprint;
                marker["factoryStarter"] = fork.FactoryStarter;
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                using (var file = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(file, new System.Text.UTF8Encoding(false)))
                    writer.Write(system.ToString(Formatting.Indented) + "\n");

                if (sourceSystem.Dirty) sourceSystem.RevertToSaved();
                if (sourceSequence.Dirty) sourceSequence.RevertToSaved();
                foreach (var srcPath in fork.CopiedSources)
                {
                    var source = Workspace.Documents.FirstOrDefault(d => d.Path == srcPath);
                    if (source?.Dirty == true) source.RevertToSaved();
                }
            }
            bool wasQuickStart = DesktopQuickStart.IsQuickStart(Workspace);
            Workspace.SelectPrimary("system", destination);
            string sequence = Path.Combine(RuntimePaths.ConfigRoot, "Apparatus", "sequence.json");
            if (File.Exists(sequence) && wasQuickStart)
                Workspace.SelectPrimary("sequence", sequence);
            Select(Workspace.System);
        }

        private void ApplyUntouchedStarterMotion()
        {
            var system = (JObject)Workspace.System.Root;
            var marker = system[DesktopApparatusProfile.MarkerName] as JObject;
            if (marker == null || !DesktopApparatusProfile.Flag(marker["factoryStarter"])) return;
            string expectedSequence = (string)marker["starterSequenceFingerprint"], reference = (string)marker["starterExperiment"];
            string savedSequence = (string)marker["starterSequence"];
            if (string.IsNullOrEmpty(reference) || string.IsNullOrEmpty(savedSequence) ||
                Workspace.Sequence.Path != Path.GetFullPath(Path.Combine(RuntimePaths.ConfigRoot, savedSequence)) ||
                ApparatusStarterFiles.Fingerprint(Workspace.Sequence.Root) != expectedSequence) return;
            var experiment = Workspace.Documents.FirstOrDefault(d => d.Path == Path.GetFullPath(ExperimentConfigFiles.Resolve(reference)));
            if (experiment == null || !File.Exists(experiment.Path)) return;
            if (ApparatusStarterFiles.Fingerprint(experiment.Root) != (string)marker["starterExperimentFingerprint"]) return;
            var modes = DesktopApparatusProfile.Rigs(system).Select(r =>
                TrackerBackend.TryParse(r["closedLoopMode"]?.ToString(), out var value)
                    ? TrackerBackend.IsWalking(value) ? "walking" : TrackerBackend.IsFlight(value) ? "flying" : "other"
                    : "other").Distinct().ToList();
            if (modes.Count != 1 || modes[0] == "other") return;
            var defaults = DesktopQuickStart.EnvironmentDefaults(modes[0], (string)marker["starterWorld"] ?? "night-sky");
            experiment.Edit(r =>
            {
                foreach (string key in new[] { "closedLoopOrientation", "closedLoopPosition", "walkingPositionGain", "walkingOrientationGain", "autopilotEnabled", "autopilotSpeed", "aglHeight" })
                    r[key] = defaults[key].DeepClone();
            });
            Workspace.System.Edit(r => DesktopApparatusProfile.Marker((JObject)r)["starterExperimentFingerprint"] = ApparatusStarterFiles.Fingerprint(experiment.Root));
        }

        private void ReviewExistingApparatus(string system, string sequence = null)
        {
            RequireApplied();
            string currentSeq = Workspace.Sequence.Path;
            Workspace.SelectPrimary("system", system);
            bool usingQuickStartSeq = currentSeq.Replace('\\', '/').IndexOf("/QuickStart/", StringComparison.OrdinalIgnoreCase) >= 0;
            if (usingQuickStartSeq && !string.IsNullOrEmpty(sequence) && File.Exists(sequence))
                Workspace.SelectPrimary("sequence", sequence);
            Select(Workspace.System);
        }

        private List<string> ApparatusConfigurationErrors()
        {
            var errors = DesktopApparatusProfile.Validate(Workspace.System.Root, ApparatusDisplayFallback);
            if (Workspace.System.LoadError != null) errors.Add("Repair the system JSON before saving: " + Workspace.System.LoadError);
            errors.AddRange(ConfigSchema.Validate(Workspace.System.Root, Workspace.Schemas.Get("system")));
            return errors;
        }

        private void FinishApparatusConfiguration()
        {
            RequireApplied();
            var errors = ApparatusConfigurationErrors();
            if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
            ApplyUntouchedStarterMotion();
            Workspace.System.Edit(r => DesktopApparatusProfile.Complete((JObject)r, ApparatusDisplayFallback));
            Workspace.SaveAll();
            MainController.Instance?.ApplyIdleFrameTiming((JObject)Workspace.System.Root);
            DesktopQuickStart.RememberWorkspace(Workspace.System.Path, Workspace.Sequence.Path);
            ShowSessionHome();
            UpdateStatus("Rig setup saved. Review cohort animal IDs or start your experiment.");
        }

        private Button BuildRigModeCard(string title, string subtitle, string name, bool isSelected, Action onClick)
        {
            var card = Button("", onClick, "rig-mode-card");
            card.name = name;
            card.style.maxWidth = StyleKeyword.None;
            card.EnableInClassList("is-selected", isSelected);
            var titleLbl = new Label(title) { pickingMode = PickingMode.Ignore };
            titleLbl.AddToClassList("rig-mode-title");
            card.Add(titleLbl);
            var subLbl = new Label(subtitle) { pickingMode = PickingMode.Ignore };
            subLbl.AddToClassList("rig-mode-sub");
            card.Add(subLbl);
            card.tooltip = $"{title} — {subtitle}";
            return card;
        }

        private void BuildApparatusEditor()
        {
            UseApparatusStyles();
            var scroll = new ScrollView { name = "apparatus-scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("apparatus-scroll");
            body.Add(scroll);

            bool demo = DesktopQuickStart.IsQuickStart(Workspace) && DesktopQuickStart.IsDemo(Workspace);
            string output = demo ? "demo" : DesktopApparatusProfile.Presentation(Workspace.System.Root);

            // 1. Top 3-Mode Progressive Hardware Switcher
            scroll.Add(WorkbenchComponents.GroupEyebrow("1 · CHOOSE HARDWARE MODE"));
            var modeGrid = new VisualElement { name = "rig-mode-grid" };
            modeGrid.AddToClassList("rig-mode-grid");
            modeGrid.style.maxWidth = StyleKeyword.None;
            modeGrid.style.width = Length.Percent(100);
            modeGrid.Add(BuildRigModeCard(
                demo ? "Desktop Demo (No Hardware)" : "Desktop / Single-Screen",
                demo
                    ? "1 virtual rig on your screen with keyboard & simulated flight/walking. Saved physical rig files stay untouched."
                    : "Render each station's front view full-screen on a standard display while retaining saved LED & monitor calibrations.",
                "apparatus-output-desktop",
                demo || output == "desktop",
                () => { if (!demo) SwitchPhysicalHardwareMode("desktop"); }));

            modeGrid.Add(BuildRigModeCard(
                "LED Panel Arena",
                "Route VR1–VR16 camera faces (D/R/B/L/F/U) into exact pixel strips on physical LED outputs + native trackers.",
                "apparatus-output-led",
                !demo && output == "led",
                () => SwitchPhysicalHardwareMode("led")));

            modeGrid.Add(BuildRigModeCard(
                "Multi-Monitor Enclosure",
                "Calibrate 3- or 4-monitor enclosures per rig with native resolution & portrait/landscape orientation + live tracking.",
                "apparatus-output-monitors",
                !demo && output == "monitors",
                () => SwitchPhysicalHardwareMode("monitors")));
            scroll.Add(modeGrid);

            if (demo)
            {
                var introActions = Row();
                if (File.Exists(OwnedApparatusPath))
                {
                    var resumeBtn = StudioButton(
                        "Resume Saved Rig Setup →",
                        "system",
                        () => ReviewExistingApparatus(OwnedApparatusPath, Path.Combine(RuntimePaths.ConfigRoot, "Apparatus", "sequence.json")),
                        "primary");
                    resumeBtn.name = "apparatus-resume-saved";
                    introActions.Add(resumeBtn);
                }
                if (!string.IsNullOrEmpty(unconfiguredSystem) && File.Exists(unconfiguredSystem) &&
                    !string.Equals(Path.GetFullPath(unconfiguredSystem), Path.GetFullPath(OwnedApparatusPath), StringComparison.OrdinalIgnoreCase))
                {
                    var existing = StudioButton("Review existing system JSON", "file", () => ReviewExistingApparatus(unconfiguredSystem, unconfiguredSequence), "quiet");
                    existing.name = "apparatus-review-existing";
                    existing.tooltip = "Review " + unconfiguredSystem + " without resetting its geometry or native calibration.";
                    introActions.Add(existing);
                }

                var demoActiveCard = WorkbenchComponents.SectionCard(
                    "Desktop Demo Mode Active",
                    "Start runs with keyboard & simulated movement on Display 1. Select 'LED Panel Arena' or 'Multi-Monitor Enclosure' above whenever you are ready to configure physical hardware.",
                    "play",
                    headerActions: introActions,
                    wide: true,
                    name: "apparatus-demo-card");
                demoActiveCard.style.maxWidth = StyleKeyword.None;

                int moveIdx = CurrentMovement == "walking" ? 1 : 0;
                var demoMoveSeg = WorkbenchComponents.SegmentedControl(
                    new[] { "Flying · Simulated + Arrows", "Walking · Keyboard WASD / Arrows" },
                    moveIdx,
                    idx =>
                    {
                        RequireApplied();
                        DesktopQuickStart.ApplyToWorkspace(Workspace, idx == 1 ? "walking" : "flying", CurrentWorld, true);
                        Select(Workspace.System);
                    },
                    "rig-demo-movement");
                demoActiveCard.Add(WorkbenchComponents.FormRow("Simulated input contract", demoMoveSeg, isLast: true, compact: true));

                var startConfigureRow = Row("apparatus-type-choices");
                startConfigureRow.Add(StudioButton("Configure LED Panels", "led-panels", () => SwitchPhysicalHardwareMode("led"), File.Exists(OwnedApparatusPath) ? "quiet" : "primary"));
                startConfigureRow.Add(StudioButton("Configure Monitors", "monitor-array", () => SwitchPhysicalHardwareMode("monitors"), "quiet"));
                startConfigureRow.Add(StudioButton("Go to Run Launchpad →", "home", OpenRun, "quiet"));
                demoActiveCard.Add(startConfigureRow);

                scroll.Add(demoActiveCard);
                BuildApparatusOperatorOptions(scroll, (JObject)Workspace.System.Root, "desktop");
                return;
            }

            var system = (JObject)Workspace.System.Root;
            var rigs = DesktopApparatusProfile.Rigs(system).ToList();
            selectedApparatusRigIndex = Mathf.Clamp(selectedApparatusRigIndex, 0, Math.Max(0, rigs.Count - 1));

            // 2. Unified Apparatus Topology & Fleet Controls Card
            var fleetActions = Row();
            var sandboxBtn = StudioButton("QuickStart Sandbox", "play", () => SwitchToDesktopDemoMode(stayOnRigSetup: true), "quiet");
            sandboxBtn.name = "rig-switch-quickstart";
            sandboxBtn.tooltip = "Park physical hardware files untouched and run in the standalone keyboard QuickStart sandbox.";
            fleetActions.Add(sandboxBtn);
            if (rigs.Count > 1)
            {
                fleetActions.Add(StudioButton("Apply Common Settings…", "system", ShowCommonRigSettings, "quiet"));
                if (output == "led")
                {
                    var stackBtn = StudioButton("Stack LED Rows", "led-panels", () =>
                        StudioEdit(Workspace.System, r => DesktopApparatusProfile.StackRows((JObject)r, ApparatusDisplayFallback)), "quiet");
                    stackBtn.name = "apparatus-stack-rows";
                    stackBtn.tooltip = "Place each rig's LED strip on successive non-overlapping rows starting at column 0.";
                    fleetActions.Add(stackBtn);
                }
            }

            var topologyCard = WorkbenchComponents.SectionCard(
                "Apparatus Topology & Fleet Controls",
                "Station count, display count & automatic native tracker launch",
                "system",
                headerActions: fleetActions,
                wide: true,
                name: "apparatus-presentation");
            topologyCard.style.maxWidth = StyleKeyword.None;
            topologyCard.style.paddingTop = 12;
            topologyCard.style.paddingBottom = 10;
            topologyCard.style.marginBottom = 10;

            var vrCountField = ApparatusInteger(
                "",
                "apparatus-vr-count",
                rigs.Count,
                value =>
                {
                    selectedApparatusRigIndex = Mathf.Clamp(selectedApparatusRigIndex, 0, Math.Max(0, value - 1));
                    StudioEdit(Workspace.System, r => DesktopApparatusProfile.ResizeRigs((JObject)r, value, ApparatusDisplayFallback));
                },
                "Number of VR stations (VR1–VR16). Adding a station assigns a dedicated ZMQ port and LED strip.",
                1,
                DesktopApparatusProfile.MaximumRigCount);
            vrCountField.style.marginRight = 0;

            var dispCountField = ApparatusInteger(
                "",
                "apparatus-monitor-count",
                DesktopApparatusProfile.MonitorCount(system, ApparatusDisplayFallback),
                value => StudioEdit(Workspace.System, r => DesktopApparatusProfile.Marker((JObject)r)["monitorCount"] = value, false),
                "Total displays used by the apparatus (including operator screen). 1-based here, 0-based in JSON.",
                1,
                32);
            dispCountField.style.marginRight = 0;

            topologyCard.Add(WorkbenchComponents.FormPairRow(
                "Active VR stations (1–16)",
                vrCountField,
                "Connected / planned displays",
                dispCountField));

            var nativeSwitch = StateSwitch(
                DesktopApparatusProfile.LaunchInstalledWithStart(system),
                value => StudioEdit(Workspace.System, r => DesktopApparatusProfile.Marker((JObject)r)[DesktopApparatusProfile.LaunchInstalledKey] = value, false),
                "apparatus-native-trackers");
            topologyCard.Add(WorkbenchComponents.FormRow(
                "Launch installed trackers with Start",
                nativeSwitch,
                null,
                isLast: true,
                compact: true,
                tooltipOverride: "Automatically launch local Rekkefly / HejjéTrac instances with each rig's calibration file."));

            scroll.Add(topologyCard);

            // 3. Single Unified Interactive Display Pixel Map (LED mode only — zero double wrapper!)
            if (output == "led")
            {
                var mapsHost = new VisualElement { name = "apparatus-map-host" };
                scroll.Add(mapsHost);
                BindViewState(mapsHost, () =>
                {
                    mapsHost.Clear();
                    BuildApparatusDisplayMap(mapsHost, (JObject)Workspace.System.Root);
                });
            }

            // 4. Tabbed Rig Bar ([VR1] [VR2] ...) + Single Unclipped 2-Column Rig Inspector
            scroll.Add(WorkbenchComponents.GroupEyebrow($"2 · CONFIGURE STATION ({rigs.Count} {(rigs.Count == 1 ? "RIG" : "RIGS")})"));
            var tabBar = new VisualElement { name = "apparatus-rig-tabs" };
            tabBar.AddToClassList("rig-tab-bar");
            tabBar.style.maxWidth = StyleKeyword.None;
            for (int i = 0; i < rigs.Count; i++)
            {
                int rigIdx = i;
                string rigId = (string)rigs[rigIdx]["vrId"] ?? ("VR" + (rigIdx + 1));
                var tabBtn = Button($"{rigId} · {RigMode(rigs[rigIdx])}", () => SelectApparatusRig(rigIdx));
                tabBtn.name = "rig-tab-" + rigId;
                tabBtn.EnableInClassList("is-selected", rigIdx == selectedApparatusRigIndex);
                tabBtn.tooltip = $"Inspect and calibrate {rigId} ({rigs[rigIdx]["zmqAddress"] ?? "localhost"}:{rigs[rigIdx]["zmqPort"] ?? 9871}).";
                tabBar.Add(tabBtn);
            }
            if (rigs.Count < DesktopApparatusProfile.MaximumRigCount)
            {
                var addRigBtn = StudioButton("Add Rig", "plus", () =>
                {
                    int nextCount = rigs.Count + 1;
                    selectedApparatusRigIndex = nextCount - 1;
                    StudioEdit(Workspace.System, r => DesktopApparatusProfile.ResizeRigs((JObject)r, nextCount, ApparatusDisplayFallback));
                }, "quiet");
                addRigBtn.name = "apparatus-add-rig";
                addRigBtn.tooltip = "Append a new VR station with an automatic unique port and LED strip.";
                tabBar.Add(addRigBtn);
            }
            scroll.Add(tabBar);

            if (rigs.Count > 0)
            {
                BuildSelectedApparatusRigColumns(scroll, rigs[selectedApparatusRigIndex], selectedApparatusRigIndex, output);
            }

            // 5. Progressive Collapsible System Timing, Telemetry & Operator Display Card
            BuildApparatusOperatorOptions(scroll, system, output);

            // Validation warnings & Save CTA
            foreach (string warning in DesktopApparatusProfile.SharedInputWarnings(system))
                scroll.Add(SessionLabel(warning, "apparatus-validation"));
            if (rigs.Select(RigMode).Distinct().Count() > 1)
                scroll.Add(SessionLabel("Mixed input contracts across rigs: verify motion gains on each sequence step.", "apparatus-validation"));

            var errors = DesktopApparatusProfile.Validate(system, ApparatusDisplayFallback);
            if (errors.Count > 0)
            {
                var validation = SessionLabel(string.Join("\n", errors), "apparatus-validation");
                validation.AddToClassList("error");
                scroll.Add(validation);
            }

            var footerActions = Row();
            footerActions.style.marginTop = 8;
            var complete = StudioButton(
                "Save Rig Setup & Return to Run",
                "system",
                FinishApparatusConfiguration,
                "primary");
            complete.name = "apparatus-complete";
            complete.tooltip = "Validate and save system.json, then return to the Run launchpad without starting an experiment.";
            footerActions.Add(complete);
            scroll.Add(footerActions);
        }

        private void BuildApparatusOperatorOptions(VisualElement parent, JObject system, string output)
        {
            const string operatorCardKey = "apparatus-operator-expanded";
            var cardShell = new VisualElement();
            cardShell.AddToClassList("ui-card");
            cardShell.AddToClassList("ui-card-wide");
            cardShell.style.maxWidth = StyleKeyword.None;

            var fold = new Foldout
            {
                text = "Operator Display, Frame Timing & Telemetry  ·  " + SystemSyncSummary(),
                value = expandedSections.Contains(operatorCardKey),
                name = "apparatus-operator-options",
                viewDataKey = "apparatus-operator-options"
            };
            fold.AddToClassList("apparatus-rig");
            fold.style.maxWidth = StyleKeyword.None;
            fold.RegisterValueChangedCallback(e =>
            {
                if (!ReferenceEquals(e.target, fold)) return;
                if (e.newValue) expandedSections.Add(operatorCardKey);
                else expandedSections.Remove(operatorCardKey);
            });
            BindViewState(fold, () => fold.text = "Operator Display, Frame Timing & Telemetry  ·  " + SystemSyncSummary());

            var displayNames = DesktopDisplay.DisplayNames.ToList();
            if (displayNames.Count > 0)
            {
                var display = new DropdownField(displayNames, Mathf.Clamp(DesktopDisplay.SelectedDisplay, 0, displayNames.Count - 1))
                {
                    name = "application-display",
                    tooltip = "Select the operator window's monitor (separate from stimulus output display routing)."
                };
                display.style.width = 240;
                display.RegisterValueChangedCallback(e => DesktopDisplay.SelectDisplay(displayNames.IndexOf(e.newValue)));
                BindViewState(display, () => display.SetEnabled(DesktopApparatusProfile.Presentation(Workspace.System.Root) != "monitors"));
                fold.Add(WorkbenchComponents.FormRow(
                    "Open MATREX operator UI on",
                    display,
                    output == "monitors" ? "Pinned to primary output while calibrated monitor enclosures are active" : null,
                    compact: true));
            }

            var schema = Workspace.Schemas.Get("system");
            Section(fold, "Rendering & frame pacing", "system", system, schema, Array.Empty<string>(),
                new[] { "targetDisplay", StimulusResolutionConfig.Field, "targetFrameRate", "vSyncCount", "saveSwarmData" });
            Section(fold, "ZMQ telemetry & overview camera", "radio", system, schema, Array.Empty<string>(),
                new[] { "telemetry", "overheadCamera" });
            AddOverlayAdvancedSettings(fold);
            cardShell.Add(fold);
            parent.Add(cardShell);
        }

        private void BuildSelectedApparatusRigColumns(VisualElement parent, JObject rig, int index, string presentation)
        {
            string id = (string)rig["vrId"] ?? "VR" + (index + 1);
            string[] RigPath(string key) => new[] { "configs", index.ToString(CultureInfo.InvariantCulture), key };
            Action<string, JToken, bool> set = (key, value, rebuild) =>
                StudioEdit(Workspace.System, r => r["configs"][index][key] = value, (key == "vrId" || key == "closedLoopMode" || key == "zmqAddress") && rebuild);

            var columns = new VisualElement { name = "apparatus-rig-" + id };
            columns.AddToClassList("rig-two-col");
            columns.style.maxWidth = StyleKeyword.None;
            columns.style.width = Length.Percent(100);
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexWrap = Wrap.Wrap;
            columns.style.alignItems = Align.FlexStart;
            columns.viewDataKey = "apparatus-rig-slot-" + index;
            parent.Add(columns);

            // Left Column: Input, Routing & Native Tracker
            var leftCol = new VisualElement();
            leftCol.AddToClassList("rig-col");
            leftCol.style.flexGrow = 1f;
            leftCol.style.flexBasis = 440;
            leftCol.style.minWidth = 320;
            leftCol.style.marginRight = 20;
            columns.Add(leftCol);

            var inputCard = WorkbenchComponents.SectionCard(
                $"{id} · Input & Native Tracker",
                $"{RigMode(rig)} · {(rig["zmqAddress"] ?? "localhost")}:{(rig["zmqPort"] ?? 9871)}",
                "motion",
                wide: true,
                name: "apparatus-connections-" + id);
            inputCard.style.maxWidth = StyleKeyword.None;

            var idField = ApparatusText("VR ID", "apparatus-id-" + id, id, value =>
            {
                if (!System.Text.RegularExpressions.Regex.IsMatch(value ?? "", @"^VR([1-9]|1[0-6])$") ||
                    DesktopApparatusProfile.Rigs(Workspace.System.Root).Where((r, n) => n != index).Any(r => (string)r["vrId"] == value))
                    throw new ArgumentException("Use a unique VR ID from VR1 through VR16.");
                set("vrId", value, true);
            }, "Hardware station identifier (VR1–VR16). Subject IDs are entered on the Run launchpad.");
            idField.label = "";
            idField.style.width = 160;
            idField.style.marginRight = 0;
            inputCard.Add(WorkbenchComponents.FormRow("Station ID", idField, compact: true));

            int modeIdx = Array.FindIndex(InputValues, m => string.Equals(m, rig["closedLoopMode"]?.ToString(), StringComparison.OrdinalIgnoreCase));
            var labels = InputLabels.ToList();
            var values = InputValues.ToList();
            if (modeIdx < 0)
            {
                labels.Add(RigMode(rig) + " · current JSON value");
                values.Add(rig["closedLoopMode"]?.ToString() ?? "FicTrac");
                modeIdx = labels.Count - 1;
            }
            var movement = new DropdownField(labels, modeIdx)
            {
                name = "apparatus-mode-" + id,
                tooltip = "Closed-loop tracking contract for this station. Legacy values remain untouched until changed."
            };
            movement.style.width = 240;
            movement.RegisterValueChangedCallback(e => set("closedLoopMode", values[labels.IndexOf(e.newValue)], true));
            inputCard.Add(WorkbenchComponents.FormRow("Movement & input", movement, compact: true));

            var speciesField = ApparatusText("", "apparatus-species-" + id, (string)rig["speciesName"],
                value => set("speciesName", value, false),
                "Species name stored in system JSON and copied into recording metadata.");
            speciesField.textEdition.placeholder = "e.g. Bogong moth";
            speciesField.style.width = 240;
            speciesField.style.marginRight = 0;
            inputCard.Add(WorkbenchComponents.FormRow("Species", speciesField, compact: true));

            var hostField = ApparatusText("", "apparatus-host-" + id, (string)rig["zmqAddress"] ?? "localhost",
                value => set("zmqAddress", value, true),
                "Tracker publisher host ('localhost' or '127.0.0.1' for local trackers launched by MATREX).");
            hostField.style.width = 136;
            hostField.style.marginRight = 0;

            var portField = ApparatusInteger("", "apparatus-port-" + id, DesktopApparatusProfile.Integer(rig["zmqPort"], 9871),
                value => set("zmqPort", value, true),
                "Unique ZeroMQ SUB port for this station.", 1, 65535);
            portField.style.width = 104;
            portField.style.marginRight = 0;
            inputCard.Add(WorkbenchComponents.FormPairRow("Tracker host", hostField, "ZMQ port", portField));

            if (presentation != "monitors")
            {
                var outDisp = ApparatusInteger("", "apparatus-display-" + id, ApparatusOutputDisplay(rig) + 1,
                    value => set("targetDisplay", value - 1, true),
                    "1-based physical output display index (stored 0-based in system JSON).", 1, 32);
                outDisp.style.marginRight = 0;
                inputCard.Add(WorkbenchComponents.FormRow("Stimulus output display #", outDisp, compact: true));
            }

            inputCard.Add(WorkbenchComponents.GroupEyebrow("NATIVE TRACKER & CALIBRATION"));
            AddTrackerControls(inputCard, rig);

            string advRigKey = "rig-adv-" + index;
            var advFold = WorkbenchComponents.AdvancedDisclosure(
                "Treadmill sphere, manual keys & launch options",
                expandedSections.Contains(advRigKey),
                open => { if (open) expandedSections.Add(advRigKey); else expandedSections.Remove(advRigKey); },
                name: "apparatus-rig-advanced-" + id);
            var rigSchema = (JObject)Workspace.Schemas.Get("system")["properties"]["configs"]["items"];
            foreach (string key in new[] { "sphereDiameter", "manualControls" })
                advFold.Add(Setting(Workspace.System, RigPath(key), ConfigSchema.Child(rigSchema, key), rig, rigSchema));

            var trackerSchema = ConfigSchema.Child(rigSchema, "tracker");
            foreach (var option in ((JObject)trackerSchema["properties"]).Properties().Where(o => o.Name != "executablePath" && o.Name != "configFile"))
                advFold.Add(Setting(Workspace.System, new[] { "configs", index.ToString(CultureInfo.InvariantCulture), "tracker", option.Name }, (JObject)option.Value, rig["tracker"] as JObject, trackerSchema));
            inputCard.Add(advFold);
            leftCol.Add(inputCard);

            // Right Column: Active-Mode-Only Display Geometry (Zero dead disabled foldouts!)
            var rightCol = new VisualElement();
            rightCol.AddToClassList("rig-col");
            rightCol.style.flexGrow = 1f;
            rightCol.style.flexBasis = 440;
            rightCol.style.minWidth = 320;
            rightCol.style.marginRight = 0;
            columns.Add(rightCol);

            if (presentation == "led")
            {
                var ledCard = WorkbenchComponents.SectionCard(
                    $"{id} · LED Panel Geometry & Face Order",
                    "Exact pixel dimensions, display offset, and camera face strip (D/R/B/L/F/U)",
                    "led-panels",
                    wide: true,
                    name: "apparatus-led-controls-" + id);
                ledCard.style.maxWidth = StyleKeyword.None;

                var sizeRow = Row();
                var wField = ApparatusInteger("", "apparatus-width-" + id, DesktopApparatusProfile.Integer(rig["ledPanelWidth"], 128),
                    value => set("ledPanelWidth", value, true), "Pixels across one LED panel face.", 1);
                wField.style.width = 82;
                wField.style.marginRight = 6;
                sizeRow.Add(wField);
                sizeRow.Add(new Label("×") { style = { marginRight = 6 } });
                var hField = ApparatusInteger("", "apparatus-height-" + id, DesktopApparatusProfile.Integer(rig["ledPanelHeight"], 128),
                    value => set("ledPanelHeight", value, true), "Pixels down one LED panel face.", 1);
                hField.style.width = 82;
                hField.style.marginRight = 8;
                sizeRow.Add(hField);
                foreach (int sz in new[] { 64, 128 })
                {
                    int chosen = sz;
                    var presetBtn = StudioButton($"{chosen}×{chosen}", null, () => StudioEdit(Workspace.System, r =>
                    {
                        r["configs"][index]["ledPanelWidth"] = chosen;
                        r["configs"][index]["ledPanelHeight"] = chosen;
                    }, false), "mini");
                    sizeRow.Add(presetBtn);
                }
                ledCard.Add(WorkbenchComponents.FormRow("Panel face size (px)", sizeRow, compact: true));

                var rowField = ApparatusInteger("", "apparatus-row-" + id, DesktopApparatusProfile.Integer(rig["startRow"], 0),
                    value => set("startRow", value, true), "Zero-based panel row offset from top (PixelY = startRow × panelHeight).", 0);
                rowField.style.width = 88;
                rowField.style.marginRight = 0;

                var colField = ApparatusInteger("", "apparatus-col-" + id, DesktopApparatusProfile.Integer(rig["startCol"], 0),
                    value => set("startCol", value, true), "Zero-based panel column offset from left (PixelX = startCol × panelWidth).", 0);
                colField.style.width = 88;
                colField.style.marginRight = 0;
                ledCard.Add(WorkbenchComponents.FormPairRow("Start row", rowField, "Start col", colField));

                var packing = new DropdownField(
                    new List<string> { "Horizontal strip", "Vertical strip" },
                    rig["horizontal"] == null || DesktopApparatusProfile.Flag(rig["horizontal"]) ? 0 : 1)
                {
                    name = "apparatus-packing-" + id,
                    tooltip = "Pack rendered camera faces left-to-right or top-to-bottom."
                };
                packing.style.width = 180;
                packing.RegisterValueChangedCallback(e => set("horizontal", e.newValue == "Horizontal strip", true));
                ledCard.Add(WorkbenchComponents.FormRow("Strip packing", packing, compact: true));

                var orderControls = Row();
                var orderField = ApparatusText("", "apparatus-order-" + id, DesktopApparatusProfile.Order(rig),
                    value => StudioEdit(Workspace.System, r => DesktopApparatusProfile.SetOrder((JObject)r["configs"][index], value), false),
                    "Unique camera letters sent to the LED strip: D (Down), R (Right), B (Back), L (Left), F (Front), U (Up).");
                orderField.style.width = 104;
                orderField.style.marginRight = 6;
                orderControls.Add(orderField);
                orderControls.Add(StudioButton("4 walls", null, () => StudioEdit(Workspace.System, r => DesktopApparatusProfile.SetOrder((JObject)r["configs"][index], "RBLF"), false), "mini"));
                orderControls.Add(StudioButton("6 faces", null, () => StudioEdit(Workspace.System, r => DesktopApparatusProfile.SetOrder((JObject)r["configs"][index], "DRBLFU"), false), "mini"));
                ledCard.Add(WorkbenchComponents.FormRow("Face sequence", orderControls, compact: true));

                var preview = new VisualElement { name = "apparatus-face-preview-" + id };
                ledCard.Add(preview);
                BindViewState(preview, () =>
                {
                    preview.Clear();
                    BuildFaceNet(preview, (JObject)Workspace.System.Root["configs"][index], index, id);
                });
                BindViewState(orderField, () => RefreshBoundText(orderField, DesktopApparatusProfile.Order((JObject)Workspace.System.Root["configs"][index])));

                ledCard.Add(SessionLabel("Click any face on the cube net to toggle it on/off in the output strip.", "apparatus-note"));
                rightCol.Add(ledCard);
            }
            else if (presentation == "monitors")
            {
                BuildMonitorCalibration(rightCol, rig, index);
            }
            else
            {
                var singleCard = WorkbenchComponents.SectionCard(
                    $"{id} · Single Full-Screen Front View",
                    $"Renders {id}'s forward perspective full-screen on Display #{ApparatusOutputDisplay(rig) + 1}.",
                    "monitor-array",
                    wide: true,
                    name: "apparatus-single-view-" + id);
                singleCard.style.maxWidth = StyleKeyword.None;
                singleCard.Add(SessionLabel(
                    "Saved LED strip and multi-monitor calibration settings remain preserved in system.json so you can switch back without re-entering geometry.",
                    "apparatus-copy"));
                rightCol.Add(singleCard);
            }

            foreach (var element in columns.Query<VisualElement>().ToList())
                if (!string.IsNullOrEmpty(element.name) && element.name.Contains("-" + id))
                    element.viewDataKey = element.name.Replace("-" + id, "-slot-" + index);
        }

        private void ShowCommonRigSettings()
        {
            RequireApplied();
            var first = DesktopApparatusProfile.Rigs(Workspace.System.Root).First();
            bool led = DesktopApparatusProfile.Presentation(Workspace.System.Root) == "led";
            var dialog = OpenModal("Apply Common Settings to All Rigs", "Checked groups are copied from VR1 to every configured station as one undoable edit.");
            var useHost = new Toggle("Tracker host") { value = true };
            var host = new TextField("Host or IP address") { value = (string)first["zmqAddress"] ?? "localhost" };
            dialog.Add(useHost);
            dialog.Add(host);
            useHost.RegisterValueChangedCallback(e => host.SetEnabled(e.newValue));

            var usePanels = new Toggle("LED panel geometry") { value = led };
            var panelFields = Row("apparatus-grid");
            var width = new IntegerField("Width (px)") { value = DesktopApparatusProfile.Integer(first["ledPanelWidth"], 128) };
            var height = new IntegerField("Height (px)") { value = DesktopApparatusProfile.Integer(first["ledPanelHeight"], 128) };
            var order = new TextField("Face order") { value = DesktopApparatusProfile.Order(first) };
            width.AddToClassList("apparatus-input");
            height.AddToClassList("apparatus-input");
            order.AddToClassList("apparatus-input");
            panelFields.Add(width);
            panelFields.Add(height);
            panelFields.Add(order);
            if (led) { dialog.Add(usePanels); dialog.Add(panelFields); }
            usePanels.RegisterValueChangedCallback(e => panelFields.SetEnabled(e.newValue));

            var useDisplay = new Toggle("Output display");
            var display = new IntegerField("Physical display number") { value = ApparatusOutputDisplay(first) + 1 };
            display.AddToClassList("apparatus-input");
            display.SetEnabled(false);
            if (led) { dialog.Add(useDisplay); dialog.Add(display); }
            useDisplay.RegisterValueChangedCallback(e => display.SetEnabled(e.newValue));

            dialog.Add(SessionLabel("Tracker ports, calibration files, and start row/column offsets remain unique per station. Use 'Stack LED Rows' afterward to repack strips.", "apparatus-note"));
            dialog.Add(StudioButton("Apply to all stations", "system", () =>
            {
                string address = host.value.Trim();
                if (useHost.value && string.IsNullOrEmpty(address)) throw new ArgumentException("Enter a tracker host or IP address.");
                if (usePanels.value && (width.value < 1 || height.value < 1)) throw new ArgumentException("Enter positive panel dimensions.");
                if (useDisplay.value && (display.value < 1 || display.value > DesktopApparatusProfile.MonitorCount(Workspace.System.Root, ApparatusDisplayFallback)))
                    throw new ArgumentException("Choose a configured display number.");
                StudioEdit(Workspace.System, rootToken =>
                {
                    foreach (var rig in DesktopApparatusProfile.Rigs(rootToken))
                    {
                        if (useHost.value) rig["zmqAddress"] = address;
                        if (usePanels.value)
                        {
                            DesktopApparatusProfile.SetOrder(rig, order.value);
                            rig["ledPanelWidth"] = width.value;
                            rig["ledPanelHeight"] = height.value;
                        }
                        if (useDisplay.value) rig["targetDisplay"] = display.value - 1;
                    }
                });
                CloseModal();
            }, "primary"));
        }

        private IntegerField ApparatusInteger(string label, string name, int value, Action<int> change, string help, int minimum = 0, int maximum = int.MaxValue)
        {
            var field = new IntegerField(label) { name = name, value = value, isDelayed = true, tooltip = help };
            field.AddToClassList("apparatus-input");
            BindDelayedInteger(field, number =>
            {
                if (number < minimum || number > maximum)
                    throw new ArgumentException((string.IsNullOrEmpty(label) ? name : label) + " must be between " + minimum + " and " + maximum + ".");
                change(number);
            });
            return field;
        }

        private TextField ApparatusText(string label, string name, string value, Action<string> change, string help)
        {
            var field = new TextField(label) { name = name, value = value ?? "", isDelayed = true, tooltip = help };
            field.AddToClassList("apparatus-input");
            BindDelayedText(field, change);
            return field;
        }

        private void BuildFaceNet(VisualElement parent, JObject rig, int index, string id)
        {
            string order = DesktopApparatusProfile.Order(rig);
            var previews = Row("apparatus-face-previews");
            previews.style.minHeight = 204;
            parent.Add(previews);

            var net = new VisualElement { name = "apparatus-net-" + id };
            net.AddToClassList("apparatus-face-net");
            previews.Add(net);

            for (int r = 0; r < 3; r++)
            {
                var line = Row("apparatus-net-row");
                net.Add(line);
                for (int c = 0; c < 4; c++)
                {
                    char face = r == 0 && c == 1 ? 'U' : r == 2 && c == 1 ? 'D' : r == 1 ? new[] { 'L', 'F', 'R', 'B' }[c] : '\0';
                    if (face == '\0')
                    {
                        var blank = new VisualElement();
                        blank.AddToClassList("apparatus-net-blank");
                        line.Add(blank);
                        continue;
                    }
                    int slot = order.IndexOf(face);
                    char chosen = face;
                    var button = StudioButton("", null, () => StudioEdit(Workspace.System, rootToken =>
                    {
                        var target = (JObject)rootToken["configs"][index];
                        string current = DesktopApparatusProfile.Order(target);
                        DesktopApparatusProfile.SetOrder(target, current.IndexOf(chosen) >= 0 ? current.Replace(chosen.ToString(), "") : current + chosen);
                    }, false), "apparatus-face");
                    button.name = "apparatus-face-" + id + "-" + face;
                    button.EnableInClassList("is-enabled", slot >= 0);
                    button.Add(new Label(face.ToString()) { pickingMode = PickingMode.Ignore });
                    button.Add(SessionLabel(DesktopApparatusProfile.FaceName(face), "apparatus-face-name"));
                    button.Add(SessionLabel(slot < 0 ? "Off" : "Slot " + (slot + 1), "apparatus-face-slot"));
                    button.tooltip = face + " · " + DesktopApparatusProfile.FaceName(face) +
                        (slot < 0 ? " is off. Click to append it to the output strip." : " is slot " + (slot + 1) + ". Click to remove.");
                    line.Add(button);
                }
            }

            var strip = new VisualElement();
            strip.AddToClassList("apparatus-strip-preview");
            strip.style.maxWidth = StyleKeyword.None;
            previews.Add(strip);
            strip.Add(SessionLabel("OUTPUT STRIP ORDER", "apparatus-eyebrow"));
            var tiles = Row("apparatus-strip-tiles");
            strip.Add(tiles);
            tiles.style.flexDirection = rig["horizontal"] == null || DesktopApparatusProfile.Flag(rig["horizontal"]) ? FlexDirection.Row : FlexDirection.Column;
            for (int slot = 0; slot < 6; slot++)
            {
                var tile = new VisualElement();
                tile.AddToClassList("apparatus-strip-tile");
                bool active = slot < order.Length;
                tile.EnableInClassList("inactive-tile", !active);
                tile.Add(new Label(active ? order[slot].ToString() : "—"));
                tile.Add(SessionLabel(active ? (slot + 1).ToString(CultureInfo.InvariantCulture) : "Off", "apparatus-face-slot"));
                tiles.Add(tile);
            }
            strip.Add(SessionLabel(
                (rig["horizontal"] == null || DesktopApparatusProfile.Flag(rig["horizontal"]) ? "Left → right" : "Top → bottom") +
                " · " + (rig["ledPanelWidth"] ?? 128) + " × " + (rig["ledPanelHeight"] ?? 128) + " px / face",
                "apparatus-note"));
        }

        private void BuildApparatusDisplayMap(VisualElement parent, JObject system)
        {
            var section = new VisualElement { name = "apparatus-layout-details" };
            section.AddToClassList("apparatus-map-section");
            section.style.maxWidth = StyleKeyword.None;
            section.style.width = Length.Percent(100);
            parent.Add(section);
            section.Add(SessionHeading("Display Output & Strip Routing", "led-panels", "Exact stimulus pixels — click any rig strip or station row to inspect it."));

            var rigs = DesktopApparatusProfile.Rigs(system).ToList();
            var palette = new[]
            {
                new Color(.16f, .45f, .43f),
                new Color(.20f, .38f, .57f),
                new Color(.46f, .35f, .19f),
                new Color(.37f, .28f, .48f),
                new Color(.47f, .26f, .28f),
                new Color(.20f, .42f, .49f)
            };

            foreach (int display in rigs.Select(r => ApparatusOutputDisplay(r)).Distinct().OrderBy(n => n))
            {
                bool attached = display >= 0 && display < Display.displays.Length;
                int width = attached ? Display.displays[display].systemWidth : 0, height = attached ? Display.displays[display].systemHeight : 0;
                if (display == 0) { width = Screen.width; height = Screen.height; }
                bool estimated = width <= 0 || height <= 0;
                if (estimated)
                {
                    width = Math.Max(1920, rigs.Where(r => ApparatusOutputDisplay(r) == display).Select(r => PixelBounds(r).Item3).DefaultIfEmpty(1920).Max());
                    height = Math.Max(1080, rigs.Where(r => ApparatusOutputDisplay(r) == display).Select(r => PixelBounds(r).Item4).DefaultIfEmpty(1080).Max());
                }
                section.Add(SessionLabel(
                    "Display " + (display + 1) + " · " + width + " × " + height + " px" +
                    (attached ? "" : " · not connected") + (estimated ? " · preview extent" : ""),
                    "apparatus-map-label"));

                var displaySplit = new VisualElement();
                displaySplit.style.flexDirection = FlexDirection.Row;
                displaySplit.style.flexWrap = Wrap.Wrap;
                displaySplit.style.alignItems = Align.FlexStart;
                displaySplit.style.width = Length.Percent(100);
                displaySplit.style.marginBottom = 8;
                section.Add(displaySplit);

                var map = new VisualElement { name = "apparatus-display-map-" + display };
                map.AddToClassList("apparatus-display-map");
                float aspect = (float)width / height;
                map.style.width = 148f * aspect;
                map.style.marginRight = 20;
                map.style.marginBottom = 6;
                displaySplit.Add(map);

                map.RegisterCallback<GeometryChangedEvent>(e =>
                {
                    float drawnWidth = Mathf.Min(e.newRect.width, e.newRect.height * aspect);
                    float drawnHeight = drawnWidth / aspect;
                    float originX = (e.newRect.width - drawnWidth) * .5f, originY = (e.newRect.height - drawnHeight) * .5f;
                    float units = drawnWidth / width, backing = panel != null ? panel.scale : 1;
                    float Snap(double pixels) => Mathf.Round((float)pixels * units * backing) / backing;
                    foreach (var cell in map.Children())
                    {
                        if (cell.userData is ApparatusPreviewCell bounds)
                        {
                            cell.style.left = originX + Snap(bounds.Left);
                            cell.style.top = originY + Snap(bounds.Top);
                            cell.style.width = Snap(bounds.Width);
                            cell.style.height = Snap(bounds.Height);
                        }
                    }
                });

                var legends = new VisualElement { name = "apparatus-map-legends-" + display };
                legends.AddToClassList("apparatus-map-legends");
                legends.style.height = StyleKeyword.Auto;
                legends.style.minHeight = 0;
                legends.style.maxHeight = StyleKeyword.None;
                legends.style.overflow = Overflow.Visible;
                legends.style.flexGrow = 1;
                legends.style.flexBasis = 320;
                legends.style.minWidth = 240;
                legends.style.marginTop = 0;
                legends.Add(SessionLabel("MAPPED STATIONS", "apparatus-eyebrow"));
                displaySplit.Add(legends);

                var warnings = new List<string>();
                foreach (var rig in rigs.Where(r => ApparatusOutputDisplay(r) == display))
                {
                    int rigIndex = rigs.IndexOf(rig);
                    bool isSelectedRig = rigIndex == selectedApparatusRigIndex;
                    string id = (string)rig["vrId"];
                    string order = DesktopApparatusProfile.Order(rig);
                    bool horizontal = rig["horizontal"] == null || DesktopApparatusProfile.Flag(rig["horizontal"]);
                    int pw = Math.Max(1, DesktopApparatusProfile.Integer(rig["ledPanelWidth"], 128));
                    int ph = Math.Max(1, DesktopApparatusProfile.Integer(rig["ledPanelHeight"], 128));
                    bool desktop = DesktopApparatusProfile.Flag(rig["desktopPreview"]);
                    Color rigColor = palette[rigIndex % palette.Length];

                    for (int slot = 0; slot < order.Length; slot++)
                    {
                        double left = desktop ? 0d : (DesktopApparatusProfile.Integer(rig["startCol"], 0) + (horizontal ? slot : 0)) * (double)pw;
                        double top = desktop ? 0d : (DesktopApparatusProfile.Integer(rig["startRow"], 0) + (horizontal ? 0 : slot)) * (double)ph;
                        double panelWidth = desktop ? width : pw, panelHeight = desktop ? height : ph;

                        var cell = new Label(order[slot].ToString()) { name = "apparatus-pixel-" + id + "-" + slot };
                        cell.AddToClassList("apparatus-pixel-cell");
                        cell.style.backgroundColor = rigColor;
                        if (isSelectedRig)
                        {
                            cell.style.borderTopColor = cell.style.borderBottomColor =
                                cell.style.borderLeftColor = cell.style.borderRightColor = new Color(.18f, .83f, .75f);
                        }
                        cell.userData = new ApparatusPreviewCell { Left = left, Top = top, Width = panelWidth, Height = panelHeight };
                        cell.tooltip = $"{id} · {order[slot]} {DesktopApparatusProfile.FaceName(order[slot])} · slot {slot + 1}\n" +
                            $"{panelWidth} × {panelHeight} px at ({left}, {top}). Click to select {id}.";
                        int targetIdx = rigIndex;
                        cell.RegisterCallback<ClickEvent>(_ => Guard(() => SelectApparatusRig(targetIdx)));
                        map.Add(cell);

                        if (left < 0 || top < 0 || left + panelWidth > width || top + panelHeight > height)
                            warnings.Add($"{id} {order[slot]} exceeds Display {display + 1} bounds ({width} × {height} px).");
                    }

                    var legendRow = Row();
                    legendRow.style.minHeight = 28;
                    legendRow.style.paddingTop = legendRow.style.paddingBottom = 4;
                    legendRow.style.paddingLeft = legendRow.style.paddingRight = 10;
                    legendRow.style.marginBottom = 4;
                    legendRow.style.borderTopLeftRadius = legendRow.style.borderTopRightRadius =
                        legendRow.style.borderBottomLeftRadius = legendRow.style.borderBottomRightRadius = 6;
                    legendRow.style.borderTopWidth = legendRow.style.borderBottomWidth =
                        legendRow.style.borderLeftWidth = legendRow.style.borderRightWidth = 1;
                    legendRow.style.backgroundColor = isSelectedRig ? new Color(0.08f, 0.19f, 0.22f, 0.9f) : new Color(0.06f, 0.09f, 0.13f, 0.8f);
                    Color rowBorder = isSelectedRig ? new Color(0.18f, 0.83f, 0.75f, 0.9f) : new Color(0.16f, 0.22f, 0.29f, 0.8f);
                    legendRow.style.borderTopColor = legendRow.style.borderBottomColor =
                        legendRow.style.borderLeftColor = legendRow.style.borderRightColor = rowBorder;

                    var swatch = new VisualElement { pickingMode = PickingMode.Ignore };
                    swatch.style.width = 10;
                    swatch.style.height = 10;
                    swatch.style.borderTopLeftRadius = swatch.style.borderTopRightRadius =
                        swatch.style.borderBottomLeftRadius = swatch.style.borderBottomRightRadius = 3;
                    swatch.style.backgroundColor = rigColor;
                    swatch.style.marginRight = 8;
                    swatch.style.flexShrink = 0;
                    legendRow.Add(swatch);

                    string legendText = $"{id} · {order} · " +
                        (desktop ? "full display" : $"{pw} × {ph} px / face · row {rig["startRow"] ?? 0}, col {rig["startCol"] ?? 0}");
                    var legendLbl = SessionLabel(legendText, "apparatus-map-legend");
                    legendLbl.style.height = StyleKeyword.Auto;
                    legendLbl.style.minHeight = 0;
                    legendLbl.style.maxHeight = StyleKeyword.None;
                    legendLbl.style.overflow = Overflow.Visible;
                    legendLbl.style.marginTop = 0;
                    legendLbl.style.flexGrow = 1;
                    legendLbl.style.color = isSelectedRig ? new Color(0.94f, 0.98f, 1f) : new Color(0.76f, 0.83f, 0.91f);
                    legendRow.Add(legendLbl);

                    int selectRigIdx = rigIndex;
                    legendRow.RegisterCallback<ClickEvent>(_ => Guard(() => SelectApparatusRig(selectRigIdx)));
                    legends.Add(legendRow);
                }

                var validationRow = Row();
                validationRow.style.justifyContent = Justify.SpaceBetween;
                var validation = SessionLabel(
                    warnings.Count == 0
                        ? "✓ All panel rectangles fit cleanly inside this display."
                        : warnings[0] + (warnings.Count > 1 ? $" ({warnings.Count} bounds issues)" : ""),
                    "apparatus-map-validation");
                validation.style.height = StyleKeyword.Auto;
                validation.style.minHeight = 22;
                validation.style.maxHeight = StyleKeyword.None;
                validation.EnableInClassList("has-warning", warnings.Count > 0);
                validation.tooltip = string.Join("\n", warnings);
                validation.style.flexGrow = 1;
                validationRow.Add(validation);

                if (warnings.Count > 0)
                {
                    var autoStackFix = StudioButton("Stack Rows", "led-panels", () =>
                        StudioEdit(Workspace.System, r => DesktopApparatusProfile.StackRows((JObject)r, ApparatusDisplayFallback)), "mini");
                    autoStackFix.name = "apparatus-map-stack-fix-" + display;
                    autoStackFix.tooltip = "Repack rig strips onto non-overlapping rows starting at column 0.";
                    validationRow.Add(autoStackFix);
                }
                section.Add(validationRow);
            }
        }

        private sealed class ApparatusPreviewCell
        {
            public double Left, Top, Width, Height;
        }

        private static Tuple<int, int, int, int> PixelBounds(JObject rig)
        {
            int width = Math.Max(1, DesktopApparatusProfile.Integer(rig["ledPanelWidth"], 128));
            int height = Math.Max(1, DesktopApparatusProfile.Integer(rig["ledPanelHeight"], 128));
            bool horizontal = rig["horizontal"] == null || DesktopApparatusProfile.Flag(rig["horizontal"]);
            int faces = DesktopApparatusProfile.Order(rig).Length;
            return Tuple.Create(
                DesktopApparatusProfile.Integer(rig["startCol"], 0) * width,
                DesktopApparatusProfile.Integer(rig["startRow"], 0) * height,
                (DesktopApparatusProfile.Integer(rig["startCol"], 0) + (horizontal ? faces : 1)) * width,
                (DesktopApparatusProfile.Integer(rig["startRow"], 0) + (horizontal ? 1 : faces)) * height);
        }
    }
}
