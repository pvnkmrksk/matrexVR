using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private bool advancedMode;
        private int activeBlock;
#pragma warning disable CS0414
        private string settingsTab = "Basics";
#pragma warning restore CS0414
        private string activePhase = "stimulus";
        private ListView blockList;
        private readonly List<int> blockIndices = new List<int>();
        private VisualElement modal;
        private string modalTitle, modalSubtitle;
        private EventCallback<KeyDownEvent> modalTabKey;
        private EventCallback<NavigationMoveEvent> modalTabNavigation;
        private EventCallback<FocusInEvent> modalFocusInTrace;
        private EventCallback<FocusOutEvent> modalFocusOutTrace;
        private readonly HashSet<string> expandedSections = new HashSet<string>();
        private VisualElement sequenceCompactHost;

        public static string Pretty(string key)
        {
            if (string.IsNullOrEmpty(key)) return key;
            if (key == "2D" || key == "3D") return key;
            if (key == "clearanceCm") return "Eye height above ground (cm)";
            if (key == "heightSmoothingCm") return "Eye height smoothing (cm)";
            if (key == "normalRadiusCm") return "Gaze smoothing radius (cm)";
            if (key == "tiltResponse") return "Gaze tilt response (1/s)";
            var names = new Dictionary<string, string>
            {
                ["durationSeconds"] = "Duration (s)",
                ["modelPath"] = "Custom GLB",
                ["kannadiModelPath"] = "Custom GLB",
                ["type"] = "Built-in object",
                ["kannadiTilePrefab"] = "Built-in model",
                ["agentVisual"] = "Population model",
                ["closedLoopOrientation"] = "Track heading (yaw)",
                ["closedLoopPosition"] = "Track position",
                ["closedLoopMode"] = "Input mode",
                ["vrId"] = "VR ID",
                ["ledPanelWidth"] = "LED panel width",
                ["ledPanelHeight"] = "LED panel height",
                ["vSyncCount"] = "VSync count",
                ["autoTrim"] = "Auto-trim",
                ["reloadScene"] = "Reload environment",
                ["autoStart"] = "Start automatically",
                ["randomise"] = "Shuffle blocks",
                ["loop"] = "Loop sequence",
                ["aglHeight"] = "Height above ground (AGL)",
                ["mu"] = "Mean heading (°)",
                ["kappa"] = "Heading concentration (κ)",
                ["muElevation"] = "Mean elevation (°)",
                ["kappaElevation"] = "Elevation concentration (κ)",
                ["numberOfLocusts"] = "Agent count",
                ["agentCount"] = "Agent count",
                ["locustSpeed"] = "Agent speed",
                ["locoSpeed"] = "Agent speed",
                ["agentSpeed"] = "Agent speed",
                ["locustSpeedStdDev"] = "Agent speed SD",
                ["agentSpeedStdDev"] = "Agent speed SD",
                ["speciesName"] = "Species name",
                ["nightSky"] = "Night sky",
                ["zmqAddress"] = "Input host",
                ["zmqPort"] = "Input port",
                ["vrConfigs"] = "Per-rig overrides",
                ["bgColor"] = "Background color",
                ["useHeadingReference"] = "Align to measured heading",
                ["headingReferenceId"] = "Saved heading reference",
                ["faintDetailCutoff"] = "Faint star cutoff",
                ["panoramaRotationDegrees"] = "Panorama north yaw (°)",
                ["horizonMaskDegrees"] = "Horizon mask angle (°)",
                ["targetSizeMeters"] = "Physical size (m)",
                ["visualAngleDegrees"] = "Visual angle (°)",
                ["waveform"] = "Grating waveform",
                ["dutyCycle"] = "Bar duty cycle",
                ["contrastCurve"] = "Contrast response",
                ["resetPhase"] = "Reset phase on step",
                ["nearClipPlane"] = "Camera near clip",
                ["farClipPlane"] = "Camera far clip",
                ["nearClipMetres"] = "Camera near clip (m)",
                ["farClipMetres"] = "Camera far clip (m)",
                ["sessionSeconds"] = "Session hard stop (s)",
                ["pathWidthCm"] = "Walking path width (cm)",
                ["timeZoneId"] = "Time zone",
                ["utcOffsetHours"] = "UTC offset",
                ["utcOffsetMinutes"] = "UTC offset (minutes)",
                ["updateIntervalMinutes"] = "Sky update interval",
                ["roundToInterval"] = "Snap to interval",
                ["advanceWithRealTime"] = "Advance sky with real time",
                ["localTime"] = "Local time",
                ["skyboxPath"] = "Panorama image",
                ["uniformSkyColor"] = "Sky color",
                ["northYawDegrees"] = "North alignment",
                ["maskBelowHorizon"] = "Mask below horizon",
                ["animationClip"] = "Animation clip",
                ["animationSpeed"] = "Animation speed",
                ["groundOnTerrain"] = "Ground on terrain",
                ["enableCollider"] = "Enable 3D collider",
                ["startGray"] = "Starting gray level",
                ["grayStep"] = "Staircase step",
                ["controlEvery"] = "Control trial interval",
                ["noBarControlSeconds"] = "Control duration",
                ["windowSeconds"] = "Window",
                ["startOffsetSeconds"] = "Start offset",
                ["preStimulusSeconds"] = "Pre-stimulus",
                ["stimulusSeconds"] = "Stimulus",
                ["postStimulusSeconds"] = "Post-stimulus"
            };
            if (names.TryGetValue(key, out string label)) return label;
            string text = Human(key).ToLowerInvariant();
            foreach (string unitSuffix in new[] { " seconds", " degrees", " meters", " metres", " cm", " m" })
            {
                if (text.Length > unitSuffix.Length && text.EndsWith(unitSuffix, StringComparison.Ordinal))
                {
                    text = text.Substring(0, text.Length - unitSuffix.Length);
                    break;
                }
            }
            return string.IsNullOrEmpty(text) ? text : char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private Button StudioButton(string text, string icon, Action action, string css = null)
        {
            string displayText = text;
            if (!string.IsNullOrEmpty(icon) && !string.IsNullOrEmpty(displayText))
            {
                while (displayText.StartsWith("+ ", StringComparison.Ordinal))
                    displayText = displayText.Substring(2).TrimStart();
            }
            var button = Button("", action, css);
            button.AddToClassList("studio-button");
            if (!string.IsNullOrEmpty(icon)) button.Add(new WorkbenchIcon(icon));
            if (!string.IsNullOrEmpty(displayText)) button.Add(new Label(displayText));
            button.tooltip = displayText;
            return button;
        }

        private Button IconButton(string icon, string tooltip, Action action)
        {
            var button = StudioButton("", icon, action, "icon-button");
            button.tooltip = tooltip;
            button.name = tooltip;
            return button;
        }

        private Label Pill(string text, string css = null)
        {
            var pill = new Label(text);
            pill.AddToClassList("pill");
            if (css != null) pill.AddToClassList(css);
            return pill;
        }

        private void BuildStudioNavigation()
        {
            side.Clear();
            side.AddToClassList("studio-sidebar");
            var area = CurrentArea;
            side.Add(new Label("WORKSPACE") { name = "navigation-title" });

            var session = StudioButton("Run", "home", OpenRun, area == WorkbenchArea.Run ? "nav-active" : null);
            session.name = "back-to-session";
            session.tooltip = "Review your active experiment, enter cohort animal IDs, or launch the hardware-free desktop demo.";
            side.Add(session);

            var experimentNav = StudioButton("Experiment", "sequence", () =>
            {
                if (area == WorkbenchArea.Experiment && currentStage == ExperimentStage.Presets) OpenSequenceSteps();
                else if (area == WorkbenchArea.Experiment && currentStage == ExperimentStage.StepDetails) OpenSequenceSteps();
                else if (currentStage == ExperimentStage.Presets) OpenExperimentPresets();
                else if (currentStage == ExperimentStage.StepDetails && selected != null && selected != Workspace.Sequence && selected != Workspace.System) BuildContent();
                else OpenSequenceSteps();
            }, area == WorkbenchArea.Experiment ? "nav-active" : null);
            experimentNav.name = "open-sequence";
            experimentNav.tooltip = "Choose an experiment preset (1), arrange sequence steps (2), and edit step details (3).";
            if (area == WorkbenchArea.Experiment)
            {
                string stageTag = currentStage == ExperimentStage.Presets ? "1" : currentStage == ExperimentStage.Steps ? "2" : "3";
                var stageBadge = new Label(stageTag) { pickingMode = PickingMode.Ignore };
                stageBadge.AddToClassList("nav-stage-pill");
                experimentNav.Add(stageBadge);
            }
            side.Add(experimentNav);

            var replay = StudioButton("Recordings", "play", OpenRecordings, area == WorkbenchArea.Recordings ? "nav-active" : null);
            replay.name = "open-recorded-replay";
            replay.tooltip = "Browse finalized recordings, inspect dataset READMEs, and launch Same-Build Replay.";
            side.Add(replay);

            var system = StudioButton("Rig Setup", "system", OpenRigSetup, area == WorkbenchArea.RigSetup ? "nav-active" : null);
            system.name = "open-system";
            system.tooltip = "Configure Desktop Demo, LED panel arenas, or calibrated monitor rigs (VR1–VR16) and trackers.";
            side.Add(system);

            var spacer = new VisualElement();
            spacer.AddToClassList("nav-spacer");
            side.Add(spacer);
            side.Add(new Label("HELP & APP"));
            var docsBtn = StudioButton("Manual & Guides", "help", () => Application.OpenURL("https://pvnkmrksk.github.io/matrexVR/manual/"), "quiet");
            docsBtn.tooltip = "Open the MATREX VR operator manual and 9-modality guide in your web browser.";
            side.Add(docsBtn);
            var quitBtn = StudioButton("Quit", "power", () => Application.Quit(), "quiet");
            quitBtn.tooltip = "Exit MATREX VR.";
            side.Add(quitBtn);
            foreach (var heading in side.Children().OfType<Label>()) heading.AddToClassList("nav-heading");
        }

        internal void BuildExperimentHierarchyBar(VisualElement target, VisualElement rightActions = null)
        {
            string seqTitle = ActiveSequenceDisplayTitle();
            int stepCount = BuilderSteps.Count;
            string stepsSummary = $"{stepCount} {(stepCount == 1 ? "step" : "steps")} · {SequenceDuration()}";

            bool editingUnlinked = IsEditingUnlinkedStimulus();
            string detailsSub = editingUnlinked
                ? "Unlinked · " + ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject)
                : stepCount > 0 && Block(ActiveStepIndex) is JObject activeStep
                    ? $"Step {(ActiveStepIndex + 1):00} · {BlockCaption(activeStep)}"
                    : "Add a step first";

            bool canOpenDetails = editingUnlinked || (stepCount > 0 && BlockDocument(ActiveStepIndex) != null);
            var stepper = WorkbenchComponents.HierarchyBreadcrumbStepper(
                currentStage,
                seqTitle,
                stepsSummary,
                detailsSub,
                canOpenDetails,
                stage =>
                {
                    if (stage == ExperimentStage.Presets) OpenExperimentPresets();
                    else if (stage == ExperimentStage.Steps) OpenSequenceSteps();
                    else if (stage == ExperimentStage.StepDetails && stepCount > 0) OpenStepDetails(ActiveStepIndex);
                },
                rightActions);
            target.Add(stepper);
        }

        private bool IsEditingUnlinkedStimulus()
        {
            if (selected == null || selected == Workspace.Sequence || selected == Workspace.System) return false;
            return !BuilderSteps.OfType<JObject>().Any(s =>
            {
                string r = BlockReference(s);
                if (string.IsNullOrEmpty(r)) return false;
                try { return Path.GetFullPath(ExperimentConfigFiles.Resolve(r)) == selected.Path; }
                catch { return false; }
            });
        }

        private int SharedStepUsageCount(ConfigDocument doc)
        {
            if (doc == null) return 0;
            return BuilderSteps.OfType<JObject>().Count(s =>
            {
                string r = BlockReference(s);
                if (string.IsNullOrEmpty(r)) return false;
                try { return Path.GetFullPath(ExperimentConfigFiles.Resolve(r)) == doc.Path; }
                catch { return false; }
            });
        }

        private void BuildStudio()
        {
            body.AddToClassList("studio-body");
            inspector.AddToClassList("studio-inspector");

            if (selected == Workspace.Sequence)
            {
                currentStage = ExperimentStage.Steps;
                var stepperActions = Row();
                var changePresetBtn = StudioButton("Presets", "overview", OpenExperimentPresets, "quiet");
                changePresetBtn.name = "open-experiment-presets";
                changePresetBtn.tooltip = "Browse the 9 publication modality presets and ready-made sequence starters.";
                stepperActions.Add(changePresetBtn);

                var saveVarBtn = StudioButton("Save Preset…", "copy", () => ShowVariation(null), "quiet");
                saveVarBtn.name = "save-sequence-preset";
                saveVarBtn.tooltip = "Save an independent copy of this sequence under UserConfigs/.";
                stepperActions.Add(saveVarBtn);

                var seqJsonBtn = StudioButton("JSON", "code", () => { RequireApplied(); jsonMode = true; BuildContent(); }, "quiet");
                seqJsonBtn.name = "open-json-editor";
                seqJsonBtn.tooltip = "Inspect or edit lossless sequence.json text directly.";
                stepperActions.Add(seqJsonBtn);

                var seqToolsBtn = StudioButton("Tools", "more", ShowEditorTools, "quiet");
                seqToolsBtn.tooltip = "Open full schema tree, effective defaults, variations, or revert to saved disk state.";
                stepperActions.Add(seqToolsBtn);

                BuildExperimentHierarchyBar(body, stepperActions);
                BuildSequenceBuilder();
                BuildStudioOverview();
                UpdateStatus();
                return;
            }

            if (selected != Workspace.System)
            {
                currentStage = ExperimentStage.StepDetails;
                BuildExperimentHierarchyBar(body);
            }

            var top = Row("studio-title-row");
            body.Add(top);
            var titles = new VisualElement();
            titles.style.flexGrow = 1;
            top.Add(titles);
            if (selected == Workspace.System)
            {
                var title = new Label("Rig Setup");
                title.AddToClassList("title");
                titles.Add(title);
            }
            else
            {
                BuildConfigIdentity(titles);
            }

            string relPath = Path.GetRelativePath(RuntimePaths.ConfigRoot, selected.Path).Replace('\\', '/');
            var subtitle = new Label(relPath) { tooltip = "Source JSON file: " + selected.Path };
            subtitle.AddToClassList("studio-subtitle");
            titles.Add(subtitle);

            if (selected.SchemaId != "system" && selected.SchemaId != "sequence")
                top.Add(EditorPresetButton(selected));

            var jsonBtn = StudioButton("JSON", "code", () =>
            {
                RequireApplied();
                jsonMode = true;
                BuildContent();
            }, "quiet");
            jsonBtn.name = "open-json-editor";
            jsonBtn.tooltip = "Inspect or edit the underlying lossless JSON document directly.";
            top.Add(jsonBtn);

            var toolsBtn = StudioButton("Tools", "more", ShowEditorTools, "quiet");
            toolsBtn.tooltip = "Open full schema tree, effective defaults, variations, or revert to saved disk state.";
            top.Add(toolsBtn);

            if (selected == Workspace.System) BuildSystemEditor();
            else BuildExperimentEditor();
            BuildStudioOverview();
            UpdateStatus();
        }

        private void BuildConfigIdentity(VisualElement parent)
        {
            var identity = Row("config-identity");
            parent.Add(identity);
            var field = new TextField
            {
                name = "config-title",
                value = selected.Root["title"]?.Type == JTokenType.String ? selected.Root["title"].ToString() : "",
                isDelayed = true
            };
            field.tooltip = "Edit the human-readable experiment or step title. Stored in root 'title'.";
            field.textEdition.placeholder = ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject);
            identity.Add(field);
            BindDelayedText(field, text => StudioEdit(selected, root =>
            {
                if (string.IsNullOrWhiteSpace(text)) ((JObject)root).Remove("title");
                else root["title"] = text.Trim();
            }, false));
            BindViewState(field, () => RefreshBoundText(field, selected.Root["title"]?.ToString()));

            var notes = IconButton("file", "Edit configuration notes", () =>
            {
                var dialog = OpenModal("Notes", "Optional notes saved in root 'comments' of this JSON configuration.");
                var comments = new TextField
                {
                    name = "config-comments",
                    value = selected.Root["comments"]?.ToString() ?? "",
                    multiline = true,
                    isDelayed = true
                };
                comments.style.minHeight = 120;
                dialog.Add(comments);
                BindDelayedText(comments, text => StudioEdit(selected, root =>
                {
                    if (string.IsNullOrWhiteSpace(text)) ((JObject)root).Remove("comments");
                    else root["comments"] = text;
                }, false));
                dialog.Add(StudioButton("Done", "next", () => { RequireApplied(); CloseModal(); }, "primary"));
            });
            notes.name = "config-notes";
            identity.Add(notes);
        }

        private JArray BuilderSteps => Workspace.Sequence.Root["sequences"] as JArray ?? new JArray();
        private JObject Block(int index) => index >= 0 && index < BuilderSteps.Count ? BuilderSteps[index] as JObject : null;
        private string BlockReference(JObject step) => (string)(step?["parameters"]?["configFile"] ?? step?["parameters"]?["design"]);
        private ConfigDocument BlockDocument(int index)
        {
            var step = Block(index);
            string reference = BlockReference(step);
            if (string.IsNullOrWhiteSpace(reference)) return null;
            try { return Workspace.Open(reference, ConfigSchema.ForScene((string)step["sceneName"])); }
            catch { return null; }
        }

        private void BuildSequenceBuilder()
        {
            activeBlock = ProtocolSelectionModel.Clamp(activeBlock, BuilderSteps.Count);
            var scroll = new ScrollView { name = "sequence-steps-scroll", horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            scroll.AddToClassList("settings-scroll");
            body.Add(scroll);

            // 1. Progressive Experiment-Level Schema Card (sequence.json root properties)
            scroll.Add(BuildSequenceFlags());

            // 2. Sequence Steps Section Header + Add Step CTA
            var stepsHeader = Row("sequence-stats");
            stepsHeader.style.maxWidth = StyleKeyword.None;
            stepsHeader.style.justifyContent = Justify.SpaceBetween;
            stepsHeader.style.marginTop = 4;
            stepsHeader.style.marginBottom = 8;

            var leftStats = Row();
            leftStats.style.flexWrap = Wrap.Wrap;
            var eyebrow = new Label("Sequence Steps");
            eyebrow.AddToClassList("ui-card-title");
            eyebrow.style.marginRight = 10;
            leftStats.Add(eyebrow);

            leftStats.Add(Pill(BuilderSteps.Count + (BuilderSteps.Count == 1 ? " step" : " steps"), "accent"));
            var total = Pill(SequenceDuration() + " total");
            total.name = "sequence-total-duration";
            leftStats.Add(total);

            var order = Pill("");
            leftStats.Add(order);
            BindViewState(order, () => order.text = ExperimentBlocks.Flag(Workspace.Sequence.Root["randomise"]) ? "Shuffled order" : "Listed order");

            var repeats = Pill("");
            leftStats.Add(repeats);
            BindViewState(repeats, () => repeats.text = ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true) ? "Loops" : "One pass");
            stepsHeader.Add(leftStats);

            var headerBtns = Row();
            var addBtn = StudioButton("Add Step…", "plus", () => ShowBlockLibrary(), "primary");
            addBtn.name = "add-sequence-step";
            addBtn.tooltip = "Choose a stimulus configuration from any of the 9 modalities to append to this sequence.";
            headerBtns.Add(addBtn);
            stepsHeader.Add(headerBtns);
            scroll.Add(stepsHeader);

            // 3. Reorderable Sequence Step Cards
            blockIndices.Clear();
            blockIndices.AddRange(Enumerable.Range(0, BuilderSteps.Count));
            if (BuilderSteps.Count > 0)
            {
                blockList = new ListView(blockIndices, 148, () => new VisualElement(), BindBlockCard)
                {
                    name = "sequence-step-list",
                    selectionType = SelectionType.Single,
                    reorderable = true,
                    reorderMode = ListViewReorderMode.Animated,
                    virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
                };
                blockList.AddToClassList("block-list");
                blockList.style.maxWidth = StyleKeyword.None;
                blockList.style.flexGrow = 0;
                blockList.style.height = Math.Min(4, Math.Max(1, BuilderSteps.Count)) * 148;
                scroll.Add(blockList);

                blockList.selectionChanged += _ =>
                {
                    FlushNumbers();
                    if (blockList.selectedIndex >= 0)
                    {
                        activeBlock = ProtocolSelectionModel.Clamp(blockList.selectedIndex, BuilderSteps.Count);
                        BuildStudioOverview();
                        UpdateStatus();
                    }
                };
                blockList.itemIndexChanged += (from, to) =>
                {
                    FlushNumbers();
                    int previous = activeBlock;
                    Workspace.Sequence.Edit(r => ExperimentBlocks.Move(r, from, to));
                    activeBlock = ProtocolSelectionModel.SelectAfterReorder(from, to, previous, BuilderSteps.Count);
                    root.schedule.Execute(() => { BuildContent(); BuildNavigation(); });
                };
                blockList.SetSelectionWithoutNotify(new[] { activeBlock });
            }
            else
            {
                var emptyCard = WorkbenchComponents.SectionCard(
                    "No steps in this sequence yet",
                    "Add a stimulus step from the 9-modality library or load a ready-made preset.",
                    "sequence",
                    wide: true);
                emptyCard.style.maxWidth = StyleKeyword.None;
                var emptyActions = Row();
                emptyActions.Add(StudioButton("Add First Step…", "plus", () => ShowBlockLibrary(), "primary"));
                emptyActions.Add(StudioButton("Browse Presets", "overview", OpenExperimentPresets, "quiet"));
                emptyCard.Add(emptyActions);
                scroll.Add(emptyCard);
            }

            // 4. Unclipped Compact Step Schema Host (used when width < 1440px so nothing clips!)
            sequenceCompactHost = new VisualElement { name = "sequence-compact-host" };
            sequenceCompactHost.style.maxWidth = StyleKeyword.None;
            sequenceCompactHost.style.display = DisplayStyle.None;
            scroll.Add(sequenceCompactHost);
        }

        private void BindBlockCard(VisualElement holder, int index)
        {
            holder.Clear();
            holder.AddToClassList("block-holder");
            JObject step = Block(index);
            if (step == null)
            {
                holder.Add(new Label("Invalid step · open JSON or Tools to repair"));
                return;
            }

            var doc = BlockDocument(index);
            JObject config = doc?.Root as JObject;
            double stepSeconds = Math.Max(0, ExperimentBlocks.EffectiveDuration(config, ExperimentBlocks.Number(step["duration"])));
            double totalSeconds = Math.Max(0.001, SequenceTotalSeconds());
            float ratio = Mathf.Clamp01((float)(stepSeconds / totalSeconds));

            var card = new VisualElement();
            card.AddToClassList("block-card");
            card.style.position = UnityEngine.UIElements.Position.Relative;
            card.style.overflow = Overflow.Hidden;
            holder.Add(card);

            var durationTrack = new VisualElement { pickingMode = PickingMode.Ignore };
            durationTrack.style.position = UnityEngine.UIElements.Position.Absolute;
            durationTrack.style.left = 0;
            durationTrack.style.right = 0;
            durationTrack.style.bottom = 0;
            durationTrack.style.height = 3;
            durationTrack.style.backgroundColor = new Color(0.14f, 0.20f, 0.28f, 0.75f);
            var durationFill = new VisualElement { pickingMode = PickingMode.Ignore };
            durationFill.style.width = Length.Percent(Mathf.Max(5f, ratio * 100f));
            durationFill.style.height = Length.Percent(100);
            durationFill.style.backgroundColor = new Color(0.18f, 0.83f, 0.75f, 0.90f);
            durationTrack.Add(durationFill);
            card.Add(durationTrack);

            var heading = Row("block-heading");
            card.Add(heading);

            var number = new Label((index + 1).ToString("00", CultureInfo.InvariantCulture));
            number.AddToClassList("block-number");
            heading.Add(number);

            string scene = (string)step["sceneName"] ?? "Choice";
            heading.Add(new WorkbenchIcon(scene == "Swarm" || scene == "Kannadi" ? "swarm" : scene == "Optomotor" ? "settings" : "motion"));

            var name = new Label(BlockCaption(step));
            name.AddToClassList("block-name");
            heading.Add(name);

            if (ForestFloorTreatment.LayoutIndex(scene) >= 0)
            {
                var terrain = StudioButton(ExperimentBlocks.HumanSceneName(scene), "settings", () => ShowForestFloorTreatment(index), "quiet");
                terrain.name = "edit-forest-floor";
                terrain.tooltip = $"Choose forest-floor layout and rugosity mode for this step ({scene}).";
                heading.Add(terrain);
            }
            else
            {
                var sceneLabel = Pill(ExperimentBlocks.HumanSceneName(scene));
                sceneLabel.tooltip = $"Unity scene: {scene}";
                heading.Add(sceneLabel);
            }

            var moveUp = IconButton("up", "Move step up", () => ReorderBlock(index, index - 1));
            moveUp.SetEnabled(index > 0);
            heading.Add(moveUp);

            var moveDown = IconButton("down", "Move step down", () => ReorderBlock(index, index + 1));
            moveDown.SetEnabled(index < BuilderSteps.Count - 1);
            heading.Add(moveDown);

            heading.Add(IconButton("copy", "Duplicate block", () => DuplicateBlock(index)));
            heading.Add(IconButton("trash", "Remove block", () => RemoveBlock(index)));

            var description = new Label(BlockDescription(step, config));
            description.AddToClassList("block-description");
            card.Add(description);

            var bottom = Row("block-bottom");
            card.Add(bottom);
            string shareText = BuilderSteps.Count > 1 ? $" · {Mathf.RoundToInt(ratio * 100f)}%" : "";
            bottom.Add(Pill(ExperimentBlocks.Time(stepSeconds) + shareText, "accent"));
            if (ExperimentBlocks.Phased(config)) bottom.Add(Pill("Phased timeline", "muted-pill"));
            if (ExperimentBlocks.Flag(step["autoTrim"])) bottom.Add(Pill("Auto-trim ON", "accent"));
            int sharedUses = SharedStepUsageCount(doc);
            if (sharedUses > 1) bottom.Add(Pill($"Shared ({sharedUses} steps)", "warm-pill"));

            var reference = new Label(BlockReference(step) ?? "Choose a stimulus file");
            reference.AddToClassList("block-reference");
            bottom.Add(reference);

            bottom.Add(IconButton("file", "Replace config", () => ShowBlockLibrary(index)));
            var editDetailsBtn = StudioButton("Step Details →", "settings", () => EditBlock(index), "primary");
            editDetailsBtn.name = "edit-step-details-" + index;
            editDetailsBtn.tooltip = "Open Step Details";
            bottom.Add(editDetailsBtn);

            card.RegisterCallback<PointerDownEvent>(_ =>
            {
                FlushNumbers();
                activeBlock = index;
                blockList?.SetSelectionWithoutNotify(new[] { index });
                BuildStudioOverview();
                UpdateStatus();
            });
        }

        public void AddPresetBlock(ExperimentPreset preset, string scene = null, int? replace = null)
        {
            RequireApplied();
            Workspace.Sequence.Edit(root =>
            {
                if (!(root["sequences"] is JArray)) root["sequences"] = new JArray();
                var steps = (JArray)root["sequences"];
                if (replace.HasValue)
                {
                    var step = steps[replace.Value] as JObject ?? throw new ArgumentException("Block must be an object.");
                    ForestFloorTreatment.ReplaceExperiment(step, preset, scene ?? preset.Scene);
                    var parameters = step["parameters"] as JObject;
                    if (parameters == null) { step["parameters"] = new JObject(); parameters = (JObject)step["parameters"]; }
                    string key = preset.Schema == "dynamic-choice" ? "design" : "configFile";
                    parameters.Remove(key == "design" ? "configFile" : "design");
                    parameters[key] = preset.Reference;
                }
                else
                {
                    steps.Add(ExperimentBlocks.NewBlock(preset, scene));
                }
            });
            activeBlock = replace.HasValue
                ? ProtocolSelectionModel.SelectAfterReplace(replace.Value, BuilderSteps.Count)
                : ProtocolSelectionModel.SelectAfterAppend(BuilderSteps.Count);
            CloseModal();
            Select(Workspace.Sequence);
        }

        public void ReorderBlock(int from, int to)
        {
            if (from < 0 || to < 0 || from >= BuilderSteps.Count || to >= BuilderSteps.Count || from == to) return;
            int previous = activeBlock;
            Workspace.Sequence.Edit(root => ExperimentBlocks.Move(root, from, to));
            activeBlock = ProtocolSelectionModel.SelectAfterReorder(from, to, previous, BuilderSteps.Count);
            BuildContent();
        }

        public void DuplicateBlock(int index)
        {
            int countBefore = BuilderSteps.Count;
            activeBlock = ProtocolSelectionModel.SelectAfterDuplicate(index, countBefore);
            StudioEdit(Workspace.Sequence, root => ExperimentBlocks.Steps(root).Insert(index + 1, ExperimentBlocks.Steps(root)[index].DeepClone()));
        }

        public void RemoveBlock(int index)
        {
            int countBefore = BuilderSteps.Count;
            activeBlock = ProtocolSelectionModel.SelectAfterRemove(index, countBefore);
            StudioEdit(Workspace.Sequence, root => ExperimentBlocks.Steps(root).RemoveAt(index));
        }

        private void EditBlock(int index)
        {
            var doc = BlockDocument(index);
            if (doc == null) throw new IOException("Choose a readable configuration for this step.");
            activeBlock = ProtocolSelectionModel.Clamp(index, BuilderSteps.Count);
            Select(doc);
        }

        private void StudioEdit(ConfigDocument doc, Action<JToken> change, bool rebuild = true)
        {
            if (rebuild) FlushNumbers();
            var state = rebuild ? WorkbenchViewState.Capture(root) : null;
            doc.Edit(change);
            if (rebuild)
            {
                if (IsEditPointerHeld()) DeferPointerEditRebuild();
                else RebuildEditedView(state);
            }
            else
            {
                RefreshStudioValues();
                UpdateStatus();
            }
        }

        private bool editPointerHeld;
        private bool editPointerUsesMouse;
        private int editPointerDownFrame = -1;
        private int pendingPointerGeneration;
        private ConfigDocument pendingPointerSelection;
        private IVisualElementScheduledItem pendingPointerRebuild;
        private IVisualElementScheduledItem pendingBlockRefresh;
        private ListView pendingBlockRefreshList;
        private int pendingBlockRefreshGeneration;
        private ConfigDocument pendingBlockRefreshSelection;

        private void InstallEditPointerTracking()
        {
            root.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                editPointerHeld = true;
                editPointerUsesMouse = e.pointerType == UnityEngine.UIElements.PointerType.mouse;
                editPointerDownFrame = Time.frameCount;
            }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(e => { if (e.button == 0) editPointerHeld = false; }, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(_ => editPointerHeld = false, TrickleDown.TrickleDown);
        }

        private bool IsEditPointerHeld()
        {
            if (editPointerHeld && editPointerUsesMouse && Time.frameCount > editPointerDownFrame)
            {
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null && !mouse.leftButton.isPressed) editPointerHeld = false;
            }
            return editPointerHeld;
        }

        private void RebuildEditedView(WorkbenchViewState state)
        {
            BuildNavigation();
            BuildContent();
            int version = viewGeneration;
            state.Restore(root, () => version == viewGeneration);
        }

        private void DeferPointerEditRebuild()
        {
            if (pendingPointerRebuild != null && pendingPointerGeneration == viewGeneration && pendingPointerSelection == selected) return;
            pendingPointerRebuild?.Pause();
            pendingPointerGeneration = viewGeneration;
            pendingPointerSelection = selected;
            pendingPointerRebuild = root.schedule.Execute(() =>
            {
                if (!isActiveAndEnabled || preparing || root.panel == null || pendingPointerGeneration != viewGeneration || pendingPointerSelection != selected)
                {
                    pendingPointerRebuild?.Pause();
                    pendingPointerRebuild = null;
                    return;
                }
                if (IsEditPointerHeld()) return;
                pendingPointerRebuild.Pause();
                pendingPointerRebuild = null;
                RebuildEditedView(WorkbenchViewState.Capture(root));
            }).Every(1);
        }

        private void ScheduleBlockItemsRefresh()
        {
            var list = blockList;
            if (list == null) return;
            if (pendingBlockRefresh != null && pendingBlockRefreshList == list && pendingBlockRefreshGeneration == viewGeneration && pendingBlockRefreshSelection == selected) return;
            pendingBlockRefresh?.Pause();
            pendingBlockRefreshList = list;
            pendingBlockRefreshGeneration = viewGeneration;
            pendingBlockRefreshSelection = selected;
            pendingBlockRefresh = root.schedule.Execute(() =>
            {
                if (!isActiveAndEnabled || preparing || root.panel == null || pendingBlockRefreshGeneration != viewGeneration || pendingBlockRefreshSelection != selected || blockList != list)
                {
                    pendingBlockRefresh?.Pause();
                    pendingBlockRefresh = null;
                    return;
                }
                if (IsEditPointerHeld()) return;
                pendingBlockRefresh.Pause();
                pendingBlockRefresh = null;
                list.RefreshItems();
            }).Every(1);
        }

        private Toggle StateSwitch(bool value, Action<bool> changed, string name = null)
        {
            var toggle = new Toggle { name = name };
            toggle.AddToClassList("studio-switch");
            toggle.SetValueWithoutNotify(value);
            toggle.EnableInClassList("is-on", value);
            var input = toggle.Q(className: "unity-toggle__input");
            if (input != null && input.Q(className: "switch-track") == null)
            {
                var track = new VisualElement { pickingMode = PickingMode.Ignore };
                track.AddToClassList("switch-track");
                var knob = new VisualElement { pickingMode = PickingMode.Ignore };
                knob.AddToClassList("switch-knob");
                track.Add(knob);
                input.Insert(0, track);
            }
            toggle.RegisterValueChangedCallback(e =>
            {
                if (e.target != toggle) return;
                toggle.EnableInClassList("is-on", e.newValue);
                Guard(() => { FlushEditorDrafts(); FlushNumbers(); changed(e.newValue); });
            });
            return toggle;
        }

        private string SequenceDuration()
        {
            double total = 0;
            var cache = new Dictionary<string, JObject>();
            foreach (var step in BuilderSteps.OfType<JObject>())
            {
                string reference = BlockReference(step) ?? "";
                if (!cache.TryGetValue(reference, out JObject config))
                {
                    try
                    {
                        string full = Path.GetFullPath(ExperimentConfigFiles.Resolve(reference));
                        config = Workspace.Documents.FirstOrDefault(d => d.Path == full)?.Root as JObject;
                    }
                    catch { config = null; }
                    cache[reference] = config;
                }
                total += ExperimentBlocks.EffectiveDuration(config, ExperimentBlocks.Number(step["duration"]));
            }
            return ExperimentBlocks.Time(total);
        }

        private void PopulateSelectedBlockControls(VisualElement container, JObject step, int blockIndex, bool compactInline = false)
        {
            var doc = BlockDocument(blockIndex);
            var config = doc?.Root as JObject;
            var itemSchema = (JObject)Workspace.Schemas.Get("sequence")["properties"]["sequences"]["items"];
            string idxStr = blockIndex.ToString(CultureInfo.InvariantCulture);

            bool narrowInspector = !compactInline;
            var openDetailsBtn = StudioButton(
                "Step Details →",
                "settings",
                () => OpenStepDetails(blockIndex),
                "primary");
            openDetailsBtn.name = "edit-selected-step-details";
            openDetailsBtn.tooltip = "Open Step Details to configure this step's stimulus, 3D objects, sky, populations, and closed-loop motion.";
            openDetailsBtn.style.marginBottom = 8;
            if (narrowInspector) openDetailsBtn.style.width = Length.Percent(100);
            container.Add(openDetailsBtn);

            var summaryLbl = new Label(BlockDescription(step, config));
            summaryLbl.AddToClassList("quiet-hint");
            container.Add(summaryLbl);

            static VisualElement FitInspectorRow(VisualElement row, bool narrow, bool stacked = false)
            {
                if (!narrow || row == null) return row;
                row.style.width = Length.Percent(100);
                row.style.maxWidth = StyleKeyword.None;
                var lhs = row.Q(className: "ui-form-label");
                var rhs = row.Q(className: "ui-form-control");
                if (stacked)
                {
                    row.style.flexDirection = FlexDirection.Column;
                    row.style.alignItems = Align.Stretch;
                    if (lhs != null) { lhs.style.flexGrow = 0; lhs.style.flexBasis = StyleKeyword.Auto; lhs.style.minWidth = 0; lhs.style.width = Length.Percent(100); lhs.style.marginRight = 0; lhs.style.marginBottom = 4; }
                    if (rhs != null) { rhs.style.width = Length.Percent(100); rhs.style.justifyContent = Justify.FlexStart; }
                }
                else
                {
                    row.style.justifyContent = Justify.SpaceBetween;
                    if (lhs != null) { lhs.style.minWidth = 84; lhs.style.flexGrow = 1; lhs.style.flexShrink = 1; lhs.style.marginRight = 10; }
                    if (rhs != null) { rhs.style.flexShrink = 0; rhs.style.justifyContent = Justify.FlexEnd; }
                }
                return row;
            }

            // Environment (sceneName) with human + schema display
            var sceneChoices = ScenesFor(ConfigSchema.ForScene((string)step["sceneName"]));
            string currentScene = (string)step["sceneName"] ?? "Choice";
            if (!sceneChoices.Contains(currentScene)) sceneChoices.Add(currentScene);
            var sceneDropdown = new DropdownField(sceneChoices, Math.Max(0, sceneChoices.IndexOf(currentScene)))
            {
                name = "selected-block-scene",
                tooltip = "Unity environment loaded for this step (sequences[].sceneName)."
            };
            sceneDropdown.formatSelectedValueCallback = s => narrowInspector
                ? ExperimentBlocks.HumanSceneName(s)
                : $"{ExperimentBlocks.HumanSceneName(s)} ({s})";
            sceneDropdown.formatListItemCallback = s => $"{ExperimentBlocks.HumanSceneName(s)} ({s})";
            if (narrowInspector)
            {
                sceneDropdown.style.width = Length.Percent(100);
                sceneDropdown.style.minWidth = 0;
                sceneDropdown.style.maxWidth = StyleKeyword.None;
            }
            sceneDropdown.RegisterValueChangedCallback(e =>
                StudioEdit(Workspace.Sequence, r => ForestFloorTreatment.ChangeScene((JObject)r["sequences"][blockIndex], config, e.newValue)));
            container.Add(FitInspectorRow(WorkbenchComponents.FormRow(
                "Environment",
                sceneDropdown,
                null,
                new[] { "sequences", idxStr, "sceneName" },
                ConfigSchema.Child(itemSchema, "sceneName"),
                compact: !compactInline), narrowInspector, stacked: true));

            // Duration (s)
            bool phased = ExperimentBlocks.Phased(config);
            var durationInput = NumericInput(
                step["duration"] ?? new JRaw("60"),
                ConfigSchema.Child(itemSchema, "duration"),
                $"step-{idxStr}-duration",
                "s",
                v => StudioEdit(Workspace.Sequence, r => r["sequences"][blockIndex]["duration"] = v, false),
                inputWidth: narrowInspector ? 80f : 86f);
            if (phased) durationInput.SetEnabled(false);
            container.Add(FitInspectorRow(WorkbenchComponents.FormRow(
                "Step duration",
                durationInput,
                phased ? "Owned by phase timeline" : null,
                new[] { "sequences", idxStr, "duration" },
                ConfigSchema.Child(itemSchema, "duration"),
                compact: !compactInline), narrowInspector));

            // Gain
            var gainInput = NumericInput(
                step["gain"] ?? new JRaw("1"),
                ConfigSchema.Child(itemSchema, "gain"),
                $"step-{idxStr}-gain",
                "×",
                v => StudioEdit(Workspace.Sequence, r => r["sequences"][blockIndex]["gain"] = v, false),
                inputWidth: narrowInspector ? 80f : 86f);
            container.Add(FitInspectorRow(WorkbenchComponents.FormRow(
                "Closed-loop gain",
                gainInput,
                null,
                new[] { "sequences", idxStr, "gain" },
                ConfigSchema.Child(itemSchema, "gain"),
                compact: !compactInline), narrowInspector));

            // Auto-trim
            var autoTrimSwitch = StateSwitch(
                ExperimentBlocks.Flag(step["autoTrim"]),
                on => StudioEdit(Workspace.Sequence, r => r["sequences"][blockIndex]["autoTrim"] = on, false),
                $"step-{idxStr}-autoTrim");
            container.Add(FitInspectorRow(WorkbenchComponents.FormRow(
                "Flight auto-trim",
                autoTrimSwitch,
                null,
                new[] { "sequences", idxStr, "autoTrim" },
                ConfigSchema.Child(itemSchema, "autoTrim"),
                compact: !compactInline), narrowInspector));

            // Reload environment
            var reloadSwitch = StateSwitch(
                ExperimentBlocks.Flag(step["reloadScene"], true),
                on => StudioEdit(Workspace.Sequence, r => r["sequences"][blockIndex]["reloadScene"] = on, false),
                $"step-{idxStr}-reloadScene");
            container.Add(FitInspectorRow(WorkbenchComponents.FormRow(
                "Reload scene on entry",
                reloadSwitch,
                null,
                new[] { "sequences", idxStr, "reloadScene" },
                ConfigSchema.Child(itemSchema, "reloadScene"),
                isLast: true,
                compact: !compactInline), narrowInspector));

            // Progressive disclosure for optional step labels, group & file actions
            string advKey = "step-advanced-meta";
            var advFold = WorkbenchComponents.AdvancedDisclosure(
                "Step label, group & file actions",
                expandedSections.Contains(advKey),
                open => { if (open) expandedSections.Add(advKey); else expandedSections.Remove(advKey); },
                name: "selected-step-advanced");

            var titleField = WorkbenchComponents.OptionalStringField(
                step["title"]?.Type == JTokenType.String ? step["title"].ToString() : "",
                BlockCaption(step),
                val => StudioEdit(Workspace.Sequence, r => r["sequences"][blockIndex]["title"] = val, false),
                () => StudioEdit(Workspace.Sequence, r => ((JObject)r["sequences"][blockIndex]).Remove("title"), false),
                name: $"step-{idxStr}-title",
                tooltip: "Optional step title override stored in sequences[].title.");
            if (narrowInspector) { var tf = titleField.Q<TextField>(); if (tf != null) { tf.style.width = StyleKeyword.Auto; tf.style.flexGrow = 1; tf.style.minWidth = 80; } }
            advFold.Add(FitInspectorRow(WorkbenchComponents.FormRow("Step title", titleField, compact: true), narrowInspector, stacked: true));

            var groupField = WorkbenchComponents.OptionalStringField(
                step["group"]?.Type == JTokenType.String ? step["group"].ToString() : "",
                "Ungrouped",
                val => StudioEdit(Workspace.Sequence, r => r["sequences"][blockIndex]["group"] = val, false),
                () => StudioEdit(Workspace.Sequence, r => ((JObject)r["sequences"][blockIndex]).Remove("group"), false),
                name: $"step-{idxStr}-group",
                tooltip: "Keep steps with matching group names together during shuffle.");
            if (narrowInspector) { var gf = groupField.Q<TextField>(); if (gf != null) { gf.style.width = StyleKeyword.Auto; gf.style.flexGrow = 1; gf.style.minWidth = 80; } }
            advFold.Add(FitInspectorRow(WorkbenchComponents.FormRow("Shuffle group", groupField, compact: true), narrowInspector, stacked: true));

            var commentField = WorkbenchComponents.OptionalStringField(
                step["comments"]?.Type == JTokenType.String ? step["comments"].ToString() : "",
                "No notes",
                val => StudioEdit(Workspace.Sequence, r => r["sequences"][blockIndex]["comments"] = val, false),
                () => StudioEdit(Workspace.Sequence, r => ((JObject)r["sequences"][blockIndex]).Remove("comments"), false),
                name: $"step-{idxStr}-comments",
                tooltip: "Optional operator notes for this sequence step.");
            if (narrowInspector) { var cf = commentField.Q<TextField>(); if (cf != null) { cf.style.width = StyleKeyword.Auto; cf.style.flexGrow = 1; cf.style.minWidth = 80; } }
            advFold.Add(FitInspectorRow(WorkbenchComponents.FormRow("Step notes", commentField, isLast: true, compact: true), narrowInspector, stacked: true));

            var fileActions = Row("editor-shortcuts");
            if (doc != null) fileActions.Add(EditorPresetButton(doc));
            var replaceBtn = StudioButton("Replace step file…", "file", () => ShowBlockLibrary(blockIndex), "quiet");
            replaceBtn.tooltip = "Point this sequence step at a different stimulus JSON file while keeping its duration and gain.";
            fileActions.Add(replaceBtn);

            var copyBtn = StudioButton("Make independent copy…", "copy", () => ShowVariation(blockIndex), "quiet");
            copyBtn.tooltip = "Duplicate this step's stimulus JSON so edits do not affect other steps.";
            fileActions.Add(copyBtn);

            var allFieldsBtn = StudioButton("All raw step fields", "settings", () =>
            {
                advancedMode = true;
                path.Clear();
                path.AddRange(new[] { "sequences", idxStr });
                BuildContent();
            }, "quiet");
            allFieldsBtn.tooltip = "Inspect all raw JSON properties on this sequence step.";
            fileActions.Add(allFieldsBtn);
            advFold.Add(fileActions);
            container.Add(advFold);
        }

        private void BuildStudioOverview()
        {
            if (advancedMode || jsonMode || metadataMode || path.Count > 0) return;
            inspector.Clear();
            int clampedIndex = ProtocolSelectionModel.Clamp(activeBlock, BuilderSteps.Count);
            bool compactSequence = selected == Workspace.Sequence &&
                (root.ClassListContains("compact-layout") || (root.resolvedStyle.width > 0 && root.resolvedStyle.width < 1440f));

            if (sequenceCompactHost != null)
            {
                sequenceCompactHost.Clear();
                if (compactSequence && BuilderSteps.Count > 0 && Block(clampedIndex) is JObject compactStep)
                {
                    sequenceCompactHost.style.display = DisplayStyle.Flex;
                    const string compactKey = "sequence-compact-inspector";
                    bool open = !expandedSections.Contains("collapse-" + compactKey);
                    var cardHandle = WorkbenchComponents.SchemaSectionCard(
                        $"Selected Step {(clampedIndex + 1):00} · {BlockCaption(compactStep)}",
                        null,
                        isExpanded: open,
                        onToggleExpand: expanded =>
                        {
                            if (expanded) expandedSections.Remove("collapse-" + compactKey);
                            else expandedSections.Add("collapse-" + compactKey);
                        },
                        summaryText: $"{ExperimentBlocks.HumanSceneName((string)compactStep["sceneName"])} · gain {compactStep["gain"] ?? new JValue(1)}×",
                        icon: "settings",
                        wide: true,
                        name: compactKey);
                    cardHandle.Root.style.maxWidth = StyleKeyword.None;
                    PopulateSelectedBlockControls(cardHandle.Body, compactStep, clampedIndex, compactInline: true);
                    sequenceCompactHost.Add(cardHandle.Root);
                }
                else
                {
                    sequenceCompactHost.style.display = DisplayStyle.None;
                }
            }

            if (compactSequence) return;

            inspector.Add(new Label("EXPERIMENT OVERVIEW") { name = "overview-title" });
            var big = new Label(SequenceDuration());
            big.AddToClassList("overview-duration");
            inspector.Add(big);
            inspector.Add(new Label($"{BuilderSteps.Count} {(BuilderSteps.Count == 1 ? "step" : "steps")} · {(Workspace.System.Root["configs"] as JArray)?.Count ?? 0} VR rigs"));
            var loopSummary = Pill("", "accent");
            inspector.Add(loopSummary);
            BindViewState(loopSummary, () => loopSummary.text = ExperimentBlocks.Flag(Workspace.Sequence.Root["loop"], true) ? "Loops continuously" : "Single pass");

            if (selected == Workspace.Sequence && BuilderSteps.Count > 0 && Block(clampedIndex) is JObject step)
            {
                var stepHeading = WorkbenchComponents.GroupEyebrow($"SELECTED STEP {(clampedIndex + 1):00} OF {BuilderSteps.Count:00}");
                inspector.Add(stepHeading);
                var titleLbl = new Label(BlockCaption(step)) { name = "selected-block-title" };
                inspector.Add(titleLbl);

                var stepConfig = BlockDocument(clampedIndex)?.Root as JObject;
                string stepScene = (string)step["sceneName"] ?? "Choice";
                int stepModality = InferStepModality(step, stepConfig);
                double stepSecs = ExperimentBlocks.EffectiveDuration(stepConfig, ExperimentBlocks.Number(step["duration"]));
                var stepVisual = CreateModalityVisualCanvas(
                    stepModality,
                    stepScene,
                    80f,
                    "visual-stage-canvas",
                    ExperimentBlocks.HumanSceneName(stepScene),
                    ExperimentBlocks.Time(stepSecs));
                stepVisual.name = "inspector-step-visual";
                stepVisual.style.marginBottom = 8;
                inspector.Add(stepVisual);

                PopulateSelectedBlockControls(inspector, step, clampedIndex, compactInline: false);
            }
            else if (selected != Workspace.System)
            {
                var payload = EditingPayload();
                inspector.Add(WorkbenchComponents.GroupEyebrow("STEP STIMULUS SUMMARY"));
                bool off = ExperimentBlocks.Phased((JObject)selected.Root) &&
                    (!(selected.Root[activePhase] is JObject) || !ExperimentBlocks.Flag(payload["enabled"], activePhase == "stimulus"));
                if (off) inspector.Add(Pill(Pretty(activePhase) + " OFF", "muted-pill"));
                inspector.Add(new Label(off ? "Saved settings are inactive for this phase." : ExperimentBlocks.Describe(payload)) { name = "config-effects" });
                int uses = SharedStepUsageCount(selected);
                inspector.Add(Pill(uses > 1 ? $"Shared · {uses} steps" : uses == 1 ? "Linked to 1 step" : "Unlinked file", uses != 1 ? "warm-pill" : "accent"));
                if (uses > 1) inspector.Add(new Label("Edits affect every step sharing this JSON file. Make an independent copy to diverge."));
                inspector.Add(StudioButton("← All Steps", "sequence", OpenSequenceSteps));
            }
            else
            {
                inspector.Add(WorkbenchComponents.GroupEyebrow("RIG OUTPUT SUMMARY"));
                var rigs = (Workspace.System.Root["configs"] as JArray ?? new JArray()).OfType<JObject>().ToList();
                foreach (var mode in rigs.GroupBy(RigMode))
                    inspector.Add(Pill(mode.Key + " · " + mode.Count() + " rigs", "accent"));
                inspector.Add(new Label(SystemSyncSummary()) { name = "system-sync" });
                inspector.Add(new Label(SystemDisplaySummary()) { name = "system-display" });
                inspector.Add(Pill("Telemetry " + (ExperimentBlocks.Flag(Workspace.System.Root["telemetry"]?["enabled"], true) ? "ON" : "OFF")));
                inspector.Add(Pill("Overview camera " + (ExperimentBlocks.Flag(Workspace.System.Root["overheadCamera"]?["enabled"], true) ? "ON" : "OFF")));
            }

            var health = new VisualElement();
            health.AddToClassList("health-card");
            inspector.Add(health);
            health.Add(new Label("CONFIGURATION CHECK"));
            summary = new Label();
            health.Add(summary);
        }

        private string SystemSyncSummary()
        {
            int sync = (int)ExperimentBlocks.Number(Workspace.System.Root["vSyncCount"]);
            return sync > 0
                ? "vSync /" + sync + " · software FPS target overridden"
                : "Software FPS target: " + (Workspace.System.Root["targetFrameRate"]?.ToString() ?? "60");
        }

        private string SystemDisplaySummary()
        {
            var counts = new Dictionary<int, int>();
            foreach (var rig in DesktopApparatusProfile.Rigs(Workspace.System.Root))
            {
                if (MonitorCalibrationProfile.Enabled(rig))
                {
                    foreach (var face in MonitorCalibrationProfile.Faces(rig))
                    {
                        int display = DesktopApparatusProfile.Integer(face["targetDisplay"], 0);
                        counts[display] = (counts.TryGetValue(display, out var n) ? n : 0) + 1;
                    }
                }
                else
                {
                    int display = ApparatusOutputDisplay(rig);
                    counts[display] = (counts.TryGetValue(display, out var n) ? n : 0) + (rig["displayOrder"]?.ToString() ?? "").Length;
                }
            }
            if (counts.Count == 0) return "Display " + (ApparatusDisplayFallback + 1) + " · no configured camera faces";
            return string.Join("\n", counts.OrderBy(p => p.Key).Select(p => "Display " + (p.Key + 1) + " · " + p.Value + " configured camera faces"));
        }

        private List<string> ScenesFor(string schema)
        {
            if (schema == "swarm") schema = "kannadi";
            var list = new List<string>();
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                string name = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(i));
                if (name != "ControlScene" && name != "ReplayScene" && name != "Swarm" && ConfigSchema.ForScene(name) == schema)
                    list.Add(name);
            }
            if (list.Count == 0)
                list.Add(schema == "swarm" ? "Kannadi" : schema == "kannadi" ? "Kannadi" : schema == "optomotor" ? "Optomotor" : schema == "dynamic-choice" ? "Choice_desync" : "Choice");
            return list;
        }

        private VisualElement OpenModal(string title, string subtitle)
        {
            CloseModal();
            modal = new VisualElement();
            modal.AddToClassList("modal-shade");
            root.Add(modal);
            var dialog = new VisualElement();
            dialog.AddToClassList("studio-dialog");
            modal.Add(dialog);
            bool trace = Environment.GetCommandLineArgs().Contains("--trace-workbench-keyboard");
            string Identity(VisualElement element) => element == null ? "none" : element.GetType().Name + "/" + element.name;
            void Trace(string text)
            {
                if (trace) Debug.Log("[Workbench keyboard] frame=" + Time.frameCount + " " + text + " focus=" + Identity(root.panel?.focusController.focusedElement as VisualElement));
            }
            void MoveFocus(bool backward)
            {
                var controls = dialog.Query<VisualElement>().ToList().Where(element =>
                    element.focusable && element.enabledInHierarchy && element.resolvedStyle.display != DisplayStyle.None &&
                    (element is Button || element is TextField || element is IntegerField || element is DropdownField || element is Toggle || element is Slider)).ToList();
                if (controls.Count == 0) return;
                var focused = root.panel?.focusController.focusedElement as VisualElement;
                int index = controls.FindIndex(element => element == focused || focused != null && element.Contains(focused));
                int next = index < 0 ? (backward ? controls.Count - 1 : 0) : (index + (backward ? -1 : 1) + controls.Count) % controls.Count;
                controls[next].Focus();
                Trace("modal move " + (backward ? "previous" : "next"));
            }
            modalTabKey = evt =>
            {
                Trace("KeyDown " + evt.keyCode + " target=" + Identity(evt.target as VisualElement));
                if (evt.keyCode != KeyCode.Tab) return;
                root.panel?.focusController.IgnoreEvent(evt);
                evt.StopPropagation();
            };
            modalTabNavigation = evt =>
            {
                Trace("Navigation " + evt.direction + " target=" + Identity(evt.target as VisualElement));
                if (evt.direction != NavigationMoveEvent.Direction.Next && evt.direction != NavigationMoveEvent.Direction.Previous) return;
                root.panel?.focusController.IgnoreEvent(evt);
                evt.StopPropagation();
                MoveFocus(evt.direction == NavigationMoveEvent.Direction.Previous);
            };
            root.RegisterCallback(modalTabKey, TrickleDown.TrickleDown);
            root.RegisterCallback(modalTabNavigation, TrickleDown.TrickleDown);
            if (trace)
            {
                modalFocusInTrace = evt => Trace("FocusIn target=" + Identity(evt.target as VisualElement));
                modalFocusOutTrace = evt => Trace("FocusOut target=" + Identity(evt.target as VisualElement));
                root.RegisterCallback(modalFocusInTrace, TrickleDown.TrickleDown);
                root.RegisterCallback(modalFocusOutTrace, TrickleDown.TrickleDown);
            }
            var head = Row();
            dialog.Add(head);
            var text = new Label(title);
            text.AddToClassList("title");
            head.Add(text);
            text.style.flexGrow = 1;
            modalTitle = title;
            modalSubtitle = subtitle;
            var close = Button("Close", CloseModal, "quiet");
            head.Add(close);
            dialog.Add(new Label(subtitle));
            close.schedule.Execute(() => close.Focus());
            return dialog;
        }

        private void CloseModal()
        {
            if (root != null)
            {
                if (modalTabKey != null) root.UnregisterCallback(modalTabKey, TrickleDown.TrickleDown);
                if (modalTabNavigation != null) root.UnregisterCallback(modalTabNavigation, TrickleDown.TrickleDown);
                if (modalFocusInTrace != null) root.UnregisterCallback(modalFocusInTrace, TrickleDown.TrickleDown);
                if (modalFocusOutTrace != null) root.UnregisterCallback(modalFocusOutTrace, TrickleDown.TrickleDown);
            }
            modalTabKey = null;
            modalTabNavigation = null;
            modalFocusInTrace = null;
            modalFocusOutTrace = null;
            modalTitle = null;
            modalSubtitle = null;
            modal?.RemoveFromHierarchy();
            modal = null;
            ScheduleKeyboardFocus();
            if (topicSetupDirty) { topicSetupDirty = false; RefreshTopicViews(); }
        }

        private Button EditorPresetButton(ConfigDocument doc)
        {
            string key = ExperimentPresetLibrary.Reference(RuntimePaths.ConfigRoot, doc.Path);
            try { return PresetMembershipButton(key, ExperimentPresetLibrary.Read(RuntimePaths.ConfigRoot).Contains(key), BuildContent); }
            catch (Exception error)
            {
                var unavailable = StudioButton("Presets unavailable", "file", () => ShowExperimentLibrary(null, true), "quiet");
                unavailable.tooltip = error.GetBaseException().Message;
                return unavailable;
            }
        }

        private Button PresetMembershipButton(string reference, bool saved, Action refresh)
        {
            var button = StudioButton(saved ? "Saved in presets" : "Save to presets", saved ? null : "plus", () =>
            {
                ExperimentPresetLibrary.SetSaved(RuntimePaths.ConfigRoot, reference, !saved);
                refresh();
            }, "quiet");
            button.name = saved ? "remove-experiment-preset" : "add-experiment-preset";
            button.tooltip = saved
                ? "Remove this stimulus from your saved preset list. The JSON file and sequence steps are kept."
                : "Bookmark this stimulus configuration in Saved Presets for quick reuse.";
            return button;
        }

        private void ShowBlockLibrary(int? replace = null) => ShowExperimentLibrary(replace, false);

        private void ShowExperimentLibrary(int? replace, bool savedOnly)
        {
            RequireApplied();
            string rootPath = RuntimePaths.ConfigRoot;
            var saved = ExperimentPresetLibrary.Read(rootPath);
            var presets = ExperimentBlocks.Catalog(rootPath);
            var byReference = presets.ToDictionary(p => p.Reference, ExperimentPresetLibrary.Comparer);
            foreach (string reference in saved.Where(r => !byReference.ContainsKey(r)))
            {
                ExperimentPreset item;
                try
                {
                    item = ExperimentBlocks.Read(reference, Path.Combine(rootPath, reference));
                    if (item.Schema == "system" || item.Schema == "sequence")
                        throw new InvalidDataException("This file is no longer an individual step stimulus.");
                }
                catch (Exception error)
                {
                    item = new ExperimentPreset
                    {
                        Reference = reference,
                        Title = ExperimentBlocks.CleanTitle(reference),
                        Category = "Unavailable",
                        LoadError = error.GetBaseException().Message
                    };
                }
                byReference.Add(reference, item);
                presets.Add(item);
            }
            foreach (var preset in presets.Where(p => p.LoadError == null))
            {
                string full = Path.GetFullPath(ExperimentConfigFiles.Resolve(preset.Reference));
                var edited = Workspace.Documents.FirstOrDefault(d => ExperimentPresetLibrary.Comparer.Equals(d.Path, full));
                if (edited != null) preset.Config = (JObject)edited.Root.DeepClone();
            }

            const string myPresets = "My presets";
            var dialog = OpenModal(
                replace.HasValue ? "Replace Step Stimulus" : savedOnly ? myPresets : "Add a Sequence Step",
                "Pick a stimulus configuration by modality, preview its world & parameters, and add it to sequences[].");
            var controls = Row();
            dialog.Add(controls);
            var find = new TextField("Search") { name = "preset-search" };
            find.textEdition.placeholder = "Filter by title, modality, or path…";
            find.style.flexGrow = 1;
            controls.Add(find);

            var category = new DropdownField(
                new List<string> { "All", myPresets, "Optomotor", "Choice", "Flight", "Swarm", "Walking", "Terrain", "Dynamic choice", "Custom", "Archive" },
                savedOnly ? 1 : 0)
            {
                name = "preset-category"
            };
            controls.Add(category);

            var layout = Row("library-layout");
            dialog.Add(layout);
            var visible = new List<ExperimentPreset>();
            ExperimentPreset chosen = null;
            var preview = new ScrollView();
            preview.AddToClassList("library-preview");
            var scenes = new DropdownField("Environment", ScenesFor("choice"), 0) { name = "preset-scene" };
            scenes.formatSelectedValueCallback = s => $"{ExperimentBlocks.HumanSceneName(s)} ({s})";
            scenes.formatListItemCallback = s => $"{ExperimentBlocks.HumanSceneName(s)} ({s})";

            var insert = StudioButton(replace.HasValue ? "Use for this step" : "Add step", "plus", () =>
            {
                if (chosen != null) AddPresetBlock(chosen, scenes.value, replace);
            }, "primary");
            insert.name = "insert-preset";
            insert.SetEnabled(false);

            var list = new ListView(visible, 78, () => new VisualElement(), (view, index) =>
            {
                view.Clear();
                var p = visible[index];
                view.AddToClassList("preset-card");
                var line = Row();
                view.Add(line);
                line.Add(new WorkbenchIcon(p.Schema == "swarm" || p.Schema == "kannadi" ? "swarm" : p.Schema == "optomotor" ? "settings" : "motion"));
                var titleLbl = new Label(p.Title);
                titleLbl.AddToClassList("preset-name");
                line.Add(titleLbl);
                line.Add(Pill(p.Category));
                var location = new Label($"{ExperimentBlocks.HumanSceneName(p.Scene)} · {p.Reference}");
                location.AddToClassList("key-hint");
                view.Add(location);
            })
            {
                selectionType = SelectionType.Single,
                virtualizationMethod = CollectionVirtualizationMethod.FixedHeight
            };
            list.name = "preset-list";
            list.AddToClassList("preset-list");
            layout.Add(list);
            layout.Add(preview);

            string Key(ExperimentPreset p) => ExperimentPresetLibrary.Reference(rootPath, p.Reference);
            void UpdateList()
            {
                visible.Clear();
                visible.AddRange(presets.Where(p =>
                    (category.value == myPresets ? saved.Contains(Key(p)) : category.value == "All" || p.Category == category.value) &&
                    (p.Reference + " " + p.Title + " " + p.Description).IndexOf(find.value ?? "", StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(p => p.Title).ThenBy(p => p.Reference));
                chosen = null;
                list.ClearSelection();
                list.Rebuild();
                preview.Clear();
                insert.SetEnabled(false);
                if (category.value == myPresets && saved.Count == 0)
                    preview.Add(new Label("No bookmarked step presets yet. Open any step's details and click 'Save to presets', or choose 'All' to browse shipped stimuli."));
                else if (visible.Count > 0)
                    list.SetSelection(0);
            }
            void SelectReference(string key)
            {
                int index = visible.FindIndex(p => ExperimentPresetLibrary.Comparer.Equals(Key(p), key));
                if (index >= 0) { list.SetSelection(index); list.ScrollToItem(index); }
            }

            bool archivesLoaded = false;
            find.RegisterValueChangedCallback(_ => UpdateList());
            category.RegisterValueChangedCallback(_ =>
            {
                if (category.value == "Archive" && !archivesLoaded)
                {
                    foreach (var item in ExperimentBlocks.Catalog(rootPath, true).Where(p => p.Category == "Archive"))
                    {
                        if (byReference.TryGetValue(item.Reference, out var existing)) existing.Category = "Archive";
                        else { byReference.Add(item.Reference, item); presets.Add(item); }
                    }
                    archivesLoaded = true;
                }
                UpdateList();
            });

            list.selectionChanged += values =>
            {
                chosen = values.OfType<ExperimentPreset>().FirstOrDefault();
                preview.Clear();
                insert.SetEnabled(false);
                if (chosen == null) return;
                string key = Key(chosen);
                preview.Add(new Label(chosen.Title) { name = "preset-title" });
                preview.Add(new Label(chosen.Reference) { tooltip = chosen.Reference });
                preview.Add(PresetMembershipButton(key, saved.Contains(key), () =>
                {
                    saved = ExperimentPresetLibrary.Read(rootPath);
                    if (!saved.Contains(key) && chosen.LoadError != null)
                    {
                        presets.Remove(chosen);
                        byReference.Remove(key);
                    }
                    UpdateList();
                    SelectReference(key);
                    BuildContent();
                }));
                if (chosen.LoadError != null)
                {
                    preview.Add(new Label(chosen.LoadError));
                    return;
                }
                preview.Add(Pill($"Schema: {chosen.Schema}", "accent"));
                preview.Add(new Label(chosen.Description));
                preview.Add(new Label(ExperimentBlocks.Time(chosen.Duration) + " default step duration"));
                var choices = ScenesFor(chosen.Schema);
                if (!choices.Contains(chosen.Scene)) choices.Add(chosen.Scene);
                scenes.choices = choices;
                scenes.SetValueWithoutNotify(chosen.Scene);
                preview.Add(scenes);
                if (ExperimentBlocks.Phased(chosen.Config))
                {
                    foreach (string phase in new[] { "preStimulus", "stimulus", "postStimulus" })
                        if (chosen.Config[phase] is JObject obj)
                            preview.Add(Pill(Pretty(phase) + " · " + (ExperimentBlocks.Flag(obj["enabled"], phase == "stimulus")
                                ? ExperimentBlocks.Time(ExperimentBlocks.Number(obj["durationSeconds"]))
                                : "OFF")));
                }
                insert.SetEnabled(true);
            };

            var custom = Row();
            dialog.Add(custom);
            var source = new TextField("Custom JSON") { name = "custom-preset-path" };
            source.style.flexGrow = 1;
            custom.Add(source);
            void LoadCustomBlock(string reference)
            {
                string full = ExperimentConfigFiles.Resolve(reference);
                string key = ExperimentPresetLibrary.Reference(rootPath, full);
                var preset = ExperimentBlocks.Read(Path.IsPathRooted(key) ? reference : key, full);
                if (preset.Schema == "system" || preset.Schema == "sequence")
                    throw new ArgumentException("Choose an individual step stimulus JSON file.");
                if (byReference.TryGetValue(key, out var existing)) presets.Remove(existing);
                byReference[key] = preset;
                presets.Add(preset);
                category.SetValueWithoutNotify("All");
                find.SetValueWithoutNotify("");
                UpdateList();
                SelectReference(key);
            }
            custom.Add(StudioButton("Load custom path", "file", () => LoadCustomBlock(source.value), "quiet"));
            custom.Add(StudioButton("Browse…", "file", () => BrowseFile("Open step stimulus JSON", "json", p =>
            {
                source.SetValueWithoutNotify(p);
                LoadCustomBlock(p);
            }), "quiet"));
            custom.Add(insert);
            source.tooltip = "Stimulus JSON path relative to the active Config folder, or an absolute path.";
            UpdateList();
        }

        private bool nativeFilePickerPending;
        private async void BrowseFile(string title, string extension, Action<string> accept)
        {
            if (nativeFilePickerPending || libraryPicker != null) return;
            var originalModal = modal;
            var originalDocument = selected;
            int originalView = viewGeneration;
            nativeFilePickerPending = true;
            try
            {
                string chosen = await ReplayFolderPicker.ChooseFileAsync(title, RuntimePaths.ConfigRoot, extension);
                if (string.IsNullOrEmpty(chosen) || this == null || !isActiveAndEnabled ||
                    modal != originalModal || selected != originalDocument || viewGeneration != originalView) return;
                if (!string.IsNullOrEmpty(extension) && !string.Equals(Path.GetExtension(chosen), "." + extension, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Choose a ." + extension + " file.");
                Guard(() => { RequireApplied(); accept(chosen); });
            }
            catch (Exception error)
            {
                if (this != null && isActiveAndEnabled) UpdateStatus(error.GetBaseException().Message);
            }
            finally { nativeFilePickerPending = false; }
        }

        private void OpenConfiguration(string role, string path)
        {
            if (role == "sequence" || role == "system")
            {
                Workspace.SelectPrimary(role, path);
                CloseModal();
                Select(role == "sequence" ? Workspace.Sequence : Workspace.System);
            }
            else
            {
                var document = Workspace.Open(path, role);
                CloseModal();
                Select(document);
            }
        }

        private void ShowOpenFile()
        {
            RequireApplied();
            var dialog = OpenModal("Open Configuration JSON", "Choose the configuration schema role, then browse for its JSON file.");
            dialog.AddToClassList("small-dialog");
            var role = new DropdownField("Configuration type", new List<string> { "sequence", "system", "choice", "swarm", "kannadi", "optomotor", "dynamic-choice", "rugosity" }, 0);
            dialog.Add(role);
            var folder = new Label(RuntimePaths.ConfigRoot) { tooltip = "The file browser starts in this configuration folder." };
            folder.name = "open-config-directory";
            folder.AddToClassList("studio-subtitle");
            dialog.Add(folder);
            dialog.Add(StudioButton("Browse JSON…", "file", () =>
            {
                string type = role.value;
                BrowseFile("Open " + type + " configuration", "json", p => OpenConfiguration(type, p));
            }, "primary"));
        }

        private void ShowVariation(int? block)
        {
            RequireApplied();
            var doc = block.HasValue ? BlockDocument(block.Value) : selected;
            if (doc == null) throw new IOException("Configuration is unavailable.");
            var dialog = OpenModal(
                block.HasValue ? "Make Independent Step Copy" : "Save Sequence Variation",
                block.HasValue
                    ? "Copies the complete stimulus JSON so edits apply only to this step. Other steps keep their original file."
                    : "Saves a complete lossless copy of this configuration under UserConfigs/.");
            dialog.AddToClassList("small-dialog");
            string cleanStem = Path.GetFileNameWithoutExtension(doc.Path);
            var destination = new TextField("New relative path")
            {
                name = "variation-destination-path",
                value = "UserConfigs/" + cleanStem + "-copy.json"
            };
            dialog.Add(destination);
            var confirmBtn = StudioButton("Create variation", "copy", () =>
            {
                string target = Path.IsPathRooted(destination.value) ? destination.value : Path.Combine(RuntimePaths.ConfigRoot, destination.value);
                if (File.Exists(target)) throw new IOException("Choose a new filename; this one already exists.");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target)));
                File.WriteAllText(target, doc.Root.ToString(Formatting.Indented) + "\n", new System.Text.UTF8Encoding(false));
                if (block.HasValue)
                {
                    string reference = Path.IsPathRooted(destination.value) ? target : destination.value.Replace('\\', '/');
                    var preset = ExperimentBlocks.Read(reference, target);
                    AddPresetBlock(preset, (string)Block(block.Value)["sceneName"], block);
                    EditBlock(block.Value);
                }
                else
                {
                    var copy = Workspace.Open(target, doc.SchemaId);
                    if (doc.SchemaId == "system" || doc.SchemaId == "sequence")
                        Workspace.SelectPrimary(doc.SchemaId, target);
                    CloseModal();
                    Select(copy);
                }
            }, "primary");
            confirmBtn.name = "confirm-create-variation";
            dialog.Add(confirmBtn);
        }
    }
}
