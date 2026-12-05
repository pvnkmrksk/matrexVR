using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private void BuildDynamicChoiceStudio(VisualElement parent, JObject root, JObject schema)
        {
            var stepsArray = root["steps"] as JArray ?? new JArray();

            // 1. Session & Protocol Overview Card
            var sessionCard = PersistentSchemaCard(
                parent,
                "dyn-protocol",
                "Dynamic Choice Protocol",
                "repetitions · sessionSeconds",
                defaultExpanded: true,
                icon: "sequence",
                name: "dynamic-choice-session-card");

            foreach (string key in new[] { "repetitions", "seed" })
            {
                if (root[key] != null || schema["properties"]?[key] != null)
                    sessionCard.Body.Add(BuildCleanSchemaPropertyRow(selected, new[] { key }, ConfigSchema.Child(schema, key), root, schema));
            }

            // Optional hard-stop sessionSeconds without extra button soup
            string[] deadlinePath = { "sessionSeconds" };
            var deadlineSchema = ConfigSchema.Child(schema, "sessionSeconds");
            var deadlineCtrl = BoundOptionalText(
                selected,
                deadlinePath,
                "No hard stop (run all repetitions)",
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
                210f);
            sessionCard.Body.Add(WorkbenchComponents.FormRow(
                "Session hard stop (s)",
                deadlineCtrl,
                "Optional maximum run duration in seconds; leave blank to run all repetitions.",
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
                    ? $"{reps} {(reps == 1 ? "rep" : "reps")} · Hard stop {ExperimentBlocks.Time(limit)}"
                    : $"{reps} {(reps == 1 ? "repetition" : "repetitions")} · Seed {cur["seed"] ?? "auto"}");
            });

            if (schema["properties"]?[LocustGroundConfig.Field] is JObject groundSchema && (root[LocustGroundConfig.Field] != null || groundSchema != null))
                BuildGroundControls(parent, selected, root, Array.Empty<string>(), groundSchema);

            // 2. Progressive Adaptive Decision Staircase Card (adaptiveDecision)
            if (root["adaptiveDecision"] is JObject || schema["properties"]?["adaptiveDecision"] != null)
            {
                var adaptSchema = ConfigSchema.Child(schema, "adaptiveDecision");
                var adaptObj = root["adaptiveDecision"] as JObject;
                bool adaptOn = adaptObj != null && ExperimentBlocks.Flag(adaptObj["enabled"]);

                var adaptCard = PersistentSchemaCard(
                    parent,
                    "dyn-adaptive",
                    "Adaptive Decision Staircase",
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
                        : "Disabled");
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
                name: "dynamic-choice-intertrial-card",
                tooltip: ConfigParameterHelp.Description("intertrial", new[] { "intertrial" }, itSchema));

            if (root["intertrial"] is JObject intertrialObj)
                BuildDynamicStepRows(itCard.Body, intertrialObj, itSchema, new[] { "intertrial" });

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
                        ? "Area zone"
                        : $"{ExperimentBlocks.Number(curIt["trigger"]?["seconds"], 5):0.##} s";
                    int nObj = (curIt["objects"] as JArray)?.Count ?? 0;
                    itCard.SetSummary($"{trigSum} · {nObj} {(nObj == 1 ? "object" : "objects")}");
                }
            });

            // 4. Trial Conditions & Decision Triggers Card (steps[])
            var stepItemSchema = ConfigSchema.Child(ConfigSchema.Child(schema, "steps"), "", true);
            var stepsActions = Row();
            var addStep = StudioButton("+ Add Trial Step", "plus", () => StudioEdit(selected, r =>
            {
                if (!(r["steps"] is JArray arr)) { arr = new JArray(); r["steps"] = arr; }
                arr.Add(new JObject
                {
                    ["name"] = "Step_" + (arr.Count + 1).ToString("00"),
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
            }), "primary");
            addStep.name = "add-dynamic-step";
            addStep.tooltip = "Append a new trial condition to steps[].";
            stepsActions.Add(addStep);

            var stepsCard = PersistentSchemaCard(
                parent,
                "dyn-steps",
                "Trial Conditions & Triggers",
                "steps[]",
                defaultExpanded: true,
                icon: "object",
                headerActions: stepsActions,
                name: "dynamic-choice-steps-card");

            BindViewState(stepsCard.Root, () =>
            {
                int count = (selected.Root["steps"] as JArray)?.Count ?? 0;
                stepsCard.SetSummary($"{count} {(count == 1 ? "condition" : "conditions")}");
            });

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
                    defaultExpanded: expandSteps || slot == 0,
                    onMoveUp: slot > 0 ? (Action)(() => StudioEdit(selected, r =>
                    {
                        var arr = r["steps"] as JArray;
                        if (arr == null || slot <= 0 || slot >= arr.Count) return;
                        var tok = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot - 1, tok);
                    })) : null,
                    onMoveDown: slot < stepsArray.Count - 1 ? (Action)(() => StudioEdit(selected, r =>
                    {
                        var arr = r["steps"] as JArray;
                        if (arr == null || slot < 0 || slot >= arr.Count - 1) return;
                        var tok = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot + 1, tok);
                    })) : null,
                    onDuplicate: () => StudioEdit(selected, r =>
                    {
                        var arr = r["steps"] as JArray;
                        arr?.Insert(slot + 1, arr[slot].DeepClone());
                    }),
                    onRemove: stepsArray.Count > 1 ? (Action)(() => StudioEdit(selected, r =>
                    {
                        var arr = r["steps"] as JArray;
                        if (arr != null && arr.Count > 1) arr.RemoveAt(slot);
                    })) : null,
                    name: "dynamic-step-" + slot);

                BindViewState(acc.Root, () =>
                {
                    var curS = ConfigDocument.At(selected.Root, stepPath) as JObject;
                    if (curS == null) return;
                    acc.TitleLabel.text = (string)curS["name"] ?? ("Step_" + (slot + 1));
                    string tt = (string)curS["trigger"]?["type"] ?? "time";
                    string trigCap = string.Equals(tt, "area", StringComparison.OrdinalIgnoreCase)
                        ? $"Goal zone ({(string)curS["trigger"]?["shape"] ?? "box"})"
                        : $"Time {ExperimentBlocks.Number(curS["trigger"]?["seconds"], 10):0.##} s";
                    int objCount = (curS["objects"] as JArray)?.Count ?? 0;
                    bool hasPath = curS["pathGround"] is JObject pg && pg.HasValues;
                    acc.SummaryLabel.text = $"{trigCap} · {objCount} {(objCount == 1 ? "object" : "objects")}" + (hasPath ? " · Path corridor" : "");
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
                    "Logged step identifier in recorded trial data.",
                    stepPath.Concat(new[] { "name" }).ToArray(),
                    ConfigSchema.Child(stepItemSchema, "name")));

                BuildDynamicStepRows(acc.Body, stepObj, stepItemSchema, stepPath);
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

            container.Add(WorkbenchComponents.FormRow(
                "Advance trigger",
                trigSeg,
                "Advance after a fixed duration or when the animal reaches a 3D goal zone.",
                trigPath,
                trigSchema));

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
                container.Add(WorkbenchComponents.GroupEyebrow("Walking Corridor (pathGround)"));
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
                ? "0 objects (corridor / background only)"
                : string.Join(", ", stepObjs.OfType<JObject>().Take(3).Select(o =>
                {
                    string t = (string)o["type"] ?? "object";
                    if (o["polar"] is JObject p) return $"{t} ({ExperimentBlocks.Number(p["angle"]):+0.#;-0.#;0}° @ {ExperimentBlocks.Number(p["radius"]):0.#})";
                    return t;
                })) + (stepObjs.Count > 3 ? $" +{stepObjs.Count - 3} more" : "");

            var inspectObjs = StudioButton($"Edit Step Objects ({stepObjs.Count}) →", "object", () =>
            {
                RequireApplied();
                if (!(ConfigDocument.At(selected.Root, stepPath.Concat(new[] { "objects" }).ToArray()) is JArray))
                    StudioEdit(selected, r => AssignAt(r, stepPath.Concat(new[] { "objects" }).ToArray(), new JArray()), false);
                advancedMode = true;
                path.Clear();
                path.AddRange(stepPath.Concat(new[] { "objects" }));
                BuildContent();
            }, "quiet");
            inspectObjs.tooltip = "Inspect, add, duplicate, or edit objects belonging specifically to this trial step.";

            container.Add(WorkbenchComponents.FormRow(
                "Step objects (objects[])",
                inspectObjs,
                objPreview,
                stepPath.Concat(new[] { "objects" }).ToArray(),
                ConfigSchema.Child(stepSchema, "objects"),
                isLast: true));
        }
    }
}
