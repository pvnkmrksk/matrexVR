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
        private string schemaBrowserFilter = "";
        private bool schemaBrowserShowOmitted;
        private int selectedSkyMode;

        internal static VisualElement AllowControlWrap(VisualElement row)
        {
            var rhs = row?.Q(className: "ui-form-control");
            if (rhs != null)
            {
                rhs.style.flexShrink = 1;
                rhs.style.minWidth = 0;
            }
            return row;
        }

        private JObject EditingPayload()
        {
            return ExperimentBlocks.Phased((JObject)selected.Root)
                ? selected.Root[activePhase] as JObject ?? new JObject()
                : ExperimentBlocks.Payload((JObject)selected.Root);
        }

        private void BuildExperimentEditor()
        {
            // Consolidate into a single full-width Step Context Bar below the 3-level hierarchy stepper.
            body.Q(className: "studio-title-row")?.RemoveFromHierarchy();

            string linkedScene = ChoiceCatalogScene();
            var matchingSteps = BuilderSteps.OfType<JObject>()
                .Select((step, idx) => new { step, idx })
                .Where(item =>
                {
                    string r = BlockReference(item.step);
                    if (string.IsNullOrEmpty(r)) return false;
                    try { return Path.GetFullPath(ExperimentConfigFiles.Resolve(r)) == selected.Path; }
                    catch { return false; }
                })
                .ToList();

            int uses = matchingSteps.Count;
            var activeLinked = matchingSteps.FirstOrDefault(item => item.idx == ActiveStepIndex) ?? matchingSteps.FirstOrDefault();

            BuildStepContextBar(body, linkedScene, uses, activeLinked?.idx);
            if (uses == 0)
                BuildUnlinkedStepBanner(body, linkedScene);

            bool phased = ExperimentBlocks.Phased((JObject)selected.Root);
            BuildPhaseSchemaBar(body, phased);

            if (phased && !(selected.Root[activePhase] is JObject))
            {
                var emptyCard = WorkbenchComponents.SectionCard(
                    Pretty(activePhase) + " phase is not configured",
                    "Viewing an unconfigured optional phase leaves JSON untouched until enabled.",
                    "sequence",
                    wide: true,
                    name: "unconfigured-phase-card");
                var addPhaseBtn = StudioButton("Enable " + Pretty(activePhase) + " Phase", "plus", () => StudioEdit(selected, r =>
                {
                    r[activePhase] = ConfigSchema.NewValue(ConfigSchema.Child(Workspace.Schemas.Get(selected.SchemaId), activePhase));
                    r[activePhase]["enabled"] = true;
                }), "primary");
                addPhaseBtn.name = "enable-optional-phase-" + activePhase;
                emptyCard.Add(addPhaseBtn);
                body.Add(emptyCard);
                return;
            }

            AddSequenceOverrideNotice(body);

            JObject payload = EditingPayload();
            JObject schema = phased
                ? ConfigSchema.Child(Workspace.Schemas.Get(selected.SchemaId), activePhase)
                : Workspace.Schemas.Get(selected.SchemaId);
            string[] prefix = phased ? new[] { activePhase } : Array.Empty<string>();

            var scroll = new ScrollView
            {
                name = "settings-editor-scroll",
                horizontalScrollerVisibility = ScrollerVisibility.Hidden
            };
            scroll.AddToClassList("settings-scroll");
            body.Add(scroll);

            AddTimingWarnings(scroll, selected);

            // Full-Width 2-Column Master-Visual Studio Split
            var studioSplit = new VisualElement { name = "step-workspace-split" };
            studioSplit.AddToClassList("workspace-split");
            scroll.Add(studioSplit);

            var mainCol = new VisualElement { name = "step-workspace-main" };
            mainCol.AddToClassList("workspace-main");
            studioSplit.Add(mainCol);

            var visualStage = new VisualElement { name = "step-visual-stage" };
            visualStage.AddToClassList("workspace-visual-stage");
            studioSplit.Add(visualStage);

            bool terrainUnits = ExperimentBlocks.Number(payload["worldUnitsPerMetre"]) > 0 && ExperimentBlocks.Number(payload["worldUnitsPerMetre"]) < 50
                || ExperimentBlocks.Number(payload["worldUnitsPerMetre"]) <= 0 && (linkedScene == "Choice_Selwyn" || linkedScene.StartsWith("Terrain", StringComparison.OrdinalIgnoreCase));
            string unitShort = terrainUnits ? "m" : "cm";
            bool supportsSky = selected.SchemaId != "optomotor" && selected.SchemaId != "dynamic-choice" &&
                (schema["properties"]?["nightSky"] != null || schema["properties"]?["skyboxPath"] != null || schema["properties"]?["uniformSkyColor"] != null);

            // 1. Left Column (.workspace-main): Progressive Schema Section Cards
            if (selected.SchemaId == "optomotor")
            {
                BuildOptomotorStudio(mainCol, payload, schema, prefix);
            }
            else if (selected.SchemaId == "dynamic-choice")
            {
                BuildDynamicChoiceStudio(mainCol, (JObject)selected.Root, schema);
            }
            else if (selected.SchemaId == "choice" || selected.SchemaId == "rugosity")
            {
                BuildStepTimingCardIfApplicable(mainCol, payload, schema, prefix, phased, activeLinked?.idx);
                if (selected.SchemaId == "rugosity" || ForestFloorTreatment.LayoutIndex(linkedScene) >= 0)
                {
                    BuildTerrainCueCard(mainCol, payload, schema, prefix, linkedScene, activeLinked?.idx);
                    if (schema["properties"]?["objects"] != null || payload["objects"] is JArray)
                        BuildObjectCollection(mainCol, payload, schema, prefix);
                }
                else
                {
                    if (schema["properties"]?["objects"] != null || payload["objects"] is JArray)
                        BuildObjectCollection(mainCol, payload, schema, prefix);
                    if (payload["rugosity"] != null || schema["properties"]?["rugosity"] != null && ForestFloorTreatment.LayoutIndex(linkedScene) >= 0)
                        BuildTerrainCueCard(mainCol, payload, schema, prefix, linkedScene, activeLinked?.idx);
                }

                if (schema["properties"]?[LocustGroundConfig.Field] is JObject groundSchema)
                    BuildGroundControls(mainCol, selected, payload, prefix, groundSchema);
            }
            else
            {
                BuildStepTimingCardIfApplicable(mainCol, payload, schema, prefix, phased, activeLinked?.idx);
                BuildPopulationAndSwarmCards(mainCol, payload, schema, prefix);
                if (schema["properties"]?["objects"] != null || payload["objects"] is JArray)
                    BuildObjectCollection(mainCol, payload, schema, prefix);
                if (schema["properties"]?[LocustGroundConfig.Field] is JObject groundSchema)
                    BuildGroundControls(mainCol, selected, payload, prefix, groundSchema);
            }

            if (supportsSky)
            {
                BuildSkyAndCelestialCard(mainCol, payload, schema, prefix);
                if (schema["properties"]?["sun"] != null || payload["sun"] != null)
                    BuildSunCard(mainCol, payload, schema, prefix);
            }

            if (selected.SchemaId != "dynamic-choice")
                BuildMotionAndHeadingCard(mainCol, payload, schema, prefix, activeLinked?.idx, unitShort);

            if (schema["properties"]?[ExperimentVisibility.Field] != null || payload[ExperimentVisibility.Field] != null)
                BuildVisibilityMatrixCard(mainCol, payload, schema, prefix);

            if (schema["properties"]?["vrConfigs"] != null || payload["vrConfigs"] is JArray)
                BuildPerRigOverridesCard(mainCol, payload, schema, prefix);

            BuildFullSchemaInspectorCard(mainCol, payload, schema, prefix);

            // 2. Right Column (.workspace-visual-stage): Live Modality Visualisers & Previews
            if (selected.SchemaId == "optomotor")
            {
                BuildOptomotorVisualStage(visualStage, payload, prefix);
                BuildHeadingAndMotionStageCard(visualStage, payload, schema, prefix, linkedScene, activeLinked?.idx, unitShort);
            }
            else if (selected.SchemaId == "dynamic-choice")
            {
                BuildDynamicChoiceVisualStage(visualStage, (JObject)selected.Root);
            }
            else if (selected.SchemaId == "choice" || selected.SchemaId == "rugosity")
            {
                bool hasObjects = (payload["objects"] as JArray)?.Count > 0;
                bool isTerrainCue = selected.SchemaId == "rugosity" || ForestFloorTreatment.LayoutIndex(linkedScene) >= 0;
                if (hasObjects || isTerrainCue)
                {
                    BuildChoiceArenaMap(visualStage, payload, prefix, unitShort, idx => JumpToObjectCard(idx));
                    if (supportsSky)
                        BuildSkyVisualStageCard(visualStage, payload, prefix, prominent: false);
                    BuildHeadingAndMotionStageCard(visualStage, payload, schema, prefix, linkedScene, activeLinked?.idx, unitShort);
                }
                else
                {
                    if (supportsSky)
                        BuildSkyVisualStageCard(visualStage, payload, prefix, prominent: true);
                    BuildHeadingAndMotionStageCard(visualStage, payload, schema, prefix, linkedScene, activeLinked?.idx, unitShort);
                    BuildChoiceArenaMap(visualStage, payload, prefix, unitShort, idx => JumpToObjectCard(idx), compactWhenEmpty: true);
                }
            }
            else
            {
                BuildSwarmVisualStageCard(visualStage, payload, schema, prefix, activeLinked?.idx);
                if (supportsSky)
                    BuildSkyVisualStageCard(visualStage, payload, prefix, prominent: false);
                if ((payload["objects"] as JArray)?.Count > 0)
                    BuildChoiceArenaMap(visualStage, payload, prefix, unitShort, idx => JumpToObjectCard(idx));
                else
                    BuildHeadingAndMotionStageCard(visualStage, payload, schema, prefix, linkedScene, activeLinked?.idx, unitShort);
            }

            if (phased)
            {
                BindViewState(scroll, () =>
                    scroll.SetEnabled(ExperimentBlocks.Flag(selected.Root[activePhase]?["enabled"], activePhase == "stimulus")));
            }
        }

        private void BuildStepContextBar(VisualElement parent, string linkedScene, int uses, int? linkedStepIndex)
        {
            var bar = new VisualElement { name = "step-details-context-bar" };
            bar.AddToClassList("step-context-bar");
            parent.Add(bar);

            var nav = new VisualElement();
            nav.AddToClassList("step-context-nav");
            bar.Add(nav);

            var backBtn = StudioButton("← All Steps", null, OpenSequenceSteps, "quiet");
            backBtn.name = "step-back-to-sequence";
            backBtn.tooltip = "Return to Sequence Steps.";
            nav.Add(backBtn);

            int totalSteps = BuilderSteps.Count;
            if (linkedStepIndex.HasValue && totalSteps > 0)
            {
                int curIdx = linkedStepIndex.Value;
                var prevBtn = StudioButton("◀", null, () => OpenStepDetails(curIdx - 1), "quiet");
                prevBtn.name = "step-prev-button";
                prevBtn.tooltip = "Inspect previous sequence step.";
                prevBtn.SetEnabled(curIdx > 0);
                nav.Add(prevBtn);

                var stepLabels = new List<string>(totalSteps);
                for (int i = 0; i < totalSteps; i++)
                {
                    var s = Block(i);
                    string cap = s != null ? BlockCaption(s) : ("Step " + (i + 1));
                    stepLabels.Add($"{(i + 1):00} / {totalSteps:00} · {cap}");
                }
                var stepSwitcher = new DropdownField(stepLabels, Mathf.Clamp(curIdx, 0, totalSteps - 1))
                {
                    name = "step-details-switcher",
                    tooltip = "Switch directly to another step in this sequence."
                };
                stepSwitcher.AddToClassList("step-switcher-dropdown");
                stepSwitcher.style.width = 360;
                stepSwitcher.style.maxWidth = 440;
                stepSwitcher.style.flexShrink = 1;
                stepSwitcher.RegisterValueChangedCallback(evt => Guard(() =>
                {
                    int nextIdx = stepLabels.IndexOf(evt.newValue);
                    if (nextIdx >= 0 && nextIdx != curIdx) OpenStepDetails(nextIdx);
                }));
                nav.Add(stepSwitcher);

                var nextBtn = StudioButton("▶", null, () => OpenStepDetails(curIdx + 1), "quiet");
                nextBtn.name = "step-next-button";
                nextBtn.tooltip = "Inspect next sequence step.";
                nextBtn.SetEnabled(curIdx < totalSteps - 1);
                nav.Add(nextBtn);
            }

            var identity = new VisualElement();
            identity.AddToClassList("step-context-identity");
            bar.Add(identity);

            var titleField = new TextField
            {
                name = "config-title",
                value = selected.Root["title"]?.Type == JTokenType.String ? selected.Root["title"].ToString() : "",
                isDelayed = true,
                tooltip = "Human-readable title for this stimulus step configuration."
            };
            titleField.textEdition.placeholder = ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject);
            identity.Add(titleField);
            BindDelayedText(titleField, text => StudioEdit(selected, root => root["title"] = text, false));
            BindViewState(titleField, () => RefreshBoundText(titleField, selected.Root["title"]?.ToString()));

            var notesBtn = IconButton("file", "Edit configuration notes", () =>
            {
                var dialog = OpenModal("Step Notes", "Optional notes saved inside this stimulus JSON file and archived with recordings.");
                dialog.AddToClassList("small-dialog");
                var comments = new TextField
                {
                    name = "config-comments",
                    value = selected.Root["comments"]?.ToString() ?? "",
                    multiline = true,
                    isDelayed = true
                };
                comments.style.minHeight = 120;
                dialog.Add(comments);
                BindDelayedText(comments, text => StudioEdit(selected, root => root["comments"] = text, false));
                dialog.Add(StudioButton("Done", "next", () => { RequireApplied(); CloseModal(); }, "primary"));
            });
            notesBtn.name = "config-notes";
            identity.Add(notesBtn);

            string relPath = Path.GetRelativePath(RuntimePaths.ConfigRoot, selected.Path).Replace('\\', '/');
            var scenePill = Pill(ExperimentBlocks.HumanSceneName(linkedScene), "accent");
            scenePill.style.marginRight = 8;
            scenePill.tooltip = $"Unity scene: {linkedScene}\nConfig file: {relPath}";
            identity.Add(scenePill);

            var actions = new VisualElement();
            actions.AddToClassList("step-context-actions");
            bar.Add(actions);

            if (uses > 1)
            {
                var sharedPill = Pill($"Shared · {uses} steps", "warm-pill");
                sharedPill.tooltip = "Edits update every step referencing this file. Click Make Independent to fork a copy.";
                actions.Add(sharedPill);

                var forkBtn = StudioButton("Make Independent", "copy", () => ShowVariation(linkedStepIndex ?? ActiveStepIndex), "quiet");
                forkBtn.name = "make-step-independent";
                forkBtn.tooltip = "Create a dedicated copy of this stimulus JSON for the current step.";
                actions.Add(forkBtn);
            }

            AddChoiceCatalogAction(actions);

            if (selected.SchemaId != "optomotor" && selected.SchemaId != "dynamic-choice")
            {
                var previews = StateSwitch(appearancePreviews, enabled =>
                {
                    appearancePreviews = enabled;
                    RebuildPreservingView();
                }, "show-appearance-previews");
                previews.text = "3D Previews";
                previews.tooltip = "Toggle live rendered 3D model and sky previews while editing.";
                actions.Add(previews);
            }

            var presetBtn = EditorPresetButton(selected);
            var presetLbl = presetBtn?.Q<Label>();
            if (presetLbl != null)
            {
                if (presetBtn.name == "add-experiment-preset") presetLbl.text = "Save Preset";
                else if (presetBtn.name == "remove-experiment-preset") presetLbl.text = "Saved";
            }
            actions.Add(presetBtn);

            var jsonBtn = StudioButton("Step JSON", "code", () => { RequireApplied(); jsonMode = true; BuildContent(); }, "quiet");
            jsonBtn.name = "open-json-editor";
            jsonBtn.tooltip = $"Inspect or edit lossless JSON directly ({relPath}).";
            actions.Add(jsonBtn);
        }

        private void BuildUnlinkedStepBanner(VisualElement parent, string linkedScene)
        {
            var banner = new VisualElement { name = "unlinked-step-banner" };
            banner.AddToClassList("unlinked-step-banner");
            parent.Add(banner);

            string cleanName = ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject);
            var msg = new Label($"'{cleanName}' is open as an external file and is not yet in your active sequence.");
            msg.AddToClassList("unlinked-step-banner-text");
            banner.Add(msg);

            ExperimentPreset BuildCurrentPreset()
            {
                string rel = ExperimentPresetLibrary.Reference(RuntimePaths.ConfigRoot, selected.Path);
                return ExperimentBlocks.Read(rel, selected.Path);
            }

            var useSingleBtn = StudioButton("Use as 1-Step Experiment", "play", () =>
            {
                RequireApplied();
                var preset = BuildCurrentPreset();
                Workspace.Sequence.Edit(root =>
                {
                    root["sequences"] = new JArray(ExperimentBlocks.NewBlock(preset, linkedScene));
                });
                activeBlock = 0;
                Workspace.RefreshReferences();
                BuildNavigation();
                BuildContent();
                UpdateStatus($"Set '{cleanName}' as a 1-step experiment.");
            }, "primary");
            useSingleBtn.name = "use-as-single-step-experiment";
            useSingleBtn.tooltip = "Replace the active sequence with a 1-step protocol running this stimulus file.";
            banner.Add(useSingleBtn);

            var appendBtn = StudioButton("Append to Steps", "plus", () =>
            {
                RequireApplied();
                var preset = BuildCurrentPreset();
                Workspace.Sequence.Edit(root =>
                {
                    if (!(root["sequences"] is JArray arr)) { arr = new JArray(); root["sequences"] = arr; }
                    arr.Add(ExperimentBlocks.NewBlock(preset, linkedScene));
                });
                activeBlock = Math.Max(0, BuilderSteps.Count - 1);
                Workspace.RefreshReferences();
                BuildNavigation();
                BuildContent();
                UpdateStatus($"Appended '{cleanName}' as Step {activeBlock + 1:00}.");
            }, "quiet");
            appendBtn.name = "append-unlinked-step";
            appendBtn.tooltip = "Append this stimulus file to the end of your active sequence.";
            banner.Add(appendBtn);
        }

        private void BuildPhaseSchemaBar(VisualElement parent, bool phased)
        {
            if (selected.SchemaId == "dynamic-choice") return;

            var bar = new VisualElement { name = "phase-schema-bar" };
            bar.AddToClassList("phase-schema-bar");
            parent.Add(bar);

            if (!phased)
            {
                bar.Add(Pill("Single-Phase", "muted-pill"));
                var hint = new Label("Optional pre- and post-stimulus baseline or recovery phases.");
                hint.AddToClassList("quiet-hint");
                hint.style.marginTop = 0;
                hint.style.marginBottom = 0;
                hint.style.marginRight = 12;
                hint.style.flexGrow = 1;
                bar.Add(hint);

                var addPhases = StudioButton("Add Phases", "plus", () =>
                {
                    double seconds = BuilderSteps.OfType<JObject>()
                        .Where(s => BlockReference(s) != null && Path.GetFullPath(ExperimentConfigFiles.Resolve(BlockReference(s))) == selected.Path)
                        .Select(s => ExperimentBlocks.Number(s["duration"], 30)).FirstOrDefault();
                    if (seconds <= 0) seconds = ExperimentBlocks.FlatDuration(selected.Root as JObject);
                    StudioEdit(selected, r => ExperimentBlocks.AddPhaseTimeline((JObject)r, seconds));
                }, "quiet");
                addPhases.name = "add-phase-timeline";
                addPhases.tooltip = "Wrap this stimulus in preStimulus / stimulus / postStimulus phases (undoable).";
                bar.Add(addPhases);
                return;
            }

            string[] phaseKeys = { "preStimulus", "stimulus", "postStimulus" };
            string[] phaseLabels = { "Pre-Stimulus", "Stimulus", "Post-Stimulus" };
            for (int i = 0; i < phaseKeys.Length; i++)
            {
                if (i > 0)
                {
                    var arrow = new Label("→") { pickingMode = PickingMode.Ignore };
                    arrow.AddToClassList("phase-arrow");
                    bar.Add(arrow);
                }
                string key = phaseKeys[i];
                string humanName = phaseLabels[i];
                var phaseObj = selected.Root[key] as JObject;
                bool isOn = phaseObj != null && ExperimentBlocks.Flag(phaseObj["enabled"], key == "stimulus");
                string durText = isOn ? ExperimentBlocks.Time(ExperimentBlocks.Number(phaseObj["durationSeconds"], 30)) : "Off";

                var btn = Button($"{(activePhase == key ? "● " : "")}{humanName} · {durText}", () =>
                {
                    activePhase = key;
                    BuildContent();
                }, "phase-node");
                btn.name = "phase-tab-" + key;
                btn.EnableInClassList("is-selected", activePhase == key);
                btn.EnableInClassList("is-off", !isOn);
                btn.tooltip = $"Inspect {humanName} phase settings.";
                bar.Add(btn);

                BindViewState(btn, () =>
                {
                    var cur = selected.Root[key] as JObject;
                    bool en = cur != null && ExperimentBlocks.Flag(cur["enabled"], key == "stimulus");
                    btn.text = $"{(activePhase == key ? "● " : "")}{humanName} · {(en ? ExperimentBlocks.Time(ExperimentBlocks.Number(cur["durationSeconds"], 30)) : "Off")}";
                    btn.EnableInClassList("is-off", !en);
                });
            }

            var spacer = new VisualElement();
            spacer.AddToClassList("phase-schema-spacer");
            bar.Add(spacer);

            if (selected.Root[activePhase] is JObject activeObj)
            {
                var phaseSchema = ConfigSchema.Child(Workspace.Schemas.Get(selected.SchemaId), activePhase);
                var phaseEnable = StateSwitch(
                    ExperimentBlocks.Flag(activeObj["enabled"], activePhase == "stimulus"),
                    v => StudioEdit(selected, r =>
                    {
                        r[activePhase]["enabled"] = v;
                        if (v && r[activePhase]["durationSeconds"] == null)
                            r[activePhase]["durationSeconds"] = phaseSchema["properties"]?["durationSeconds"]?["default"]?.DeepClone() ?? new JRaw("10");
                    }, false),
                    "phase-enabled");
                phaseEnable.text = Pretty(activePhase) + " enabled";
                phaseEnable.style.marginRight = 12;
                bar.Add(phaseEnable);

                bool preserve = new[] { "stimulus", "postStimulus" }
                    .Select(k => selected.Root[k] as JObject)
                    .Where(p => p != null)
                    .All(p => !ExperimentBlocks.Flag(p["resetPositionOnStart"], true) && !ExperimentBlocks.Flag(p["resetRotationOnStart"], true));
                var keepPose = StateSwitch(preserve, on => StudioEdit(selected, r =>
                {
                    foreach (string ph in new[] { "stimulus", "postStimulus" })
                        if (r[ph] is JObject item)
                        {
                            item["resetPositionOnStart"] = !on;
                            item["resetRotationOnStart"] = !on;
                        }
                }, false), "phase-keep-pose");
                keepPose.text = "Keep pose across phases";
                keepPose.tooltip = "Carry animal position and heading seamlessly into stimulus and post-stimulus.";
                bar.Add(keepPose);
            }
        }

        private void BuildStepTimingCardIfApplicable(VisualElement parent, JObject payload, JObject schema, string[] prefix, bool phased, int? linkedStepIdx)
        {
            bool hasPayloadDuration = payload["durationSeconds"] != null || (phased && schema["properties"]?["durationSeconds"] != null);
            if (!hasPayloadDuration && !linkedStepIdx.HasValue) return;

            var card = PersistentSchemaCard(
                parent,
                "step-timing",
                phased ? Pretty(activePhase) + " Timing" : "Step Timing",
                phased ? activePhase + ".durationSeconds" : "durationSeconds",
                defaultExpanded: true,
                icon: "sequence",
                wide: true,
                name: "schema-card-timing");

            if (hasPayloadDuration)
            {
                string[] durPath = prefix.Concat(new[] { "durationSeconds" }).ToArray();
                var durSchema = ConfigSchema.Child(schema, "durationSeconds");
                JToken shownDur = ConfigSchema.EffectiveValue(ConfigDocument.At(selected.Root, durPath), durSchema) ?? new JRaw("30");
                var durCtrl = NumericInput(shownDur, durSchema, "durationSeconds", "s",
                    v => StudioEdit(selected, r => AssignAt(r, durPath, v), false), 88f);
                card.Body.Add(WorkbenchComponents.FormRow(
                    phased ? "Phase duration" : "Stimulus duration",
                    durCtrl,
                    null,
                    durPath,
                    durSchema,
                    isLast: !linkedStepIdx.HasValue || phased));
            }

            if (!phased && linkedStepIdx.HasValue && Block(linkedStepIdx.Value) is JObject seqStep)
            {
                int idx = linkedStepIdx.Value;
                var seqItemSchema = (JObject)Workspace.Schemas.Get("sequence")?["properties"]?["sequences"]?["items"] ?? new JObject();
                var durSchema = ConfigSchema.Child(seqItemSchema, "duration");
                string[] seqDurPath = { "sequences", idx.ToString(CultureInfo.InvariantCulture), "duration" };
                JToken curSeqDur = ConfigSchema.EffectiveValue(seqStep["duration"], durSchema) ?? new JRaw("30");
                var seqDurCtrl = NumericInput(curSeqDur, durSchema, "sequence-duration", "s",
                    v => StudioEdit(Workspace.Sequence, r => AssignAt(r, seqDurPath, v), false), 88f);
                card.Body.Add(WorkbenchComponents.FormRow(
                    $"Step {(idx + 1):00} duration",
                    seqDurCtrl,
                    hasPayloadDuration ? "Fallback when stimulus omits duration" : null,
                    seqDurPath,
                    durSchema,
                    isLast: true));
            }

            BindViewState(card.Root, () =>
            {
                var curPayload = prefix.Length == 0 ? ExperimentBlocks.Payload((JObject)selected.Root) : ConfigDocument.At(selected.Root, prefix) as JObject;
                double sec = curPayload?["durationSeconds"] != null
                    ? ExperimentBlocks.Number(curPayload["durationSeconds"], 30)
                    : linkedStepIdx.HasValue && Block(linkedStepIdx.Value) is JObject st
                        ? ExperimentBlocks.Number(st["duration"], 30)
                        : 30;
                card.SetSummary(ExperimentBlocks.Time(sec));
            });
        }

        private void BuildPopulationAndSwarmCards(VisualElement parent, JObject payload, JObject schema, string[] prefix)
        {
            string popMode = (string)payload["populationMode"] ?? (selected.SchemaId == "swarm" ? "Swarm" : "Mirror");
            bool isKannadiSchema = selected.SchemaId == "kannadi";
            bool isMixed = isKannadiSchema && string.Equals(popMode, "Mixed", StringComparison.OrdinalIgnoreCase);
            bool isSwarm = selected.SchemaId == "swarm" || (isKannadiSchema && string.Equals(popMode, "Swarm", StringComparison.OrdinalIgnoreCase));
            bool isMirror = !isSwarm && !isMixed;

            bool nestedSwarm = isSwarm && payload["swarm"] is JObject;
            JObject swarmOwner = nestedSwarm ? (JObject)payload["swarm"] : payload;
            JObject swarmSchema = nestedSwarm ? ConfigSchema.Child(schema, "swarm") : schema;
            string[] swarmPrefix = nestedSwarm ? prefix.Concat(new[] { "swarm" }).ToArray() : prefix;

            bool? swarmEnabledFlag = null;
            Action<bool> toggleSwarmEnabled = null;
            if (nestedSwarm && (swarmSchema["properties"]?["enabled"] != null || swarmOwner["enabled"] != null))
            {
                swarmEnabledFlag = ExperimentBlocks.Flag(swarmOwner["enabled"], true);
                toggleSwarmEnabled = next => StudioEdit(selected, r => AssignAt(r, swarmPrefix.Concat(new[] { "enabled" }).ToArray(), new JValue(next)), false);
            }

            var popCard = PersistentSchemaCard(
                parent,
                "population-spawn",
                isMirror ? "Social Mirror & Replicas" : isMixed ? "Swarm & Tracked Peers" : "Swarm & Population",
                nestedSwarm ? "swarm" : isKannadiSchema ? "populationMode" : "swarm",
                defaultExpanded: true,
                icon: "swarm",
                isEnabled: swarmEnabledFlag,
                onToggleEnabled: toggleSwarmEnabled,
                wide: true,
                name: "schema-card-population");

            if (isKannadiSchema)
            {
                string[] modeValues = { "Mirror", "Swarm", "Mixed" };
                string[] modeLabels = { "Mirror (Kannadi)", "Generated Swarm", "Mixed" };
                int curModeIdx = Math.Max(0, Array.FindIndex(modeValues, m => string.Equals(m, popMode, StringComparison.OrdinalIgnoreCase)));
                string[] modePath = prefix.Concat(new[] { "populationMode" }).ToArray();
                var seg = WorkbenchComponents.SegmentedControl(modeLabels, curModeIdx, idx =>
                    StudioEdit(selected, r => AssignAt(r, modePath, new JValue(modeValues[idx])), true),
                    "population-mode-segment");
                popCard.Body.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "Population mode",
                    seg,
                    null,
                    modePath,
                    ConfigSchema.Child(schema, "populationMode"))));
            }

            if (isMirror || isMixed)
            {
                BuildMirrorSpawnRows(popCard.Body, payload, schema, prefix, isMixed);
            }

            if (isSwarm || isMixed)
            {
                BuildSwarmPopulationRows(popCard.Body, swarmOwner, swarmSchema, swarmPrefix);
            }

            BindViewState(popCard.Root, () =>
            {
                var curP = prefix.Length == 0 ? ExperimentBlocks.Payload((JObject)selected.Root) : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;
                string modeNow = (string)curP["populationMode"] ?? (selected.SchemaId == "swarm" ? "Swarm" : "Mirror");
                if (string.Equals(modeNow, "Mirror", StringComparison.OrdinalIgnoreCase) && selected.SchemaId == "kannadi")
                {
                    int rings = (int)ExperimentBlocks.Number(curP["numberOfRings"], 0);
                    popCard.SetSummary($"Mirror · {(rings < 0 ? "Replicas off" : rings + " hex rings")}");
                }
                else
                {
                    var sw = curP["swarm"] as JObject ?? curP;
                    if (nestedSwarm)
                        popCard.SetEnabledState(ExperimentBlocks.Flag(sw["enabled"], true));
                    string cntKey = AgentCountKey(sw);
                    int cnt = (sw["agentGroups"] is JArray gr && gr.Count > 0)
                        ? gr.OfType<JObject>().Sum(g => (int)ExperimentBlocks.Number(g["count"], 128))
                        : (int)ExperimentBlocks.Number(sw[cntKey], 256);
                    string dim = (string)sw["dimension"] ?? "2D";
                    popCard.SetSummary($"{modeNow} · {cnt} agents · {dim}");
                }
            });

            // Agent Visuals & 3D Preview Card
            BuildPopulationAppearance(parent, payload, schema, prefix);

            // Arena Boundaries & Camera Clipping Card
            JObject boundOwner = (isSwarm && nestedSwarm) ? swarmOwner : payload;
            JObject boundSchema = (isSwarm && nestedSwarm) ? swarmSchema : schema;
            string[] boundPrefix = (isSwarm && nestedSwarm) ? swarmPrefix : prefix;
            string[] boundKeys = { "periodicBoundary", "seamlessPeriodicView", "boundaryLengthX", "boundaryLengthZ", "followAnimalPosition", "wrapY", "boundaryHeight", "volumeHalfExtentMetres", "nearClipMetres", "farClipMetres" };
            var availableBoundKeys = boundKeys.Where(k => boundOwner[k] != null || boundSchema["properties"]?[k] != null).ToList();
            if (availableBoundKeys.Count > 0)
            {
                var boundCard = PersistentSchemaCard(
                    parent,
                    "arena-boundaries",
                    "Arena Boundaries",
                    "periodicBoundary",
                    defaultExpanded: false,
                    icon: "navigation",
                    wide: true,
                    name: "schema-card-boundaries");

                for (int i = 0; i < availableBoundKeys.Count; i++)
                {
                    string key = availableBoundKeys[i];
                    boundCard.Body.Add(BuildCleanSchemaPropertyRow(selected, boundPrefix.Concat(new[] { key }).ToArray(),
                        ConfigSchema.Child(boundSchema, key), boundOwner, boundSchema, i == availableBoundKeys.Count - 1));
                }

                BindViewState(boundCard.Root, () =>
                {
                    var cur = ConfigDocument.At(selected.Root, boundPrefix) as JObject ?? boundOwner;
                    double bx = ExperimentBlocks.Number(cur["boundaryLengthX"], 200);
                    double bz = ExperimentBlocks.Number(cur["boundaryLengthZ"], 200);
                    bool per = ExperimentBlocks.Flag(cur["periodicBoundary"], true);
                    boundCard.SetSummary($"{(per ? "Periodic" : "Open")} {bx:0.#} × {bz:0.#}");
                });
            }
        }

        private void BuildMirrorSpawnRows(VisualElement container, JObject payload, JObject schema, string[] prefix, bool isMixed)
        {
            string[] mirrorPath = prefix.Concat(new[] { "mirrorSpawn" }).ToArray();
            var mirrorSchema = ConfigSchema.Child(schema, "mirrorSpawn");
            if (mirrorSchema["properties"] is JObject || payload["mirrorSpawn"] != null)
            {
                bool hasMirrorLayout = payload["mirrorSpawn"] is JObject;
                var layoutSwitch = StateSwitch(hasMirrorLayout, on => StudioEdit(selected, r =>
                {
                    AssignAt(r, mirrorPath, on ? ConfigSchema.NewValue(mirrorSchema) : JValue.CreateNull());
                }, true), "flag-mirrorSpawn-active");
                layoutSwitch.text = hasMirrorLayout ? "Grid / Random area" : "Authored poses";
                container.Add(WorkbenchComponents.FormRow(
                    "Tracked start layout",
                    layoutSwitch,
                    null,
                    mirrorPath,
                    mirrorSchema));

                if (payload["mirrorSpawn"] is JObject mirrorObj)
                {
                    foreach (string sub in new[] { "layout", "width", "depth" })
                    {
                        if (mirrorObj[sub] != null || mirrorSchema["properties"]?[sub] != null)
                            container.Add(BuildCleanSchemaPropertyRow(selected, mirrorPath.Concat(new[] { sub }).ToArray(),
                                ConfigSchema.Child(mirrorSchema, sub), mirrorObj, mirrorSchema));
                    }
                }
            }

            string[] mirrorKeys = isMixed
                ? new[] { "avatarCopyOffsets", "hideInactiveAnimals", "hideStationaryAnimals" }
                : new[] { "numberOfRings", "hexRadius", "hideInactiveAnimals", "hideStationaryAnimals" };
            foreach (string key in mirrorKeys)
            {
                if (payload[key] != null || schema["properties"]?[key] != null)
                    container.Add(BuildCleanSchemaPropertyRow(selected, prefix.Concat(new[] { key }).ToArray(),
                        ConfigSchema.Child(schema, key), payload, schema));
            }
        }

        private void BuildSwarmPopulationRows(VisualElement container, JObject population, JObject populationSchema, string[] populationPath)
        {
            if (populationSchema["properties"]?["dimension"] != null || population["dimension"] != null)
            {
                string[] dimOpts = { "2D", "3D" };
                string curDim = (string)ConfigSchema.EffectiveValue(population["dimension"], ConfigSchema.Child(populationSchema, "dimension")) ?? "2D";
                int dimIdx = string.Equals(curDim, "3D", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
                string[] dimPath = populationPath.Concat(new[] { "dimension" }).ToArray();
                var dimSeg = WorkbenchComponents.SegmentedControl(new[] { "2D Planar", "3D Volume" }, dimIdx, idx =>
                    StudioEdit(selected, r => AssignAt(r, dimPath, new JValue(dimOpts[idx])), true), "swarm-dimension-segment");
                container.Add(AllowControlWrap(WorkbenchComponents.FormRow("Swarm dimension", dimSeg,
                    null,
                    dimPath, ConfigSchema.Child(populationSchema, "dimension"))));
            }

            bool hasGroups = population["agentGroups"] is JArray gr && gr.Count > 0;
            if (!hasGroups)
            {
                string cntKey = AgentCountKey(population);
                if (populationSchema["properties"]?[cntKey] != null || population[cntKey] != null)
                    container.Add(BuildCleanSchemaPropertyRow(selected, populationPath.Concat(new[] { cntKey }).ToArray(),
                        ConfigSchema.Child(populationSchema, cntKey), population, populationSchema));
            }

            foreach (string key in new[] { "spawnType", "spawnRelativeToAnimal", "spawnAreaSize", "spawnVolumeSize", "spawnCenter" })
            {
                if (population[key] != null || populationSchema["properties"]?[key] != null)
                {
                    if (key == "spawnVolumeSize" && string.Equals((string)population["dimension"] ?? "2D", "2D", StringComparison.OrdinalIgnoreCase) && population["spawnVolumeSize"] == null)
                        continue;
                    container.Add(BuildCleanSchemaPropertyRow(selected, populationPath.Concat(new[] { key }).ToArray(),
                        ConfigSchema.Child(populationSchema, key), population, populationSchema));
                }
            }

            // Heading & Speed rows
            string spdKey = AgentSpeedKey(population);
            string stdKey = HasValue(population, "agentSpeedStdDev") ? "agentSpeedStdDev" : "locustSpeedStdDev";
            bool is3D = string.Equals((string)population["dimension"], "3D", StringComparison.OrdinalIgnoreCase);
            var kinematicKeys = new List<string> { "mu", "kappa", spdKey, stdKey };
            if (is3D) kinematicKeys.AddRange(new[] { "muElevation", "kappaElevation", "directionDistribution" });
            foreach (string key in kinematicKeys.Distinct())
            {
                if (population[key] != null || populationSchema["properties"]?[key] != null)
                    container.Add(BuildCleanSchemaPropertyRow(selected, populationPath.Concat(new[] { key }).ToArray(),
                        ConfigSchema.Child(populationSchema, key), population, populationSchema));
            }

            // Sub-population groups (agentGroups[])
            if (populationSchema["properties"]?["agentGroups"] != null || population["agentGroups"] is JArray)
            {
                var groupsWrap = new VisualElement();
                BuildSwarmGroups(groupsWrap, selected, populationPath.Concat(new[] { "agentGroups" }).ToArray(),
                    ConfigSchema.Child(populationSchema, "agentGroups"));
                container.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "Sub-population groups",
                    groupsWrap,
                    null,
                    populationPath.Concat(new[] { "agentGroups" }).ToArray(),
                    ConfigSchema.Child(populationSchema, "agentGroups"))));
            }

            // Optional Recorded Trajectory CSV Playback
            if (populationSchema["properties"]?["trajectoryFile"] != null || population["trajectoryFile"] != null || population["playback"] is JObject)
            {
                bool hasCsv = !string.IsNullOrWhiteSpace((string)population["trajectoryFile"]);
                var csvDisc = WorkbenchComponents.AdvancedDisclosure(
                    hasCsv ? $"Recorded Trajectory CSV ({Path.GetFileName((string)population["trajectoryFile"])})" : "Recorded Trajectory Playback (CSV)",
                    hasCsv,
                    name: "swarm-trajectory-disclosure");
                foreach (string key in new[] { "trajectoryFile", "worldUnitsPerMetre", "dataUnitsPerMetre" })
                {
                    if (population[key] != null || populationSchema["properties"]?[key] != null)
                        csvDisc.Add(BuildCleanSchemaPropertyRow(selected, populationPath.Concat(new[] { key }).ToArray(),
                            ConfigSchema.Child(populationSchema, key), population, populationSchema));
                }
                if (population["playback"] is JObject pbObj || populationSchema["properties"]?["playback"] is JObject)
                {
                    var pbSchema = ConfigSchema.Child(populationSchema, "playback");
                    string[] pbPath = populationPath.Concat(new[] { "playback" }).ToArray();
                    var pbSource = population["playback"] as JObject ?? new JObject();
                    foreach (string pbKey in new[] { "speed", "loop", "periodicBoundary", "continueAfterTrack", "preRollSeconds", "despawnDistanceMetres", "yawOffsetDegrees", "centerOnAnimal" })
                    {
                        if (pbSource[pbKey] != null || pbSchema["properties"]?[pbKey] != null)
                            csvDisc.Add(BuildCleanSchemaPropertyRow(selected, pbPath.Concat(new[] { pbKey }).ToArray(),
                                ConfigSchema.Child(pbSchema, pbKey), pbSource, pbSchema));
                    }
                }
                container.Add(csvDisc);
            }
        }

        private void BuildSkyAndCelestialCard(VisualElement parent, JObject payload, JObject schema, string[] prefix)
        {
            int ResolveSkyMode(JObject cur) =>
                cur?["uniformSkyColor"] is JObject ? 1 :
                !string.IsNullOrWhiteSpace((string)cur?["skyboxPath"]) ? 2 :
                ExperimentBlocks.Flag(cur?["nightSky"]?["enabled"]) ? 3 : 0;

            selectedSkyMode = ResolveSkyMode(payload);

            var card = PersistentSchemaCard(
                parent,
                "sky-celestial",
                "Sky & Celestial",
                "nightSky · skyboxPath",
                defaultExpanded: selectedSkyMode != 0,
                icon: "sky",
                wide: true,
                name: "appearance-sky");

            BuildSkyChoices(card.Body, payload, schema, prefix);

            var modeBody = new VisualElement { name = "sky-active-mode-rows" };
            card.Body.Add(modeBody);

            if (selectedSkyMode == 0)
            {
                var note = new Label("Using the Unity scene's authored skybox and horizon.");
                note.AddToClassList("quiet-hint");
                modeBody.Add(note);
            }
            else if (selectedSkyMode == 1)
            {
                string[] colPath = prefix.Concat(new[] { "uniformSkyColor" }).ToArray();
                var colObj = payload["uniformSkyColor"] as JObject ?? new JObject { ["r"] = 0.12, ["g"] = 0.12, ["b"] = 0.12, ["a"] = 1 };
                modeBody.Add(WorkbenchComponents.FormRow(
                    "Sky color",
                    ColorControl(selected, colPath, colObj),
                    null,
                    colPath,
                    ConfigSchema.Child(schema, "uniformSkyColor"),
                    isLast: true));
            }
            else if (selectedSkyMode == 2)
            {
                string[] pathParts = prefix.Concat(new[] { "skyboxPath" }).ToArray();
                var panoRow = Row();
                panoRow.style.flexWrap = Wrap.Wrap;
                var pathInput = new TextField
                {
                    name = "skybox-panorama-input",
                    value = (string)payload["skyboxPath"] ?? "",
                    isDelayed = true
                };
                pathInput.style.width = 220;
                BindDelayedText(pathInput, entered => StudioEdit(selected, r => AssignAt(r, pathParts, new JValue(entered.Trim())), false));
                BindViewState(pathInput, () => RefreshBoundText(pathInput, ConfigDocument.At(selected.Root, pathParts)?.ToString() ?? ""));
                panoRow.Add(pathInput);
                panoRow.Add(StudioButton("Browse…", "file", () => OpenPanoramaPickerModal(prefix), "quiet"));

                modeBody.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "360° Panorama",
                    panoRow,
                    null,
                    pathParts,
                    ConfigSchema.Child(schema, "skyboxPath"))));

                string[] rotParts = prefix.Concat(new[] { "panoramaRotationDegrees" }).ToArray();
                var rotSchema = ConfigSchema.Child(schema, "panoramaRotationDegrees");
                JToken rotShown = ConfigSchema.EffectiveValue(payload["panoramaRotationDegrees"], rotSchema) ?? new JRaw("0");
                modeBody.Add(WorkbenchComponents.FormRow(
                    "North azimuth",
                    NumericInput(rotShown, rotSchema, "panoramaRotationDegrees", "°",
                        v => StudioEdit(selected, r => AssignAt(r, rotParts, v), false)),
                    "0° = +Z North, +clockwise",
                    rotParts,
                    rotSchema,
                    isLast: true));
            }
            else if (selectedSkyMode == 3)
            {
                BuildMilkyWayFormRows(modeBody, payload, schema, prefix);
            }

            BindViewState(card.Root, () =>
            {
                var cur = prefix.Length == 0 ? ExperimentBlocks.Payload((JObject)selected.Root) : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;
                int m = ResolveSkyMode(cur);
                if (m == 0) card.SetSummary("Scene default sky");
                else if (m == 1)
                {
                    var c = cur["uniformSkyColor"] as JObject;
                    Color col = c != null ? new Color((float)ExperimentBlocks.Number(c["r"], 0.12), (float)ExperimentBlocks.Number(c["g"], 0.12), (float)ExperimentBlocks.Number(c["b"], 0.12)) : new Color(0.12f, 0.12f, 0.12f);
                    card.SetSummary("Solid #" + ColorUtility.ToHtmlStringRGB(col));
                }
                else if (m == 2)
                {
                    string p = (string)cur["skyboxPath"] ?? "";
                    card.SetSummary("Panorama · " + (string.IsNullOrEmpty(p) ? "unset" : Path.GetFileName(p)));
                }
                else
                {
                    var ns = cur["nightSky"] as JObject;
                    double lat = ExperimentBlocks.Number(ns?["latitude"], 47.69);
                    double lon = ExperimentBlocks.Number(ns?["longitude"], 9.19);
                    string lt = (string)ns?["localTime"];
                    string timeCap = string.IsNullOrWhiteSpace(lt) || string.Equals(lt, "now", StringComparison.OrdinalIgnoreCase) ? "Live clock" : lt;
                    card.SetSummary($"Milky Way · {lat:0.##}°, {lon:0.##}° · {timeCap}");
                }
            });
        }

        private void BuildMilkyWayFormRows(VisualElement container, JObject payload, JObject schema, string[] prefix)
        {
            string[] skyParts = prefix.Concat(new[] { "nightSky" }).ToArray();
            var skySchema = ConfigSchema.Child(schema, "nightSky");
            var skyObj = payload["nightSky"] as JObject ?? (ConfigSchema.NewValue(skySchema) as JObject ?? new JObject());

            // Row 1: Field station preset
            var presetHolder = new VisualElement();
            BuildNightSkyLocationPresets(presetHolder, selected, skyParts);
            var presetPicker = presetHolder.Q<DropdownField>("night-sky-site-preset");
            if (presetPicker != null)
            {
                presetPicker.label = "";
                presetPicker.style.width = 436;
                presetPicker.style.maxWidth = Length.Percent(100);
                container.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "Field station",
                    presetPicker,
                    null,
                    skyParts)));
            }

            // Row 2: Paired Latitude & Longitude
            string[] latParts = skyParts.Concat(new[] { "latitude" }).ToArray();
            string[] lonParts = skyParts.Concat(new[] { "longitude" }).ToArray();
            var latSchema = ConfigSchema.Child(skySchema, "latitude");
            var lonSchema = ConfigSchema.Child(skySchema, "longitude");
            var latCtrl = NumericInput(ConfigSchema.EffectiveValue(skyObj["latitude"], latSchema) ?? new JRaw("47.6896"), latSchema, "latitude", "°N",
                v => StudioEdit(selected, r => AssignAt(r, latParts, v), false), 98f);
            var lonCtrl = NumericInput(ConfigSchema.EffectiveValue(skyObj["longitude"], lonSchema) ?? new JRaw("9.1881"), lonSchema, "longitude", "°E",
                v => StudioEdit(selected, r => AssignAt(r, lonParts, v), false), 98f);
            container.Add(WorkbenchComponents.FormPairRow("Latitude", latCtrl, "Longitude", lonCtrl));

            // Row 3: Observation time mode [Live System Clock | Fixed Date & Time]
            string curLocalTime = (string)skyObj["localTime"];
            bool isLiveClock = string.IsNullOrWhiteSpace(curLocalTime) || string.Equals(curLocalTime, "now", StringComparison.OrdinalIgnoreCase);
            var timeModeSeg = WorkbenchComponents.SegmentedControl(
                new[] { "Live System Clock", "Fixed Date & Time" },
                isLiveClock ? 0 : 1,
                idx => StudioEdit(selected, r =>
                {
                    AssignAt(r, skyParts.Concat(new[] { "localTime" }).ToArray(), new JValue(idx == 0 ? "now" : "22:00:00"));
                }, true),
                "night-sky-time-mode");
            container.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                "Observation time",
                timeModeSeg,
                null,
                skyParts.Concat(new[] { "localTime" }).ToArray(),
                ConfigSchema.Child(skySchema, "localTime"))));

            if (!isLiveClock)
            {
                string[] dateParts = skyParts.Concat(new[] { "date" }).ToArray();
                string[] timeParts = skyParts.Concat(new[] { "localTime" }).ToArray();
                var dateCtrl = BoundOptionalText(
                    selected,
                    dateParts,
                    "Today (YYYY-MM-DD)",
                    entered => StudioEdit(selected, r => AssignAt(r, dateParts, new JValue(entered.Trim())), false),
                    () => StudioEdit(selected, r =>
                    {
                        if (ConfigDocument.At(r, skyParts) is JObject ns) ns.Remove("date");
                    }, false),
                    "night-sky-date",
                    ConfigParameterHelp.Description("date", dateParts, ConfigSchema.Child(skySchema, "date")),
                    136f);

                var timeInput = new TextField
                {
                    name = "night-sky-local-time",
                    value = curLocalTime ?? "22:00:00",
                    isDelayed = true
                };
                timeInput.style.width = 112;
                BindDelayedText(timeInput, entered => StudioEdit(selected, r => AssignAt(r, timeParts, new JValue(string.IsNullOrWhiteSpace(entered) ? "22:00:00" : entered.Trim())), false));
                BindViewState(timeInput, () => RefreshBoundText(timeInput, ConfigDocument.At(selected.Root, timeParts)?.ToString() ?? "22:00:00"));

                container.Add(WorkbenchComponents.FormPairRow("Date", dateCtrl, "Local time", timeInput));
                container.Add(BuildUnifiedTimeZoneRow(skyParts, skyObj, skySchema));
            }

            // Row 4: Starlight exposure & North alignment
            string[] expParts = skyParts.Concat(new[] { "exposure" }).ToArray();
            string[] yawParts = skyParts.Concat(new[] { "northYawDegrees" }).ToArray();
            var expSchema = ConfigSchema.Child(skySchema, "exposure");
            var yawSchema = ConfigSchema.Child(skySchema, "northYawDegrees");
            double expStep = (double?)expSchema["x-ui"]?["slider"]?["step"] ?? 0.1;
            var expCtrl = SliderNumericInput(ConfigSchema.EffectiveValue(skyObj["exposure"], expSchema) ?? new JRaw("1"), expSchema, "exposure", 0.1, 5.0, expStep, "×",
                v => StudioEdit(selected, r => AssignAt(r, expParts, v), false), 68f);
            var yawCtrl = NumericInput(ConfigSchema.EffectiveValue(skyObj["northYawDegrees"], yawSchema) ?? new JRaw("0"), yawSchema, "northYawDegrees", "°",
                v => StudioEdit(selected, r => AssignAt(r, yawParts, v), false), 74f);
            container.Add(WorkbenchComponents.FormPairRow("Starlight exposure", expCtrl, "North yaw", yawCtrl));

            // Row 5: Progressive Advanced Celestial Options
            var advSky = WorkbenchComponents.AdvancedDisclosure("Horizon mask, faint-star cutoff & sky refresh", false, name: "night-sky-advanced");
            string[] advKeys = { "maskBelowHorizon", "horizonMaskDegrees", "faintDetailCutoff", "advanceWithRealTime", "updateIntervalMinutes", "roundToInterval", "imageWidth", "skyEulerOffset" };
            for (int i = 0; i < advKeys.Length; i++)
            {
                string k = advKeys[i];
                if (skyObj[k] != null || skySchema["properties"]?[k] != null)
                    advSky.Add(BuildCleanSchemaPropertyRow(selected, skyParts.Concat(new[] { k }).ToArray(),
                        ConfigSchema.Child(skySchema, k), skyObj, skySchema, i == advKeys.Length - 1));
            }
            container.Add(advSky);
        }

        private VisualElement BuildUnifiedTimeZoneRow(string[] skyParts, JObject skyObj, JObject skySchema)
        {
            var namedZones = new (string id, string label)[]
            {
                ("Europe/Berlin", "Europe/Berlin (CET/CEST · auto DST)"),
                ("Europe/Zurich", "Europe/Zurich (Alps · auto DST)"),
                ("Europe/Stockholm", "Europe/Stockholm (Lund · auto DST)"),
                ("Australia/Sydney", "Australia/Sydney (AEST/AEDT · auto DST)"),
                ("UTC", "UTC (Coordinated Universal Time)")
            };
            var fixedOffsets = new double[] { -12, -11, -10, -9, -8, -7, -6, -5, -4, -3, -2, -1, 0, 1, 2, 3, 4, 5, 5.5, 5.75, 6, 7, 8, 9, 9.5, 10, 10.5, 11, 12, 13, 14 }
                .ToList();

            double? CurrentOffsetHours(JObject ns)
            {
                if (ns == null) return null;
                if (ns["utcOffsetHours"] != null && ns["utcOffsetHours"].Type != JTokenType.Null)
                    return ExperimentBlocks.Number(ns["utcOffsetHours"]);
                if (ns["utcOffsetMinutes"] != null && ns["utcOffsetMinutes"].Type != JTokenType.Null)
                    return ExperimentBlocks.Number(ns["utcOffsetMinutes"]) / 60.0;
                return null;
            }

            string FormatOffset(double hrs) =>
                "UTC" + (hrs >= 0 ? "+" : "−") + TimeSpan.FromHours(Math.Abs(hrs)).ToString(@"hh\:mm", CultureInfo.InvariantCulture) + " (fixed offset)";

            double? curHrs = CurrentOffsetHours(skyObj);
            if (curHrs.HasValue && !fixedOffsets.Any(v => Math.Abs(v - curHrs.Value) < 1e-4))
            {
                fixedOffsets.Add(curHrs.Value);
                fixedOffsets.Sort();
            }

            var labels = new List<string>();
            var tokens = new List<(bool isZone, string zoneId, double offsetHrs)>();
            foreach (var z in namedZones)
            {
                labels.Add(z.label);
                tokens.Add((true, z.id, 0));
            }
            string curZone = (string)skyObj["timeZoneId"];
            if (!string.IsNullOrWhiteSpace(curZone) && !namedZones.Any(z => string.Equals(z.id, curZone, StringComparison.OrdinalIgnoreCase)))
            {
                labels.Add(curZone + " (named zone)");
                tokens.Add((true, curZone, 0));
            }
            foreach (double off in fixedOffsets)
            {
                labels.Add(FormatOffset(off));
                tokens.Add((false, null, off));
            }

            int ResolveChoiceIndex(JObject ns)
            {
                double? h = CurrentOffsetHours(ns);
                if (h.HasValue)
                {
                    int fIdx = tokens.FindIndex(t => !t.isZone && Math.Abs(t.offsetHrs - h.Value) < 1e-4);
                    if (fIdx >= 0) return fIdx;
                }
                string zId = (string)ns?["timeZoneId"];
                if (!string.IsNullOrWhiteSpace(zId))
                {
                    int zIdx = tokens.FindIndex(t => t.isZone && string.Equals(t.zoneId, zId, StringComparison.OrdinalIgnoreCase));
                    if (zIdx >= 0) return zIdx;
                }
                return 0; // Europe/Berlin fallback
            }

            var dropdown = new DropdownField(labels, ResolveChoiceIndex(skyObj))
            {
                name = "night-sky-unified-timezone",
                tooltip = "Choose a named IANA time zone (with seasonal DST) or a fixed UTC offset. Replaces separate timeZoneId / utcOffsetHours / utcOffsetMinutes fields."
            };
            dropdown.style.width = 276;
            dropdown.RegisterValueChangedCallback(evt => Guard(() =>
            {
                RequireApplied();
                int idx = labels.IndexOf(evt.newValue);
                if (idx < 0) return;
                var chosen = tokens[idx];
                StudioEdit(selected, r =>
                {
                    if (!(ConfigDocument.At(r, skyParts) is JObject ns))
                    {
                        ns = new JObject();
                        AssignAt(r, skyParts, ns);
                    }
                    ns.Remove("utcOffsetMinutes");
                    if (chosen.isZone)
                    {
                        ns["timeZoneId"] = chosen.zoneId;
                        ns.Remove("utcOffsetHours");
                    }
                    else
                    {
                        ns["utcOffsetHours"] = new JRaw(Math.Round(chosen.offsetHrs, 4).ToString("0.####", CultureInfo.InvariantCulture));
                        ns.Remove("timeZoneId");
                    }
                }, false);
            }));
            BindViewState(dropdown, () =>
            {
                int idx = ResolveChoiceIndex(ConfigDocument.At(selected.Root, skyParts) as JObject);
                if (idx >= 0 && idx < labels.Count)
                    dropdown.SetValueWithoutNotify(labels[idx]);
            });

            return AllowControlWrap(WorkbenchComponents.FormRow(
                "Time zone",
                dropdown,
                null,
                skyParts.Concat(new[] { "utcOffsetHours" }).ToArray(),
                ConfigSchema.Child(skySchema, "utcOffsetHours")));
        }

        private void BuildSkyChoices(VisualElement target, JObject payload, JObject schema, string[] prefix)
        {
            var tileCaptions = new[] { "Scene Default", "Solid Color", "360° Panorama", "Milky Way Sky" };
            var tileSubtitles = new[] { "Authored skybox", "Uniform RGB", "Equirectangular", "Lat / Lon & UTC" };
            int mode = payload["uniformSkyColor"] is JObject ? 1
                : !string.IsNullOrWhiteSpace((string)payload["skyboxPath"]) ? 2
                : ExperimentBlocks.Flag(payload["nightSky"]?["enabled"]) ? 3 : 0;
            selectedSkyMode = mode;

            var tileRow = Row("sky-mode-grid");
            target.Add(tileRow);

            void ApplySkyMode(int next, string panoramaPath)
            {
                selectedSkyMode = next;
                StudioEdit(selected, r =>
                {
                    var owner = prefix.Length == 0 ? (JObject)r : (JObject)ConfigDocument.At(r, prefix);
                    owner["uniformSkyColor"] = next == 1
                        ? (owner["uniformSkyColor"] is JObject old ? old.DeepClone() : new JObject { ["r"] = 0.12, ["g"] = 0.12, ["b"] = 0.12, ["a"] = 1 })
                        : JValue.CreateNull();
                    owner["skyboxPath"] = next == 2 ? panoramaPath : "";
                    var sky = owner["nightSky"] as JObject;
                    if (next == 3 && sky == null)
                    {
                        sky = ConfigSchema.NewValue(ConfigSchema.Child(schema, "nightSky")) as JObject ?? new JObject();
                        owner["nightSky"] = sky;
                    }
                    if (sky != null) sky["enabled"] = next == 3;
                }, true);
            }

            for (int t = 0; t < 4; t++)
            {
                int tileMode = t;
                var tile = Button("", () =>
                {
                    RequireApplied();
                    if (tileMode == 2)
                    {
                        string existingPath = (string)payload["skyboxPath"];
                        if (!string.IsNullOrWhiteSpace(existingPath)) ApplySkyMode(2, existingPath);
                        else OpenPanoramaPickerModal(prefix);
                    }
                    else
                    {
                        ApplySkyMode(tileMode, null);
                    }
                }, "sky-mode-tile");
                tile.name = "sky-tile-" + tileMode;
                tile.tooltip = tileCaptions[tileMode] + " — " + tileSubtitles[tileMode];
                var cap = new Label(tileCaptions[tileMode]) { pickingMode = PickingMode.Ignore };
                cap.AddToClassList("sky-mode-tile-title");
                tile.Add(cap);
                var sub = new Label(tileSubtitles[tileMode]) { pickingMode = PickingMode.Ignore };
                sub.AddToClassList("sky-mode-tile-sub");
                tile.Add(sub);
                tile.EnableInClassList("is-selected", selectedSkyMode == tileMode);
                BindViewState(tile, () => tile.EnableInClassList("is-selected", selectedSkyMode == tileMode));
                tileRow.Add(tile);
            }
        }

        private void OpenPanoramaPickerModal(string[] prefix)
        {
            var dialog = OpenModal("Choose 360° Panorama", "Select a 2:1 equirectangular PNG or JPEG image. MATREX archives the image with the run.");
            dialog.AddToClassList("small-dialog");
            var curOwner = prefix.Length == 0 ? (JObject)selected.Root : ConfigDocument.At(selected.Root, prefix) as JObject;
            var input = new TextField("Image path") { name = "panorama-path", value = (string)curOwner?["skyboxPath"] ?? "", isDelayed = true };
            dialog.Add(input);
            var formats = new List<string> { "png", "jpg", "jpeg" };
            int formatIndex = formats.IndexOf(Path.GetExtension(input.value).TrimStart('.').ToLowerInvariant());
            var format = new DropdownField(formats, Math.Max(0, formatIndex)) { tooltip = "Filter the native image picker by file format." };
            var browse = Row();
            browse.Add(format);
            browse.Add(StudioButton("Browse…", "file", () => BrowseFile("Open sky panorama", format.value, chosen => input.value = chosen), "quiet"));
            dialog.Add(browse);
            dialog.Add(StudioButton("Use panorama", "sky", () =>
            {
                RequireApplied();
                string reference = input.value.Trim();
                if (string.IsNullOrEmpty(reference) || !File.Exists(ExperimentConfigFiles.Resolve(reference)))
                    throw new ArgumentException("Choose an existing panorama image.");
                selectedSkyMode = 2;
                StudioEdit(selected, r =>
                {
                    var owner = prefix.Length == 0 ? (JObject)r : (JObject)ConfigDocument.At(r, prefix);
                    owner["uniformSkyColor"] = JValue.CreateNull();
                    owner["skyboxPath"] = reference;
                    if (owner["nightSky"] is JObject sky) sky["enabled"] = false;
                }, true);
                CloseModal();
            }, "primary"));
        }

        private void BuildSunCard(VisualElement parent, JObject payload, JObject schema, string[] prefix)
        {
            string[] sunParts = prefix.Concat(new[] { "sun" }).ToArray();
            var sunSchema = ConfigSchema.Child(schema, "sun");
            var sunObj = payload["sun"] as JObject;
            bool sunEnabled = sunObj != null && ExperimentBlocks.Flag(sunObj["enabled"]);

            var card = PersistentSchemaCard(
                parent,
                "directional-sun",
                "Directional Sun",
                "sun",
                defaultExpanded: sunEnabled,
                icon: "sky",
                isEnabled: sunEnabled,
                onToggleEnabled: next => StudioEdit(selected, r =>
                {
                    if (!(ConfigDocument.At(r, sunParts) is JObject s))
                    {
                        s = ConfigSchema.NewValue(sunSchema) as JObject ?? new JObject
                        {
                            ["enabled"] = next,
                            ["intensity"] = new JRaw("1"),
                            ["color"] = new JObject { ["r"] = 1, ["g"] = 0.97, ["b"] = 0.9, ["a"] = 1 },
                            ["rotation"] = new JObject { ["x"] = 50, ["y"] = -30, ["z"] = 0 }
                        };
                        AssignAt(r, sunParts, s);
                    }
                    s["enabled"] = next;
                }, true),
                wide: true,
                name: "schema-card-sun",
                tooltip: ConfigParameterHelp.Description("sun", sunParts, sunSchema));

            if (sunObj != null)
            {
                string[] intParts = sunParts.Concat(new[] { "intensity" }).ToArray();
                var intSchema = ConfigSchema.Child(sunSchema, "intensity");
                double intStep = (double?)intSchema["x-ui"]?["slider"]?["step"] ?? 0.1;
                card.Body.Add(WorkbenchComponents.FormRow(
                    "Intensity",
                    SliderNumericInput(ConfigSchema.EffectiveValue(sunObj["intensity"], intSchema) ?? new JRaw("1"), intSchema, "intensity", 0, 4, intStep, "×",
                        v => StudioEdit(selected, r => AssignAt(r, intParts, v), false)),
                    null,
                    intParts,
                    intSchema));

                string[] colParts = sunParts.Concat(new[] { "color" }).ToArray();
                var colVal = sunObj["color"] as JObject ?? new JObject { ["r"] = 1, ["g"] = 0.97, ["b"] = 0.9, ["a"] = 1 };
                card.Body.Add(WorkbenchComponents.FormRow(
                    "Color",
                    ColorControl(selected, colParts, colVal),
                    null,
                    colParts,
                    ConfigSchema.Child(sunSchema, "color")));

                string[] rotParts = sunParts.Concat(new[] { "rotation" }).ToArray();
                var rotSchema = ConfigSchema.Child(sunSchema, "rotation");
                var rotObj = sunObj["rotation"] as JObject ?? new JObject { ["x"] = 50, ["y"] = -30, ["z"] = 0 };
                string[] axes = { "x", "y", "z" };
                var vec = Vector3Input(
                    axes.Select(a => rotObj[a] ?? new JRaw("0")).ToList(),
                    new[] { "Pitch", "Yaw", "Roll" },
                    axes.Select(a => ConfigSchema.Child(rotSchema, a)).ToList(),
                    axes,
                    (axisIdx, val) => StudioEdit(selected, r =>
                    {
                        if (!(ConfigDocument.At(r, rotParts) is JObject curRot))
                        {
                            curRot = (JObject)rotObj.DeepClone();
                            AssignAt(r, rotParts, curRot);
                        }
                        curRot[axes[axisIdx]] = val;
                    }, false),
                    64f);
                card.Body.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "Sun direction",
                    vec,
                    "Pitch = elevation down, Yaw = azimuth",
                    rotParts,
                    rotSchema,
                    isLast: true)));
            }

            BindViewState(card.Root, () =>
            {
                var cur = ConfigDocument.At(selected.Root, sunParts) as JObject;
                bool en = cur != null && ExperimentBlocks.Flag(cur["enabled"]);
                card.SetEnabledState(en);
                card.SetSummary(en ? $"Intensity {ExperimentBlocks.Number(cur["intensity"], 1):0.##}×" : "Scene default sun");
            });
        }

        private void BuildTerrainCueCard(VisualElement parent, JObject payload, JObject schema, string[] prefix, string linkedScene, int? linkedStepIdx)
        {
            int layoutIdx = ForestFloorTreatment.LayoutIndex(linkedScene);
            string[] rugParts = prefix.Concat(new[] { "rugosity" }).ToArray();
            var rugSchema = ConfigSchema.Child(schema, "rugosity");
            var rugObj = payload["rugosity"] as JObject;
            bool isTerrainScene = layoutIdx >= 0 || selected.SchemaId == "rugosity" || string.Equals(linkedScene, "TerrainCueLab", StringComparison.OrdinalIgnoreCase);
            if (!isTerrainScene && rugObj == null) return;

            bool rugEnabled = rugObj == null || ExperimentBlocks.Flag(rugObj["enabled"], true);

            var card = PersistentSchemaCard(
                parent,
                "terrain-rugosity",
                "Terrain & Surface Cues",
                "rugosity",
                defaultExpanded: true,
                icon: "forest",
                isEnabled: rugObj != null || selected.SchemaId == "rugosity" ? (bool?)rugEnabled : null,
                onToggleEnabled: rugObj != null || selected.SchemaId == "rugosity" ? (Action<bool>)(next => StudioEdit(selected, r =>
                {
                    if (!(ConfigDocument.At(r, rugParts) is JObject rg))
                    {
                        rg = ConfigSchema.NewValue(rugSchema) as JObject ?? new JObject();
                        AssignAt(r, rugParts, rg);
                    }
                    rg["enabled"] = next;
                }, true)) : null,
                wide: true,
                name: "inline-terrain-cue-card",
                tooltip: ConfigParameterHelp.Description("rugosity", rugParts, rugSchema));

            // Forest-Floor Layout + 4 Sensory Cue Preset Tiles when linked to a ForestFloor block
            if (linkedStepIdx.HasValue && layoutIdx >= 0 && Block(linkedStepIdx.Value) is JObject seqStep)
            {
                int blkIdx = linkedStepIdx.Value;
                int curMode = ForestFloorTreatment.ModeIndex(seqStep, selected.Root as JObject, layoutIdx);

                var layoutSeg = WorkbenchComponents.SegmentedControl(
                    ForestFloorTreatment.Layouts.Select(l => l.label).ToList(),
                    layoutIdx,
                    nextLayout =>
                    {
                        int applyMode = curMode >= 0 ? curMode : 0;
                        StudioEdit(Workspace.Sequence, r =>
                            ForestFloorTreatment.Apply((JObject)r["sequences"][blkIdx], selected.Root as JObject, nextLayout, applyMode));
                    },
                    "rugosity-layout-segment");
                card.Body.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                    "Runway layout",
                    layoutSeg,
                    "Left / right strips from start",
                    new[] { "sequences", blkIdx.ToString(CultureInfo.InvariantCulture), "sceneName" })));

                card.Body.Add(WorkbenchComponents.GroupEyebrow("Sensory Cue Isolation Preset"));
                var tileGrid = new VisualElement();
                tileGrid.AddToClassList("cue-preset-grid");
                card.Body.Add(tileGrid);

                for (int m = 0; m < ForestFloorTreatment.Modes.Length; m++)
                {
                    int modeChoice = m;
                    var modeDef = ForestFloorTreatment.Modes[modeChoice];
                    var tile = Button("", () =>
                    {
                        StudioEdit(Workspace.Sequence, r =>
                            ForestFloorTreatment.Apply((JObject)r["sequences"][blkIdx], selected.Root as JObject, layoutIdx, modeChoice));
                    }, "cue-preset-tile");
                    tile.name = "cue-preset-" + modeDef.id;
                    tile.tooltip = modeDef.label + " — " + modeDef.description;
                    tile.EnableInClassList("is-selected", curMode == modeChoice);

                    var tLbl = new Label(modeDef.label) { pickingMode = PickingMode.Ignore };
                    tLbl.AddToClassList("cue-preset-title");
                    tile.Add(tLbl);

                    var sLbl = new Label(modeDef.description) { pickingMode = PickingMode.Ignore };
                    sLbl.AddToClassList("cue-preset-sub");
                    tile.Add(sLbl);

                    tileGrid.Add(tile);
                }
            }

            // Surface roles & Clearance / B-spline smoothing
            var effectiveRug = rugObj ?? (ConfigSchema.NewValue(rugSchema) as JObject ?? new JObject());
            foreach (string roleKey in new[] { "visualSurface", "collisionSurface", "heightMode", "orientationMode" })
            {
                if (effectiveRug[roleKey] != null || rugSchema["properties"]?[roleKey] != null)
                    card.Body.Add(BuildCleanSchemaPropertyRow(selected, rugParts.Concat(new[] { roleKey }).ToArray(),
                        ConfigSchema.Child(rugSchema, roleKey), effectiveRug, rugSchema));
            }

            var smoothDisc = WorkbenchComponents.AdvancedDisclosure("Clearance & B-spline terrain smoothing", false, name: "rugosity-smoothing-disclosure");
            string[] smoothKeys = { "clearanceCm", "absoluteHeight", "heightSurface", "normalSurface", "heightSmoothingCm", "normalRadiusCm", "normalSamples", "tiltResponse", "textureScale" };
            for (int i = 0; i < smoothKeys.Length; i++)
            {
                string k = smoothKeys[i];
                if (effectiveRug[k] != null || rugSchema["properties"]?[k] != null)
                    smoothDisc.Add(BuildCleanSchemaPropertyRow(selected, rugParts.Concat(new[] { k }).ToArray(),
                        ConfigSchema.Child(rugSchema, k), effectiveRug, rugSchema, i == smoothKeys.Length - 1));
            }
            card.Body.Add(smoothDisc);

            BindViewState(card.Root, () =>
            {
                if (linkedStepIdx.HasValue && layoutIdx >= 0 && Block(linkedStepIdx.Value) is JObject st)
                {
                    int m = ForestFloorTreatment.ModeIndex(st, selected.Root as JObject, layoutIdx);
                    string modeCap = m >= 0 ? ForestFloorTreatment.Modes[m].label : "Custom cues";
                    card.SetSummary($"{ForestFloorTreatment.Layouts[layoutIdx].code} · {modeCap}");
                }
                else
                {
                    var curR = ConfigDocument.At(selected.Root, rugParts) as JObject;
                    bool en = curR == null || ExperimentBlocks.Flag(curR["enabled"], true);
                    string vis = (string)curR?["visualSurface"] ?? "Scene default";
                    card.SetSummary(en ? $"Visual: {vis}" : "Disabled");
                }
            });
        }

        private void BuildMotionAndHeadingCard(VisualElement parent, JObject payload, JObject schema, string[] prefix, int? linkedStepIdx, string unitShort)
        {
            bool expandByDefault = false;
            var card = PersistentSchemaCard(
                parent,
                "motion-heading",
                "Motion & Heading",
                "closedLoop · headingReference",
                defaultExpanded: expandByDefault,
                icon: "motion",
                wide: true,
                name: "schema-card-motion");

            // 1. Sequence-level Yaw Gain & Auto-Trim when linked to a sequence step
            if (linkedStepIdx.HasValue && Block(linkedStepIdx.Value) is JObject seqStep)
            {
                int blkIdx = linkedStepIdx.Value;
                var seqItemSchema = (JObject)Workspace.Schemas.Get("sequence")?["properties"]?["sequences"]?["items"] ?? new JObject();
                string[] gainPath = { "sequences", blkIdx.ToString(CultureInfo.InvariantCulture), "gain" };
                string[] trimPath = { "sequences", blkIdx.ToString(CultureInfo.InvariantCulture), "autoTrim" };
                var gainSchema = ConfigSchema.Child(seqItemSchema, "gain");
                var trimSchema = ConfigSchema.Child(seqItemSchema, "autoTrim");

                var gainCtrl = SliderNumericInput(
                    ConfigSchema.EffectiveValue(seqStep["gain"], gainSchema) ?? new JRaw("1"),
                    gainSchema,
                    "sequence-gain",
                    -2.0,
                    3.0,
                    0.1,
                    "×",
                    v => StudioEdit(Workspace.Sequence, r => AssignAt(r, gainPath, v), false));
                card.Body.Add(WorkbenchComponents.FormRow(
                    "Closed-loop yaw gain",
                    gainCtrl,
                    "1 = normal, 0 = open-loop, −1 = inverted",
                    gainPath,
                    gainSchema));

                var trimSwitch = StateSwitch(
                    ExperimentBlocks.Flag(seqStep["autoTrim"]),
                    v => StudioEdit(Workspace.Sequence, r => AssignAt(r, trimPath, new JValue(v)), false),
                    "flag-sequence-autotrim");
                card.Body.Add(WorkbenchComponents.FormRow(
                    "Flight auto-trim",
                    trimSwitch,
                    null,
                    trimPath,
                    trimSchema));
            }

            // 2. Closed-loop Orientation & Position + Walking Gains
            foreach (string clKey in new[] { "closedLoopOrientation", "closedLoopPosition", "walkingOrientationGain", "walkingPositionGain" })
            {
                if (payload[clKey] != null || schema["properties"]?[clKey] != null)
                    card.Body.Add(BuildCleanSchemaPropertyRow(selected, prefix.Concat(new[] { clKey }).ToArray(),
                        ConfigSchema.Child(schema, clKey), payload, schema));
            }

            // 3. Progressive Autopilot (autopilotEnabled -> reveals autopilotSpeed)
            if (schema["properties"]?["autopilotEnabled"] != null || payload["autopilotEnabled"] != null)
            {
                string[] apFlagPath = prefix.Concat(new[] { "autopilotEnabled" }).ToArray();
                var apFlagSchema = ConfigSchema.Child(schema, "autopilotEnabled");
                bool apOn = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(payload["autopilotEnabled"], apFlagSchema));

                var apSwitch = StateSwitch(apOn, v => StudioEdit(selected, r => AssignAt(r, apFlagPath, new JValue(v)), true), "flag-autopilotEnabled");
                card.Body.Add(WorkbenchComponents.FormRow(
                    "Forward autopilot",
                    apSwitch,
                    null,
                    apFlagPath,
                    apFlagSchema));

                if (apOn && (schema["properties"]?["autopilotSpeed"] != null || payload["autopilotSpeed"] != null))
                {
                    string[] apSpdPath = prefix.Concat(new[] { "autopilotSpeed" }).ToArray();
                    var apSpdSchema = ConfigSchema.Child(schema, "autopilotSpeed");
                    double apStep = (double?)apSpdSchema["x-ui"]?["slider"]?["step"] ?? 0.1;
                    var apSpdCtrl = SliderNumericInput(
                        ConfigSchema.EffectiveValue(payload["autopilotSpeed"], apSpdSchema) ?? new JRaw("5"),
                        apSpdSchema,
                        "autopilotSpeed",
                        0,
                        25,
                        apStep,
                        unitShort + "/s",
                        v => StudioEdit(selected, r => AssignAt(r, apSpdPath, v), false));
                    card.Body.Add(WorkbenchComponents.FormRow(
                        "Autopilot speed",
                        apSpdCtrl,
                        null,
                        apSpdPath,
                        apSpdSchema));
                }
            }

            // 4. Altitude & Camera Clipping
            foreach (string clipKey in new[] { "aglHeight", "nearClipPlane", "farClipPlane", "animateOnMove", "animationSpeedThreshold" })
            {
                if (payload[clipKey] != null || (schema["properties"]?[clipKey] != null && (clipKey == "aglHeight" || payload[clipKey] != null || clipKey.EndsWith("ClipPlane", StringComparison.Ordinal))))
                {
                    if ((clipKey == "nearClipPlane" || clipKey == "farClipPlane") && payload[clipKey] == null && selected.SchemaId != "choice" && selected.SchemaId != "rugosity")
                        continue;
                    card.Body.Add(BuildCleanSchemaPropertyRow(selected, prefix.Concat(new[] { clipKey }).ToArray(),
                        ConfigSchema.Child(schema, clipKey), payload, schema));
                }
            }

            // 5. Progressive Heading Reference (headingReference + useHeadingReference)
            BuildHeadingReferenceRows(card.Body, payload, schema, prefix);

            // 6. Progressive Pose, Resets, Wind & Auto-Trim Tuning
            var poseDisc = WorkbenchComponents.AdvancedDisclosure("Starting pose, resets, wind & auto-trim tuning", false, name: "motion-pose-details");
            string[] poseAndEnvKeys =
            {
                "resetPositionOnStart", "resetRotationOnStart", "randomInitialRotation", "initialHeadingDistribution",
                "initialHeadingSeed", "initialPosition", "initialRotation", "windSpeed", "windDirection", "groundLayerMask"
            };
            foreach (string k in poseAndEnvKeys)
            {
                if (payload[k] != null || schema["properties"]?[k] != null)
                    poseDisc.Add(BuildCleanSchemaPropertyRow(selected, prefix.Concat(new[] { k }).ToArray(),
                        ConfigSchema.Child(schema, k), payload, schema));
            }
            if (payload["autoTrimSettings"] is JObject trimObj || (schema["properties"]?["autoTrimSettings"] != null && ExperimentBlocks.Flag(Context["flight"])))
            {
                var trimSchema = ConfigSchema.Child(schema, "autoTrimSettings");
                string[] trimParts = prefix.Concat(new[] { "autoTrimSettings" }).ToArray();
                var curTrim = payload["autoTrimSettings"] as JObject ?? (ConfigSchema.NewValue(trimSchema) as JObject ?? new JObject());
                poseDisc.Add(WorkbenchComponents.GroupEyebrow("Flight Auto-Trim Algorithm"));
                foreach (string tk in new[] { "windowSeconds", "maxWindowSeconds", "centerStatistic", "noiseAware", "aggressiveness", "settleSeconds" })
                {
                    if (curTrim[tk] != null || trimSchema["properties"]?[tk] != null)
                        poseDisc.Add(BuildCleanSchemaPropertyRow(selected, trimParts.Concat(new[] { tk }).ToArray(),
                            ConfigSchema.Child(trimSchema, tk), curTrim, trimSchema));
                }
            }
            card.Body.Add(poseDisc);

            BindViewState(card.Root, () =>
            {
                var cur = prefix.Length == 0 ? ExperimentBlocks.Payload((JObject)selected.Root) : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;
                bool yaw = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur["closedLoopOrientation"], ConfigSchema.Child(schema, "closedLoopOrientation")), true);
                bool pos = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur["closedLoopPosition"], ConfigSchema.Child(schema, "closedLoopPosition")), false);
                bool ap = ExperimentBlocks.Flag(ConfigSchema.EffectiveValue(cur["autopilotEnabled"], ConfigSchema.Child(schema, "autopilotEnabled")), false);
                string summaryText = $"Yaw {(yaw ? "ON" : "OFF")} · Pos {(pos ? "ON" : "OFF")}";
                if (ap) summaryText += $" · Autopilot {ExperimentBlocks.Number(cur["autopilotSpeed"], 5):0.#} {unitShort}/s";
                if (ExperimentBlocks.Flag(cur["headingReference"]?["enabled"])) summaryText += " · Heading obs ON";
                card.SetSummary(summaryText);
            });
        }

        private void BuildHeadingReferenceRows(VisualElement container, JObject payload, JObject schema, string[] prefix)
        {
            if (schema["properties"]?["headingReference"] != null || payload["headingReference"] != null)
            {
                string[] hrParts = prefix.Concat(new[] { "headingReference" }).ToArray();
                var hrSchema = ConfigSchema.Child(schema, "headingReference");
                var hrObj = payload["headingReference"] as JObject;
                bool hrOn = hrObj != null && ExperimentBlocks.Flag(hrObj["enabled"]);

                container.Add(WorkbenchComponents.GroupEyebrow("Heading Observation & Alignment"));
                var hrSwitch = StateSwitch(hrOn, next => StudioEdit(selected, r =>
                {
                    if (!(ConfigDocument.At(r, hrParts) is JObject h))
                    {
                        h = ConfigSchema.NewValue(hrSchema) as JObject ?? new JObject
                        {
                            ["enabled"] = next,
                            ["windowSeconds"] = new JRaw("10"),
                            ["startOffsetSeconds"] = new JRaw("0"),
                            ["saveAs"] = "baseline"
                        };
                        AssignAt(r, hrParts, h);
                    }
                    h["enabled"] = next;
                }, true), "flag-headingReference-enabled");
                container.Add(WorkbenchComponents.FormRow(
                    "Measure mean heading",
                    hrSwitch,
                    null,
                    hrParts,
                    hrSchema));

                if (hrOn && hrObj != null)
                {
                    foreach (string hk in new[] { "windowSeconds", "startOffsetSeconds", "saveAs" })
                    {
                        if (hrObj[hk] != null || hrSchema["properties"]?[hk] != null)
                            container.Add(BuildCleanSchemaPropertyRow(selected, hrParts.Concat(new[] { hk }).ToArray(),
                                ConfigSchema.Child(hrSchema, hk), hrObj, hrSchema));
                    }
                }
            }

            // Align to saved heading reference (on payload or nested swarm)
            JObject alignOwner = payload["swarm"] is JObject sw && schema["properties"]?["useHeadingReference"] == null ? sw : payload;
            JObject alignSchema = ReferenceEquals(alignOwner, payload) ? schema : ConfigSchema.Child(schema, "swarm");
            string[] alignPrefix = ReferenceEquals(alignOwner, payload) ? prefix : prefix.Concat(new[] { "swarm" }).ToArray();

            if (alignSchema["properties"]?["useHeadingReference"] != null || alignOwner["useHeadingReference"] != null)
            {
                string[] useParts = alignPrefix.Concat(new[] { "useHeadingReference" }).ToArray();
                bool alignOn = ExperimentBlocks.Flag(alignOwner["useHeadingReference"]);
                var alignSwitch = StateSwitch(alignOn, v => StudioEdit(selected, r => AssignAt(r, useParts, new JValue(v)), true), "flag-useHeadingReference");
                container.Add(WorkbenchComponents.FormRow(
                    "Align to measured heading",
                    alignSwitch,
                    null,
                    useParts,
                    ConfigSchema.Child(alignSchema, "useHeadingReference")));

                if (alignOn && (alignSchema["properties"]?["headingReferenceId"] != null || alignOwner["headingReferenceId"] != null))
                {
                    string[] idParts = alignPrefix.Concat(new[] { "headingReferenceId" }).ToArray();
                    var savedIds = CollectSavedHeadingReferenceIds();
                    var idCtrl = WorkbenchComponents.OptionalDropdownField(
                        savedIds,
                        (string)alignOwner["headingReferenceId"],
                        "Within-step observation",
                        chosen => StudioEdit(selected, r => AssignAt(r, idParts, new JValue(chosen)), false),
                        () => StudioEdit(selected, r => AssignAt(r, idParts, new JValue("")), false),
                        "heading-reference-id-picker",
                        ConfigParameterHelp.Description("headingReferenceId", idParts, ConfigSchema.Child(alignSchema, "headingReferenceId")));
                    container.Add(WorkbenchComponents.FormRow(
                        "Saved heading ID",
                        idCtrl,
                        null,
                        idParts,
                        ConfigSchema.Child(alignSchema, "headingReferenceId")));
                }
            }
        }

        private List<string> CollectSavedHeadingReferenceIds()
        {
            var savedIds = new List<string>();
            foreach (var step in BuilderSteps.OfType<JObject>())
            {
                string refPath = BlockReference(step);
                if (string.IsNullOrEmpty(refPath)) continue;
                try
                {
                    string full = Path.GetFullPath(ExperimentConfigFiles.Resolve(refPath));
                    var doc = Workspace.Documents.FirstOrDefault(d => d.Path == full);
                    if (doc?.Root is JObject rootObj)
                    {
                        foreach (var phaseObj in new[] { rootObj, rootObj["preStimulus"] as JObject, rootObj["stimulus"] as JObject, rootObj["postStimulus"] as JObject })
                        {
                            string saveAs = (string)phaseObj?["headingReference"]?["saveAs"];
                            if (!string.IsNullOrWhiteSpace(saveAs) && !savedIds.Contains(saveAs))
                                savedIds.Add(saveAs);
                        }
                    }
                }
                catch { }
            }
            return savedIds;
        }

        private void BuildVisibilityMatrixCard(VisualElement parent, JObject payload, JObject schema, string[] prefix)
        {
            string[] visParts = prefix.Concat(new[] { ExperimentVisibility.Field }).ToArray();
            var visSchema = ConfigSchema.Child(schema, ExperimentVisibility.Field);
            var visObj = payload[ExperimentVisibility.Field] as JObject;
            bool visEnabled = visObj != null && ExperimentBlocks.Flag(visObj["enabled"]);

            var card = PersistentSchemaCard(
                parent,
                "visibility-matrix",
                "Peer Visibility",
                ExperimentVisibility.Field,
                defaultExpanded: visEnabled,
                icon: "visibility",
                isEnabled: visEnabled,
                onToggleEnabled: next => StudioEdit(selected, r =>
                {
                    if (!(ConfigDocument.At(r, visParts) is JObject m))
                    {
                        m = ExperimentVisibility.Default();
                        AssignAt(r, visParts, m);
                    }
                    m["enabled"] = next;
                }, true),
                wide: true,
                name: "advanced-visibility",
                tooltip: ConfigParameterHelp.Description(ExperimentVisibility.Field, visParts, visSchema));

            if (card.EnableSwitch != null)
                card.EnableSwitch.name = "visibility-matrix-enabled";
            card.Body.Add(BuildVisibilityMatrixControl(selected, visParts, includeEnableToggle: false));

            BindViewState(card.Root, () =>
            {
                var cur = ConfigDocument.At(selected.Root, visParts) as JObject;
                bool en = cur != null && ExperimentBlocks.Flag(cur["enabled"]);
                card.SetEnabledState(en);
                int rigCount = Math.Max(1, (Workspace.System.Root["configs"] as JArray)?.Count ?? 1);
                card.SetSummary(en ? $"Custom {rigCount}×{rigCount} peer matrix" : "All peers visible (default)");
            });
        }

        private void BuildPerRigOverridesCard(VisualElement parent, JObject payload, JObject schema, string[] prefix)
        {
            string[] vrParts = prefix.Concat(new[] { "vrConfigs" }).ToArray();
            var vrArraySchema = ConfigSchema.Child(schema, "vrConfigs");
            var vrItemSchema = ConfigSchema.Child(vrArraySchema, "", true);
            var vrArray = payload["vrConfigs"] as JArray ?? new JArray();

            var headerActions = Row();
            var addBtn = StudioButton("Add Rig Override", "plus", () => StudioEdit(selected, r =>
            {
                if (!(ConfigDocument.At(r, vrParts) is JArray arr))
                {
                    arr = new JArray();
                    AssignAt(r, vrParts, arr);
                }
                var created = ConfigSchema.NewValue(vrItemSchema) as JObject ?? new JObject();
                int nextVr = 1;
                while (arr.OfType<JObject>().Any(o => (int)ExperimentBlocks.Number(o["vrIndex"], 0) == nextVr)) nextVr++;
                created["vrIndex"] = nextVr;
                arr.Add(created);
            }), "quiet");
            addBtn.name = "add-vr-override";
            headerActions.Add(addBtn);

            var card = PersistentSchemaCard(
                parent,
                "vr-configs",
                "Per-Rig Overrides",
                "vrConfigs[]",
                defaultExpanded: vrArray.Count > 0,
                icon: "system",
                headerActions: headerActions,
                wide: true,
                name: "schema-card-vrconfigs");

            if (vrArray.Count == 0)
            {
                var empty = new Label("All active VR rigs share the stimulus pose and closed-loop settings above.");
                empty.AddToClassList("quiet-hint");
                card.Body.Add(empty);
            }
            else
            {
                for (int i = 0; i < vrArray.Count; i++)
                {
                    if (!(vrArray[i] is JObject itemObj)) continue;
                    int slot = i;
                    string[] itemPath = vrParts.Concat(new[] { slot.ToString(CultureInfo.InvariantCulture) }).ToArray();
                    int vrIdx = (int)ExperimentBlocks.Number(itemObj["vrIndex"], slot + 1);
                    string watchSummary = itemObj["watchIndex"] != null && itemObj["watchIndex"].Type != JTokenType.Null
                        ? $"watches VR{(int)ExperimentBlocks.Number(itemObj["watchIndex"], vrIdx)}"
                        : "shared peers";

                    var acc = PersistentAccordionItem(
                        card.Body,
                        "vr-override-" + slot,
                        slot,
                        $"VR{vrIdx} Override",
                        watchSummary,
                        defaultExpanded: vrArray.Count <= 2,
                        onDuplicate: () => StudioEdit(selected, r => ((JArray)ConfigDocument.At(r, vrParts)).Insert(slot + 1, ConfigDocument.At(r, itemPath).DeepClone())),
                        onRemove: () => StudioEdit(selected, r => ((JArray)ConfigDocument.At(r, vrParts)).RemoveAt(slot)),
                        name: "vr-override-item-" + slot);

                    string[] fields = { "vrIndex", "watchIndex", "initialPosition", "initialRotation", "closedLoopOrientation", "closedLoopPosition" };
                    var activeFields = fields.Where(k => itemObj[k] != null || vrItemSchema["properties"]?[k] != null).ToList();
                    for (int f = 0; f < activeFields.Count; f++)
                    {
                        string fk = activeFields[f];
                        acc.Body.Add(BuildCleanSchemaPropertyRow(selected, itemPath.Concat(new[] { fk }).ToArray(),
                            ConfigSchema.Child(vrItemSchema, fk), itemObj, vrItemSchema, f == activeFields.Count - 1));
                    }
                }
            }

            BindViewState(card.Root, () =>
            {
                int cnt = (ConfigDocument.At(selected.Root, vrParts) as JArray)?.Count ?? 0;
                card.SetSummary(cnt == 0 ? "None (shared)" : $"{cnt} {(cnt == 1 ? "rig override" : "rig overrides")}");
            });
        }

        private void BuildFullSchemaInspectorCard(VisualElement parent, JObject payload, JObject schema, string[] prefix)
        {
            var card = PersistentSchemaCard(
                parent,
                "all-schema-fields",
                "All Parameters & Extensions",
                "schemas.json",
                defaultExpanded: false,
                icon: "code",
                wide: true,
                name: "advanced-all-parameters");

            var toolbar = new VisualElement();
            toolbar.AddToClassList("schema-browser-toolbar");
            card.Body.Add(toolbar);

            var searchBox = new TextField("Search")
            {
                name = "schema-browser-search",
                value = schemaBrowserFilter,
                tooltip = "Filter by parameter title, JSON key, or current value."
            };
            searchBox.AddToClassList("schema-browser-search");
            toolbar.Add(searchBox);

            var showOmittedToggle = StateSwitch(schemaBrowserShowOmitted, next =>
            {
                schemaBrowserShowOmitted = next;
            }, "show-omitted-settings");
            showOmittedToggle.text = "Show omitted schema defaults";
            showOmittedToggle.tooltip = "Inspect optional schema fields without writing default values into JSON.";
            showOmittedToggle.style.marginRight = 12;
            toolbar.Add(showOmittedToggle);

            var addParamBtn = StudioButton("Add Custom Key…", "plus", () => ShowParameterDialog(selected, prefix), "quiet");
            addParamBtn.name = "add-custom-schema-key";
            addParamBtn.tooltip = "Add a custom JSON extension key to this configuration (preserved losslessly).";
            toolbar.Add(addParamBtn);

            var listHost = new VisualElement { name = "schema-browser-rows" };
            card.Body.Add(listHost);

            void RenderSchemaRows()
            {
                listHost.Clear();
                var curOwner = prefix.Length == 0 ? ExperimentBlocks.Payload((JObject)selected.Root) : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;
                var schemaProps = schema["properties"] as JObject ?? new JObject();
                var explicitKeys = curOwner.Properties().Select(p => p.Name)
                    .Where(k => k != "preStimulus" && k != "stimulus" && k != "postStimulus").ToList();
                var allKeys = new List<string>(explicitKeys);
                if (schemaBrowserShowOmitted)
                {
                    foreach (var sp in schemaProps.Properties())
                        if (!allKeys.Contains(sp.Name) && sp.Name != "preStimulus" && sp.Name != "stimulus" && sp.Name != "postStimulus")
                            allKeys.Add(sp.Name);
                }

                string query = (schemaBrowserFilter ?? "").Trim();
                var filtered = allKeys.Where(k =>
                {
                    if (query.Length == 0) return true;
                    string text = k + " " + Pretty(k) + " " + curOwner[k]?.ToString(Formatting.None);
                    return text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
                }).ToList();

                if (filtered.Count == 0)
                {
                    var none = new Label(schemaBrowserShowOmitted
                        ? "No schema fields match your search filter."
                        : "All active explicit fields match above. Enable 'Show omitted schema defaults' to browse every optional schema property.");
                    none.AddToClassList("quiet-hint");
                    listHost.Add(none);
                    return;
                }

                foreach (string key in filtered)
                {
                    bool isExplicit = curOwner.Property(key) != null;
                    bool isKnownSchema = schemaProps[key] != null;
                    var childSchema = ConfigSchema.Child(schema, key);
                    string[] keyParts = prefix.Concat(new[] { key }).ToArray();
                    JToken rawVal = curOwner[key];

                    var row = new VisualElement { name = "schema-inspector-row-" + key };
                    row.AddToClassList("schema-browser-row");
                    row.tooltip = ConfigParameterHelp.Description(key, keyParts, childSchema);

                    var meta = new VisualElement();
                    meta.AddToClassList("schema-browser-meta");
                    var keyLine = new VisualElement();
                    keyLine.AddToClassList("schema-browser-key-row");

                    var titleLbl = new Label(Pretty(key));
                    titleLbl.AddToClassList("schema-browser-title");
                    keyLine.Add(titleLbl);

                    var keyBadge = new Label(key);
                    keyBadge.AddToClassList("schema-key-badge");
                    keyLine.Add(keyBadge);

                    var statePill = Pill(
                        !isKnownSchema ? "Custom Extension" : isExplicit ? "Explicit" : "Schema Default",
                        !isKnownSchema ? "warm-pill" : isExplicit ? "accent" : "muted-pill");
                    keyLine.Add(statePill);
                    meta.Add(keyLine);
                    row.Add(meta);

                    var right = new VisualElement();
                    right.AddToClassList("schema-browser-controls");

                    JToken shown = ConfigSchema.EffectiveValue(rawVal, childSchema);
                    if (shown is JArray arr)
                    {
                        right.Add(Pill($"{arr.Count} items", "muted-pill"));
                        right.Add(StudioButton("Open Tree →", "settings", () =>
                        {
                            RequireApplied();
                            advancedMode = true;
                            path.Clear();
                            path.AddRange(keyParts);
                            BuildContent();
                        }, "quiet"));
                    }
                    else if (shown is JObject obj && !(new[] { "r", "g", "b" }.All(c => obj[c] != null)) && !(new[] { "x", "y", "z" }.All(c => obj[c] != null) && obj.Properties().Count() == 3))
                    {
                        right.Add(StudioButton("Inspect Object →", "settings", () =>
                        {
                            RequireApplied();
                            advancedMode = true;
                            path.Clear();
                            path.AddRange(keyParts);
                            BuildContent();
                        }, "quiet"));
                    }
                    else
                    {
                        right.Add(BuildScalarControlForSchemaRow(selected, keyParts, key, rawVal, shown, childSchema, curOwner));
                    }

                    if (isExplicit && key != "enabled")
                    {
                        var resetBtn = IconButton("undo", $"Remove explicit '{key}' and restore schema default", () =>
                            StudioEdit(selected, r =>
                            {
                                var targetObj = prefix.Length == 0 ? ExperimentBlocks.Payload((JObject)r) : ConfigDocument.At(r, prefix) as JObject;
                                if (targetObj?.Property(key) != null)
                                {
                                    ForestFloorTreatment.PrepareFieldEdit(targetObj, key);
                                    targetObj.Property(key).Remove();
                                }
                            }, true));
                        resetBtn.name = "reset-schema-key-" + key;
                        right.Add(resetBtn);
                    }

                    row.Add(right);
                    listHost.Add(row);
                }
            }

            searchBox.RegisterValueChangedCallback(e =>
            {
                schemaBrowserFilter = e.newValue ?? "";
                RenderSchemaRows();
            });
            showOmittedToggle.RegisterValueChangedCallback(_ => RenderSchemaRows());
            RenderSchemaRows();

            BindViewState(card.Root, () =>
            {
                var cur = prefix.Length == 0 ? ExperimentBlocks.Payload((JObject)selected.Root) : ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;
                var schemaProps = schema["properties"] as JObject ?? new JObject();
                int explicitCnt = cur.Properties().Count(p => p.Name != "preStimulus" && p.Name != "stimulus" && p.Name != "postStimulus");
                int customCnt = cur.Properties().Count(p => schemaProps[p.Name] == null && p.Name != "title" && p.Name != "comments");
                card.SetSummary(customCnt > 0 ? $"{explicitCnt} explicit · {customCnt} custom" : $"{explicitCnt} explicit keys");
            });
        }

        internal VisualElement BuildCleanSchemaPropertyRow(
            ConfigDocument doc,
            string[] parts,
            JObject propSchema,
            JObject owner,
            JObject ownerSchema,
            bool isLast = false,
            string labelOverride = null,
            string descriptionOverride = null)
        {
            string key = parts.Last();
            JToken rawVal = ConfigDocument.At(doc.Root, parts);
            JToken shown = ConfigSchema.EffectiveValue(rawVal, propSchema);
            string unit = (string)propSchema?["x-ui"]?["unit"];
            string title = labelOverride ?? ResolveCleanFieldTitle(key, unit);

            var control = BuildScalarControlForSchemaRow(doc, parts, key, rawVal, shown, propSchema, owner);
            var row = WorkbenchComponents.FormRow(
                title,
                control,
                descriptionOverride,
                parts,
                propSchema,
                isLast: isLast,
                name: "setting-" + string.Join("-", parts));

            if (WorkbenchTooltips.NeedsHelpBadge(key))
            {
                var lblContainer = row.Q(className: "ui-form-label");
                if (lblContainer != null)
                {
                    var titleEl = lblContainer.Q<Label>(className: "ui-form-label-title");
                    if (titleEl != null) titleEl.text += "  ?";
                }
            }

            BindViewState(row, () =>
            {
                var currentOwner = ConfigSchema.EffectiveValue(ConfigDocument.At(doc.Root, parts.Take(parts.Length - 1).ToArray()), ownerSchema, true);
                bool active = ConfigSchema.Enabled(currentOwner, ownerSchema, key, Context) && ConfigSchema.Visible(currentOwner, ownerSchema, key, Context);
                if ((key == "agentCount" || key == "numberOfLocusts" || key == "density") &&
                    currentOwner?["agentGroups"] is JArray groups && groups.Count > 0) active = false;
                if ((key == "modelAppearance" || key == "modelPath") && string.Equals((string)currentOwner?["agentVisual"], "Bogong", StringComparison.OrdinalIgnoreCase)) active = false;
                if (key == "kannadiTilePrefab" && (!string.IsNullOrWhiteSpace(currentOwner?["kannadiModelPath"]?.ToString()) || !string.IsNullOrWhiteSpace(currentOwner?["modelPath"]?.ToString()))) active = false;
                if ((key == "type" || key == "material") && ChoiceAssetCatalog.IsObjectField(parts) && currentOwner?["modelPath"] is JValue mp && mp.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)mp)) active = false;
                row.SetEnabled(active);
            });

            return row;
        }

        private VisualElement BuildScalarControlForSchemaRow(
            ConfigDocument doc,
            string[] parts,
            string key,
            JToken value,
            JToken shown,
            JObject schema,
            JObject owner)
        {
            Action<JToken, bool> assign = (v, rebuild) => StudioEdit(doc, root =>
            {
                AssignAt(root, parts, v);
                if (v?.Type == JTokenType.String && !string.IsNullOrWhiteSpace(v.ToString()) &&
                    (key == "kannadiTilePrefab" || key == "type" && ChoiceAssetCatalog.IsObjectField(parts)))
                {
                    var parentObj = ConfigDocument.At(root, parts.Take(parts.Length - 1).ToArray()) as JObject;
                    if (parentObj != null)
                    {
                        string externalKey = key == "kannadiTilePrefab" ? "kannadiModelPath" : "modelPath";
                        if (!string.IsNullOrWhiteSpace(parentObj[externalKey]?.ToString())) parentObj[externalKey] = "";
                        if (key == "kannadiTilePrefab" && !string.IsNullOrWhiteSpace(parentObj["modelPath"]?.ToString())) parentObj["modelPath"] = "";
                    }
                }
            }, rebuild);

            if (parts.Length == 1 && key == StimulusResolutionConfig.Field)
            {
                var holder = new VisualElement();
                BuildStimulusResolutionControls(holder, doc, parts, schema);
                return holder;
            }
            if (TryChoiceCatalogControl(parts, value, v => assign(v, false), out var catalogCtrl))
                return catalogCtrl;

            // Dual boolean-or-number closedLoopOrientation / closedLoopPosition support
            if ((key == "closedLoopOrientation" || key == "closedLoopPosition") && ConfigSchema.Types(schema).Contains("number") &&
                value != null && (value.Type == JTokenType.Float || value.Type == JTokenType.Integer || LosslessJson.Kind(value) == "number"))
            {
                return NumericInput(value, schema, key, "×", v => assign(v, false), 80f);
            }

            if (BooleanControl(shown, schema))
            {
                var sw = StateSwitch(ExperimentBlocks.Flag(value, ExperimentBlocks.Flag(shown)),
                    v => assign(BooleanValue(v, ConfigDocument.At(doc.Root, parts), schema), false),
                    "flag-" + string.Join("-", parts));
                BindViewState(sw, () => sw.SetValueWithoutNotify(ExperimentBlocks.Flag(ConfigDocument.At(doc.Root, parts), ExperimentBlocks.Flag(shown))));
                return sw;
            }

            if (key == "position" && shown is JObject dualPos && schema["properties"]?["radius"] != null && schema["properties"]?["x"] != null)
            {
                var holder = Row();
                var labelSlot = Row();
                holder.Add(labelSlot);
                BuildDualPositionControls(holder, labelSlot, doc, parts, schema, dualPos);
                return holder;
            }

            if (shown is JObject vecObj && new[] { "x", "y", "z" }.All(k => vecObj[k] != null) && vecObj.Properties().All(p => new[] { "x", "y", "z" }.Contains(p.Name)))
            {
                string[] axes = { "x", "y", "z" };
                return Vector3Input(
                    axes.Select(a => vecObj[a]).ToList(),
                    new[] { "X", "Y", "Z" },
                    axes.Select(a => ConfigSchema.Child(schema, a)).ToList(),
                    axes,
                    (idx, v) => StudioEdit(doc, r =>
                    {
                        if (!(ConfigDocument.At(r, parts) is JObject)) AssignAt(r, parts, vecObj.DeepClone());
                        ConfigDocument.At(r, parts)[axes[idx]] = v;
                    }, false),
                    72f);
            }

            if (shown is JObject colObj && new[] { "r", "g", "b" }.All(k => colObj[k] != null))
                return ColorControl(doc, parts, colObj);

            if (key == "closedLoopMode")
            {
                var modes = new List<ClosedLoopMode> { ClosedLoopMode.Hejjetrac, ClosedLoopMode.Rekkefly, ClosedLoopMode.Tirbala };
                var current = TrackerBackend.Parse(shown?.ToString() ?? "Hejjetrac");
                if (!modes.Contains(current)) modes.Add(current);
                Func<ClosedLoopMode, string> title = mode => TrackerBackend.DisplayName(mode) + (mode == ClosedLoopMode.FicTrac ? " · legacy FicTrac" : mode == ClosedLoopMode.Kinefly ? " · legacy Kinefly" : TrackerBackend.IsWalking(mode) ? " · walking" : TrackerBackend.IsFlight(mode) ? " · flight" : " · force/torque");
                var choices = modes.Select(title).ToList();
                var dropdown = new DropdownField(choices, modes.IndexOf(current)) { name = "tracker-backend-" + string.Join("-", parts) };
                dropdown.RegisterValueChangedCallback(e => Guard(() => assign(new JValue(modes[choices.IndexOf(e.newValue)].ToString()), false)));
                return dropdown;
            }

            if (schema["enum"] is JArray enumOptions && shown != null && shown.Type != JTokenType.Null)
                return EnumControl(enumOptions, shown, v => assign(v, key == "populationMode"));

            // Clean nullable scalar / object handling without any raw JSON-null buttons
            if (shown == null || shown.Type == JTokenType.Null)
            {
                var types = ConfigSchema.Types(schema).ToList();
                if (types.Contains("number") || types.Contains("integer"))
                {
                    return BoundOptionalText(
                        doc,
                        parts,
                        "Default (auto)",
                        entered =>
                        {
                            JToken parsed = LosslessJson.Parse(entered);
                            string kind = LosslessJson.Kind(parsed);
                            if (kind != "integer" && kind != "number")
                                throw new ArgumentException("Enter a valid numeric value.");
                            assign(parsed, false);
                        },
                        () => StudioEdit(doc, r =>
                        {
                            var parentObj = ConfigDocument.At(r, parts.Take(parts.Length - 1).ToArray()) as JObject;
                            if (parentObj != null)
                            {
                                if (value == null) parentObj.Remove(key);
                                else parentObj[key] = JValue.CreateNull();
                            }
                        }, false),
                        "opt-num-" + string.Join("-", parts),
                        width: 148f);
                }
                if (types.Contains("object"))
                {
                    var objSwitch = StateSwitch(false, on => assign(on ? NewSettingValue(key, owner, schema) : JValue.CreateNull(), true),
                        "opt-obj-" + string.Join("-", parts));
                    objSwitch.text = "Custom override";
                    return objSwitch;
                }
                return BoundOptionalText(
                    doc,
                    parts,
                    "Default",
                    entered => assign(new JValue(entered), false),
                    () => StudioEdit(doc, r =>
                    {
                        var parentObj = ConfigDocument.At(r, parts.Take(parts.Length - 1).ToArray()) as JObject;
                        if (parentObj != null)
                        {
                            if (value == null) parentObj.Remove(key);
                            else parentObj[key] = JValue.CreateNull();
                        }
                    }, false),
                    "opt-str-" + string.Join("-", parts));
            }

            if (LosslessJson.Kind(shown) == "number" || LosslessJson.Kind(shown) == "integer")
                return NumberControl(shown, schema, key, v => assign(v, false));

            var textInput = new TextField
            {
                value = shown.ToString(),
                isDelayed = true,
                multiline = key == "comments",
                name = "text-" + string.Join("-", parts)
            };
            textInput.style.width = IsPathSetting(key) ? 280 : 210;
            BindDelayedText(textInput, text => assign(new JValue(text), false));
            BindViewState(textInput, () => RefreshBoundText(textInput, ConfigSchema.EffectiveValue(ConfigDocument.At(doc.Root, parts), schema)?.ToString()));
            return textInput;
        }

        private static bool HasValue(JObject payload, string key) => payload[key] != null && payload[key].Type != JTokenType.Null;

        private static string ResolveCleanFieldTitle(string key, string rawUnit)
        {
            switch (key)
            {
                case "mirrorSpawn": return "Tracked start layout";
                case "seamlessPeriodicView": return "See-through boundaries";
                case "windowSeconds": return "Observation window (s)";
                case "startOffsetSeconds": return "Start delay (s)";
                case "maxWindowSeconds": return "Max observation window (s)";
                case "settleSeconds": return "Settle time (s)";
                case "timeoutSeconds": return "Decision timeout (s)";
                case "swapAfterSeconds": return "Swap colors after (s)";
                case "preRollSeconds": return "Incoming pre-roll (s)";
                case "despawnDistanceMetres": return "Despawn distance (m)";
                case "volumeHalfExtentMetres": return "Arena half-extent (m)";
                case "bodyLengthMetres": return "Body length (m)";
                case "bodyDiameterMetres": return "Body diameter (m)";
                case "wingSpanMetres": return "Wing span (m)";
                case "flapFrequencyHz": return "Wing flap rate (Hz)";
                case "flickerFrequencyHz": return "Flicker rate (Hz)";
            }
            string baseTitle = Pretty(key);
            if (string.IsNullOrWhiteSpace(rawUnit) || baseTitle.Contains("("))
                return baseTitle;
            string shortUnit = rawUnit == "seconds" ? "s"
                : rawUnit == "degrees" ? "°"
                : rawUnit == "metres" || rawUnit == "meters" ? "m"
                : rawUnit == "centimetres" || rawUnit == "centimeters" ? "cm"
                : rawUnit;
            if (baseTitle.IndexOf(rawUnit, StringComparison.OrdinalIgnoreCase) >= 0 ||
                baseTitle.EndsWith(" " + shortUnit, StringComparison.OrdinalIgnoreCase))
                return baseTitle;
            return $"{baseTitle} ({shortUnit})";
        }
        private static string AgentCountKey(JObject payload) => HasValue(payload, "agentCount") ? "agentCount" : HasValue(payload, "numberOfLocusts") ? "numberOfLocusts" : "agentCount";
        private static string AgentSpeedKey(JObject payload) => HasValue(payload, "agentSpeed") ? "agentSpeed" : HasValue(payload, "locustSpeed") ? "locustSpeed" : HasValue(payload, "locoSpeed") ? "locoSpeed" : "agentSpeed";

        internal static IEnumerable<string> DisplayKeys(JObject owner, JObject schema)
        {
            return owner.Properties().Select(p => p.Name)
                .Concat((schema["properties"] as JObject ?? new JObject()).Properties()
                    .Where(p => p.Value["default"] != null && p.Value["default"].Type != JTokenType.Null).Select(p => p.Name))
                .Where(k => k != "title" && k != "comments" && k != "description").Distinct();
        }

        // Cross-file compatibility entry points used by Apparatus.cs, Overlay.cs, and Builder.cs
        private void Section(VisualElement target, string title, string icon, JObject owner, JObject schema, string[] prefix, IEnumerable<string> keys, bool hideInapplicable = true)
        {
            var names = keys.Where(k => owner[k] != null || schema["properties"]?[k] != null).Distinct().ToList();
            if (names.Count == 0) return;
            var section = new VisualElement();
            section.AddToClassList("settings-section");
            target.Add(section);
            var head = Row("section-heading");
            section.Add(head);
            head.Add(new WorkbenchIcon(icon));
            head.Add(new Label(title));
            var grid = new VisualElement();
            grid.AddToClassList("settings-grid");
            section.Add(grid);
            foreach (string key in names)
                grid.Add(Setting(selected, prefix.Concat(new[] { key }).ToArray(), ConfigSchema.Child(schema, key), owner, schema));
        }

        private VisualElement Setting(ConfigDocument doc, string[] parts, JObject schema, JObject owner, JObject ownerSchema)
        {
            string key = parts.Last();
            JToken value = ConfigDocument.At(doc.Root, parts);
            JToken shown = ConfigSchema.EffectiveValue(value, schema);

            // Handle structured nested objects cleanly via progressive disclosure (used by Rig Setup telemetry / overheadCamera / manualControls)
            if (shown is JObject nested &&
                key != StimulusResolutionConfig.Field &&
                key != "modelAppearance" &&
                key != "position" &&
                !(new[] { "x", "y", "z" }.All(k => nested[k] != null) && nested.Properties().All(p => new[] { "x", "y", "z" }.Contains(p.Name))) &&
                !(new[] { "r", "g", "b" }.All(k => nested[k] != null)))
            {
                string flag = schema["properties"]?["enabled"] != null || nested["enabled"]?.Type == JTokenType.Boolean
                    ? "enabled"
                    : schema["properties"]?["visible"] != null || nested["visible"]?.Type == JTokenType.Boolean ? "visible" : null;
                bool? enabledFlag = flag != null
                    ? ExperimentBlocks.Flag(nested[flag], ExperimentBlocks.Flag(schema["properties"]?[flag]?["default"], true))
                    : (bool?)null;

                string cardId = doc.Path + "|nested|" + string.Join("/", parts);
                bool isOpen = expandedSections.Contains(cardId);
                var handle = WorkbenchComponents.SchemaSectionCard(
                    title: Pretty(key),
                    schemaKey: key,
                    isExpanded: isOpen,
                    onToggleExpand: next => { if (next) expandedSections.Add(cardId); else expandedSections.Remove(cardId); },
                    isEnabled: enabledFlag,
                    onToggleEnabled: flag != null ? (Action<bool>)(v => StudioEdit(doc, r => AssignAt(r, parts.Concat(new[] { flag }).ToArray(), new JValue(v)), false)) : null,
                    name: "setting-" + string.Join("-", parts),
                    tooltip: ConfigParameterHelp.Description(key, parts, schema));

                var subKeys = DisplayKeys(nested, schema).Where(p => p != flag).ToList();
                for (int i = 0; i < subKeys.Count; i++)
                {
                    string prop = subKeys[i];
                    handle.Body.Add(Setting(doc, parts.Concat(new[] { prop }).ToArray(), ConfigSchema.Child(schema, prop), nested, schema));
                }

                if (flag != null)
                {
                    BindViewState(handle.Root, () =>
                    {
                        bool en = ExperimentBlocks.Flag(ConfigDocument.At(doc.Root, parts)?[flag], ExperimentBlocks.Flag(schema["properties"]?[flag]?["default"], true));
                        handle.SetEnabledState(en);
                    });
                }
                return handle.Root;
            }

            var setting = new VisualElement { name = "setting-" + string.Join("-", parts) };
            setting.AddToClassList("studio-setting");
            var label = Row("setting-label");
            setting.Add(label);
            var caption = new Label(key == "mirrorSpawn" ? "Tracked start layout" : key == "seamlessPeriodicView" ? "See-through boundaries" : Pretty(key));
            caption.AddToClassList("setting-title");
            label.Add(caption);

            string unit = (string)schema["x-ui"]?["unit"];
            if (!string.IsNullOrEmpty(unit)) label.Add(Pill(unit, "unit-pill"));

            setting.tooltip = ConfigParameterHelp.Description(key, parts, schema);
            caption.tooltip = setting.tooltip;
            if (WorkbenchTooltips.NeedsHelpBadge(key))
                label.Add(WorkbenchTooltips.CreateHelpBadge(setting.tooltip));

            if (value != null && ConfigSchema.Validate(value, schema).Count > 0)
            {
                var fallback = Pill("Check JSON", "warm-pill");
                fallback.tooltip = "Invalid value in JSON; edit to repair before starting.";
                label.Add(fallback);
                BindViewState(fallback, () => fallback.style.visibility = ConfigSchema.Validate(ConfigDocument.At(doc.Root, parts), schema).Count > 0 ? Visibility.Visible : Visibility.Hidden);
            }

            if (key == "agentGroups" && schema["items"] is JObject)
            {
                BuildSwarmGroups(setting, doc, parts, schema);
            }
            else if (key == "modelAppearance" && schema["properties"] != null)
            {
                setting.AddToClassList("surface-setting");
                BuildSurfaceControls(setting, schema, parts);
            }
            else if (TryVisibilityControl(doc, parts, out var visibilityControl))
            {
                setting.AddToClassList("visibility-setting");
                setting.Add(visibilityControl);
            }
            else if (key == "position" && shown is JObject dualPos && schema["properties"]?["radius"] != null && schema["properties"]?["x"] != null)
            {
                BuildDualPositionControls(setting, label, doc, parts, schema, dualPos);
            }
            else
            {
                if (IsPathSetting(key)) setting.AddToClassList("path-setting");
                setting.Add(BuildScalarControlForSchemaRow(doc, parts, key, value, shown, schema, owner));
            }

            BindViewState(setting, () =>
            {
                var currentOwner = ConfigSchema.EffectiveValue(ConfigDocument.At(doc.Root, parts.Take(parts.Length - 1).ToArray()), ownerSchema, true);
                bool active = ConfigSchema.Enabled(currentOwner, ownerSchema, key, Context) && ConfigSchema.Visible(currentOwner, ownerSchema, key, Context);
                if ((key == "agentCount" || key == "numberOfLocusts" || key == "density") &&
                    currentOwner?["agentGroups"] is JArray groups && groups.Count > 0) active = false;
                if ((key == "modelAppearance" || key == "modelPath") && string.Equals((string)currentOwner?["agentVisual"], "Bogong", StringComparison.OrdinalIgnoreCase)) active = false;
                if (key=="kannadiTilePrefab" && (!string.IsNullOrWhiteSpace(currentOwner?["kannadiModelPath"]?.ToString()) || !string.IsNullOrWhiteSpace(currentOwner?["modelPath"]?.ToString()))) active = false;
                if ((key=="type"||key=="material") && ChoiceAssetCatalog.IsObjectField(parts) && currentOwner?["modelPath"] is JValue modelPath && modelPath.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)modelPath)) active = false;
                setting.SetEnabled(active);
            });

            if (!buildingObjectCard) AddObjectPreview(setting, doc, parts);
            return setting;
        }

        internal void BuildDualPositionControls(VisualElement setting, VisualElement labelRow, ConfigDocument doc, string[] parts, JObject schema, JObject shown)
        {
            setting.AddToClassList("vector-setting");
            var rawPos = ConfigDocument.At(doc.Root, parts) as JObject;
            bool isCartesian = rawPos != null && rawPos["x"] != null && rawPos["x"].Type != JTokenType.Null && rawPos["z"] != null && rawPos["z"].Type != JTokenType.Null;

            var modeBar = Row("segmented-bar");
            modeBar.style.marginRight = 8;
            var polBtn = Button("Polar (r, θ°)", () => StudioEdit(doc, r =>
            {
                var ownerObj = ConfigDocument.At(r, parts.Take(parts.Length - 1).ToArray()) as JObject;
                if (ownerObj == null) return;
                ArenaGeometryMath.ResolveObjectPlanarPose(ownerObj, out _, out double cy, out _, out double cr, out double ca, out _, out _);
                ArenaGeometryMath.ApplyPolarPlacement(ownerObj, cr, ca, cy);
            }, true), "segment-button");
            polBtn.EnableInClassList("is-selected", !isCartesian);
            polBtn.tooltip = "Edit cylindrical polar coordinates (R = radial distance, θ° = clockwise from +Z North, H = height).";

            var xyzBtn = Button("XYZ", () => StudioEdit(doc, r =>
            {
                var ownerObj = ConfigDocument.At(r, parts.Take(parts.Length - 1).ToArray()) as JObject;
                ArenaGeometryMath.ResolveObjectPlanarPose(ownerObj, out double cx, out double cy, out double cz, out _, out _, out _, out _);
                AssignAt(r, parts, new JObject
                {
                    ["x"] = new JRaw(Math.Round(cx, 6).ToString("0.######", CultureInfo.InvariantCulture)),
                    ["y"] = new JRaw(Math.Round(cy, 6).ToString("0.######", CultureInfo.InvariantCulture)),
                    ["z"] = new JRaw(Math.Round(cz, 6).ToString("0.######", CultureInfo.InvariantCulture))
                });
            }, true), "segment-button");
            xyzBtn.EnableInClassList("is-selected", isCartesian);
            xyzBtn.tooltip = "Edit Cartesian world coordinates (X = East, Y = Height, Z = North).";

            modeBar.Add(polBtn);
            modeBar.Add(xyzBtn);
            labelRow.Add(modeBar);

            var vector = Row("vector-controls");
            setting.Add(vector);
            if (isCartesian)
            {
                foreach (string axis in new[] { "x", "y", "z" })
                {
                    var component = Row("vector-axis");
                    vector.Add(component);
                    var axisSchema = ConfigSchema.Child(schema, axis);
                    JToken axisVal = rawPos?[axis] != null && rawPos[axis].Type != JTokenType.Null ? rawPos[axis] : new JRaw("0");
                    var field = NumberControl(axisVal, axisSchema, axis, v => StudioEdit(doc, r =>
                    {
                        if (!(ConfigDocument.At(r, parts) is JObject curObj)) { curObj = new JObject(); AssignAt(r, parts, curObj); }
                        if (curObj["x"] == null || curObj["x"].Type == JTokenType.Null) curObj["x"] = new JRaw("0");
                        if (curObj["y"] == null || curObj["y"].Type == JTokenType.Null) curObj["y"] = new JRaw("0");
                        if (curObj["z"] == null || curObj["z"].Type == JTokenType.Null) curObj["z"] = new JRaw("0");
                        curObj[axis] = v;
                    }, false), false, 64);
                    field.tooltip = ConfigParameterHelp.Description(axis, parts.Concat(new[] { axis }).ToArray(), axisSchema);
                    component.Add(new Label(axis.ToUpperInvariant()));
                    component.Add(field);
                }
            }
            else
            {
                foreach (var (fieldKey, shortCaption) in new[] { ("radius", "r"), ("angle", "θ°"), ("height", "h") })
                {
                    string propName = fieldKey;
                    var component = Row("vector-axis");
                    vector.Add(component);
                    var propSchema = ConfigSchema.Child(schema, propName);
                    JToken propVal = (rawPos?[propName] ?? shown[propName]) ?? new JRaw("0");
                    if (propVal.Type == JTokenType.Null) propVal = new JRaw("0");
                    var field = NumberControl(propVal, propSchema, propName, v => StudioEdit(doc, r =>
                    {
                        if (!(ConfigDocument.At(r, parts) is JObject curObj)) { curObj = new JObject(); AssignAt(r, parts, curObj); }
                        curObj[propName] = v;
                        curObj["x"] = JValue.CreateNull();
                        curObj["y"] = JValue.CreateNull();
                        curObj["z"] = JValue.CreateNull();
                    }, false), false, 64);
                    field.tooltip = ConfigParameterHelp.Description(propName, parts.Concat(new[] { propName }).ToArray(), propSchema);
                    component.Add(new Label(shortCaption));
                    component.Add(field);
                }
            }
        }

        private void BuildSwarmGroups(VisualElement setting, ConfigDocument document, string[] groupPath, JObject schema)
        {
            JArray Groups(JToken root) => ConfigDocument.At(root, groupPath) as JArray;
            var groups = Groups(document.Root);
            var itemSchema = ConfigSchema.Child(schema, "", true);
            var countSchema = ConfigSchema.Child(itemSchema, "count");
            var appearanceSchema = ConfigSchema.Child(itemSchema, "appearance");
            var offsetSchema = ConfigSchema.Child(itemSchema, "spawnOffset");

            var toolbar = Row("swarm-group-toolbar");
            setting.Add(toolbar);
            var add = StudioButton("Add Group", "plus", () => StudioEdit(document, root =>
            {
                if (Groups(root) == null) AssignAt(root, groupPath, new JArray());
                Groups(root).Add(ConfigSchema.NewValue(itemSchema));
            }), "quiet");
            add.name = "add-swarm-group";
            toolbar.Add(add);
            if (groups == null || groups.Count == 0) return;

            setting.AddToClassList("swarm-group-setting");
            var summaryLbl = new Label { name = "swarm-group-total" };
            summaryLbl.AddToClassList("quiet-hint");
            toolbar.Add(summaryLbl);
            BindViewState(summaryLbl, () =>
            {
                var current = Groups(document.Root);
                if (current == null) { summaryLbl.text = ""; return; }
                long total = 0;
                foreach (var item in current)
                {
                    JToken count = (item as JObject)?["count"] ?? countSchema["default"];
                    if (!(item is JObject) || !int.TryParse(count?.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n <= 0)
                    {
                        summaryLbl.text = current.Count + " groups · check counts";
                        return;
                    }
                    total += n;
                }
                summaryLbl.text = current.Count + (current.Count == 1 ? " group · " : " groups · ") + total + " agents/rig";
            });

            var cards = Row("swarm-group-grid");
            setting.Add(cards);
            for (int index = 0; index < groups.Count; index++)
            {
                int slot = index;
                string[] itemPath = groupPath.Concat(new[] { slot.ToString(CultureInfo.InvariantCulture) }).ToArray();
                var item = groups[slot] as JObject;
                var card = new VisualElement { name = "swarm-group-" + slot };
                card.AddToClassList("swarm-group-card");
                cards.Add(card);
                var header = Row("swarm-group-header");
                card.Add(header);
                header.Add(new Label("Group " + (slot + 1)));
                header.Add(IconButton("copy", "Duplicate group " + (slot + 1), () => StudioEdit(document, root => Groups(root).Insert(slot + 1, Groups(root)[slot].DeepClone()))));
                header.Add(IconButton("trash", "Remove group " + (slot + 1), () => StudioEdit(document, root => Groups(root).RemoveAt(slot))));
                void SetValue(string[] keys, JToken val) => StudioEdit(document, root =>
                {
                    if (!(Groups(root)[slot] is JObject)) Groups(root)[slot] = new JObject();
                    AssignAt(root, itemPath.Concat(keys).ToArray(), val);
                }, false);

                var values = Row("swarm-group-values");
                card.Add(values);
                JToken shownCount = ConfigSchema.EffectiveValue(item?["count"], countSchema) ?? new JValue(128);
                AddSwarmGroupField(values, "Count", NumberControl(shownCount, countSchema, "count", v => SetValue(new[] { "count" }, v), false, 78));
                JToken shownAppearance = ConfigSchema.EffectiveValue(item?["appearance"], appearanceSchema) ?? new JValue("Stock");
                if (shownAppearance.Type == JTokenType.Raw && int.TryParse(shownAppearance.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int choice))
                    shownAppearance = new JValue(choice);
                if (appearanceSchema["enum"] is JArray options)
                {
                    var appearance = EnumControl(options, shownAppearance, v => SetValue(new[] { "appearance" }, v));
                    appearance.name = "swarm-group-appearance-" + slot;
                    AddSwarmGroupField(values, "Appearance", appearance);
                }

                var offsets = Row("swarm-group-values");
                card.Add(offsets);
                foreach (string axis in new[] { "x", "y", "z" })
                {
                    var axisSchema = ConfigSchema.Child(offsetSchema, axis);
                    JToken axisValue = ConfigSchema.EffectiveValue((item?["spawnOffset"] as JObject)?[axis], axisSchema) ?? new JValue(0);
                    var field = NumberControl(axisValue, axisSchema, axis, v => SetValue(new[] { "spawnOffset", axis }, v), false, 72);
                    AddSwarmGroupField(offsets, "Offset " + axis.ToUpperInvariant(), field);
                }
            }
        }

        private static void AddSwarmGroupField(VisualElement target, string label, VisualElement control)
        {
            var field = new VisualElement();
            field.AddToClassList("swarm-group-field");
            var caption = new Label(label);
            caption.AddToClassList("swarm-group-label");
            field.Add(caption);
            field.Add(control);
            target.Add(field);
        }

        private static bool IsPathSetting(string key) =>
            key.EndsWith("File", StringComparison.Ordinal) || key.EndsWith("Path", StringComparison.Ordinal) || key == "design";

        private static JToken NewSettingValue(string key, JObject owner, JObject schema)
        {
            if (key == "nearClipMetres") return new JValue(0.001);
            if (key == "farClipMetres") return new JValue(10);
            if (key == "boundaryLengthX" || key == "boundaryLengthZ") return new JValue(200);
            if (key != "spawnAreaSize" && key != "spawnVolumeSize" && key != "boundaryHeight") return ConfigSchema.NewValue(schema);
            double x = ExperimentBlocks.Number(owner["boundaryLengthX"], 200);
            double z = ExperimentBlocks.Number(owner["boundaryLengthZ"], 200);
            double y = ExperimentBlocks.Number(owner["boundaryHeight"], Math.Min(x, z));
            double side = Math.Min(1, Math.Min(x, Math.Min(y, z)));
            if (key == "boundaryHeight") return new JValue(ExperimentBlocks.Number((owner["spawnVolumeSize"] as JObject)?["y"],
                ExperimentBlocks.Number(owner["spawnAreaSize"], Math.Min(200, Math.Min(x, z)))));
            if (key == "spawnAreaSize") return new JValue(side);
            if (key == "spawnVolumeSize") return new JObject { ["x"] = side, ["y"] = side, ["z"] = side };
            return ConfigSchema.NewValue(schema);
        }

        internal void BuildGroundControls(VisualElement parent, ConfigDocument document, JObject payload, string[] prefix, JObject schema)
        {
            var groundPath = prefix.Concat(new[] { LocustGroundConfig.Field }).ToArray();
            var ground = payload[LocustGroundConfig.Field] as JObject ?? new JObject();
            Enum.TryParse((string)ground["texture"], true, out LocustGroundTexture savedTexture);

            var card = PersistentSchemaCard(
                parent,
                "ground-appearance",
                "Ground Surface",
                LocustGroundConfig.Field,
                defaultExpanded: ground.HasValues,
                icon: "palette",
                wide: true,
                name: "appearance-ground");

            var textures = new List<string> { "Scene default (dry grass)", "Sand", "Grass", "Custom image…" };
            var customFiles = new List<string>();
            string directory = Path.Combine(RuntimePaths.ConfigRoot, "GroundTextures");
            if (Directory.Exists(directory))
            {
                customFiles.AddRange(Directory.EnumerateFiles(directory)
                    .Where(file => new[] { ".png", ".jpg", ".jpeg" }.Contains(Path.GetExtension(file), StringComparer.OrdinalIgnoreCase))
                    .Select(Path.GetFileName)
                    .OrderBy(file => file, StringComparer.OrdinalIgnoreCase));
            }
            const int customIndex = (int)LocustGroundTexture.Custom;
            textures.AddRange(customFiles.Select(file => "GroundTextures/" + file));
            string savedPath = (string)ground["groundTexturePath"];
            int choice = Enum.IsDefined(typeof(LocustGroundTexture), savedTexture) ? (int)savedTexture : 0;
            if (choice == customIndex && !string.IsNullOrWhiteSpace(savedPath))
            {
                if (!textures.Contains(savedPath)) textures.Add(savedPath);
                choice = textures.IndexOf(savedPath);
            }
            var picker = new DropdownField(textures, choice)
            {
                name = "ground-texture",
                tooltip = "Choose a stock ground surface or add a PNG/JPEG under Config/GroundTextures."
            };
            picker.style.width = 240;

            void SelectGround(LocustGroundTexture texture, string reference)
            {
                StudioEdit(document, root =>
                {
                    AssignAt(root, groundPath.Concat(new[] { "texture" }).ToArray(), new JValue(texture.ToString()));
                    var settings = (JObject)ConfigDocument.At(root, groundPath);
                    if (reference == null) settings.Remove("groundTexturePath");
                    else settings["groundTexturePath"] = reference;
                });
            }

            picker.RegisterValueChangedCallback(eventArgs => Guard(() =>
            {
                RequireApplied();
                int index = textures.IndexOf(eventArgs.newValue);
                if (index < customIndex) SelectGround((LocustGroundTexture)index, null);
                else if (index > customIndex) SelectGround(LocustGroundTexture.Custom, eventArgs.newValue);
                else
                {
                    picker.SetValueWithoutNotify(textures[choice]);
                    var dialog = OpenModal("Choose Ground Texture", "Use a PNG or JPEG image. MATREX archives it with the recording.");
                    dialog.AddToClassList("small-dialog");
                    var input = new TextField("Image path") { value = savedPath ?? "" };
                    dialog.Add(input);
                    var format = new DropdownField(new List<string> { "png", "jpg", "jpeg" }, 0);
                    var browse = Row();
                    browse.Add(format);
                    browse.Add(StudioButton("Browse…", "file", () => BrowseFile("Open ground texture", format.value, file => input.value = file), "quiet"));
                    dialog.Add(browse);
                    dialog.Add(StudioButton("Use texture", "image", () =>
                    {
                        RequireApplied();
                        string reference = input.value.Trim();
                        ModelTextureLibrary.ValidateReference(reference);
                        if (!File.Exists(ExperimentConfigFiles.Resolve(reference)))
                            throw new ArgumentException("Choose an existing ground image.");
                        CloseModal();
                        SelectGround(LocustGroundTexture.Custom, reference);
                    }, "primary"));
                }
            }));

            card.Body.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                "Ground surface",
                picker,
                null,
                groundPath,
                schema)));

            var txSchema = ConfigSchema.Child(schema, "tilingX");
            var tySchema = ConfigSchema.Child(schema, "tilingY");
            var txCtrl = BoundOptionalText(document, groundPath.Concat(new[] { "tilingX" }).ToArray(), "Material default",
                entered => StudioEdit(document, r => AssignAt(r, groundPath.Concat(new[] { "tilingX" }).ToArray(), LosslessJson.Parse(entered)), false),
                () => StudioEdit(document, r => (ConfigDocument.At(r, groundPath) as JObject)?.Remove("tilingX"), false),
                "ground-tiling-x", width: 120f);
            var tyCtrl = BoundOptionalText(document, groundPath.Concat(new[] { "tilingY" }).ToArray(), "Material default",
                entered => StudioEdit(document, r => AssignAt(r, groundPath.Concat(new[] { "tilingY" }).ToArray(), LosslessJson.Parse(entered)), false),
                () => StudioEdit(document, r => (ConfigDocument.At(r, groundPath) as JObject)?.Remove("tilingY"), false),
                "ground-tiling-y", width: 120f);
            card.Body.Add(WorkbenchComponents.FormPairRow("Tiling X", txCtrl, "Tiling Y", tyCtrl, isLast: true));

            BindViewState(card.Root, () =>
            {
                var cur = ConfigDocument.At(document.Root, groundPath) as JObject;
                string tex = (string)cur?["texture"] ?? "Default";
                card.SetSummary(tex == "Default" ? "Scene default" : tex);
            });
        }

        private void BuildNightSkyLocationPresets(VisualElement parent, ConfigDocument doc, string[] skyParts)
        {
            var presets = new (string label, double lat, double lon, double utc)[]
            {
                ("Custom / saved coordinates", 0, 0, 0),
                ("Selwyn / Adaminaby, NSW (−35.89°, 148.45°, UTC+11)", -35.89, 148.45, 11),
                ("Col de Jaman, Swiss Alps (46.45°, 6.99°, UTC+2)", 46.452, 6.994, 2),
                ("Chamonix, French Alps (45.92°, 6.87°, UTC+2)", 45.9237, 6.8694, 2),
                ("Konstanz, Germany (47.69°, 9.19°, UTC+1)", 47.6896, 9.1881, 1),
                ("Lund, Sweden (55.70°, 13.19°, UTC+1)", 55.7047, 13.191, 1)
            };
            int MatchPreset(JObject skyObj)
            {
                if (skyObj == null) return 0;
                double lat = ExperimentBlocks.Number(skyObj["latitude"], 999), lon = ExperimentBlocks.Number(skyObj["longitude"], 999);
                for (int i = 1; i < presets.Length; i++)
                    if (Math.Abs(lat - presets[i].lat) < 0.15 && Math.Abs(lon - presets[i].lon) < 0.15) return i;
                return 0;
            }
            var initialSky = ConfigDocument.At(doc.Root, skyParts) as JObject;
            var labels = presets.Select(p => p.label).ToList();
            var picker = new DropdownField("Field site preset", labels, MatchPreset(initialSky))
            {
                name = "night-sky-site-preset",
                tooltip = "Quick-fill astronomical coordinates and UTC offset for research field stations, or keep custom coordinates."
            };
            picker.RegisterValueChangedCallback(e => Guard(() =>
            {
                RequireApplied();
                int idx = labels.IndexOf(e.newValue);
                if (idx <= 0) return;
                var chosen = presets[idx];
                StudioEdit(doc, r =>
                {
                    if (!(ConfigDocument.At(r, skyParts) is JObject skyObj))
                    {
                        skyObj = new JObject();
                        AssignAt(r, skyParts, skyObj);
                    }
                    skyObj["latitude"] = new JRaw(chosen.lat.ToString("0.######", CultureInfo.InvariantCulture));
                    skyObj["longitude"] = new JRaw(chosen.lon.ToString("0.######", CultureInfo.InvariantCulture));
                    skyObj["utcOffsetHours"] = new JRaw(chosen.utc.ToString("0.##", CultureInfo.InvariantCulture));
                    skyObj.Remove("utcOffsetMinutes");
                }, false);
            }));
            BindViewState(picker, () => picker.SetValueWithoutNotify(labels[MatchPreset(ConfigDocument.At(doc.Root, skyParts) as JObject)]));
            parent.Add(picker);
        }

        private VisualElement NumberControl(JToken value, JObject schema, string key, Action<JToken> commit, bool allowSlider = true, float inputWidth = 112)
        {
            var control = new VisualElement();
            control.AddToClassList("number-control");
            var spin = Row("spin-box");
            static string InvariantJsonNumber(JToken tok) =>
                tok == null ? "0" :
                (tok.Type == JTokenType.Float || tok.Type == JTokenType.Integer) ? tok.ToString(Formatting.None) :
                tok.ToString();
            control.Add(spin);
            string initialNumberText = InvariantJsonNumber(value);
            var input = new TextField { value = initialNumberText, isDelayed = true, name = "number-" + key };
            input.AddToClassList("exact-number");
            spin.Add(input);
            string lastValidText = initialNumberText;
            input.style.width = inputWidth;
            Slider slider = null;
            IVisualElementScheduledItem pending = null;
            JToken draft = null;
            Action flush = () =>
            {
                if (draft == null) return;
                var number = draft;
                draft = null;
                numberDrafts.Remove(control);
                Guard(() => { commit(number); lastValidText = InvariantJsonNumber(number); MarkEditorCommitted(input, lastValidText); });
                RefreshSaveAvailability();
            };
            var range = schema["x-ui"]?["slider"] as JObject;
            bool integer = ConfigSchema.Types(schema).Contains("integer") ||
                (schema["type"] == null && LosslessJson.Kind(value) == "integer");
            string step = integer ? "1" : (range?["step"] != null ? InvariantJsonNumber(range["step"]) : "0.1");
            Action<int, int> increment = (direction, power) => Guard(() =>
            {
                pending?.Pause();
                draft = null;
                numberDrafts.Remove(control);
                textDrafts.Remove(input);
                FlushEditorDrafts();
                var current = LosslessJson.Parse(input.value);
                JToken next = JsonNumberStepper.Step(current, step, direction, power);
                commit(next);
                string nextText = InvariantJsonNumber(next);
                input.SetValueWithoutNotify(nextText);
                lastValidText = nextText;
                MarkEditorCommitted(input, lastValidText);
                if (slider != null) slider.SetValueWithoutNotify((float)ExperimentBlocks.Number(next));
            });
            var arrows = new VisualElement();
            arrows.AddToClassList("spin-arrows");
            spin.Add(arrows);
            var up = IconButton("up", "Increase " + Pretty(key), () => increment(1, 0));
            up.name = "spin-up-" + key;
            var down = IconButton("down", "Decrease " + Pretty(key), () => increment(-1, 0));
            down.name = "spin-down-" + key;
            arrows.Add(up);
            arrows.Add(down);
            input.RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.UpArrow && evt.keyCode != KeyCode.DownArrow) return;
                increment(evt.keyCode == KeyCode.UpArrow ? 1 : -1, evt.shiftKey ? 1 : evt.altKey && !integer ? -1 : 0);
                input.panel?.focusController?.IgnoreEvent(evt);
                evt.StopImmediatePropagation();
            }, TrickleDown.TrickleDown);
            spin.RegisterCallback<WheelEvent>(evt =>
            {
                if (input.panel?.focusController.focusedElement != input && !input.Contains(input.panel?.focusController.focusedElement as VisualElement)) return;
                increment(evt.delta.y < 0 ? 1 : -1, evt.shiftKey ? 1 : 0);
                evt.StopPropagation();
            });
            control.tooltip = "Exact number · ↑/↓ or arrows to step · Shift ×10 · Alt ÷10 · wheel when focused";
            bool forceSlider = ExperimentBlocks.Flag(schema["x-ui"]?["forceSlider"]);
            bool usefulSlider = forceSlider || new[]
            {
                "gain", "autopilotSpeed", "locustSpeed", "locustSpeedStdDev", "windSpeed", "kappa", "kappaElevation",
                "angularSizeDegrees", "contrast", "dutyCycle", "wingOpacity", "exposure", "faintDetailCutoff",
                "aggressiveness", "flickerDutyCycle", "metallic", "smoothness", "startGray", "grayStep"
            }.Contains(key);
            if (allowSlider && usefulSlider && !integer && range != null && double.TryParse(InvariantJsonNumber(value), NumberStyles.Float, CultureInfo.InvariantCulture, out double n) && !double.IsInfinity(n))
            {
                control.AddToClassList("with-slider");
                double min = (double)range["min"], max = (double)range["max"], sliderStep = (double?)range["step"] ?? 0.01;
                slider = new Slider((float)min, (float)max) { name = "slider-" + key };
                slider.SetValueWithoutNotify((float)Math.Max(min, Math.Min(max, n)));
                control.Add(slider);
                if (n < min || n > max)
                {
                    var outside = new Label("Outside slider range · exact value retained");
                    outside.AddToClassList("key-hint");
                    control.Add(outside);
                }
                slider.RegisterValueChangedCallback(e =>
                {
                    double chosen = Math.Round(Math.Round(e.newValue / sliderStep) * sliderStep, 6);
                    string text = chosen.ToString("0.######", CultureInfo.InvariantCulture);
                    input.SetValueWithoutNotify(text);
                    draft = new JRaw(text);
                    numberDrafts.Add(control);
                    RefreshSaveAvailability();
                    pending?.Pause();
                    pending = control.schedule.Execute(flush).StartingIn(180);
                });
                slider.RegisterCallback<PointerUpEvent>(_ => flush());
                slider.RegisterCallback<FocusOutEvent>(_ => flush());
            }
            BindDelayedText(input, text =>
            {
                pending?.Pause();
                draft = null;
                numberDrafts.Remove(control);
                textDrafts.Remove(input);
                try
                {
                    JToken parsed = LosslessJson.Parse(text);
                    string kind = LosslessJson.Kind(parsed);
                    if (kind != "integer" && kind != "number") throw new ArgumentException("Enter a JSON number.");
                    commit(parsed);
                    lastValidText = parsed.ToString();
                    if (slider != null) slider.SetValueWithoutNotify((float)ExperimentBlocks.Number(parsed));
                }
                catch
                {
                    input.SetValueWithoutNotify(lastValidText);
                    throw;
                }
            });
            control.RegisterCallback<DetachFromPanelEvent>(_ => { numberFlushes.Remove(flush); numberDrafts.Remove(control); });
            numberFlushes.Add(flush);
            return control;
        }

        private readonly List<Action> numberFlushes = new List<Action>();
        private readonly List<Action> enableUpdates = new List<Action>();
        private void FlushNumbers() { foreach (var flush in numberFlushes.ToArray()) flush(); }

        private void RefreshStudioValues()
        {
            var timing = body.Q<VisualElement>("timing-warnings");
            if (timing != null) PopulateTimingWarnings(timing, selected);
            var duration = inspector.Q<Label>(className: "overview-duration");
            var total = body.Q<Label>("sequence-total-duration");
            if (duration != null || total != null)
            {
                string value = SequenceDuration();
                if (duration != null) duration.text = value;
                if (total != null) total.text = value + " total";
            }
            var effects = inspector.Q<Label>("config-effects");
            if (effects != null) effects.text = ExperimentBlocks.Describe(EditingPayload());
            foreach (var update in enableUpdates.ToArray()) update();
            var sync = inspector.Q<Label>("system-sync");
            if (sync != null) sync.text = SystemSyncSummary();
            var display = inspector.Q<Label>("system-display");
            if (display != null) display.text = SystemDisplaySummary();
            ScheduleBlockItemsRefresh();
        }

        private void BuildSystemEditor() { BuildApparatusEditor(); }
    }
}
