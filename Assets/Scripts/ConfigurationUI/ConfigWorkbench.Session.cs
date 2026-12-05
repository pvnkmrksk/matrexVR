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
                "sequence.json",
                isExpanded: isExpanded,
                onToggleExpand: next =>
                {
                    if (next) expandedSections.Remove(cardStateKey);
                    else expandedSections.Add(cardStateKey);
                },
                summaryText: SummaryText(),
                icon: "sequence",
                wide: false,
                name: "sequence-flags");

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
            titleField.style.width = 240;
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
                "Shown across Run, Recordings, and exported dataset READMEs",
                new[] { "title" },
                ConfigSchema.Child(seqSchema, "title"),
                compact: true));

            // Row 2: Loop + progressive reveal of loopStartIndex
            var loopWrap = Row();
            var loopSwitch = StateSwitch(
                ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true),
                on => StudioEdit(Workspace.Sequence, r => { r["loop"] = on; handle.SetSummary(SummaryText()); }, false),
                "sequence-loop");
            loopWrap.Add(loopSwitch);

            var loopStartWrap = Row();
            loopStartWrap.style.marginLeft = 14;
            var loopStartLabel = new Label("from step #");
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
                "Repeat sequence (loop)",
                loopWrap,
                "Cycle steps continuously until stopped or session hard stop",
                new[] { "loop" },
                ConfigSchema.Child(seqSchema, "loop"),
                compact: true));

            // Row 3: Shuffle (randomise)
            var shuffleSwitch = StateSwitch(
                ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"]),
                on => StudioEdit(Workspace.Sequence, r => { r["randomise"] = on; handle.SetSummary(SummaryText()); }, false),
                "sequence-randomise");
            bodyEl.Add(WorkbenchComponents.FormRow(
                "Shuffle step order",
                shuffleSwitch,
                "Randomize step order per cycle while keeping matching groups together",
                new[] { "randomise" },
                ConfigSchema.Child(seqSchema, "randomise"),
                compact: true));

            // Row 4: Random Seed Mode + progressive reveal of explicit seed
            var seedWrap = Row("sequence-seed");
            string selectedMode = (string)Workspace.Sequence.Root["randomSeedMode"] ?? "Fixed";
            bool randomMode = string.Equals(selectedMode, "Random", StringComparison.OrdinalIgnoreCase);
            var mode = new DropdownField(new List<string> { "Fixed", "Random" }, randomMode ? 1 : 0)
            {
                name = "sequence-seed-mode",
                tooltip = "Fixed repeats the configured seed identically. Random draws a fresh seed per run and archives it for replay."
            };
            mode.style.width = 112;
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
                "Resolved seed is recorded in reproducibility.json for Same-Build Replay",
                new[] { "randomSeedMode" },
                ConfigSchema.Child(seqSchema, "randomSeedMode"),
                isLast: true,
                compact: true));

            // Progressive disclosure for session hard stop, pre-experiment staging & auto-start
            const string seqAdvKey = "sequence-root-advanced";
            var adv = WorkbenchComponents.AdvancedDisclosure(
                "Session hard stop, animal staging & startup options",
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
                "Preview live closed-loop tracking while placing animals before recording begins",
                compact: true));

            var autoStart = StateSwitch(
                ExperimentBlocks.Flag(Workspace.Sequence.Root["autoStart"]),
                on => StudioEdit(Workspace.Sequence, r => r["autoStart"] = on, false),
                "sequence-autoStart");
            adv.Add(WorkbenchComponents.FormRow(
                "Auto-start on next launch",
                autoStart,
                "Automatically launch this saved sequence when MATREX opens (pass -configure to override)",
                isLast: true,
                compact: true));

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
            scroll.Add(overview);

            // Left: Clean Demo Launch Card with inline Flying/Walking switch + 3-stage actions
            var launcherCol = new VisualElement();
            launcherCol.AddToClassList("home-launcher");
            overview.Add(launcherCol);

            var demoCard = WorkbenchComponents.SectionCard(
                "Explore in Desktop Demo",
                "Try the complete closed-loop loop immediately with keyboard & simulated input — no animal, camera, or LED panels required.",
                "play",
                name: "demo-launch-card");

            int modeIndex = CurrentMovement == "walking" ? 1 : 0;
            var modeSwitch = WorkbenchComponents.SegmentedControl(
                new[] { "Flying · Simulated + Arrows", "Walking · Keyboard WASD / Arrows" },
                modeIndex,
                idx => ChooseQuickStart(idx == 1 ? "walking" : "flying", CurrentWorld, true),
                "quickstart-demo-mode",
                new[]
                {
                    "Simulated tethered flight with forward autopilot and Arrow / A-D steering.",
                    "Keyboard spherical-treadmill walking demo using Arrow keys and A / D rotation."
                });
            demoCard.Add(WorkbenchComponents.FormRow("Demo input mode", modeSwitch, isLast: false, compact: true));

            var quickWorldsLabel = WorkbenchComponents.GroupEyebrow("QUICK STARTER WORLDS");
            demoCard.Add(quickWorldsLabel);
            var previews = Row("world-previews");
            previews.style.marginBottom = 10;
            previews.Add(WorldChoice("night-sky", "Night sky", "Selwyn satellite terrain beneath a calibrated star sky.", "night"));
            previews.Add(WorldChoice("forest", "Forest corridor", "Grounded tree landscape with closed-loop flight or walking.", "forest"));
            demoCard.Add(previews);

            var launchActions = Row();
            launchActions.style.flexWrap = Wrap.Wrap;
            launchActions.style.marginTop = 4;
            var chooseExpBtn = StudioButton("Choose Experiment ①", "overview", OpenExperimentPresets, "quiet");
            chooseExpBtn.name = "demo-open-presets";
            chooseExpBtn.tooltip = "Browse all 9 publication modalities and 29 ready-made study sequences.";
            launchActions.Add(chooseExpBtn);

            var configStepsBtn = StudioButton("Configure Steps ②", "sequence", OpenSequenceSteps, "quiet");
            configStepsBtn.name = "demo-open-steps";
            configStepsBtn.tooltip = "Inspect or reorder sequence steps and step parameters.";
            launchActions.Add(configStepsBtn);

            var startDemoBtn = StudioButton(UsePreExperimentScene ? "Prepare demo" : "Start demo", "play", RunPrimaryAction, "primary");
            startDemoBtn.name = "demo-start-inline";
            launchActions.Add(startDemoBtn);
            demoCard.Add(launchActions);
            launcherCol.Add(demoCard);

            var rigBanner = Row("demo-configure");
            rigBanner.Add(new WorkbenchIcon("system"));
            var copy = SessionLabel("Have physical rigs, LED panels, or cameras? Configure VR1–VR16 outputs and native trackers.", "apparatus-copy");
            copy.style.flexGrow = 1;
            rigBanner.Add(copy);
            var rigBtn = StudioButton("Rig Setup →", "settings", OpenRigSetup, "quiet");
            rigBtn.name = "demo-configure";
            rigBanner.Add(rigBtn);
            launcherCol.Add(rigBanner);

            // Right: Active Experiment & Steps Summary Card
            var rightCol = new VisualElement();
            rightCol.style.flexGrow = 1;
            rightCol.style.flexBasis = 440;
            rightCol.style.minWidth = 360;
            overview.Add(rightCol);
            BuildActiveExperimentSummaryCard(rightCol);

            // Compact collapsible Recording & Subject Metadata below
            var recActions = Row();
            recActions.Add(BuildSwarmRecordingButton());
            AddSessionPlotLink(recActions);
            var demoMetaCard = WorkbenchComponents.SchemaSectionCard(
                "Subject & Recording Metadata",
                "AnimalMetadata.json",
                isExpanded: sessionDetailsOpen,
                onToggleExpand: open => sessionDetailsOpen = open,
                summaryText: "Pose CSV + self-documenting README.md archived automatically",
                icon: "camera",
                headerActions: recActions,
                wide: true,
                name: "recording-details");
            BuildCompactSessionAndCohortBody(demoMetaCard.Body);
            scroll.Add(demoMetaCard.Root);
        }

        private void BuildConfiguredRigLaunchpad(VisualElement scroll)
        {
            var rigs = DesktopApparatusProfile.Rigs(Workspace.System.Root).ToList();
            string presentation = DesktopApparatusProfile.Presentation(Workspace.System.Root);
            string outputText = presentation == "led" ? "LED panels" : presentation == "monitors" ? "Calibrated monitors" : "Single view";

            // Top Compact Readiness & Staging Bar (fits in 54px!)
            var readinessBar = Row("recording-summary");
            readinessBar.name = "configured-readiness-bar";
            readinessBar.style.maxWidth = 1240;
            readinessBar.style.marginBottom = 10;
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

            var demoBenchBtn = StudioButton("Switch to Desktop Demo", "overview", () => SwitchToDesktopDemoMode(false), "quiet");
            demoBenchBtn.name = "switch-to-desktop-demo";
            demoBenchBtn.tooltip = "Bench-test protocols with keyboard/simulated movement while keeping your physical rig configuration saved.";
            readinessBar.Add(demoBenchBtn);

            scroll.Add(readinessBar);

            // Above-the-Fold 2-Column Rig Launchpad (1920x1080)
            var columns = new VisualElement();
            columns.AddToClassList("rig-two-col");
            columns.style.flexDirection = FlexDirection.Row;
            columns.style.flexWrap = Wrap.Wrap;
            columns.style.alignItems = Align.FlexStart;
            columns.style.maxWidth = 1240;
            scroll.Add(columns);

            // Left Column: Active Cohort Animal IDs (TOP!) + Compact Session & Recording Card
            var leftCol = new VisualElement();
            leftCol.AddToClassList("rig-col");
            leftCol.style.flexBasis = 640;
            leftCol.style.flexGrow = 1.45f;
            leftCol.style.marginRight = 16;
            columns.Add(leftCol);

            BuildActiveCohortCard(leftCol, rigs);
            BuildCompactSessionRecordingCard(leftCol);

            // Right Column: Active Experiment & Steps Summary
            var rightCol = new VisualElement();
            rightCol.AddToClassList("rig-col");
            rightCol.style.flexBasis = 420;
            rightCol.style.flexGrow = 1f;
            rightCol.style.marginRight = 0;
            columns.Add(rightCol);

            BuildActiveExperimentSummaryCard(rightCol);
        }

        private void BuildActiveCohortCard(VisualElement parent, List<JObject> rigs)
        {
            var cohortActions = Row();
            var increment = StudioButton("+ Next Cohort IDs", "plus", () =>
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
                "Active Cohort — Animal IDs",
                $"{rigs.Count} configured {(rigs.Count == 1 ? "station" : "stations")} · saved per run in AnimalMetadata.json",
                "person",
                headerActions: cohortActions,
                wide: true,
                name: "cohort-animals-card");

            var grid = Row("subject-grid");
            cohortCard.Add(grid);

            foreach (var rig in rigs)
            {
                string id = (string)rig["vrId"];
                var fly = metadata.Animals.First(f => f.VR == id);
                var card = new VisualElement { name = "subject-" + id };
                card.AddToClassList("subject-card");
                card.style.flexBasis = rigs.Count > 2 ? 268 : 300;
                card.style.minWidth = 252;
                card.style.maxWidth = rigs.Count > 2 ? 360 : 420;
                card.style.flexGrow = 1;
                card.style.marginTop = card.style.marginBottom = 4;
                card.style.marginLeft = card.style.marginRight = 4;
                card.style.paddingTop = card.style.paddingBottom = 8;
                card.style.paddingLeft = card.style.paddingRight = 12;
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
                wide: false,
                name: "session-recording-card");
            sessionCard.style.maxWidth = 860;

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

        private void BuildActiveExperimentSummaryCard(VisualElement parent)
        {
            string order = (ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"]) ? "Shuffled order" : "Listed order") +
                " · " + (ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true) ? "Loops" : "One pass");
            if (BuilderSteps.Count == 1 && ExperimentBlocks.Number((BlockDocument(0)?.Root as JObject)?["sessionSeconds"]) > 0)
                order = "Randomized complete blocks · Hard stop";

            var actions = Row();
            var switchExp = StudioButton(ApparatusConfigured ? "Switch Experiment ①" : "Presets ①", "overview", OpenExperimentPresets, "quiet");
            switchExp.name = "session-load-sequence";
            switchExp.tooltip = "Choose from the 9 publication modalities or ready-made study sequences.";
            actions.Add(switchExp);

            var editSteps = StudioButton(ApparatusConfigured ? "Edit Steps ②" : "Steps ②", "sequence", OpenSequenceSteps, "quiet");
            editSteps.name = "session-edit-sequence";
            editSteps.tooltip = "Arrange sequence steps, durations, and closed-loop gains.";
            actions.Add(editSteps);

            var expCard = WorkbenchComponents.SectionCard(
                ActiveSequenceDisplayTitle(),
                $"{BuilderSteps.Count} {(BuilderSteps.Count == 1 ? "step" : "steps")} · {SequenceDuration()} · {order}",
                "sequence",
                headerActions: actions,
                wide: true,
                name: "session-active-experiment-card");

            string relSeq = Path.GetRelativePath(RuntimePaths.ConfigRoot, Workspace.Sequence.Path).Replace('\\', '/');
            var seqRef = SessionLabel(relSeq, "config-reference");
            seqRef.name = "session-sequence-reference";
            seqRef.tooltip = Workspace.Sequence.Path;
            expCard.Add(seqRef);

            if (BuilderSteps.Count > 0)
            {
                var summaryIndices = Enumerable.Range(0, BuilderSteps.Count).ToList();
                var plan = new ListView(summaryIndices, 64, () => new VisualElement(), BindSessionBlock)
                {
                    name = "session-plan",
                    selectionType = SelectionType.None,
                    virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
                };
                plan.AddToClassList("session-plan");
                plan.style.height = Math.Min(5, Math.Max(1, BuilderSteps.Count)) * 64;
                expCard.Add(plan);
            }
            else
            {
                expCard.Add(StudioButton("+ Add your first step", "plus", () => { OpenSequenceSteps(); ShowBlockLibrary(); }, "primary"));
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
            button.EnableInClassList("is-selected", DesktopQuickStart.IsQuickStart(Workspace) && CurrentWorld == world);
            var image = new Image
            {
                image = Resources.Load<Texture2D>("ConfigurationUI/Previews/" + world),
                scaleMode = ScaleMode.ScaleAndCrop
            };
            image.AddToClassList("world-image");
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
            var block = Block(index);
            if (block == null) return;
            var row = Row("session-plan-row");
            holder.Add(row);

            var number = new Label((index + 1).ToString("00", CultureInfo.InvariantCulture));
            number.AddToClassList("block-number");
            row.Add(number);

            string sceneName = (string)block["sceneName"] ?? "Choice";
            row.Add(new WorkbenchIcon(sceneName == "Swarm" || sceneName == "Kannadi" ? "swarm" : sceneName == "Optomotor" ? "settings" : "motion"));

            var text = new VisualElement { style = { flexGrow = 1, flexBasis = 0 } };
            row.Add(text);
            var name = new Label(BlockCaption(block));
            name.AddToClassList("session-plan-title");
            text.Add(name);

            var config = BlockDocument(index)?.Root as JObject;
            var description = new Label(BlockDescription(block, config));
            description.AddToClassList("session-plan-description");
            text.Add(description);

            var scenePill = Pill(ExperimentBlocks.HumanSceneName(sceneName));
            scenePill.tooltip = "Scene: " + sceneName;
            row.Add(scenePill);
            row.Add(Pill(ExperimentBlocks.Time(ExperimentBlocks.EffectiveDuration(config, ExperimentBlocks.Number(block["duration"]))), "accent"));
            row.Add(IconButton("settings", "Edit step " + (index + 1) + " details ③", () => OpenStepDetails(index)));
        }

        private void BuildExperimentConfigs()
        {
            currentStage = ExperimentStage.Presets;
            var headerActions = Row();
            var blankBtn = StudioButton("+ Blank Experiment", "plus", CreateBlankExperiment, "quiet");
            blankBtn.name = "create-blank-experiment";
            blankBtn.tooltip = "Create a clean single-step sequence under UserConfigs/ and open Stage ② Sequence Steps.";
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

            // Top Active Experiment Banner (1-click advance to Stage 2 or Start)
            var activeBannerActions = Row();
            var configureStepsBtn = StudioButton("Configure Steps ② →", "sequence", OpenSequenceSteps, "quiet");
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
            body.Add(activeBanner);

            // Filter & Search Bar across 9 Modalities + All 29 Starters + Saved Presets
            var galleryCategories = new List<string> { "9 Modalities", "All", "Saved Presets" };
            foreach (string c in ExperimentStarterCatalog.Categories)
                if (!galleryCategories.Contains(c)) galleryCategories.Add(c);

            var filterBar = Row("preset-gallery-filter-bar");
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

                    var openCta = new Label(isCurrent ? "Review steps ② →" : "Select & steps ② →") { pickingMode = PickingMode.Ignore };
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
                            stimCard.tooltip = $"Bookmarked stimulus: {stimPreset.Reference}\nClick to append as a step and open Sequence Steps ②.";

                            var topRow = new VisualElement { pickingMode = PickingMode.Ignore };
                            topRow.AddToClassList("preset-card-top");
                            var badge = new Label("Saved Step Preset") { pickingMode = PickingMode.Ignore };
                            badge.AddToClassList("preset-card-modality");
                            topRow.Add(badge);
                            var schemaBadge = new Label(stimPreset.Schema) { pickingMode = PickingMode.Ignore };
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
                            var cta = new Label("+ Append step ② →") { pickingMode = PickingMode.Ignore };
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
                            ? "No saved presets yet. Save a sequence variation in Stage ② or bookmark a step stimulus in Stage ③."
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
