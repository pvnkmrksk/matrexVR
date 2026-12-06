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
        private int focusedDynamicStepIndex;
        private int? pendingScrollToDynamicStepIndex;
        private Action refreshDynamicVisualStage;

        private void FocusDynamicStep(int index, bool expandAndScroll = false)
        {
            focusedDynamicStepIndex = index;
            if (expandAndScroll && selected != null)
            {
                if (index < 0)
                {
                    expandedSections.Remove(selected.Path + "|card|dyn-intertrial:closed");
                    expandedSections.Add(selected.Path + "|card|dyn-intertrial");
                }
                else
                {
                    expandedSections.Remove(selected.Path + "|card|dyn-steps:closed");
                    expandedSections.Add(selected.Path + "|card|dyn-steps");
                    expandedSections.Remove(selected.Path + "|item|dynamic-step-" + index + ":closed");
                    expandedSections.Add(selected.Path + "|item|dynamic-step-" + index);
                    pendingScrollToDynamicStepIndex = index;
                }
                BuildContent();
                return;
            }
            refreshDynamicVisualStage?.Invoke();
        }

        private void BuildDynamicChoiceStudio(VisualElement parent, JObject root, JObject schema)
        {
            var stepsArray = root["steps"] as JArray ?? new JArray();

            // 1. Session Protocol Card
            var sessionCard = PersistentSchemaCard(
                parent,
                "dyn-protocol",
                "Session Protocol",
                "repetitions · sessionSeconds",
                defaultExpanded: true,
                icon: "sequence",
                wide: true,
                name: "dynamic-choice-session-card");

            foreach (string key in new[] { "repetitions", "seed" })
            {
                if (root[key] != null || schema["properties"]?[key] != null)
                    sessionCard.Body.Add(BuildCleanSchemaPropertyRow(selected, new[] { key }, ConfigSchema.Child(schema, key), root, schema));
            }

            string[] deadlinePath = { "sessionSeconds" };
            var deadlineSchema = ConfigSchema.Child(schema, "sessionSeconds");
            var deadlineCtrl = BoundOptionalText(
                selected,
                deadlinePath,
                "No hard stop",
                entered =>
                {
                    JToken parsed = LosslessJson.Parse(entered);
                    string kind = LosslessJson.Kind(parsed);
                    if (kind != "integer" && kind != "number")
                        throw new ArgumentException("Enter a positive duration in seconds.");
                    StudioEdit(selected, r => AssignAt(r, deadlinePath, parsed), false);
                },
                () => StudioEdit(selected, r => ((JObject)r).Remove("sessionSeconds"), false),
                "dynamic-session-seconds",
                ConfigParameterHelp.Description("sessionSeconds", deadlinePath, deadlineSchema),
                188f);
            sessionCard.Body.Add(WorkbenchComponents.FormRow(
                "Session hard stop (s)",
                deadlineCtrl,
                null,
                deadlinePath,
                deadlineSchema,
                isLast: root["sync"] == null));

            if (root["sync"] != null)
                sessionCard.Body.Add(BuildCleanSchemaPropertyRow(selected, new[] { "sync" }, ConfigSchema.Child(schema, "sync"), root, schema, isLast: true));

            BindViewState(sessionCard.Root, () =>
            {
                var cur = (JObject)selected.Root;
                int reps = (int)ExperimentBlocks.Number(cur["repetitions"], 1);
                double limit = ExperimentBlocks.Number(cur["sessionSeconds"], 0);
                sessionCard.SetSummary(limit > 0
                    ? $"{reps} {(reps == 1 ? "rep" : "reps")} · Limit {ExperimentBlocks.Time(limit)}"
                    : $"{reps} {(reps == 1 ? "repetition" : "repetitions")} · Seed {cur["seed"] ?? "auto"}");
            });

            if (schema["properties"]?[LocustGroundConfig.Field] is JObject groundSchema && (root[LocustGroundConfig.Field] != null || groundSchema != null))
                BuildGroundControls(parent, selected, root, Array.Empty<string>(), groundSchema);

            // 2. Progressive Adaptive Staircase Card (adaptiveDecision)
            if (root["adaptiveDecision"] is JObject || schema["properties"]?["adaptiveDecision"] != null)
            {
                var adaptSchema = ConfigSchema.Child(schema, "adaptiveDecision");
                var adaptObj = root["adaptiveDecision"] as JObject;
                bool adaptOn = adaptObj != null && ExperimentBlocks.Flag(adaptObj["enabled"]);

                var adaptCard = PersistentSchemaCard(
                    parent,
                    "dyn-adaptive",
                    "Adaptive Staircase",
                    "adaptiveDecision",
                    defaultExpanded: adaptOn,
                    icon: "auto",
                    isEnabled: adaptOn,
                    onToggleEnabled: on => StudioEdit(selected, r =>
                    {
                        if (!(r["adaptiveDecision"] is JObject existing))
                        {
                            existing = ConfigSchema.NewValue(adaptSchema) as JObject ?? new JObject
                            {
                                ["enabled"] = on,
                                ["startGray"] = new JRaw("0.5"),
                                ["grayStep"] = new JRaw("0.05"),
                                ["controlEvery"] = 5,
                                ["noBarControlSeconds"] = new JRaw("10")
                            };
                            r["adaptiveDecision"] = existing;
                        }
                        existing["enabled"] = on;
                    }, true),
                    wide: true,
                    name: "dynamic-choice-adaptive-card",
                    tooltip: ConfigParameterHelp.Description("adaptiveDecision", new[] { "adaptiveDecision" }, adaptSchema));

                if (adaptObj != null)
                {
                    string[] adaptKeys = { "startGray", "grayStep", "controlEvery", "noBarControlSeconds" };
                    for (int i = 0; i < adaptKeys.Length; i++)
                    {
                        string k = adaptKeys[i];
                        adaptCard.Body.Add(BuildCleanSchemaPropertyRow(selected, new[] { "adaptiveDecision", k },
                            ConfigSchema.Child(adaptSchema, k), adaptObj, adaptSchema, i == adaptKeys.Length - 1));
                    }
                }

                BindViewState(adaptCard.Root, () =>
                {
                    var curA = selected.Root["adaptiveDecision"] as JObject;
                    bool en = curA != null && ExperimentBlocks.Flag(curA["enabled"]);
                    adaptCard.SetEnabledState(en);
                    adaptCard.SetSummary(en
                        ? $"Start {ExperimentBlocks.Number(curA["startGray"], 0.5):0.##} · Step {ExperimentBlocks.Number(curA["grayStep"], 0.05):0.###}"
                        : "Off");
                });
            }

            // 3. Progressive Inter-Trial Baseline Card (intertrial)
            bool hasIntertrial = root["intertrial"] is JObject;
            var itSchema = ConfigSchema.Child(schema, "intertrial");
            var itCard = PersistentSchemaCard(
                parent,
                "dyn-intertrial",
                "Inter-Trial Baseline",
                "intertrial",
                defaultExpanded: hasIntertrial,
                icon: "loop",
                isEnabled: hasIntertrial,
                onToggleEnabled: on => StudioEdit(selected, r =>
                {
                    if (on)
                    {
                        if (!(r["intertrial"] is JObject))
                        {
                            r["intertrial"] = new JObject
                            {
                                ["name"] = "intertrial",
                                ["trigger"] = new JObject { ["type"] = "time", ["seconds"] = new JRaw("5") },
                                ["closedLoopOrientation"] = true,
                                ["closedLoopPosition"] = true,
                                ["objects"] = new JArray()
                            };
                        }
                    }
                    else
                    {
                        r["intertrial"] = JValue.CreateNull();
                    }
                }, true),
                wide: true,
                name: "dynamic-choice-intertrial-card",
                tooltip: ConfigParameterHelp.Description("intertrial", new[] { "intertrial" }, itSchema));

            if (root["intertrial"] is JObject intertrialObj)
            {
                itCard.Body.RegisterCallback<PointerDownEvent>(_ =>
                {
                    if (focusedDynamicStepIndex != -1)
                    {
                        focusedDynamicStepIndex = -1;
                        refreshDynamicVisualStage?.Invoke();
                    }
                }, TrickleDown.TrickleDown);
                BuildDynamicStepRows(itCard.Body, intertrialObj, itSchema, new[] { "intertrial" });
            }

            BindViewState(itCard.Root, () =>
            {
                var curIt = selected.Root["intertrial"] as JObject;
                bool active = curIt != null;
                itCard.SetEnabledState(active);
                if (!active) itCard.SetSummary("Off (back-to-back trials)");
                else
                {
                    string tt = (string)curIt["trigger"]?["type"] ?? "time";
                    string trigSum = string.Equals(tt, "area", StringComparison.OrdinalIgnoreCase)
                        ? "Goal zone"
                        : $"{ExperimentBlocks.Number(curIt["trigger"]?["seconds"], 5):0.##} s";
                    int nObj = (curIt["objects"] as JArray)?.Count ?? 0;
                    itCard.SetSummary($"{trigSum} · {nObj} {(nObj == 1 ? "object" : "objects")}");
                }
            });

            // 4. Trial Conditions Card (steps[])
            var stepItemSchema = ConfigSchema.Child(ConfigSchema.Child(schema, "steps"), "", true);
            var stepsActions = Row();
            var addStep = StudioButton("Add Trial Step", "plus", () => StudioEdit(selected, r =>
            {
                if (!(r["steps"] is JArray arr)) { arr = new JArray(); r["steps"] = arr; }
                arr.Add(new JObject
                {
                    ["name"] = "Step_" + (arr.Count + 1).ToString("00", CultureInfo.InvariantCulture),
                    ["trigger"] = new JObject
                    {
                        ["type"] = "time",
                        ["seconds"] = new JRaw("10"),
                        ["shape"] = "cylinder",
                        ["radius"] = new JRaw("2.5"),
                        ["height"] = new JRaw("5"),
                        ["timeoutSeconds"] = new JRaw("60"),
                        ["advanceOnTrigger"] = true
                    },
                    ["closedLoopOrientation"] = true,
                    ["closedLoopPosition"] = true,
                    ["objects"] = new JArray()
                });
                focusedDynamicStepIndex = arr.Count - 1;
            }), "primary");
            addStep.name = "add-dynamic-step";
            addStep.tooltip = "Append a new trial condition.";
            stepsActions.Add(addStep);

            var stepsCard = PersistentSchemaCard(
                parent,
                "dyn-steps",
                "Trial Conditions",
                "steps[]",
                defaultExpanded: true,
                icon: "object",
                headerActions: stepsActions,
                wide: true,
                name: "dynamic-choice-steps-card");

            BindViewState(stepsCard.Root, () =>
            {
                int count = (selected.Root["steps"] as JArray)?.Count ?? 0;
                stepsCard.SetSummary($"{count} {(count == 1 ? "condition" : "conditions")}");
            });

            if (stepsArray.Count > 0 && focusedDynamicStepIndex >= stepsArray.Count)
                focusedDynamicStepIndex = stepsArray.Count - 1;

            bool expandSteps = stepsArray.Count <= 3;
            for (int index = 0; index < stepsArray.Count; index++)
            {
                if (!(stepsArray[index] is JObject stepObj)) continue;
                int slot = index;
                string[] stepPath = { "steps", slot.ToString(CultureInfo.InvariantCulture) };

                var acc = PersistentAccordionItem(
                    stepsCard.Body,
                    "dynamic-step-" + slot,
                    slot,
                    (string)stepObj["name"] ?? ("Step_" + (slot + 1)),
                    "",
                    defaultExpanded: expandSteps || slot == 0 || pendingScrollToDynamicStepIndex == slot,
                    onMoveUp: slot > 0 ? (Action)(() =>
                    {
                        focusedDynamicStepIndex = slot - 1;
                        StudioEdit(selected, r =>
                        {
                            var arr = r["steps"] as JArray;
                            if (arr == null || slot <= 0 || slot >= arr.Count) return;
                            var tok = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot - 1, tok);
                        });
                    }) : null,
                    onMoveDown: slot < stepsArray.Count - 1 ? (Action)(() =>
                    {
                        focusedDynamicStepIndex = slot + 1;
                        StudioEdit(selected, r =>
                        {
                            var arr = r["steps"] as JArray;
                            if (arr == null || slot < 0 || slot >= arr.Count - 1) return;
                            var tok = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot + 1, tok);
                        });
                    }) : null,
                    onDuplicate: () =>
                    {
                        focusedDynamicStepIndex = slot + 1;
                        StudioEdit(selected, r =>
                        {
                            var arr = r["steps"] as JArray;
                            arr?.Insert(slot + 1, arr[slot].DeepClone());
                        });
                    },
                    onRemove: stepsArray.Count > 1 ? (Action)(() =>
                    {
                        focusedDynamicStepIndex = Math.Max(0, slot - 1);
                        StudioEdit(selected, r =>
                        {
                            var arr = r["steps"] as JArray;
                            if (arr != null && arr.Count > 1) arr.RemoveAt(slot);
                        });
                    }) : null,
                    name: "dynamic-step-" + slot);

                acc.Root.RegisterCallback<PointerDownEvent>(_ =>
                {
                    if (focusedDynamicStepIndex != slot)
                    {
                        focusedDynamicStepIndex = slot;
                        refreshDynamicVisualStage?.Invoke();
                    }
                }, TrickleDown.TrickleDown);

                BindViewState(acc.Root, () =>
                {
                    var curS = ConfigDocument.At(selected.Root, stepPath) as JObject;
                    if (curS == null) return;
                    acc.TitleLabel.text = (string)curS["name"] ?? ("Step_" + (slot + 1));
                    string tt = (string)curS["trigger"]?["type"] ?? "time";
                    string trigCap = string.Equals(tt, "area", StringComparison.OrdinalIgnoreCase)
                        ? $"Goal zone ({(string)curS["trigger"]?["shape"] ?? "box"})"
                        : $"{ExperimentBlocks.Number(curS["trigger"]?["seconds"], 10):0.##} s";
                    int objCount = (curS["objects"] as JArray)?.Count ?? 0;
                    string pathCap = curS["pathGround"] is JObject pg && pg.HasValues
                        ? (ExperimentBlocks.Flag(pg["pathVisible"], true) ? $" · {ExperimentBlocks.Number(pg["openingAngle"], 85):0.#}° fork" : " · No-path")
                        : "";
                    acc.SummaryLabel.text = $"{trigCap} · {objCount} {(objCount == 1 ? "object" : "objects")}" + pathCap;
                });

                var nameField = new TextField
                {
                    value = (string)stepObj["name"] ?? ("Step_" + (slot + 1)),
                    isDelayed = true,
                    name = "dynamic-step-name-" + slot
                };
                nameField.style.width = 220;
                BindDelayedText(nameField, entered => StudioEdit(selected, r => AssignAt(r, stepPath.Concat(new[] { "name" }).ToArray(), new JValue(entered)), false));
                BindViewState(nameField, () => RefreshBoundText(nameField, ConfigDocument.At(selected.Root, stepPath.Concat(new[] { "name" }).ToArray())?.ToString() ?? ""));
                acc.Body.Add(WorkbenchComponents.FormRow(
                    "Condition label",
                    nameField,
                    null,
                    stepPath.Concat(new[] { "name" }).ToArray(),
                    ConfigSchema.Child(stepItemSchema, "name")));

                BuildDynamicStepRows(acc.Body, stepObj, stepItemSchema, stepPath);

                if (pendingScrollToDynamicStepIndex == slot)
                {
                    pendingScrollToDynamicStepIndex = null;
                    acc.Root.schedule.Execute(() => acc.Root.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(acc.Root)).StartingIn(30);
                }
            }
        }

        private void BuildDynamicStepRows(VisualElement container, JObject stepObj, JObject stepSchema, string[] stepPath)
        {
            string[] trigPath = stepPath.Concat(new[] { "trigger" }).ToArray();
            var trigSchema = ConfigSchema.Child(stepSchema, "trigger");
            var trigObj = stepObj["trigger"] as JObject ?? new JObject { ["type"] = "time", ["seconds"] = new JRaw("10") };
            string curTrigType = ((string)trigObj["type"] ?? "time").ToLowerInvariant();
            bool isArea = curTrigType == "area";

            var trigSeg = WorkbenchComponents.SegmentedControl(
                new[] { "Fixed Time (s)", "Spatial Goal Zone" },
                isArea ? 1 : 0,
                idx => StudioEdit(selected, r =>
                {
                    if (!(ConfigDocument.At(r, trigPath) is JObject t))
                    {
                        t = new JObject();
                        AssignAt(r, trigPath, t);
                    }
                    string chosen = idx == 0 ? "time" : "area";
                    t["type"] = chosen;
                    if (chosen == "time" && t["seconds"] == null) t["seconds"] = new JRaw("10");
                    if (chosen == "area")
                    {
                        if (t["shape"] == null) t["shape"] = "cylinder";
                        if (t["radius"] == null) t["radius"] = new JRaw("2.5");
                        if (t["timeoutSeconds"] == null) t["timeoutSeconds"] = new JRaw("60");
                    }
                }, true),
                "dyn-trigger-mode-" + string.Join("-", stepPath));

            container.Add(AllowControlWrap(WorkbenchComponents.FormRow(
                "Advance trigger",
                trigSeg,
                null,
                trigPath,
                trigSchema)));

            string[] trigFields = isArea
                ? new[] { "shape", "areaTag", "radius", "height", "size", "timeoutSeconds", "advanceOnTrigger", "triggerOnExit" }
                : new[] { "seconds" };
            foreach (string key in trigFields)
            {
                if (trigObj[key] != null || trigSchema["properties"]?[key] != null)
                    container.Add(BuildCleanSchemaPropertyRow(selected, trigPath.Concat(new[] { key }).ToArray(),
                        ConfigSchema.Child(trigSchema, key), trigObj, trigSchema));
            }

            foreach (string key in new[] { "closedLoopOrientation", "closedLoopPosition", "randomInitialRotation", "swapAfterSeconds" })
            {
                if (stepObj[key] != null || stepSchema["properties"]?[key] != null)
                    container.Add(BuildCleanSchemaPropertyRow(selected, stepPath.Concat(new[] { key }).ToArray(),
                        ConfigSchema.Child(stepSchema, key), stepObj, stepSchema));
            }

            if (stepObj["pathGround"] is JObject pathGroundObj && pathGroundObj.HasValues)
            {
                container.Add(WorkbenchComponents.GroupEyebrow("Walking Corridor"));
                var pgSchema = ConfigSchema.Child(stepSchema, "pathGround");
                foreach (var prop in pathGroundObj.Properties().ToList())
                {
                    string pName = prop.Name;
                    var pChildSchema = ConfigSchema.Child(pgSchema, pName);
                    if (pChildSchema.Count == 0) pChildSchema = new JObject { ["type"] = LosslessJson.Kind(prop.Value) };
                    container.Add(BuildCleanSchemaPropertyRow(selected, stepPath.Concat(new[] { "pathGround", pName }).ToArray(),
                        pChildSchema, pathGroundObj, pgSchema));
                }
            }

            var stepObjs = stepObj["objects"] as JArray ?? new JArray();
            string objPreview = stepObjs.Count == 0
                ? "Background / corridor only"
                : string.Join(", ", stepObjs.OfType<JObject>().Take(2).Select(o =>
                {
                    string t = (string)o["type"] ?? "Object";
                    if (o["polar"] is JObject p) return $"{t} ({ExperimentBlocks.Number(p["angle"]):+0.#;-0.#;0}°)";
                    return t;
                })) + (stepObjs.Count > 2 ? $" +{stepObjs.Count - 2} more" : "");
            if (objPreview.Length > 54) objPreview = objPreview.Substring(0, 51) + "…";

            var inspectObjs = StudioButton($"Edit Objects ({stepObjs.Count}) →", "object", () =>
            {
                RequireApplied();
                if (!(ConfigDocument.At(selected.Root, stepPath.Concat(new[] { "objects" }).ToArray()) is JArray))
                    StudioEdit(selected, r => AssignAt(r, stepPath.Concat(new[] { "objects" }).ToArray(), new JArray()), false);
                advancedMode = true;
                path.Clear();
                path.AddRange(stepPath.Concat(new[] { "objects" }));
                BuildContent();
            }, "quiet");
            inspectObjs.tooltip = "Inspect, add, duplicate, or edit objects belonging specifically to this trial condition.";

            container.Add(WorkbenchComponents.FormRow(
                "Trial objects",
                inspectObjs,
                objPreview,
                stepPath.Concat(new[] { "objects" }).ToArray(),
                ConfigSchema.Child(stepSchema, "objects"),
                isLast: true));
        }

        internal void BuildDynamicChoiceVisualStage(VisualElement stageParent, JObject initialRoot)
        {
            var stageCard = new VisualElement { name = "dynamic-choice-visual-stage-card" };
            stageCard.AddToClassList("visual-stage-card");
            stageParent.Add(stageCard);

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            header.style.marginBottom = 10;
            var titleLbl = new Label("Trial Arena & Path");
            titleLbl.AddToClassList("ui-card-title");
            header.Add(titleLbl);

            var activePill = Pill("Step 01", "accent");
            header.Add(activePill);
            stageCard.Add(header);

            var canvas = new VisualElement { name = "dynamic-choice-arena-canvas" };
            canvas.AddToClassList("visual-stage-canvas");
            canvas.style.width = Length.Percent(100);
            canvas.style.height = 232;
            canvas.style.minHeight = 232;
            canvas.style.position = UnityEngine.UIElements.Position.Relative;
            canvas.tooltip = "Top-down trial arena showing walking corridor fork geometry, target beacons, and spatial goal trigger zones.";
            stageCard.Add(canvas);

            var nTag = new Label("N (+Z · 0°)") { pickingMode = PickingMode.Ignore };
            nTag.style.position = UnityEngine.UIElements.Position.Absolute;
            nTag.style.top = 6; nTag.style.left = 10; nTag.style.fontSize = 10;
            nTag.style.unityFontStyleAndWeight = FontStyle.Bold;
            nTag.style.color = new Color(0.64f, 0.75f, 0.86f);
            canvas.Add(nTag);

            var geomTag = new Label { pickingMode = PickingMode.Ignore };
            geomTag.style.position = UnityEngine.UIElements.Position.Absolute;
            geomTag.style.bottom = 6; geomTag.style.right = 10; geomTag.style.fontSize = 10;
            geomTag.style.color = new Color(0.64f, 0.75f, 0.86f);
            canvas.Add(geomTag);

            string cachedAppearanceRef = null;
            double cachedPathWidthCm = 4.0;
            double ResolvePathWidthCm(JObject docRoot)
            {
                if (docRoot?["groundAppearance"] is JObject inlineGa && inlineGa["pathWidthCm"] != null)
                    return Math.Max(0.5, ExperimentBlocks.Number(inlineGa["pathWidthCm"], 4.0));
                string gaRef = docRoot?["groundAppearance"]?.Type == JTokenType.String ? (string)docRoot["groundAppearance"] : null;
                if (!string.IsNullOrWhiteSpace(gaRef))
                {
                    if (gaRef == cachedAppearanceRef) return cachedPathWidthCm;
                    cachedAppearanceRef = gaRef;
                    try
                    {
                        string resolved = ExperimentConfigFiles.Resolve(gaRef);
                        if (File.Exists(resolved))
                        {
                            var gaObj = JObject.Parse(File.ReadAllText(resolved));
                            cachedPathWidthCm = Math.Max(0.5, ExperimentBlocks.Number(gaObj["pathWidthCm"], 4.0));
                        }
                    }
                    catch { cachedPathWidthCm = 4.0; }
                    return cachedPathWidthCm;
                }
                return 4.0;
            }

            JObject CurrentActiveStep(out string label, out int resolvedIdx, out int totalSteps)
            {
                var docRoot = selected.Root as JObject ?? initialRoot;
                var arr = docRoot["steps"] as JArray ?? new JArray();
                totalSteps = arr.Count;
                if (focusedDynamicStepIndex < 0 && docRoot["intertrial"] is JObject itObj)
                {
                    resolvedIdx = -1;
                    label = "Inter-Trial";
                    return itObj;
                }
                if (arr.Count > 0)
                {
                    resolvedIdx = Mathf.Clamp(focusedDynamicStepIndex, 0, arr.Count - 1);
                    var st = arr[resolvedIdx] as JObject ?? new JObject();
                    label = $"Step {(resolvedIdx + 1):00} / {arr.Count:00}";
                    return st;
                }
                resolvedIdx = 0;
                label = "0 steps";
                return new JObject();
            }

            canvas.generateVisualContent += ctx =>
            {
                float w = canvas.contentRect.width, h = canvas.contentRect.height;
                if (w <= 20f || h <= 20f) return;
                var painter = ctx.painter2D;
                var docRoot = selected.Root as JObject ?? initialRoot;
                var step = CurrentActiveStep(out _, out _, out _);
                var objs = step["objects"] as JArray ?? new JArray();
                var pg = step["pathGround"] as JObject;
                bool hasPath = pg != null && pg.HasValues;

                if (hasPath)
                {
                    // Y-fork walking corridor coordinates: start (0, 0) near bottom, goals at (±20.52, 56.38) cm near top
                    Vector2 originPx = new Vector2(w * 0.5f, h * 0.80f);
                    float pxPerCm = Mathf.Min((w * 0.72f) / 60f, (h * 0.66f) / 65f);
                    Vector2 WorldToPx(float xCm, float zCm) => new Vector2(originPx.x + xCm * pxPerCm, originPx.y - zCm * pxPerCm);

                    float openingAngle = Mathf.Clamp((float)ExperimentBlocks.Number(pg["openingAngle"], 85), 40f, 210f);
                    bool pathVisible = ExperimentBlocks.Flag(pg["pathVisible"], true);
                    float forkZ = PathGround.ForkZ(openingAngle);
                    Vector2 rightGoal = PathGround.RightGoal;
                    Vector2 leftGoal = new Vector2(-rightGoal.x, rightGoal.y);
                    float pathW = Mathf.Max(3f, (float)ResolvePathWidthCm(docRoot) * pxPerCm);

                    // Subtle coordinate grid
                    painter.lineWidth = 1f;
                    painter.strokeColor = new Color(0.18f, 0.26f, 0.35f, 0.55f);
                    painter.BeginPath();
                    painter.MoveTo(new Vector2(w * 0.5f, 12f));
                    painter.LineTo(new Vector2(w * 0.5f, h - 12f));
                    painter.MoveTo(new Vector2(18f, originPx.y));
                    painter.LineTo(new Vector2(w - 18f, originPx.y));
                    painter.Stroke();

                    Vector2 forkPx = WorldToPx(0f, Mathf.Max(-12f, forkZ));
                    Vector2 leftPx = WorldToPx(leftGoal.x, leftGoal.y);
                    Vector2 rightPx = WorldToPx(rightGoal.x, rightGoal.y);

                    // Walking path stem + Y-fork arms
                    painter.lineWidth = pathVisible ? Mathf.Clamp(pathW, 4.5f, 14f) : 2f;
                    painter.strokeColor = pathVisible
                        ? new Color(0.24f, 0.84f, 0.76f, 0.42f)
                        : new Color(0.45f, 0.54f, 0.64f, 0.30f);
                    painter.BeginPath();
                    if (forkZ > 0f)
                    {
                        painter.MoveTo(originPx);
                        painter.LineTo(forkPx);
                    }
                    painter.MoveTo(forkZ > 0f ? forkPx : originPx);
                    painter.LineTo(leftPx);
                    painter.MoveTo(forkZ > 0f ? forkPx : originPx);
                    painter.LineTo(rightPx);
                    painter.Stroke();

                    // Opening-angle arc at fork vertex
                    Vector2 vertex = forkZ > 0f ? forkPx : originPx;
                    painter.lineWidth = 1.5f;
                    painter.strokeColor = new Color(0.60f, 0.96f, 0.89f, 0.85f);
                    painter.BeginPath();
                    painter.Arc(vertex, 18f, -90f - openingAngle * 0.5f, -90f + openingAngle * 0.5f);
                    painter.Stroke();

                    // Spatial goal trigger zones around goals
                    if (string.Equals((string)step["trigger"]?["type"], "area", StringComparison.OrdinalIgnoreCase))
                    {
                        float trigR = Mathf.Clamp((float)ExperimentBlocks.Number(step["trigger"]?["radius"], 2.5) * pxPerCm * 2.2f, 9f, 22f);
                        painter.lineWidth = 1.5f;
                        painter.strokeColor = new Color(0.98f, 0.78f, 0.25f, 0.85f);
                        foreach (var g in new[] { leftPx, rightPx })
                        {
                            painter.BeginPath();
                            painter.Arc(g, trigR, 0f, 360f);
                            painter.Stroke();
                        }
                    }

                    // Step objects (e.g. ScalingCylinders at ±20°, r=60)
                    foreach (var o in objs.OfType<JObject>().Take(16))
                    {
                        ArenaGeometryMath.ResolveObjectPlanarPose(o, out double ox, out _, out double oz, out _, out _, out _, out bool en);
                        if (!en) continue;
                        Vector2 pt = WorldToPx((float)ox, (float)oz);
                        Color beaconCol = new Color(0.92f, 0.95f, 0.99f, 0.95f);
                        if (o["color"] is JArray ca && ca.Count >= 3)
                        {
                            float cr = (float)ExperimentBlocks.Number(ca[0], 0);
                            float cg = (float)ExperimentBlocks.Number(ca[1], 0);
                            float cb = (float)ExperimentBlocks.Number(ca[2], 0);
                            // Keep dark black cylinders clearly visible with a crisp bright rim on dark canvas
                            beaconCol = (cr + cg + cb < 0.15f) ? new Color(0.18f, 0.24f, 0.32f, 1f) : new Color(cr, cg, cb, 0.95f);
                        }
                        painter.fillColor = beaconCol;
                        painter.BeginPath();
                        painter.Arc(pt, 6f, 0f, 360f);
                        painter.Fill();

                        painter.strokeColor = new Color(0.60f, 0.96f, 0.89f, 0.95f);
                        painter.lineWidth = 1.6f;
                        painter.BeginPath();
                        painter.Arc(pt, 6f, 0f, 360f);
                        painter.Stroke();
                    }

                    // Animal start marker at (0, 0)
                    painter.fillColor = new Color(0.98f, 0.99f, 1f, 1f);
                    painter.BeginPath();
                    painter.Arc(originPx, 4.2f, 0f, 360f);
                    painter.Fill();
                }
                else
                {
                    // Generic radial trial arena + trigger zone + objects
                    Vector2 center = new Vector2(w * 0.5f, h * 0.52f);
                    float maxR = Mathf.Min(w, h) * 0.39f;
                    double worldMax = 10.0;
                    foreach (var o in objs.OfType<JObject>())
                    {
                        ArenaGeometryMath.ResolveObjectPlanarPose(o, out double ox, out _, out double oz, out _, out _, out double ow, out _);
                        worldMax = Math.Max(worldMax, Math.Sqrt(ox * ox + oz * oz) + ow);
                    }
                    double trigRad = ExperimentBlocks.Number(step["trigger"]?["radius"], 2.5);
                    worldMax = Math.Max(worldMax, trigRad * 2.5);
                    float scale = (float)(maxR / (worldMax * 1.15));

                    painter.lineWidth = 1f;
                    painter.strokeColor = new Color(0.22f, 0.32f, 0.42f, 0.8f);
                    painter.BeginPath();
                    painter.Arc(center, maxR, 0f, 360f);
                    painter.MoveTo(new Vector2(center.x, center.y - maxR));
                    painter.LineTo(new Vector2(center.x, center.y + maxR));
                    painter.MoveTo(new Vector2(center.x - maxR, center.y));
                    painter.LineTo(new Vector2(center.x + maxR, center.y));
                    painter.Stroke();

                    if (string.Equals((string)step["trigger"]?["type"], "area", StringComparison.OrdinalIgnoreCase))
                    {
                        float rPx = Mathf.Clamp((float)trigRad * scale, 10f, maxR * 0.65f);
                        painter.strokeColor = new Color(0.98f, 0.78f, 0.25f, 0.85f);
                        painter.lineWidth = 1.6f;
                        painter.BeginPath();
                        painter.Arc(center, rPx, 0f, 360f);
                        painter.Stroke();
                    }

                    foreach (var o in objs.OfType<JObject>().Take(24))
                    {
                        ArenaGeometryMath.ResolveObjectPlanarPose(o, out double ox, out _, out double oz, out _, out _, out _, out bool en);
                        if (!en) continue;
                        Vector2 pt = center + new Vector2((float)ox * scale, -(float)oz * scale);
                        painter.fillColor = new Color(0.18f, 0.83f, 0.75f, 0.92f);
                        painter.BeginPath();
                        painter.Arc(pt, 6f, 0f, 360f);
                        painter.Fill();
                    }

                    painter.fillColor = Color.white;
                    painter.BeginPath();
                    painter.Arc(center, 4f, 0f, 360f);
                    painter.Fill();
                }
            };

            // 4 Metric Tiles
            var metricsRow = new VisualElement();
            metricsRow.style.flexDirection = FlexDirection.Row;
            metricsRow.style.flexWrap = Wrap.Wrap;
            metricsRow.style.marginTop = 10;
            stageCard.Add(metricsRow);

            (VisualElement box, Label val) MakeTile(string cap, bool last = false)
            {
                var b = new VisualElement();
                b.style.flexGrow = 1; b.style.flexBasis = 92; b.style.minWidth = 82;
                b.style.paddingTop = 7; b.style.paddingBottom = 7; b.style.paddingLeft = 9; b.style.paddingRight = 9;
                b.style.marginRight = last ? 0 : 6; b.style.marginBottom = 6;
                b.style.backgroundColor = new Color(0.055f, 0.078f, 0.11f, 1f);
                b.style.borderTopWidth = 1; b.style.borderBottomWidth = 1; b.style.borderLeftWidth = 1; b.style.borderRightWidth = 1;
                b.style.borderTopColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderBottomColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderLeftColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderRightColor = new Color(0.15f, 0.21f, 0.28f, 1f);
                b.style.borderTopLeftRadius = 7; b.style.borderTopRightRadius = 7; b.style.borderBottomLeftRadius = 7; b.style.borderBottomRightRadius = 7;
                var cl = new Label(cap) { style = { fontSize = 10, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.61f, 0.68f, 0.76f), marginBottom = 2 } };
                var vl = new Label("—") { style = { fontSize = 13, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(0.95f, 0.96f, 0.98f) } };
                b.Add(cl); b.Add(vl);
                return (b, vl);
            }

            var tSession = MakeTile("SESSION");
            var tTrigger = MakeTile("TRIGGER");
            var tCorridor = MakeTile("CORRIDOR");
            var tObjects = MakeTile("OBJECTS", last: true);
            metricsRow.Add(tSession.box);
            metricsRow.Add(tTrigger.box);
            metricsRow.Add(tCorridor.box);
            metricsRow.Add(tObjects.box);

            // Condition selector chips
            var stripHeader = WorkbenchComponents.GroupEyebrow("Conditions");
            stripHeader.style.marginTop = 4;
            stageCard.Add(stripHeader);

            var chipFlow = new VisualElement { name = "dynamic-condition-strip" };
            chipFlow.style.flexDirection = FlexDirection.Row;
            chipFlow.style.flexWrap = Wrap.Wrap;
            stageCard.Add(chipFlow);

            void RefreshDynamicStage()
            {
                var docRoot = selected.Root as JObject ?? initialRoot;
                var step = CurrentActiveStep(out string badgeText, out int curIdx, out int totalSteps);
                activePill.text = badgeText;

                int reps = (int)ExperimentBlocks.Number(docRoot["repetitions"], 1);
                double limit = ExperimentBlocks.Number(docRoot["sessionSeconds"], 0);
                tSession.val.text = limit > 0 ? $"{reps}× · {ExperimentBlocks.Time(limit)}" : $"{reps} {(reps == 1 ? "rep" : "reps")}";

                string trigType = (string)step["trigger"]?["type"] ?? "time";
                if (string.Equals(trigType, "area", StringComparison.OrdinalIgnoreCase))
                    tTrigger.val.text = $"Goal r={ExperimentBlocks.Number(step["trigger"]?["radius"], 2.5):0.#}";
                else
                    tTrigger.val.text = $"{ExperimentBlocks.Number(step["trigger"]?["seconds"], 10):0.#} s";

                if (step["pathGround"] is JObject pg && pg.HasValues)
                {
                    double ang = ExperimentBlocks.Number(pg["openingAngle"], 85);
                    bool vis = ExperimentBlocks.Flag(pg["pathVisible"], true);
                    double pw = ResolvePathWidthCm(docRoot);
                    tCorridor.val.text = vis ? $"{ang:0.#}° · {pw:0.#} cm" : "No-path";
                    geomTag.text = vis ? $"Fork θ={ang:0.#}° · Z={PathGround.ForkZ((float)ang):0.#} cm" : "Grass-only control";
                }
                else
                {
                    tCorridor.val.text = "Open arena";
                    geomTag.text = (string)step["name"] ?? "";
                }

                int nObj = (step["objects"] as JArray)?.Count ?? 0;
                tObjects.val.text = $"{nObj} {(nObj == 1 ? "target" : "targets")}";

                chipFlow.Clear();
                if (docRoot["intertrial"] is JObject)
                {
                    bool selIt = curIdx == -1;
                    var itBtn = Button("IT", () => FocusDynamicStep(-1, expandAndScroll: true), selIt ? "primary" : "quiet");
                    itBtn.AddToClassList("mini");
                    itBtn.tooltip = "Preview Inter-Trial baseline";
                    chipFlow.Add(itBtn);
                }

                var stepsArr = docRoot["steps"] as JArray ?? new JArray();
                int chipLimit = Math.Min(stepsArr.Count, 18);
                for (int i = 0; i < chipLimit; i++)
                {
                    int idx = i;
                    var sObj = stepsArr[idx] as JObject;
                    string sName = (string)sObj?["name"] ?? $"Step {idx + 1}";
                    var btn = Button((idx + 1).ToString("00", CultureInfo.InvariantCulture),
                        () => FocusDynamicStep(idx, expandAndScroll: true),
                        idx == curIdx ? "primary" : "quiet");
                    btn.AddToClassList("mini");
                    btn.tooltip = $"{sName} — click to inspect";
                    chipFlow.Add(btn);
                }

                canvas.MarkDirtyRepaint();
            }

            refreshDynamicVisualStage = RefreshDynamicStage;
            stageCard.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (refreshDynamicVisualStage == RefreshDynamicStage)
                    refreshDynamicVisualStage = null;
            });
            BindViewState(stageCard, RefreshDynamicStage);
            RefreshDynamicStage();
        }
    }
}
