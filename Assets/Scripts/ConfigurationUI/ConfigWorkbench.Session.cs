using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private void ShowSessionHome()
        {
            RequireApplied();
            CloseModal();
            LeaveRecordingLibrary();
            selected = Workspace.Sequence;
            path.Clear();
            homeMode = true;
            experimentIndexMode = false;
            metadataMode = jsonMode = advancedMode = false;
            BuildNavigation();
            BuildContent();
        }

        private void ShowExperimentConfigs() => OpenExperimentPresets();

        private VisualElement BuildSequenceFlags()
        {
            const string cardStateKey = "collapse-sequence-root-schema";
            bool isExpanded = !expandedSections.Contains(cardStateKey);
            var seqSchema = Workspace.Schemas.Get("sequence");

            string SummaryText()
            {
                bool loops = ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true);
                bool shuffled = ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"]);
                int startOneBased = ((int?)Workspace.Sequence.Root["loopStartIndex"] ?? 0) + 1;
                string seedModeStr = (string)Workspace.Sequence.Root["randomSeedMode"] ?? "Fixed";
                bool isRandSeed = string.Equals(seedModeStr, "Random", StringComparison.OrdinalIgnoreCase);
                int seedNum = (int?)Workspace.Sequence.Root["randomSeed"] ?? 1;
                string orderPart = shuffled ? "Shuffled" : "Listed order";
                string loopPart = loops ? (shuffled || startOneBased <= 1 ? "Loops" : $"Loops from #{startOneBased}") : "One pass";
                string seedPart = isRandSeed ? "Random seed" : $"Seed #{seedNum}";
                return $"{orderPart} · {loopPart} · {seedPart}";
            }

            var handle = WorkbenchComponents.SchemaSectionCard(
                "Experiment Protocol Settings",
                null,
                isExpanded: isExpanded,
                onToggleExpand: next =>
                {
                    if (next) expandedSections.Remove(cardStateKey);
                    else expandedSections.Add(cardStateKey);
                },
                summaryText: SummaryText(),
                icon: "sequence",
                wide: true,
                name: "sequence-flags",
                tooltip: "Protocol-level execution settings saved in sequence.json.");
            handle.Root.style.maxWidth = StyleKeyword.None;

            var bodyEl = handle.Body;

            // Row 1: Experiment Title + Notes
            var titleControlWrap = Row();
            var titleField = new TextField
            {
                name = "config-title",
                value = Workspace.Sequence.Root["title"]?.Type == JTokenType.String ? Workspace.Sequence.Root["title"].ToString() : "",
                isDelayed = true,
                tooltip = "Human-readable experiment title saved in sequence.json ('title')."
            };
            titleField.style.width = 280;
            titleField.textEdition.placeholder = ActiveSequenceDisplayTitle();
            BindDelayedText(titleField, text => StudioEdit(Workspace.Sequence, root =>
            {
                if (string.IsNullOrWhiteSpace(text)) ((JObject)root).Remove("title");
                else root["title"] = text.Trim();
                handle.SetSummary(SummaryText());
            }, false));
            BindViewState(titleField, () => RefreshBoundText(titleField, Workspace.Sequence.Root["title"]?.ToString()));
            titleControlWrap.Add(titleField);

            var notesBtn = IconButton("file", "Edit sequence notes", () =>
            {
                var dialog = OpenModal("Experiment Notes", "Optional protocol notes saved in sequence.json ('comments').");
                var comments = new TextField
                {
                    name = "config-comments",
                    value = Workspace.Sequence.Root["comments"]?.ToString() ?? "",
                    multiline = true,
                    isDelayed = true
                };
                comments.style.minHeight = 120;
                dialog.Add(comments);
                BindDelayedText(comments, text => StudioEdit(Workspace.Sequence, root =>
                {
                    if (string.IsNullOrWhiteSpace(text)) ((JObject)root).Remove("comments");
                    else root["comments"] = text;
                }, false));
                dialog.Add(StudioButton("Done", "next", () => { RequireApplied(); CloseModal(); }, "primary"));
            });
            notesBtn.name = "config-notes";
            titleControlWrap.Add(notesBtn);
            bodyEl.Add(WorkbenchComponents.FormRow(
                "Experiment title",
                titleControlWrap,
                null,
                new[] { "title" },
                ConfigSchema.Child(seqSchema, "title"),
                compact: true));

            // Row 2: Repeat sequence + inline 'from step'
            var loopWrap = Row();
            var loopSwitch = StateSwitch(
                ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true),
                on => StudioEdit(Workspace.Sequence, r => { r["loop"] = on; handle.SetSummary(SummaryText()); }, false),
                "sequence-loop");
            loopWrap.Add(loopSwitch);

            var loopStartWrap = Row();
            loopStartWrap.style.marginLeft = 14;
            var loopStartLabel = new Label("from step");
            loopStartLabel.AddToClassList("ui-unit-suffix");
            loopStartLabel.style.marginRight = 6;
            loopStartWrap.Add(loopStartLabel);

            var loopStart = new IntegerField
            {
                name = "sequence-loop-start",
                value = ((int?)Workspace.Sequence.Root["loopStartIndex"] ?? 0) + 1,
                isDelayed = true,
                tooltip = "1 repeats every step. 2 runs Step 01 once (e.g. baseline), then repeats from Step 02."
            };
            loopStart.style.width = 58;
            BindDelayedInteger(loopStart, number => StudioEdit(Workspace.Sequence, r =>
            {
                r["loopStartIndex"] = Math.Max(0, number - 1);
                handle.SetSummary(SummaryText());
            }, false));
            loopStartWrap.Add(loopStart);
            loopWrap.Add(loopStartWrap);

            BindViewState(loopStartWrap, () =>
            {
                bool showLoopStart = ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true) &&
                    !ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"]);
                loopStartWrap.style.display = showLoopStart ? DisplayStyle.Flex : DisplayStyle.None;
                loopStart.SetValueWithoutNotify(((int?)Workspace.Sequence.Root["loopStartIndex"] ?? 0) + 1);
            });

            bodyEl.Add(WorkbenchComponents.FormRow(
                "Repeat sequence",
                loopWrap,
                null,
                new[] { "loop" },
                ConfigSchema.Child(seqSchema, "loop"),
                compact: true));

            // Row 3: Shuffle step order + Reproducibility seed
            var shuffleSwitch = StateSwitch(
                ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"]),
                on => StudioEdit(Workspace.Sequence, r => { r["randomise"] = on; handle.SetSummary(SummaryText()); }, false),
                "sequence-randomise");
            bodyEl.Add(WorkbenchComponents.FormRow(
                "Shuffle step order",
                shuffleSwitch,
                null,
                new[] { "randomise" },
                ConfigSchema.Child(seqSchema, "randomise"),
                compact: true));

            var seedWrap = Row("sequence-seed");
            string selectedMode = (string)Workspace.Sequence.Root["randomSeedMode"] ?? "Fixed";
            bool randomMode = string.Equals(selectedMode, "Random", StringComparison.OrdinalIgnoreCase);
            var mode = new DropdownField(new List<string> { "Fixed", "Random" }, randomMode ? 1 : 0)
            {
                name = "sequence-seed-mode",
                tooltip = "Fixed repeats the configured seed identically. Random draws a fresh seed per run and archives it for replay."
            };
            mode.style.width = 116;
            seedWrap.Add(mode);

            var explicitSeedBox = Row();
            explicitSeedBox.style.marginLeft = 10;
            var seedPrefix = new Label("#");
            seedPrefix.AddToClassList("ui-unit-suffix");
            seedPrefix.style.marginRight = 4;
            explicitSeedBox.Add(seedPrefix);
            var seed = new IntegerField
            {
                name = "sequence-random-seed",
                value = (int?)Workspace.Sequence.Root["randomSeed"] ?? 1,
                isDelayed = true,
                tooltip = "Explicit seed for shuffled step order and stochastic populations."
            };
            seed.style.width = 76;
            BindDelayedInteger(seed, number => StudioEdit(Workspace.Sequence, r =>
            {
                r["randomSeed"] = number;
                handle.SetSummary(SummaryText());
            }, false));
            explicitSeedBox.Add(seed);
            seedWrap.Add(explicitSeedBox);

            mode.RegisterValueChangedCallback(e => StudioEdit(Workspace.Sequence, r =>
            {
                r["randomSeedMode"] = e.newValue;
                handle.SetSummary(SummaryText());
            }, false));

            BindViewState(explicitSeedBox, () =>
            {
                bool isRand = string.Equals((string)Workspace.Sequence.Root["randomSeedMode"], "Random", StringComparison.OrdinalIgnoreCase);
                explicitSeedBox.style.display = isRand ? DisplayStyle.None : DisplayStyle.Flex;
                seed.SetValueWithoutNotify((int?)Workspace.Sequence.Root["randomSeed"] ?? 1);
            });

            bodyEl.Add(WorkbenchComponents.FormRow(
                "Reproducibility seed",
                seedWrap,
                null,
                new[] { "randomSeedMode" },
                ConfigSchema.Child(seqSchema, "randomSeedMode"),
                isLast: true,
                compact: true));

            // Progressive disclosure for session hard stop, pre-experiment staging & auto-start
            const string seqAdvKey = "sequence-root-advanced";
            var adv = WorkbenchComponents.AdvancedDisclosure(
                "Session hard stop, animal staging & startup",
                expandedSections.Contains(seqAdvKey),
                open => { if (open) expandedSections.Add(seqAdvKey); else expandedSections.Remove(seqAdvKey); },
                name: "sequence-advanced-options");

            string currentSessionSeconds = Workspace.Sequence.Root["sessionSeconds"] != null &&
                Workspace.Sequence.Root["sessionSeconds"].Type != JTokenType.Null
                ? Workspace.Sequence.Root["sessionSeconds"].ToString()
                : "";
            var sessionStopField = WorkbenchComponents.OptionalStringField(
                currentSessionSeconds,
                "No hard stop",
                val =>
                {
                    if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed) || parsed <= 0)
                        throw new ArgumentException("Session hard stop must be a positive number of seconds.");
                    StudioEdit(Workspace.Sequence, r => r["sessionSeconds"] = new JRaw(val.Trim()), false);
                },
                () => StudioEdit(Workspace.Sequence, r => ((JObject)r).Remove("sessionSeconds"), false),
                name: "sequence-sessionSeconds",
                tooltip: "Optional maximum total run duration in seconds across loops.");
            adv.Add(WorkbenchComponents.FormRow("Session hard stop (s)", sessionStopField, compact: true));

            var preExperiment = StateSwitch(
                UsePreExperimentScene,
                on =>
                {
                    StudioEdit(Workspace.Sequence, r => r["preExperimentScene"] = on, false);
                    RefreshStartCaption();
                },
                "sequence-preExperimentScene");
            adv.Add(WorkbenchComponents.FormRow(
                "Pre-experiment animal staging",
                preExperiment,
                null,
                compact: true,
                tooltipOverride: "Preview live closed-loop tracking while placing animals before recording begins."));

            var autoStart = StateSwitch(
                ExperimentBlocks.Flag(Workspace.Sequence.Root["autoStart"]),
                on => StudioEdit(Workspace.Sequence, r => r["autoStart"] = on, false),
                "sequence-autoStart");
            adv.Add(WorkbenchComponents.FormRow(
                "Auto-start on next launch",
                autoStart,
                null,
                isLast: true,
                compact: true,
                tooltipOverride: "Automatically launch this saved sequence when MATREX opens (pass -configure to override)."));

            bodyEl.Add(adv);
            return handle.Root;
        }

        private TextField SessionField(VisualElement parent, string label, string name, string value, Action<string> change, string placeholder, bool multiline = false)
        {
            var field = new TextField(label) { name = name, value = value ?? "", multiline = multiline };
            field.tooltip = label + ". " + placeholder + ". Saved in this run's subject/session metadata.";
            field.textEdition.placeholder = placeholder;
            field.AddToClassList("session-field");
            if (multiline) field.AddToClassList("session-comments");
            field.RegisterValueChangedCallback(e => { if (e.target != field) return; change(e.newValue); UpdateStatus(); });
            parent.Add(field);
            return field;
        }

        private VisualElement SessionHeading(string title, string icon, string detail = null)
        {
            var row = Row("session-section-heading");
            row.Add(new WorkbenchIcon(icon));
            var label = new Label(title);
            label.AddToClassList("session-section-title");
            row.Add(label);
            if (detail != null)
            {
                var hint = new Label(detail);
                hint.AddToClassList("session-hint");
                row.Add(hint);
            }
            return row;
        }

        private bool sessionDetailsOpen;
        private string CurrentMovement => DesktopQuickStart.IsQuickStart(Workspace)
            ? DesktopQuickStart.Mode(Workspace)
            : (Workspace.System.Root["configs"] as JArray ?? new JArray()).OfType<JObject>().All(r =>
                TrackerBackend.TryParse(r["closedLoopMode"]?.ToString(), out var mode) && TrackerBackend.IsWalking(mode))
                ? "walking"
                : "flying";
        private string CurrentWorld => DesktopQuickStart.IsQuickStart(Workspace) ? DesktopQuickStart.Scene(Workspace) : "night-sky";
        private bool CurrentDemo => DesktopQuickStart.IsQuickStart(Workspace) && DesktopQuickStart.IsDemo(Workspace);
        private bool ApparatusDraft => !ApparatusConfigured && !DesktopQuickStart.IsQuickStart(Workspace);

        private List<string> PrimaryActionErrors() =>
            (ApparatusDraft || (CurrentArea == WorkbenchArea.RigSetup && !CurrentDemo))
                ? ApparatusConfigurationErrors()
                : Workspace.Validate();

        private WorkbenchActionDecision EvaluatePrimaryAction(int validationErrorCount)
        {
            return WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
            {
                Area = CurrentArea,
                Stage = currentStage,
                IsApparatusConfigured = ApparatusConfigured,
                IsQuickStart = DesktopQuickStart.IsQuickStart(Workspace),
                IsDemo = CurrentDemo,
                UsePreExperimentScene = UsePreExperimentScene,
                HasSelectedRecording = SelectedLibraryEntry != null,
                SelectedRecordingPlayable = LibrarySelectionReady,
                HasRawJsonDraft = rawPending,
                IsPreparing = preparing,
                IsSequenceStopping = MainController.Instance?.SequenceStopping == true,
                ValidationErrorCount = validationErrorCount,
                ActiveSequenceTitle = ActiveSequenceDisplayTitle(),
                SequenceStepCount = BuilderSteps.Count,
                EditingUnlinkedDocument = CurrentArea == WorkbenchArea.Experiment && currentStage == ExperimentStage.StepDetails && IsEditingUnlinkedStimulus(),
                EditingDocumentTitle = selected != null ? ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject) : null
            });
        }

        private void RunPrimaryAction()
        {
            if (replayLibraryMode)
            {
                OpenLibrarySelection();
                return;
            }
            if (ApparatusDraft || CurrentArea == WorkbenchArea.RigSetup)
            {
                if (CurrentDemo && CurrentArea == WorkbenchArea.RigSetup)
                {
                    RequireApplied();
                    Workspace.SaveAll();
                    SaveMetadata();
                    MainController.Instance?.ApplyIdleFrameTiming((JObject)Workspace.System.Root);
                    ShowSessionHome();
                    UpdateStatus("Desktop demo settings saved.");
                    return;
                }
                FinishApparatusConfiguration();
                return;
            }
            if (CurrentArea == WorkbenchArea.Experiment && currentStage == ExperimentStage.StepDetails && IsEditingUnlinkedStimulus())
            {
                LinkCurrentDocumentToSequence(replaceAllSteps: false);
                return;
            }
            StartExperiment();
        }

        private void ChooseQuickStart(string mode, string world, bool demo)
        {
            RequireApplied();
            DesktopQuickStart.ApplyToWorkspace(Workspace, mode, world, demo);
            selected = Workspace.Sequence;
            path.Clear();
            homeMode = true;
            experimentIndexMode = metadataMode = jsonMode = advancedMode = false;
            BuildNavigation();
            BuildContent();
            UpdateStatus((demo ? "Desktop demo" : "Camera setup") + " ready. Your saved rig and experiment files are preserved.");
        }

        internal void SwitchToDesktopDemoMode(bool stayOnRigSetup = false)
        {
            RequireApplied();
            if (ApparatusConfigured)
            {
                unconfiguredSystem = Workspace.System.Path;
                unconfiguredSequence = Workspace.Sequence.Path;
                Workspace.SaveAll();
            }
            string activeSeqPath = Workspace.Sequence.Path;
            string quickFolder = DesktopQuickStart.EnsureProfile(RuntimePaths.ConfigRoot, CurrentMovement == "walking" ? "walking" : "flying", CurrentWorld, true);
            Workspace.SelectPrimary("system", Path.Combine(quickFolder, "system.json"));
            // Keep the researcher's chosen experiment sequence if it isn't the internal Apparatus starter
            if (!string.IsNullOrEmpty(activeSeqPath) && File.Exists(activeSeqPath) &&
                !activeSeqPath.Replace('\\', '/').EndsWith("/Apparatus/sequence.json", StringComparison.OrdinalIgnoreCase))
            {
                Workspace.SelectPrimary("sequence", activeSeqPath);
            }
            else
            {
                Workspace.SelectPrimary("sequence", Path.Combine(quickFolder, "sequence.json"));
            }

            if (stayOnRigSetup) Select(Workspace.System);
            else ShowSessionHome();
            UpdateStatus("Switched to hardware-free Desktop Demo. Your physical rig configuration remains saved.");
        }

        private void BuildSessionHome()
        {
            if (ConsumePendingReturnToRecordings(out string returnDir, out int returnTab))
            {
                OpenRecordingsWithSelection(returnDir, returnTab);
                return;
            }

            EnsureDailyWorkspace();
            EnsureMetadata();
            UseApparatusStyles();

            var scroll = new ScrollView { name = "start-workspace", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("session-scroll");
            body.Add(scroll);

            BuildPostRunBanner(scroll);

            if (ApparatusConfigured)
            {
                BuildConfiguredRigLaunchpad(scroll);
            }
            else
            {
                BuildDesktopDemoLaunchpad(scroll);
            }

            RefreshStartCaption();
            UpdateStatus();
        }

        private void BuildPostRunBanner(VisualElement parent)
        {
            if (!TryGetRecentCompletedRun(out string runDir, out string runTitle, out string runMeta))
                return;

            var bannerActions = Row();
            var replayBtn = StudioButton("Replay Run", "play", () =>
            {
                RequireApplied();
                Workspace.SaveAll();
                EnsureMetadata();
                SaveMetadata();
                ReplayController.OpenSession(runDir);
            }, "primary");
            replayBtn.name = "post-run-replay";
            bannerActions.Add(replayBtn);

            var readmeBtn = StudioButton("Dataset README", "file", () =>
            {
                OpenRecordingsWithSelection(runDir, detailTab: 1);
            }, "quiet");
            readmeBtn.name = "post-run-readme";
            bannerActions.Add(readmeBtn);

            var dismissBtn = IconButton("close", "Dismiss post-run summary", () =>
            {
                DismissRecentCompletedRun(runDir);
                BuildContent();
            });
            if (dismissBtn.Q<WorkbenchIcon>() == null) dismissBtn.text = "×";
            bannerActions.Add(dismissBtn);

            var card = WorkbenchComponents.SectionCard(
                $"Saved \"{runTitle}\"",
                $"Finalized recording · {runMeta}",
                "check",
                headerActions: bannerActions,
                wide: true,
                name: "post-run-banner");
            card.style.paddingBottom = 6;
            var accentBorder = new Color(.18f, .55f, .50f);
            card.style.borderTopColor = accentBorder;
            card.style.borderRightColor = accentBorder;
            card.style.borderBottomColor = accentBorder;
            card.style.borderLeftColor = accentBorder;
            parent.Add(card);
        }

        private void BuildDesktopDemoLaunchpad(VisualElement scroll)
        {
            var overview = Row("home-overview");
            overview.style.maxWidth = StyleKeyword.None;
            overview.style.width = Length.Percent(100);
            overview.style.alignItems = Align.FlexStart;
            scroll.Add(overview);

            // Left: Clean Demo Launch Card with inline Flying/Walking switch + vivid starter worlds
            var launcherCol = new VisualElement();
            launcherCol.AddToClassList("home-launcher");
            launcherCol.style.flexGrow = 1.25f;
            launcherCol.style.flexBasis = 540;
            launcherCol.style.minWidth = 360;
            launcherCol.style.maxWidth = StyleKeyword.None;
            launcherCol.style.marginRight = 22;
            overview.Add(launcherCol);

            var demoCard = WorkbenchComponents.SectionCard(
                "Desktop Demo",
                "Explore closed-loop scenes immediately with keyboard and simulated movement—no arena hardware needed.",
                "play",
                wide: true,
                name: "demo-launch-card");
            demoCard.style.maxWidth = StyleKeyword.None;

            int modeIndex = CurrentMovement == "walking" ? 1 : 0;
            var modeSwitch = WorkbenchComponents.SegmentedControl(
                new[] { "Flying · Simulated + Arrows", "Walking · WASD / Arrows" },
                modeIndex,
                idx => ChooseQuickStart(idx == 1 ? "walking" : "flying", CurrentWorld, true),
                "quickstart-demo-mode",
                new[]
                {
                    "Simulated tethered flight with forward autopilot and Arrow / A-D steering.",
                    "Keyboard spherical-treadmill walking demo using Arrow keys and A / D rotation."
                });
            demoCard.Add(WorkbenchComponents.FormRow("Demo input", modeSwitch, isLast: false, compact: true));

            var quickWorldsLabel = WorkbenchComponents.GroupEyebrow("STARTER WORLDS");
            demoCard.Add(quickWorldsLabel);
            var previews = Row("world-previews");
            previews.style.width = Length.Percent(100);
            previews.style.marginBottom = 12;
            var nightCard = WorldChoice("night-sky", "Night sky", "Calibrated star sky above Snowy Mountains terrain.", "night");
            var forestCard = WorldChoice("forest", "Forest corridor", "Grounded tree corridor for flight or walking.", "forest");
            forestCard.style.marginRight = 0;
            previews.Add(nightCard);
            previews.Add(forestCard);
            demoCard.Add(previews);

            var launchActions = Row();
            launchActions.style.flexWrap = Wrap.Wrap;
            launchActions.style.marginTop = 4;
            var chooseExpBtn = StudioButton("Change Preset", "overview", OpenExperimentPresets, "quiet");
            chooseExpBtn.name = "demo-open-presets";
            chooseExpBtn.tooltip = "Browse all 9 publication modalities and ready-made study sequences.";
            launchActions.Add(chooseExpBtn);

            var configStepsBtn = StudioButton("Edit Steps", "sequence", OpenSequenceSteps, "quiet");
            configStepsBtn.name = "demo-open-steps";
            configStepsBtn.tooltip = "Inspect or reorder sequence steps and step parameters.";
            launchActions.Add(configStepsBtn);

            var startDemoBtn = StudioButton(UsePreExperimentScene ? "Prepare demo" : "Start demo", "play", RunPrimaryAction, "primary");
            startDemoBtn.name = "demo-start-inline";
            launchActions.Add(startDemoBtn);
            demoCard.Add(launchActions);
            launcherCol.Add(demoCard);

            var rigBanner = Row("demo-configure");
            rigBanner.style.maxWidth = StyleKeyword.None;
            rigBanner.Add(new WorkbenchIcon("system"));
            var copy = SessionLabel("Ready for physical rigs, LED panels, or cameras? Configure VR1–VR16 outputs and trackers.", "apparatus-copy");
            copy.style.flexGrow = 1;
            rigBanner.Add(copy);
            var rigBtn = StudioButton("Rig Setup →", "settings", OpenRigSetup, "quiet");
            rigBtn.name = "demo-configure";
            rigBanner.Add(rigBtn);
            launcherCol.Add(rigBanner);

            // Right: Visual Protocol Overview Card
            var rightCol = new VisualElement();
            rightCol.AddToClassList("home-sequence-col");
            rightCol.style.flexGrow = 1f;
            rightCol.style.flexBasis = 460;
            rightCol.style.minWidth = 360;
            rightCol.style.maxWidth = StyleKeyword.None;
            overview.Add(rightCol);
            BuildActiveExperimentSummaryCard(rightCol);

            // Compact collapsible Recording & Subject Metadata below
            var recActions = Row();
            recActions.Add(BuildSwarmRecordingButton());
            AddSessionPlotLink(recActions);
            var demoMetaCard = WorkbenchComponents.SchemaSectionCard(
                "Subject & Recording Metadata",
                null,
                isExpanded: sessionDetailsOpen,
                onToggleExpand: open => sessionDetailsOpen = open,
                summaryText: "Pose CSV + dataset guide archived automatically",
                icon: "camera",
                headerActions: recActions,
                wide: true,
                name: "recording-details",
                tooltip: "Saved per run in AnimalMetadata.json and README.md.");
            demoMetaCard.Root.style.maxWidth = StyleKeyword.None;
            BuildCompactSessionAndCohortBody(demoMetaCard.Body);
            scroll.Add(demoMetaCard.Root);
        }

        private void BuildConfiguredRigLaunchpad(VisualElement scroll)
        {
            var rigs = DesktopApparatusProfile.Rigs(Workspace.System.Root).ToList();
            string presentation = DesktopApparatusProfile.Presentation(Workspace.System.Root);
            string outputText = presentation == "led" ? "LED panels" : presentation == "monitors" ? "Calibrated monitors" : "Single view";

            // Top Full-Width Readiness & Staging Bar
            var readinessBar = Row("recording-summary");
            readinessBar.name = "configured-readiness-bar";
            readinessBar.style.maxWidth = StyleKeyword.None;
            readinessBar.style.width = Length.Percent(100);
            readinessBar.style.marginBottom = 12;
            readinessBar.Add(new WorkbenchIcon("system"));

            var hwSummary = SessionLabel(
                $"{rigs.Count} {(rigs.Count == 1 ? "VR" : "VRs")} · {outputText} · {string.Join(" / ", rigs.Select(RigMode).Distinct())}",
                "recording-summary-title");
            hwSummary.name = "configured-apparatus-summary";
            hwSummary.tooltip = SystemHeadline();
            readinessBar.Add(hwSummary);

            var spacer = new VisualElement { style = { flexGrow = 1 } };
            readinessBar.Add(spacer);

            var stagingToggle = StateSwitch(
                UsePreExperimentScene,
                on =>
                {
                    StudioEdit(Workspace.Sequence, r => r["preExperimentScene"] = on, false);
                    RefreshStartCaption();
                },
                "session-pre-experiment-switch");
            stagingToggle.text = "Pre-experiment staging";
            stagingToggle.tooltip = "Open live closed-loop feedback while placing animals before starting the timed recording.";
            stagingToggle.style.marginRight = 10;
            readinessBar.Add(stagingToggle);

            var launchTrackersBtn = StudioButton("Launch Trackers", "play", OpenQuickTracker, "quiet");
            launchTrackersBtn.name = "initialize-tracking";
            launchTrackersBtn.tooltip = "Launch configured local native trackers (Rekkefly / HejjéTrac) now to check calibration.";
            readinessBar.Add(launchTrackersBtn);

            AddSessionPlotLink(readinessBar);

            var demoBenchBtn = StudioButton("Desktop Demo", "overview", () => SwitchToDesktopDemoMode(false), "quiet");
            demoBenchBtn.name = "switch-to-desktop-demo";
            demoBenchBtn.tooltip = "Bench-test protocols with keyboard/simulated movement while keeping your physical rig configuration saved.";
            readinessBar.Add(demoBenchBtn);

            scroll.Add(readinessBar);

            // Full-Width 2-Column Rig Launchpad
            var columns = new VisualElement();
            columns.AddToClassList("rig-two-col");
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexWrap = Wrap.Wrap;
            columns.style.alignItems = Align.FlexStart;
            columns.style.maxWidth = StyleKeyword.None;
            columns.style.width = Length.Percent(100);
            scroll.Add(columns);

            // Left Column: Active Cohort Animal IDs + Session & Recording Card
            var leftCol = new VisualElement();
            leftCol.AddToClassList("rig-col");
            leftCol.style.flexBasis = 560;
            leftCol.style.flexGrow = 1.25f;
            leftCol.style.minWidth = 360;
            leftCol.style.marginRight = 22;
            columns.Add(leftCol);

            BuildActiveCohortCard(leftCol, rigs);
            BuildCompactSessionRecordingCard(leftCol);

            // Right Column: Visual Protocol Overview
            var rightCol = new VisualElement();
            rightCol.AddToClassList("rig-col");
            rightCol.style.flexBasis = 480;
            rightCol.style.flexGrow = 1f;
            rightCol.style.minWidth = 360;
            rightCol.style.marginRight = 0;
            columns.Add(rightCol);

            BuildActiveExperimentSummaryCard(rightCol);
        }

        private void BuildActiveCohortCard(VisualElement parent, List<JObject> rigs)
        {
            var cohortActions = Row();
            var increment = StudioButton("Next Cohort IDs", "plus", () =>
            {
                var active = rigs.Select(r => (string)r["vrId"]).ToList();
                previousAnimalIds = metadata.Animals.Where(a => active.Contains(a.VR)).ToDictionary(a => a.VR, a => a.AnimalID);
                for (int index = 0; index < active.Count; index++)
                {
                    var animal = metadata.Animals.First(a => a.VR == active[index]);
                    animal.AnimalID = ExperimentBlocks.NextAnimalId(animal.AnimalID, active.Count, index + 1);
                }
                BuildContent();
                UpdateStatus("Animal IDs advanced by " + active.Count + ". Non-numeric labels are retained.");
            }, "quiet");
            increment.name = "increment-animal-ids";
            increment.tooltip = "Advance every numeric or numbered Animal ID by the active VR count (e.g. 1–4 → 5–8).";
            cohortActions.Add(increment);

            if (previousAnimalIds != null)
            {
                var undoInc = StudioButton("Undo IDs", "back", () =>
                {
                    foreach (var animal in metadata.Animals)
                        if (previousAnimalIds.TryGetValue(animal.VR, out string prevId))
                            animal.AnimalID = prevId;
                    previousAnimalIds = null;
                    BuildContent();
                }, "quiet");
                cohortActions.Add(undoInc);
            }

            var cohortCard = WorkbenchComponents.SectionCard(
                "Active Cohort",
                $"{rigs.Count} {(rigs.Count == 1 ? "station" : "stations")} · saved per run",
                "person",
                headerActions: cohortActions,
                wide: true,
                name: "cohort-animals-card");
            cohortCard.style.maxWidth = StyleKeyword.None;

            var grid = Row("subject-grid");
            grid.style.maxWidth = StyleKeyword.None;
            grid.style.width = Length.Percent(100);
            cohortCard.Add(grid);

            for (int rIdx = 0; rIdx < rigs.Count; rIdx++)
            {
                var rig = rigs[rIdx];
                string id = (string)rig["vrId"];
                var fly = metadata.Animals.First(f => f.VR == id);
                var card = new VisualElement { name = "subject-" + id };
                card.AddToClassList("subject-card");
                card.style.flexBasis = rigs.Count > 1 ? Length.Percent(47) : Length.Percent(100);
                card.style.minWidth = 248;
                card.style.maxWidth = StyleKeyword.None;
                card.style.flexGrow = 1;
                card.style.marginTop = card.style.marginBottom = 5;
                card.style.marginLeft = 0;
                card.style.marginRight = rigs.Count > 1 && (rIdx % 2 == 0) ? 10 : 0;
                card.style.paddingTop = card.style.paddingBottom = 10;
                card.style.paddingLeft = card.style.paddingRight = 14;
                grid.Add(card);

                var heading = Row("subject-heading");
                heading.style.marginBottom = 4;
                heading.Add(new WorkbenchIcon("person"));
                var label = new Label(id);
                label.AddToClassList("subject-name");
                heading.Add(label);
                heading.Add(Pill(RigMode(rig), "accent"));
                card.Add(heading);

                BuildTopicFields(card, fly, "Animal");

                if (!CurrentDemo && TrackerBackend.TryParse(rig["closedLoopMode"]?.ToString(), out var videoMode) &&
                    (TrackerBackend.IsFlight(videoMode) || TrackerBackend.IsWalking(videoMode)))
                {
                    JToken videoSetting = (rig["tracker"] as JObject)?["saveVideo"];
                    var videoSwitch = StateSwitch(
                        videoSetting?.Type == JTokenType.Boolean ? (bool)videoSetting : true,
                        enabled => StudioEdit(Workspace.System, r =>
                        {
                            var current = (r["configs"] as JArray).OfType<JObject>().First(row => (string)row["vrId"] == id);
                            if (!(current["tracker"] is JObject tracker)) { tracker = new JObject(); current["tracker"] = tracker; }
                            tracker["saveVideo"] = enabled;
                        }, false),
                        "recording-save-video-" + id);
                    videoSwitch.tooltip = "Record native tracker camera video for " + id + " alongside pose logs.";
                    var videoRow = WorkbenchComponents.FormRow("Tracker video", videoSwitch, isLast: true, compact: true);
                    StyleCompactSubjectRow(videoRow);
                    card.Add(videoRow);
                }
            }

            parent.Add(cohortCard);
        }

        private Button BuildSwarmRecordingButton()
        {
            var swarm = StudioButton("Save swarm data", "radio", () => StudioEdit(Workspace.System, r =>
            {
                r["saveSwarmData"] = !ExperimentBlocks.Flag(r["saveSwarmData"], true);
            }, false), "quiet");
            swarm.name = "save-swarm-data";
            swarm.tooltip = "Toggle binary .matpop virtual swarm recording for this run. Animal pose CSV is always recorded.";
            BindViewState(swarm, () =>
            {
                bool savePopulation = ExperimentBlocks.Flag(Workspace.System.Root["saveSwarmData"], true);
                swarm.Q<Label>().text = savePopulation ? "Swarm data: ON" : "Swarm data: OFF";
                swarm.EnableInClassList("is-on", savePopulation);
            });
            return swarm;
        }

        private void BuildCompactSessionRecordingCard(VisualElement parent)
        {
            var headerActions = Row();
            headerActions.Add(BuildSwarmRecordingButton());

            if (!CurrentDemo)
            {
                var video = StudioButton("Tracker video", "camera", () => StudioEdit(Workspace.System, r =>
                {
                    r["saveTrackerVideo"] = !ExperimentBlocks.Flag(r["saveTrackerVideo"], true);
                }, false), "quiet");
                video.name = "save-tracker-video";
                video.tooltip = "Master switch for automatic tracker camera video across rigs.";
                BindViewState(video, () =>
                {
                    bool enabled = ExperimentBlocks.Flag(Workspace.System.Root["saveTrackerVideo"], true);
                    video.Q<Label>().text = enabled ? "Video: ON" : "Video: OFF";
                    video.EnableInClassList("is-on", enabled);
                });
                headerActions.Add(video);
            }

            var customizeBtn = StudioButton("Customize Fields…", "settings", ShowTopicSetup, "quiet");
            customizeBtn.name = "customize-metadata-topics";
            customizeBtn.tooltip = "Choose which Recording and Animal metadata fields appear (e.g. Starved since, Instar, Genotype).";
            headerActions.Add(customizeBtn);

            var sessionCard = WorkbenchComponents.SectionCard(
                "Session & Recording",
                "Experiment label, experimenter & optional physiological context",
                "camera",
                headerActions: headerActions,
                wide: true,
                name: "session-recording-card");
            sessionCard.style.maxWidth = StyleKeyword.None;

            var details = new VisualElement();
            BuildTopicFields(details, metadata, "Recording");
            sessionCard.Add(details);
            parent.Add(sessionCard);
        }

        private void BuildCompactSessionAndCohortBody(VisualElement container)
        {
            var topBar = Row();
            topBar.style.justifyContent = Justify.FlexEnd;
            topBar.style.marginBottom = 6;
            var customizeBtn = StudioButton("Customize Fields…", "settings", ShowTopicSetup, "quiet");
            customizeBtn.name = "customize-metadata-topics";
            topBar.Add(customizeBtn);
            container.Add(topBar);

            BuildTopicFields(container, metadata, "Recording");
            var rigs = DesktopApparatusProfile.Rigs(Workspace.System.Root).ToList();
            BuildActiveCohortCard(container, rigs);
        }

        private double SequenceTotalSeconds()
        {
            double total = 0;
            for (int i = 0; i < BuilderSteps.Count; i++)
            {
                if (!(Block(i) is JObject step)) continue;
                var config = BlockDocument(i)?.Root as JObject;
                total += Math.Max(0, ExperimentBlocks.EffectiveDuration(config, ExperimentBlocks.Number(step["duration"])));
            }
            return total;
        }

        private void BuildActiveExperimentSummaryCard(VisualElement parent)
        {
            bool shuffled = ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"]);
            bool loops = ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true);
            string loopTag = loops ? "Loops" : "One pass";
            if (BuilderSteps.Count == 1 && ExperimentBlocks.Number((BlockDocument(0)?.Root as JObject)?["sessionSeconds"]) > 0)
                loopTag = "Hard stop";
            int rigCount = DesktopApparatusProfile.Rigs(Workspace.System.Root).Count();
            string rigTag = CurrentDemo ? "Desktop Demo" : $"{rigCount} {(rigCount == 1 ? "VR" : "VRs")}";
            string orderPrefix = shuffled ? "Shuffled · " : "";

            var actions = Row();
            var switchExp = StudioButton("Change Preset", "overview", OpenExperimentPresets, "quiet");
            switchExp.name = "session-load-sequence";
            switchExp.tooltip = "Choose from the 9 publication modalities or ready-made study sequences.";
            actions.Add(switchExp);

            var editSteps = StudioButton("Edit Steps", "sequence", OpenSequenceSteps, "quiet");
            editSteps.name = "session-edit-sequence";
            editSteps.tooltip = "Arrange sequence steps, durations, and closed-loop gains.";
            actions.Add(editSteps);

            var expCard = WorkbenchComponents.SectionCard(
                ActiveSequenceDisplayTitle(),
                $"{BuilderSteps.Count} {(BuilderSteps.Count == 1 ? "step" : "steps")} · {SequenceDuration()} · {orderPrefix}{loopTag} · {rigTag}",
                "sequence",
                headerActions: actions,
                wide: true,
                name: "session-active-experiment-card");
            expCard.style.maxWidth = StyleKeyword.None;

            var firstStep = BuilderSteps.OfType<JObject>().FirstOrDefault();
            var firstDoc = BuilderSteps.Count > 0 ? BlockDocument(0)?.Root as JObject : null;
            string firstScene = (string)firstStep?["sceneName"] ?? "Choice";
            int activeModality = InferStepModality(firstStep, firstDoc, Workspace.Sequence.Path);
            string relSeq = Path.GetRelativePath(RuntimePaths.ConfigRoot, Workspace.Sequence.Path).Replace('\\', '/');

            var visualBanner = CreateModalityVisualCanvas(
                activeModality,
                firstScene,
                94f,
                "visual-stage-canvas",
                ExperimentBlocks.HumanSceneName(firstScene),
                $"Modality {activeModality} · {SequenceDuration()}");
            visualBanner.name = "session-visual-banner";
            visualBanner.style.marginBottom = 10;
            visualBanner.tooltip = Workspace.Sequence.Path;
            expCard.Add(visualBanner);

            var seqRef = SessionLabel(relSeq, "config-reference");
            seqRef.name = "session-sequence-reference";
            seqRef.tooltip = Workspace.Sequence.Path;
            seqRef.style.marginBottom = 6;
            expCard.Add(seqRef);

            if (BuilderSteps.Count > 0)
            {
                var summaryIndices = Enumerable.Range(0, BuilderSteps.Count).ToList();
                var plan = new ListView(summaryIndices, 68, () => new VisualElement(), BindSessionBlock)
                {
                    name = "session-plan",
                    selectionType = SelectionType.None,
                    virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
                };
                plan.AddToClassList("session-plan");
                plan.style.maxWidth = StyleKeyword.None;
                plan.style.height = Math.Min(6, Math.Max(1, BuilderSteps.Count)) * 68;
                expCard.Add(plan);
            }
            else
            {
                expCard.Add(StudioButton("Add your first step", "plus", () => { OpenSequenceSteps(); ShowBlockLibrary(); }, "primary"));
            }

            parent.Add(expCard);
        }

        private void AddSessionPlotLink(VisualElement parent)
        {
            var plots = StudioButton("Live Plots", "radio", DesktopDashboard.Open, "text-link");
            plots.name = "open-live-plots";
            plots.tooltip = "Open the optional independent live trajectory dashboard (Daari Deepa).";
            parent.Add(plots);
            var state = SessionLabel("", "viewer-launch-state");
            parent.Add(state);
            state.schedule.Execute(() =>
            {
                if (!DesktopDashboard.Status.StartsWith("Optional", StringComparison.Ordinal))
                    state.text = DesktopDashboard.Status;
            }).Every(500);
        }

        private Button WorldChoice(string world, string title, string detail, string icon)
        {
            var button = StudioButton("", null, () => ChooseQuickStart(CurrentMovement, world, DesktopQuickStart.IsQuickStart(Workspace) ? CurrentDemo : true), "world-card");
            button.name = "quickstart-world-" + world;
            button.style.maxWidth = StyleKeyword.None;
            button.style.flexBasis = 0;
            button.style.flexGrow = 1;
            button.EnableInClassList("is-selected", DesktopQuickStart.IsQuickStart(Workspace) && CurrentWorld == world);
            var image = new Image
            {
                image = Resources.Load<Texture2D>("ConfigurationUI/Previews/" + world),
                scaleMode = ScaleMode.ScaleAndCrop
            };
            image.AddToClassList("world-image");
            image.style.height = 122;
            button.Add(image);
            var caption = Row("world-caption");
            caption.Add(new WorkbenchIcon(icon));
            caption.Add(SessionLabel(title, "world-title"));
            button.Add(caption);
            button.Add(SessionLabel(detail, "world-detail"));
            button.tooltip = "Open the " + title + " starter sequence. Each demo world keeps its own editable JSON files.";
            return button;
        }

        private void RefreshFooterRunTarget(int validationErrorCount)
        {
            if (footerRunTarget == null) return;
            var decision = EvaluatePrimaryAction(validationErrorCount);
            if (string.IsNullOrEmpty(decision.RunTargetTitle))
            {
                footerRunTarget.style.display = DisplayStyle.None;
            }
            else
            {
                footerRunTarget.style.display = DisplayStyle.Flex;
                footerRunTargetLabel.text = decision.RunTargetBadge ?? "NEXT RUN";
                footerRunTargetTitle.text = decision.RunTargetTitle;
                footerRunTarget.tooltip = decision.Tooltip;
            }
            RefreshStartCaption(validationErrorCount);
        }

        private void RefreshStartCaption() => RefreshStartCaption(0);

        private void RefreshStartCaption(int validationErrorCount)
        {
            if (replayLibraryMode)
            {
                RefreshLibraryFooter();
                return;
            }
            if (start == null) return;
            var decision = EvaluatePrimaryAction(validationErrorCount);
            var label = start.Q<Label>();
            if (label != null) label.text = decision.Label;
            start.tooltip = decision.Tooltip;
        }

        private Dictionary<string, string> previousAnimalIds;

        private void ShowSubjectDetails(AnimalMetadata fly) => ShowAllTopicDetails(fly, "Animal");

        private string SystemHeadline()
        {
            var rigs = (Workspace.System.Root["configs"] as JArray ?? new JArray()).OfType<JObject>().ToList();
            string modes = string.Join(" / ", rigs.Select(RigMode).Distinct());
            string panels = string.Join(" / ", rigs.Select(r => ((string)r["displayOrder"] ?? "").Length + " panels per VR · " + (r["ledPanelWidth"]?.ToString() ?? "128") + " × " + (r["ledPanelHeight"]?.ToString() ?? "128") + " · " + r["displayOrder"]).Distinct());
            string inputs = string.Join(", ", rigs.Select(r => r["vrId"] + " " + (r["zmqAddress"]?.ToString() ?? "localhost") + ":" + (r["zmqPort"]?.ToString() ?? "9872")));
            var telemetry = Workspace.System.Root["telemetry"] as JObject;
            string output = ExperimentBlocks.Flag(telemetry?["enabled"], true)
                ? "Telemetry → " + (telemetry?["bindAddress"]?.ToString() ?? "127.0.0.1") + ":" + (telemetry?["port"]?.ToString() ?? "9880")
                : "Telemetry off";
            return modes + " · " + rigs.Count + " VRs · " + panels + "\nClosed loop input: " + inputs + "\n" + output;
        }

        private static string RigMode(JObject rig)
        {
            string value = rig["closedLoopMode"]?.ToString() ?? "FicTrac";
            if (string.Equals(value, "Kinefly", StringComparison.OrdinalIgnoreCase)) return "Kinefly (legacy)";
            if (string.Equals(value, "FicTrac", StringComparison.OrdinalIgnoreCase)) return "FicTrac (legacy)";
            return TrackerBackend.TryParse(value, out ClosedLoopMode mode) ? TrackerBackend.DisplayName(mode) : value;
        }

        private void AddTrackerControls(VisualElement parent, JObject rig)
        {
            string id = (string)rig["vrId"];
            if (string.IsNullOrWhiteSpace(id)) return;
            var container = new VisualElement();
            container.AddToClassList("tracker-controls");
            parent.Add(container);
            var state = SessionLabel("", "apparatus-note");
            container.Add(state);
            var row = Row();
            container.Add(row);
            var launchBtn = StudioButton("Launch tracker", "play", () => OpenTracker(id), "quiet");
            launchBtn.name = "tracker-launch-" + id;
            row.Add(launchBtn);
            var show = StudioButton("Show", "external", () => TrackerProcessManager.Instance.Show(id), "quiet");
            row.Add(show);
            var stop = StudioButton("Stop tracker", "stop", () =>
            {
                TrackerProcessManager.Instance.Stop(id);
                UpdateStatus(id + " tracker stopped.");
            }, "quiet");
            stop.name = "tracker-stop-" + id;
            row.Add(stop);
            stop.tooltip = "Stop only the tracker MATREX launched for this rig. Save calibration in its window first.";

            bool supportedBackend = TrackerBackend.TryParse(rig["closedLoopMode"]?.ToString(), out var mode);
            bool canConfigure = !CurrentDemo && supportedBackend &&
                (TrackerBackend.IsFlight(mode) || TrackerBackend.IsWalking(mode)) && DesktopApparatusProfile.LocalAddress((string)rig["zmqAddress"]);
            JObject CurrentRig(JToken rootToken) => DesktopApparatusProfile.Rigs(rootToken).SingleOrDefault(r => (string)r["vrId"] == id);
            string TrackerValue(string key) => (string)CurrentRig(Workspace.System.Root)?["tracker"]?[key] ?? "";
            void SetTrackerValue(string key, string value)
            {
                StudioEdit(Workspace.System, rootToken =>
                {
                    var current = CurrentRig(rootToken);
                    if (current == null) throw new ArgumentException("The selected rig changed. Reopen its tracker settings.");
                    if (!(current["tracker"] is JObject tracker)) { tracker = new JObject(); current["tracker"] = tracker; }
                    tracker[key] = value;
                }, false);
            }
            string detected = canConfigure ? TrackerInstallation.Find(mode) : "";
            string EffectiveLauncher()
            {
                string configured = TrackerValue("executablePath");
                return string.IsNullOrWhiteSpace(configured) ? detected : configured;
            }
            Action refresh = () =>
            {
                bool running = TrackerProcessManager.IsRunning(id);
                bool hasLauncher = canConfigure && !string.IsNullOrWhiteSpace(EffectiveLauncher());
                bool hasCalibration = canConfigure && !string.IsNullOrWhiteSpace(TrackerValue("configFile"));
                state.text = running
                    ? TrackerProcessManager.Status(id)
                    : !canConfigure
                        ? "Tracking input is managed independently."
                        : !hasLauncher
                            ? "Tracker launcher was not detected. Install " + TrackerBackend.DisplayName(mode) + " or browse for its executable."
                            : !hasCalibration
                                ? "Select the tracker calibration file for " + id + "."
                                : "Installed tracker and calibration are ready.";
                launchBtn.SetEnabled(hasLauncher && hasCalibration && !running);
                show.SetEnabled(running);
                stop.SetEnabled(running);
            };
            refresh();
            row.schedule.Execute(refresh).Every(500);
            if (!canConfigure) return;

            var launcherRow = Row();
            container.Add(launcherRow);
            var launcher = ApparatusText(
                "Tracker launcher",
                "tracker-executable-" + id,
                EffectiveLauncher(),
                value => SetTrackerValue("executablePath", string.IsNullOrWhiteSpace(value) ? "" : TrackerInstallation.ResolveSelection(value, mode)),
                "Uses the detected installation when no override is set. Browse for the executable or macOS .app bundle to select a specific build.");
            launcher.style.flexGrow = 1;
            launcherRow.Add(launcher);
            launcherRow.Add(StudioButton("Browse…", "file", () => BrowseFile("Choose " + TrackerBackend.DisplayName(mode) + " launcher", null, p =>
                SetTrackerValue("executablePath", TrackerInstallation.ResolveSelection(p, mode))), "quiet"));
            launcherRow.Add(StudioButton("Detect", "search", () =>
            {
                detected = TrackerInstallation.Find(mode);
                if (string.IsNullOrWhiteSpace(TrackerValue("executablePath"))) RefreshBoundText(launcher, detected);
                refresh();
                UpdateStatus(string.IsNullOrEmpty(detected)
                    ? "No installed tracker was detected. Browse for its launcher."
                    : string.IsNullOrWhiteSpace(TrackerValue("executablePath"))
                        ? "Detected " + detected
                        : "Detected " + detected + ". Configured override remains selected.");
            }, "quiet"));
            BindViewState(launcher, () => { RefreshBoundText(launcher, EffectiveLauncher()); refresh(); });

            var calibrationRow = Row();
            container.Add(calibrationRow);
            var calibration = ApparatusText(
                "Tracker calibration",
                "tracker-calibration-" + id,
                TrackerValue("configFile"),
                value => SetTrackerValue("configFile", value),
                "Calibration/profile passed to the tracker without modification.");
            calibration.style.flexGrow = 1;
            calibrationRow.Add(calibration);
            calibrationRow.Add(StudioButton("Browse…", "file", () => BrowseFile("Choose tracker calibration", null, p =>
                SetTrackerValue("configFile", Path.GetFullPath(p))), "quiet"));
            BindViewState(calibration, () => RefreshBoundText(calibration, TrackerValue("configFile")));
        }

        private void BindSessionBlock(VisualElement holder, int index)
        {
            holder.Clear();
            holder.AddToClassList("session-plan-holder");
            holder.style.height = 68;
            var block = Block(index);
            if (block == null) return;

            var row = Row("session-plan-row");
            row.style.height = 62;
            row.style.position = UnityEngine.UIElements.Position.Relative;
            row.style.overflow = Overflow.Hidden;
            holder.Add(row);

            var config = BlockDocument(index)?.Root as JObject;
            double stepSeconds = Math.Max(0, ExperimentBlocks.EffectiveDuration(config, ExperimentBlocks.Number(block["duration"])));
            double totalSeconds = Math.Max(0.001, SequenceTotalSeconds());
            float ratio = Mathf.Clamp01((float)(stepSeconds / totalSeconds));

            var propBarTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            propBarTrack.style.position = UnityEngine.UIElements.Position.Absolute;
            propBarTrack.style.left = 0;
            propBarTrack.style.right = 0;
            propBarTrack.style.bottom = 0;
            propBarTrack.style.height = 3;
            propBarTrack.style.backgroundColor = new Color(0.14f, 0.20f, 0.27f, 0.7f);
            var propBarFill = new VisualElement { pickingMode = PickingMode.Ignore };
            propBarFill.style.width = Length.Percent(Mathf.Max(6f, ratio * 100f));
            propBarFill.style.height = Length.Percent(100);
            propBarFill.style.backgroundColor = new Color(0.18f, 0.83f, 0.75f, 0.85f);
            propBarTrack.Add(propBarFill);
            row.Add(propBarTrack);

            var number = new Label((index + 1).ToString("00", CultureInfo.InvariantCulture));
            number.AddToClassList("block-number");
            row.Add(number);

            string sceneName = (string)block["sceneName"] ?? "Choice";
            row.Add(new WorkbenchIcon(sceneName == "Swarm" || sceneName == "Kannadi" ? "swarm" : sceneName == "Optomotor" ? "settings" : "motion"));

            var text = new VisualElement { style = { flexGrow = 1, flexBasis = 0, minWidth = 120, marginRight = 10 } };
            row.Add(text);
            var name = new Label(BlockCaption(block));
            name.AddToClassList("session-plan-title");
            text.Add(name);

            string humanScene = ExperimentBlocks.HumanSceneName(sceneName);
            string stimDesc = BlockDescription(block, config);
            var description = new Label(string.IsNullOrWhiteSpace(stimDesc) ? humanScene : $"{humanScene} · {stimDesc}");
            description.AddToClassList("session-plan-description");
            text.Add(description);

            string pctLabel = BuilderSteps.Count > 1 ? $" · {Mathf.RoundToInt(ratio * 100f)}%" : "";
            var durPill = Pill(ExperimentBlocks.Time(stepSeconds) + pctLabel, "accent");
            durPill.tooltip = $"{ExperimentBlocks.Time(stepSeconds)} ({Mathf.RoundToInt(ratio * 100f)}% of protocol)";
            row.Add(durPill);

            var detailsBtn = StudioButton("Details →", null, () => OpenStepDetails(index), "mini");
            detailsBtn.name = "session-step-details-" + index;
            detailsBtn.tooltip = "Open Step " + (index + 1) + " details";
            row.Add(detailsBtn);
        }

        private void BuildExperimentConfigs()
        {
            currentStage = ExperimentStage.Presets;
            var headerActions = Row();
            var blankBtn = StudioButton("Blank Experiment", "plus", CreateBlankExperiment, "quiet");
            blankBtn.name = "create-blank-experiment";
            blankBtn.tooltip = "Create a clean single-step sequence under UserConfigs/ and open Sequence Steps.";
            headerActions.Add(blankBtn);

            var addBlockModalBtn = StudioButton("Stimulus Library…", "sequence", () => ShowExperimentLibrary(null, false), "quiet");
            addBlockModalBtn.name = "open-step-library";
            addBlockModalBtn.tooltip = "Append an individual stimulus template directly into the current sequence.";
            headerActions.Add(addBlockModalBtn);

            var openCustomBtn = StudioButton("Open JSON…", "code", ShowOpenFile, "quiet");
            openCustomBtn.name = "open-custom-sequence-json";
            openCustomBtn.tooltip = "Open any sequence or stimulus JSON file from disk.";
            headerActions.Add(openCustomBtn);

            BuildExperimentHierarchyBar(body, headerActions);

            // Top Active Experiment Banner (1-click advance to Steps or Start)
            var activeBannerActions = Row();
            var configureStepsBtn = StudioButton("Edit Steps →", "sequence", OpenSequenceSteps, "quiet");
            configureStepsBtn.name = "preset-banner-open-steps";
            activeBannerActions.Add(configureStepsBtn);

            var startFromPresetsBtn = StudioButton(CurrentDemo ? "Start Demo" : "Start Experiment", "play", RunPrimaryAction, "primary");
            startFromPresetsBtn.name = "preset-banner-start";
            activeBannerActions.Add(startFromPresetsBtn);

            string firstScene = (string)(BuilderSteps.OfType<JObject>().FirstOrDefault()?["sceneName"]) ?? "Choice";
            var activeBanner = WorkbenchComponents.SectionCard(
                ActiveSequenceDisplayTitle(),
                $"Active experiment · {BuilderSteps.Count} {(BuilderSteps.Count == 1 ? "step" : "steps")} · {SequenceDuration()} · {ExperimentBlocks.HumanSceneName(firstScene)}",
                "play",
                headerActions: activeBannerActions,
                wide: true,
                name: "active-experiment-banner");
            activeBanner.style.paddingBottom = 6;
            activeBanner.style.maxWidth = StyleKeyword.None;
            body.Add(activeBanner);

            // Filter & Search Bar across 9 Modalities + All 29 Starters + Saved Presets
            var galleryCategories = new List<string> { "9 Modalities", "All", "Saved Presets" };
            foreach (string c in ExperimentStarterCatalog.Categories)
                if (!galleryCategories.Contains(c)) galleryCategories.Add(c);

            var filterBar = Row("preset-gallery-filter-bar");
            filterBar.style.maxWidth = StyleKeyword.None;
            var searchBox = new TextField { name = "preset-gallery-search", value = presetGallerySearch ?? "" };
            searchBox.textEdition.placeholder = "Filter presets, scenes, or modalities…";
            searchBox.AddToClassList("preset-gallery-search");
            filterBar.Add(searchBox);

            int catIdx = Math.Max(0, galleryCategories.FindIndex(c => string.Equals(c, presetGalleryCategory, StringComparison.OrdinalIgnoreCase)));
            var catBar = WorkbenchComponents.SegmentedControl(galleryCategories, catIdx, chosenIdx =>
            {
                presetGalleryCategory = galleryCategories[chosenIdx];
                BuildContent();
            }, "preset-gallery-category");
            filterBar.Add(catBar);
            body.Add(filterBar);

            var scroll = new ScrollView { name = "preset-gallery-scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("settings-scroll");
            body.Add(scroll);

            var grid = new VisualElement { name = "preset-gallery-grid" };
            grid.AddToClassList("preset-gallery-grid");
            grid.style.maxWidth = StyleKeyword.None;
            grid.style.width = Length.Percent(100);
            scroll.Add(grid);

            var userSequenceEntries = DiscoverUserSequenceEntries();
            var savedStimulusRefs = ExperimentPresetLibrary.Read(RuntimePaths.ConfigRoot);

            void PopulateCards(string query)
            {
                grid.Clear();
                string activeSeqRel = Path.GetRelativePath(RuntimePaths.ConfigRoot, Workspace.Sequence.Path).Replace('\\', '/');
                bool savedMode = string.Equals(presetGalleryCategory, "Saved Presets", StringComparison.OrdinalIgnoreCase);

                IEnumerable<ExperimentStarterEntry> matches;
                if (savedMode)
                {
                    matches = userSequenceEntries.Where(e =>
                        string.IsNullOrWhiteSpace(query) ||
                        (e.Title + " " + e.Subtitle + " " + e.SequencePath).IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0);
                }
                else
                {
                    matches = ExperimentStarterCatalog.Filter(presetGalleryCategory, query);
                    if (string.Equals(presetGalleryCategory, "All", StringComparison.OrdinalIgnoreCase))
                    {
                        matches = matches.Concat(userSequenceEntries.Where(e =>
                            string.IsNullOrWhiteSpace(query) ||
                            (e.Title + " " + e.Subtitle + " " + e.SequencePath).IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) >= 0));
                    }
                }

                int rendered = 0;
                foreach (var item in matches)
                {
                    rendered++;
                    var entry = item;
                    bool isCurrent = string.Equals(activeSeqRel, entry.SequencePath, StringComparison.OrdinalIgnoreCase) ||
                        Workspace.Sequence.Path.Replace('\\', '/').EndsWith("/" + entry.SequencePath, StringComparison.OrdinalIgnoreCase);

                    var card = Button("", () => LoadExperimentPreset(entry, advanceToSteps: true), "preset-gallery-card");
                    card.name = "preset-card-" + entry.Id;
                    card.EnableInClassList("is-selected", isCurrent);
                    card.tooltip = $"{entry.Title}\n\nEnvironment: {ExperimentBlocks.HumanSceneName(entry.SceneName)} ({entry.SceneName})\nSequence JSON: {entry.SequencePath}";

                    int visModality = entry.ModalityNumber > 0 ? entry.ModalityNumber : InferStepModality(null, null, entry.SequencePath, entry.SceneName);
                    card.Add(CreateModalityVisualCanvas(visModality, entry.SceneName, 72f, "preset-card-visual"));

                    var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
                    topRow.AddToClassList("preset-card-top");
                    var modBadge = new Label(entry.ModalityNumber > 0 ? $"Modality {entry.ModalityNumber}" : "Saved Sequence") { pickingMode = PickingMode.Ignore };
                    modBadge.AddToClassList("preset-card-modality");
                    topRow.Add(modBadge);

                    if (!string.IsNullOrEmpty(entry.Badge))
                    {
                        var rightBadge = new Label(isCurrent ? "Active · " + entry.Badge : entry.Badge) { pickingMode = PickingMode.Ignore };
                        rightBadge.AddToClassList("preset-card-badge");
                        topRow.Add(rightBadge);
                    }
                    card.Add(topRow);

                    var titleLbl = new Label(entry.Title) { pickingMode = PickingMode.Ignore };
                    titleLbl.AddToClassList("preset-card-title");
                    card.Add(titleLbl);

                    var subLbl = new Label(entry.Subtitle) { pickingMode = PickingMode.Ignore };
                    subLbl.AddToClassList("preset-card-subtitle");
                    card.Add(subLbl);

                    var footRow = new VisualElement { pickingMode = PickingMode.Ignore };
                    footRow.AddToClassList("preset-card-footer");
                    var envMeta = new Label(ExperimentBlocks.HumanSceneName(entry.SceneName)) { pickingMode = PickingMode.Ignore };
                    envMeta.AddToClassList("preset-card-meta");
                    footRow.Add(envMeta);

                    var openCta = new Label(isCurrent ? "Edit Steps →" : "Load Preset →") { pickingMode = PickingMode.Ignore };
                    openCta.AddToClassList("preset-card-modality");
                    footRow.Add(openCta);
                    card.Add(footRow);

                    grid.Add(card);
                }

                // In Saved Presets mode, also surface bookmarked step presets from ExperimentPresetLibrary
                if (savedMode && savedStimulusRefs.Count > 0)
                {
                    foreach (string savedRef in savedStimulusRefs)
                    {
                        try
                        {
                            string full = ExperimentConfigFiles.Resolve(savedRef);
                            var stimPreset = ExperimentBlocks.Read(savedRef, full);
                            if (!string.IsNullOrWhiteSpace(query) &&
                                (stimPreset.Title + " " + stimPreset.Description + " " + stimPreset.Reference).IndexOf(query.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
                                continue;
                            rendered++;
                            var stimCard = Button("", () => AddPresetBlock(stimPreset, stimPreset.Scene, null), "preset-gallery-card");
                            stimCard.tooltip = $"Bookmarked stimulus: {stimPreset.Reference}\nClick to append as a step and open Sequence Steps.";

                            int stimModality = InferStepModality(null, stimPreset.Config, null, stimPreset.Scene);
                            stimCard.Add(CreateModalityVisualCanvas(stimModality, stimPreset.Scene, 72f, "preset-card-visual"));

                            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
                            topRow.AddToClassList("preset-card-top");
                            var badge = new Label("Saved Step Preset") { pickingMode = PickingMode.Ignore };
                            badge.AddToClassList("preset-card-modality");
                            topRow.Add(badge);
                            var schemaBadge = new Label(Pretty(stimPreset.Schema)) { pickingMode = PickingMode.Ignore };
                            schemaBadge.AddToClassList("preset-card-badge");
                            topRow.Add(schemaBadge);
                            stimCard.Add(topRow);

                            var titleLbl = new Label(stimPreset.Title) { pickingMode = PickingMode.Ignore };
                            titleLbl.AddToClassList("preset-card-title");
                            stimCard.Add(titleLbl);

                            var subLbl = new Label(stimPreset.Description) { pickingMode = PickingMode.Ignore };
                            subLbl.AddToClassList("preset-card-subtitle");
                            stimCard.Add(subLbl);

                            var footRow = new VisualElement { pickingMode = PickingMode.Ignore };
                            footRow.AddToClassList("preset-card-footer");
                            var envLbl = new Label(ExperimentBlocks.HumanSceneName(stimPreset.Scene)) { pickingMode = PickingMode.Ignore };
                            envLbl.AddToClassList("preset-card-meta");
                            footRow.Add(envLbl);
                            var cta = new Label("Append Step →") { pickingMode = PickingMode.Ignore };
                            cta.AddToClassList("preset-card-modality");
                            footRow.Add(cta);
                            stimCard.Add(footRow);

                            grid.Add(stimCard);
                        }
                        catch { }
                    }
                }

                if (rendered == 0)
                {
                    grid.Add(SessionLabel(
                        savedMode
                            ? "No saved presets yet. Save a sequence variation in Sequence Steps or bookmark a step stimulus in Step Details."
                            : "No presets match this filter. Clear search or choose 'All'.",
                        "quiet-hint"));
                }
            }

            searchBox.RegisterValueChangedCallback(evt =>
            {
                presetGallerySearch = evt.newValue ?? "";
                PopulateCards(presetGallerySearch);
            });
            PopulateCards(presetGallerySearch);
            UpdateStatus();
        }

        internal static int InferStepModality(JObject step, JObject config, string sequencePath = null, string fallbackScene = null)
        {
            if (!string.IsNullOrWhiteSpace(sequencePath))
            {
                var catalogMatch = ExperimentStarterCatalog.FindBySequencePath(sequencePath);
                if (catalogMatch != null && catalogMatch.ModalityNumber > 0)
                    return catalogMatch.ModalityNumber;
            }

            string scene = (string)step?["sceneName"] ?? fallbackScene ?? "Choice";
            JObject payload = config != null ? ExperimentBlocks.Payload(config) : null;

            if (string.Equals(scene, "Optomotor", StringComparison.OrdinalIgnoreCase) || config?["stimuli"] is JArray)
                return 1;
            if (payload != null && ExperimentBlocks.Flag(payload["nightSky"]?["enabled"]))
                return 7;
            if (payload != null && !string.IsNullOrWhiteSpace((string)payload["skyboxPath"]))
                return 6;
            if (string.Equals(scene, "Choice_Hangar3d", StringComparison.OrdinalIgnoreCase))
                return 5;
            if (string.Equals(scene, "Kannadi", StringComparison.OrdinalIgnoreCase) || string.Equals(scene, "Swarm", StringComparison.OrdinalIgnoreCase))
                return 4;
            if (ExperimentBlocks.Flag(step?["autoTrim"]) || (payload != null && ExperimentBlocks.Flag(payload["headingReference"]?["enabled"])))
                return 9;
            if (string.Equals(scene, "Choice_Selwyn", StringComparison.OrdinalIgnoreCase))
                return 8;
            if (scene.StartsWith("TerrainChoice_", StringComparison.OrdinalIgnoreCase))
                return 4;
            if ((payload?["objects"] as JArray)?.Count >= 4)
                return 2;
            return 3;
        }

        internal static VisualElement CreateModalityVisualCanvas(
            int modalityNumber,
            string sceneName,
            float heightPx,
            string cssClass,
            string overlayLeft = null,
            string overlayRight = null)
        {
            int mod = Mathf.Clamp(modalityNumber, 1, 9);
            var canvas = new VisualElement { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(cssClass)) canvas.AddToClassList(cssClass);
            canvas.style.width = Length.Percent(100);
            canvas.style.height = heightPx;
            canvas.style.minHeight = heightPx;
            canvas.style.position = UnityEngine.UIElements.Position.Relative;
            canvas.style.overflow = Overflow.Hidden;
            canvas.style.backgroundColor = new Color(0.047f, 0.067f, 0.094f, 1f);

            canvas.generateVisualContent += ctx =>
            {
                float w = canvas.contentRect.width;
                float h = canvas.contentRect.height;
                if (w <= 12f || h <= 12f) return;
                var p = ctx.painter2D;
                DrawModalityArtwork(p, mod, w, h);
            };

            if (mod == 6 && string.IsNullOrEmpty(overlayLeft))
            {
                string[] dirs = { "W", "N", "E", "S" };
                float[] fracs = { 0.14f, 0.38f, 0.62f, 0.86f };
                for (int i = 0; i < dirs.Length; i++)
                {
                    var tickLbl = new Label(dirs[i]) { pickingMode = PickingMode.Ignore };
                    tickLbl.style.position = UnityEngine.UIElements.Position.Absolute;
                    tickLbl.style.left = Length.Percent(fracs[i] * 100f);
                    tickLbl.style.bottom = 3;
                    tickLbl.style.fontSize = 9.5f;
                    tickLbl.style.unityFontStyleAndWeight = dirs[i] == "N" ? FontStyle.Bold : FontStyle.Normal;
                    tickLbl.style.color = dirs[i] == "N" ? new Color(0.37f, 0.92f, 0.83f, 0.95f) : new Color(0.64f, 0.74f, 0.84f, 0.85f);
                    canvas.Add(tickLbl);
                }
            }
            else if (mod == 8 && string.IsNullOrEmpty(overlayRight))
            {
                var scaleLbl = new Label("59 × 51 km") { pickingMode = PickingMode.Ignore };
                scaleLbl.style.position = UnityEngine.UIElements.Position.Absolute;
                scaleLbl.style.right = 8;
                scaleLbl.style.bottom = 4;
                scaleLbl.style.fontSize = 9.5f;
                scaleLbl.style.unityFontStyleAndWeight = FontStyle.Bold;
                scaleLbl.style.color = new Color(0.60f, 0.96f, 0.89f, 0.92f);
                canvas.Add(scaleLbl);
            }

            if (!string.IsNullOrEmpty(overlayLeft))
            {
                var leftChip = new Label(overlayLeft) { pickingMode = PickingMode.Ignore };
                leftChip.style.position = UnityEngine.UIElements.Position.Absolute;
                leftChip.style.left = 8;
                leftChip.style.bottom = 6;
                leftChip.style.fontSize = 10.5f;
                leftChip.style.unityFontStyleAndWeight = FontStyle.Bold;
                leftChip.style.paddingLeft = leftChip.style.paddingRight = 7;
                leftChip.style.paddingTop = leftChip.style.paddingBottom = 2;
                leftChip.style.borderTopLeftRadius = leftChip.style.borderTopRightRadius =
                    leftChip.style.borderBottomLeftRadius = leftChip.style.borderBottomRightRadius = 5;
                leftChip.style.backgroundColor = new Color(0.06f, 0.09f, 0.13f, 0.84f);
                leftChip.style.color = new Color(0.92f, 0.96f, 0.99f, 0.96f);
                canvas.Add(leftChip);
            }

            if (!string.IsNullOrEmpty(overlayRight))
            {
                var rightChip = new Label(overlayRight) { pickingMode = PickingMode.Ignore };
                rightChip.style.position = UnityEngine.UIElements.Position.Absolute;
                rightChip.style.right = 8;
                rightChip.style.bottom = 6;
                rightChip.style.fontSize = 10.5f;
                rightChip.style.unityFontStyleAndWeight = FontStyle.Bold;
                rightChip.style.paddingLeft = rightChip.style.paddingRight = 7;
                rightChip.style.paddingTop = rightChip.style.paddingBottom = 2;
                rightChip.style.borderTopLeftRadius = rightChip.style.borderTopRightRadius =
                    rightChip.style.borderBottomLeftRadius = rightChip.style.borderBottomRightRadius = 5;
                rightChip.style.backgroundColor = new Color(0.06f, 0.16f, 0.17f, 0.88f);
                rightChip.style.color = new Color(0.60f, 0.96f, 0.89f, 0.96f);
                canvas.Add(rightChip);
            }

            return canvas;
        }

        private static void DrawModalityArtwork(Painter2D p, int mod, float w, float h)
        {
            Color teal = new Color(0.18f, 0.83f, 0.75f, 0.92f);
            Color cyan = new Color(0.22f, 0.74f, 0.97f, 0.85f);
            Color amber = new Color(0.98f, 0.75f, 0.18f, 0.92f);
            Color gridStroke = new Color(0.20f, 0.30f, 0.40f, 0.55f);

            static void DrawArcPolyline(Painter2D painter, Vector2 c, float r, float startRad, float endRad, int segs = 20)
            {
                painter.BeginPath();
                for (int i = 0; i <= segs; i++)
                {
                    float a = Mathf.Lerp(startRad, endRad, i / (float)segs);
                    Vector2 pt = new Vector2(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r);
                    if (i == 0) painter.MoveTo(pt);
                    else painter.LineTo(pt);
                }
                painter.Stroke();
            }

            static void DrawArrowHead(Painter2D painter, Vector2 tip, Vector2 dir, float size, Color color)
            {
                Vector2 n = dir.normalized;
                Vector2 perp = new Vector2(-n.y, n.x);
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(tip);
                painter.LineTo(tip - n * size + perp * (size * 0.58f));
                painter.LineTo(tip - n * size - perp * (size * 0.58f));
                painter.ClosePath();
                painter.Fill();
            }

            switch (mod)
            {
                case 1: // Optomotor: sinusoidal/square grating stripes + curved yaw rotation arrow
                {
                    float stripW = w * 0.64f;
                    int cols = 28;
                    float cw = stripW / cols;
                    for (int i = 0; i < cols; i++)
                    {
                        float phase = (i / (float)cols) * Mathf.PI * 2f * 4.5f;
                        float lum = 0.5f + 0.5f * Mathf.Cos(phase);
                        p.fillColor = Color.Lerp(new Color(0.06f, 0.10f, 0.15f, 0.95f), new Color(0.35f, 0.88f, 0.82f, 0.52f), lum);
                        p.BeginPath();
                        float x0 = i * cw;
                        p.MoveTo(new Vector2(x0, 0));
                        p.LineTo(new Vector2(x0 + cw + 0.6f, 0));
                        p.LineTo(new Vector2(x0 + cw + 0.6f, h));
                        p.LineTo(new Vector2(x0, h));
                        p.ClosePath();
                        p.Fill();
                    }

                    Vector2 c = new Vector2(w * 0.82f, h * 0.52f);
                    float r = Mathf.Min(h * 0.34f, w * 0.13f);
                    p.lineWidth = 1.5f;
                    p.strokeColor = new Color(0.32f, 0.46f, 0.60f, 0.8f);
                    p.BeginPath();
                    p.Arc(c, r, 0f, 360f);
                    p.Stroke();

                    p.strokeColor = teal;
                    p.lineWidth = 2.2f;
                    float a0 = -2.35f, a1 = -0.35f;
                    DrawArcPolyline(p, c, r + 5f, a0, a1, 18);
                    Vector2 tip = new Vector2(c.x + Mathf.Cos(a1) * (r + 5f), c.y + Mathf.Sin(a1) * (r + 5f));
                    Vector2 tan = new Vector2(-Mathf.Sin(a1), Mathf.Cos(a1));
                    DrawArrowHead(p, tip, tan, 6.5f, teal);

                    p.fillColor = Color.white;
                    p.BeginPath();
                    p.Arc(c, 3.2f, 0f, 360f);
                    p.Fill();
                    break;
                }

                case 2: // Simple Stimuli: high-contrast vertical fixation bar + horizon dot cluster
                {
                    float hy = h * 0.76f;
                    p.strokeColor = gridStroke;
                    p.lineWidth = 1f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(10f, hy));
                    p.LineTo(new Vector2(w - 10f, hy));
                    p.Stroke();

                    float bx = w * 0.28f;
                    float bw = 12f;
                    float bt = h * 0.14f, bb = h * 0.80f;
                    p.fillColor = new Color(0.93f, 0.97f, 1.0f, 0.94f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(bx - bw * 0.5f, bt));
                    p.LineTo(new Vector2(bx + bw * 0.5f, bt));
                    p.LineTo(new Vector2(bx + bw * 0.5f, bb));
                    p.LineTo(new Vector2(bx - bw * 0.5f, bb));
                    p.ClosePath();
                    p.Fill();

                    p.strokeColor = teal;
                    p.lineWidth = 1.2f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(bx - 16f, bt)); p.LineTo(new Vector2(bx - 11f, bt));
                    p.MoveTo(new Vector2(bx - 16f, bb)); p.LineTo(new Vector2(bx - 11f, bb));
                    p.Stroke();

                    Vector2[] dots =
                    {
                        new Vector2(0.56f, 0.48f), new Vector2(0.62f, 0.34f), new Vector2(0.65f, 0.60f),
                        new Vector2(0.71f, 0.44f), new Vector2(0.76f, 0.30f), new Vector2(0.78f, 0.56f),
                        new Vector2(0.84f, 0.42f), new Vector2(0.89f, 0.52f), new Vector2(0.60f, 0.68f)
                    };
                    float[] radii = { 4.8f, 3.4f, 4.0f, 5.4f, 3.0f, 4.4f, 3.8f, 3.2f, 2.8f };
                    for (int i = 0; i < dots.Length; i++)
                    {
                        p.fillColor = i % 2 == 0 ? teal : new Color(0.82f, 0.92f, 0.98f, 0.9f);
                        p.BeginPath();
                        p.Arc(new Vector2(w * dots[i].x, h * dots[i].y), radii[i], 0f, 360f);
                        p.Fill();
                    }
                    break;
                }

                case 3: // 2-Way / N-Object Choice + .glb: polar arena rings, origin vector, ±45° target beacons
                {
                    Vector2 c = new Vector2(w * 0.50f, h * 0.66f);
                    float rOuter = Mathf.Min(h * 0.52f, w * 0.28f);
                    p.lineWidth = 1f;
                    p.strokeColor = gridStroke;
                    DrawArcPolyline(p, c, rOuter * 0.55f, -Mathf.PI * 0.92f, -Mathf.PI * 0.08f, 20);
                    DrawArcPolyline(p, c, rOuter, -Mathf.PI * 0.92f, -Mathf.PI * 0.08f, 24);

                    Vector2 tLeft = c + new Vector2(-0.707f, -0.707f) * rOuter * 0.92f;
                    Vector2 tRight = c + new Vector2(0.707f, -0.707f) * rOuter * 0.92f;

                    p.strokeColor = new Color(0.18f, 0.83f, 0.75f, 0.35f);
                    p.BeginPath();
                    p.MoveTo(c); p.LineTo(tLeft);
                    p.MoveTo(c); p.LineTo(tRight);
                    p.Stroke();

                    p.strokeColor = new Color(0.94f, 0.97f, 1f, 0.9f);
                    p.lineWidth = 1.8f;
                    Vector2 northTip = c + new Vector2(0f, -rOuter * 0.48f);
                    p.BeginPath(); p.MoveTo(c); p.LineTo(northTip); p.Stroke();
                    DrawArrowHead(p, northTip, new Vector2(0f, -1f), 5.5f, Color.white);

                    p.fillColor = Color.white;
                    p.BeginPath(); p.Arc(c, 3.6f, 0f, 360f); p.Fill();

                    p.fillColor = teal;
                    p.BeginPath(); p.Arc(tLeft, 6.2f, 0f, 360f); p.Fill();

                    // Right beacon: crisp 3D diamond/cube prism
                    float s = 6.8f;
                    p.fillColor = amber;
                    p.BeginPath();
                    p.MoveTo(tRight + new Vector2(0, -s));
                    p.LineTo(tRight + new Vector2(s, 0));
                    p.LineTo(tRight + new Vector2(0, s));
                    p.LineTo(tRight + new Vector2(-s, 0));
                    p.ClosePath();
                    p.Fill();
                    break;
                }

                case 4: // Forest, Swarms & Kannadi: multi-tree canopy dots + aligned cohesive swarm vectors
                {
                    Vector2[] trees =
                    {
                        new Vector2(0.11f, 0.25f), new Vector2(0.18f, 0.74f), new Vector2(0.24f, 0.20f),
                        new Vector2(0.80f, 0.24f), new Vector2(0.88f, 0.72f), new Vector2(0.74f, 0.78f)
                    };
                    foreach (var t in trees)
                    {
                        Vector2 tc = new Vector2(w * t.x, h * t.y);
                        p.fillColor = new Color(0.10f, 0.42f, 0.36f, 0.55f);
                        p.BeginPath(); p.Arc(tc, 9.5f, 0f, 360f); p.Fill();
                        p.strokeColor = new Color(0.20f, 0.68f, 0.56f, 0.75f);
                        p.lineWidth = 1.2f;
                        p.BeginPath(); p.Arc(tc, 9.5f, 0f, 360f); p.Stroke();
                    }

                    Vector2[] agents =
                    {
                        new Vector2(0.34f, 0.66f), new Vector2(0.41f, 0.46f), new Vector2(0.45f, 0.72f),
                        new Vector2(0.51f, 0.34f), new Vector2(0.54f, 0.56f), new Vector2(0.61f, 0.42f),
                        new Vector2(0.64f, 0.66f), new Vector2(0.70f, 0.50f)
                    };
                    Vector2 flowDir = new Vector2(0.86f, -0.50f).normalized;
                    for (int i = 0; i < agents.Length; i++)
                    {
                        bool peer = i == 4;
                        Color col = peer ? amber : teal;
                        Vector2 pos = new Vector2(w * agents[i].x, h * agents[i].y);
                        Vector2 tip = pos + flowDir * (peer ? 13f : 10f);
                        p.strokeColor = col;
                        p.lineWidth = peer ? 2.2f : 1.6f;
                        p.BeginPath(); p.MoveTo(pos - flowDir * 4f); p.LineTo(tip); p.Stroke();
                        DrawArrowHead(p, tip, flowDir, peer ? 6f : 4.8f, col);
                    }
                    break;
                }

                case 5: // 3D-Scanned Landscape Mesh: perspective terrain mesh grid + AGL floor-tracking marker
                {
                    float horizonY = h * 0.24f;
                    float bottomY = h * 0.92f;
                    p.strokeColor = new Color(0.20f, 0.64f, 0.78f, 0.48f);
                    p.lineWidth = 1.1f;

                    for (int i = -3; i <= 3; i++)
                    {
                        float topX = w * 0.5f + i * (w * 0.065f);
                        float botX = w * 0.5f + i * (w * 0.16f);
                        p.BeginPath();
                        p.MoveTo(new Vector2(topX, horizonY));
                        p.LineTo(new Vector2(botX, bottomY));
                        p.Stroke();
                    }

                    for (int r = 0; r < 4; r++)
                    {
                        float t = (r + 1) / 4.2f;
                        float baseY = Mathf.Lerp(horizonY, bottomY, t * t);
                        p.strokeColor = r == 2 ? teal : new Color(0.22f, 0.68f, 0.76f, 0.55f);
                        p.lineWidth = r == 2 ? 1.5f : 1.1f;
                        p.BeginPath();
                        int steps = 20;
                        for (int s = 0; s <= steps; s++)
                        {
                            float u = s / (float)steps;
                            float x = Mathf.Lerp(w * 0.06f, w * 0.94f, u);
                            float relief = Mathf.Sin(u * Mathf.PI * 3f + r * 0.9f) * (4.5f + r * 2.2f);
                            Vector2 pt = new Vector2(x, baseY - relief);
                            if (s == 0) p.MoveTo(pt);
                            else p.LineTo(pt);
                        }
                        p.Stroke();
                    }

                    Vector2 craft = new Vector2(w * 0.54f, h * 0.25f);
                    Vector2 ground = new Vector2(w * 0.54f, h * 0.67f);
                    p.strokeColor = amber;
                    p.lineWidth = 1.6f;
                    p.BeginPath(); p.MoveTo(craft); p.LineTo(ground); p.Stroke();
                    p.fillColor = amber;
                    p.BeginPath(); p.Arc(craft, 4.2f, 0f, 360f); p.Fill();
                    p.strokeColor = amber;
                    p.BeginPath(); p.Arc(ground, 5.5f, 0f, 360f); p.Stroke();
                    break;
                }

                case 6: // 360° Photosphere Panorama: horizon mountain/tree silhouette + N/E/S/W ticks
                {
                    float baseH = h * 0.76f;
                    float[] xs = { 0f, 0.10f, 0.21f, 0.32f, 0.43f, 0.55f, 0.67f, 0.79f, 0.90f, 1.0f };
                    float[] ys = { 0.56f, 0.42f, 0.52f, 0.28f, 0.48f, 0.34f, 0.54f, 0.38f, 0.50f, 0.44f };

                    p.fillColor = new Color(0.11f, 0.25f, 0.32f, 0.85f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(0, h));
                    for (int i = 0; i < xs.Length; i++)
                        p.LineTo(new Vector2(w * xs[i], h * ys[i]));
                    p.LineTo(new Vector2(w, h));
                    p.ClosePath();
                    p.Fill();

                    p.strokeColor = teal;
                    p.lineWidth = 1.8f;
                    p.BeginPath();
                    for (int i = 0; i < xs.Length; i++)
                    {
                        Vector2 pt = new Vector2(w * xs[i], h * ys[i]);
                        if (i == 0) p.MoveTo(pt);
                        else p.LineTo(pt);
                    }
                    p.Stroke();

                    p.strokeColor = new Color(0.45f, 0.62f, 0.78f, 0.65f);
                    p.lineWidth = 1f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(0, baseH));
                    p.LineTo(new Vector2(w, baseH));
                    for (int t = 1; t < 16; t++)
                    {
                        float tx = w * (t / 16f);
                        float tickLen = (t % 4 == 2) ? 6f : 3f;
                        p.MoveTo(new Vector2(tx, baseH - tickLen));
                        p.LineTo(new Vector2(tx, baseH + 2f));
                    }
                    p.Stroke();
                    break;
                }

                case 7: // Milky Way & Earth Night Sky: starfield + diagonal galactic band + horizon arc
                {
                    // Diagonal luminous Milky Way band
                    p.lineWidth = h * 0.34f;
                    p.strokeColor = new Color(0.22f, 0.48f, 0.78f, 0.18f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(w * 0.08f, h * 0.86f));
                    p.LineTo(new Vector2(w * 0.90f, h * 0.10f));
                    p.Stroke();

                    p.lineWidth = h * 0.14f;
                    p.strokeColor = new Color(0.42f, 0.84f, 0.95f, 0.24f);
                    p.BeginPath();
                    p.MoveTo(new Vector2(w * 0.12f, h * 0.82f));
                    p.LineTo(new Vector2(w * 0.86f, h * 0.14f));
                    p.Stroke();

                    for (int i = 0; i < 26; i++)
                    {
                        float sx = ((i * 37 + 13) % 97) / 97f * (w - 16f) + 8f;
                        float sy = ((i * 53 + 29) % 83) / 83f * (h * 0.76f) + 5f;
                        float sr = (i % 5 == 0) ? 2.3f : (i % 3 == 0 ? 1.6f : 1.1f);
                        p.fillColor = (i % 5 == 0) ? new Color(0.75f, 0.96f, 1f, 0.95f) : new Color(0.85f, 0.91f, 0.98f, 0.72f);
                        p.BeginPath();
                        p.Arc(new Vector2(sx, sy), sr, 0f, 360f);
                        p.Fill();
                    }

                    p.strokeColor = teal;
                    p.lineWidth = 1.6f;
                    p.BeginPath();
                    for (int s = 0; s <= 20; s++)
                    {
                        float u = s / 20f;
                        float hx = u * w;
                        float hy = h * 0.88f - Mathf.Sin(u * Mathf.PI) * (h * 0.13f);
                        if (s == 0) p.MoveTo(new Vector2(hx, hy));
                        else p.LineTo(new Vector2(hx, hy));
                    }
                    p.Stroke();
                    break;
                }

                case 8: // Continental Satellite Terrain (RWT): smooth topographic contour lines + scale bar
                {
                    Vector2[] peaks = { new Vector2(w * 0.34f, h * 0.50f), new Vector2(w * 0.66f, h * 0.44f) };
                    for (int pk = 0; pk < peaks.Length; pk++)
                    {
                        for (int ring = 1; ring <= 4; ring++)
                        {
                            float rx = ring * (w * 0.068f) * (pk == 0 ? 1.1f : 0.92f);
                            float ry = ring * (h * 0.115f);
                            p.strokeColor = ring == 1 ? teal : new Color(0.18f, 0.72f, 0.68f, Mathf.Lerp(0.75f, 0.25f, (ring - 1) / 3f));
                            p.lineWidth = ring == 1 ? 1.6f : 1.1f;
                            p.BeginPath();
                            int segs = 28;
                            for (int s = 0; s <= segs; s++)
                            {
                                float a = (s / (float)segs) * Mathf.PI * 2f;
                                float warp = 1f + 0.14f * Mathf.Sin(a * 3f + pk * 1.7f) + 0.08f * Mathf.Cos(a * 2f);
                                Vector2 pt = peaks[pk] + new Vector2(Mathf.Cos(a) * rx * warp, Mathf.Sin(a) * ry * warp);
                                if (s == 0) p.MoveTo(pt);
                                else p.LineTo(pt);
                            }
                            p.Stroke();
                        }
                    }

                    // Scale bar ticks in bottom-right
                    float sx0 = w - 76f, sx1 = w - 12f, sy = h - 18f;
                    p.strokeColor = new Color(0.72f, 0.94f, 0.90f, 0.9f);
                    p.lineWidth = 1.5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(sx0, sy - 3f)); p.LineTo(new Vector2(sx0, sy));
                    p.LineTo(new Vector2(sx1, sy)); p.LineTo(new Vector2(sx1, sy - 3f));
                    p.Stroke();
                    break;
                }

                default: // Modality 9: Heading, Gain & Auto-Trim: circular compass ring + confidence sector + mean vector
                {
                    Vector2 c = new Vector2(w * 0.42f, h * 0.50f);
                    float r = Mathf.Min(h * 0.37f, w * 0.18f);

                    // Confidence sector wedge around -55° (NNE)
                    float meanAng = -1.10f, halfSpan = 0.42f;
                    p.fillColor = new Color(0.18f, 0.83f, 0.75f, 0.22f);
                    p.BeginPath();
                    p.MoveTo(c);
                    for (int s = 0; s <= 14; s++)
                    {
                        float a = Mathf.Lerp(meanAng - halfSpan, meanAng + halfSpan, s / 14f);
                        p.LineTo(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                    }
                    p.ClosePath();
                    p.Fill();

                    p.strokeColor = new Color(0.32f, 0.48f, 0.62f, 0.85f);
                    p.lineWidth = 1.4f;
                    p.BeginPath();
                    p.Arc(c, r, 0f, 360f);
                    for (int t = 0; t < 8; t++)
                    {
                        float a = t * Mathf.PI * 0.25f;
                        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                        p.MoveTo(c + dir * (r - 3.5f));
                        p.LineTo(c + dir * (r + 2.5f));
                    }
                    p.Stroke();

                    Vector2 vecTip = c + new Vector2(Mathf.Cos(meanAng), Mathf.Sin(meanAng)) * (r * 0.88f);
                    p.strokeColor = teal;
                    p.lineWidth = 2.4f;
                    p.BeginPath(); p.MoveTo(c); p.LineTo(vecTip); p.Stroke();
                    DrawArrowHead(p, vecTip, new Vector2(Mathf.Cos(meanAng), Mathf.Sin(meanAng)), 6.2f, teal);

                    // Auto-trim baseline balance gauge on right
                    float gx = w * 0.76f, gy = h * 0.52f, gw = w * 0.14f;
                    p.strokeColor = gridStroke;
                    p.lineWidth = 1.5f;
                    p.BeginPath();
                    p.MoveTo(new Vector2(gx - gw, gy)); p.LineTo(new Vector2(gx + gw, gy));
                    p.MoveTo(new Vector2(gx, gy - 10f)); p.LineTo(new Vector2(gx, gy + 10f));
                    p.Stroke();
                    p.fillColor = cyan;
                    p.BeginPath(); p.Arc(new Vector2(gx, gy), 4f, 0f, 360f); p.Fill();
                    break;
                }
            }
        }

        private Label SessionLabel(string text, string css)
        {
            var label = new Label(text);
            label.AddToClassList(css);
            return label;
        }

        private void ShowReplayLauncher() => ShowRecordingLibrary();

        private void ShowEditorTools()
        {
            var dialog = OpenModal("Configuration Tools", "Every JSON value remains accessible with full lossless fidelity, including custom extensions.");
            dialog.Add(StudioButton("All schema parameters", "settings", () => { CloseModal(); advancedMode = true; BuildContent(); }));
            dialog.Add(StudioButton("Edit raw JSON", "code", () => { CloseModal(); jsonMode = true; BuildContent(); }));
            dialog.Add(StudioButton("Effective JSON & defaults", "file", ShowEffectiveConfiguration));
            dialog.Add(StudioButton("Keyboard shortcuts", "help", ShowKeyboardHelp));
            dialog.Add(StudioButton("Open another JSON file…", "file", () => { CloseModal(); ShowOpenFile(); }));
            dialog.Add(StudioButton("Save an independent copy…", "copy", () => { CloseModal(); ShowVariation(null); }));
            var revert = StudioButton("Revert to saved disk JSON", "loop", () =>
            {
                selected.RevertToSaved();
                CloseModal();
                BuildNavigation();
                BuildContent();
            });
            revert.tooltip = "Restore this file's last saved disk bytes. Undo restores your draft, including custom fields.";
            dialog.Add(revert);
        }
    }
}
