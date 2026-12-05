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
            // 1. Session & Protocol Overview Card
            var sessionCard = new VisualElement { name = "dynamic-choice-session-card" };
            sessionCard.AddToClassList("property-card");
            parent.Add(sessionCard);

            var head = Row("property-card-header");
            sessionCard.Add(head);
            head.Add(new WorkbenchIcon("sequence"));
            var title = new Label("Dynamic Choice Protocol (Choice_desync)");
            title.AddToClassList("property-card-title");
            head.Add(title);

            var stepsArray = root["steps"] as JArray ?? new JArray();
            head.Add(Pill($"{stepsArray.Count} trial {(stepsArray.Count == 1 ? "condition" : "conditions")}", "accent"));
            if (root["intertrial"] is JObject)
                head.Add(Pill("Inter-trial active", "muted-pill"));
            if (ExperimentBlocks.Number(root["sessionSeconds"]) > 0)
                head.Add(Pill("Hard stop: " + ExperimentBlocks.Time(ExperimentBlocks.Number(root["sessionSeconds"])), "warm-pill"));

            var sessionGrid = new VisualElement();
            sessionGrid.AddToClassList("settings-grid");
            sessionCard.Add(sessionGrid);
            foreach (string key in new[] { "repetitions", "sessionSeconds", "seed", "sync", "groundAppearance" })
            {
                if (root[key] != null || key == "repetitions" || key == "seed")
                    sessionGrid.Add(Setting(selected, new[] { key }, ConfigSchema.Child(schema, key), root, schema));
            }
            if (root["sessionSeconds"] == null)
            {
                var addDeadline = StudioButton("Set session hard stop (s)", "plus", () =>
                    StudioEdit(selected, r => r["sessionSeconds"] = new JRaw("1800")), "quiet");
                addDeadline.tooltip = ConfigParameterHelp.Description("sessionSeconds", new[] { "sessionSeconds" }, ConfigSchema.Child(schema, "sessionSeconds"));
                sessionCard.Add(addDeadline);
            }

            // 2. Adaptive Decision Staircase Card
            if (root["adaptiveDecision"] is JObject || schema["properties"]?["adaptiveDecision"] != null)
            {
                var adaptCard = new VisualElement { name = "dynamic-choice-adaptive-card" };
                adaptCard.AddToClassList("property-card");
                parent.Add(adaptCard);
                var adaptSchema = ConfigSchema.Child(schema, "adaptiveDecision");
                var adaptObj = root["adaptiveDecision"] as JObject;
                var adaptHead = Row("property-card-header");
                adaptCard.Add(adaptHead);
                adaptHead.Add(new WorkbenchIcon("auto"));
                var adaptTitle = new Label("Adaptive Decision Staircase");
                adaptTitle.AddToClassList("property-card-title");
                adaptHead.Add(adaptTitle);

                var adaptEnable = StateSwitch(ExperimentBlocks.Flag(adaptObj?["enabled"]), on => StudioEdit(selected, r =>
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
                }, true), "flag-adaptiveDecision-enabled");
                adaptEnable.text = "Enabled";
                adaptEnable.tooltip = ConfigParameterHelp.Description("adaptiveDecision", new[] { "adaptiveDecision" }, adaptSchema);
                adaptHead.Add(adaptEnable);

                if (adaptObj != null && ExperimentBlocks.Flag(adaptObj["enabled"]))
                {
                    var adaptGrid = new VisualElement();
                    adaptGrid.AddToClassList("settings-grid");
                    adaptCard.Add(adaptGrid);
                    foreach (string key in new[] { "startGray", "grayStep", "controlEvery", "noBarControlSeconds" })
                        adaptGrid.Add(Setting(selected, new[] { "adaptiveDecision", key }, ConfigSchema.Child(adaptSchema, key), adaptObj, adaptSchema));
                }
            }

            // 3. Inter-trial Baseline Card
            var itCard = new VisualElement { name = "dynamic-choice-intertrial-card" };
            itCard.AddToClassList("property-card");
            parent.Add(itCard);
            var itHead = Row("property-card-header");
            itCard.Add(itHead);
            itHead.Add(new WorkbenchIcon("loop"));
            var itTitle = new Label("Inter-Trial Baseline Step");
            itTitle.AddToClassList("property-card-title");
            itHead.Add(itTitle);

            if (root["intertrial"] is JObject intertrialObj)
            {
                var stepSchema = ConfigSchema.Child(schema, "intertrial");
                var removeIt = StudioButton("Disable inter-trial", "trash", () =>
                    StudioEdit(selected, r => r["intertrial"] = JValue.CreateNull()), "quiet");
                removeIt.tooltip = "Set intertrial to null so trials advance back-to-back without an inter-trial interval.";
                itHead.Add(removeIt);
                BuildDynamicStepBody(itCard, intertrialObj, stepSchema, new[] { "intertrial" }, isOpenByDefault: false);
            }
            else
            {
                var addIt = StudioButton("Add inter-trial step", "plus", () => StudioEdit(selected, r =>
                {
                    r["intertrial"] = new JObject
                    {
                        ["name"] = "intertrial",
                        ["trigger"] = new JObject { ["type"] = "time", ["seconds"] = new JRaw("5") },
                        ["closedLoopOrientation"] = true,
                        ["closedLoopPosition"] = true,
                        ["objects"] = new JArray()
                    };
                }), "quiet");
                addIt.tooltip = ConfigParameterHelp.Description("intertrial", new[] { "intertrial" }, ConfigSchema.Child(schema, "intertrial"));
                itHead.Add(addIt);
            }

            // 4. Trial Steps Card
            var stepsCard = new VisualElement { name = "dynamic-choice-steps-card" };
            stepsCard.AddToClassList("property-card");
            parent.Add(stepsCard);
            var stepsHead = Row("property-card-header");
            stepsCard.Add(stepsHead);
            stepsHead.Add(new WorkbenchIcon("object"));
            var stepsTitle = new Label("Trial Steps & Decision Triggers");
            stepsTitle.AddToClassList("property-card-title");
            stepsHead.Add(stepsTitle);

            var stepItemSchema = ConfigSchema.Child(ConfigSchema.Child(schema, "steps"), "", true);
            var addStep = StudioButton("Add Trial Step", "plus", () => StudioEdit(selected, r =>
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
            stepsHead.Add(addStep);

            bool expandSteps = stepsArray.Count <= 3;
            for (int index = 0; index < stepsArray.Count; index++)
            {
                if (!(stepsArray[index] is JObject stepObj)) continue;
                int slot = index;
                string[] stepPath = { "steps", slot.ToString(CultureInfo.InvariantCulture) };

                var stepCard = new VisualElement { name = "dynamic-step-" + slot };
                stepCard.AddToClassList("dynamic-step-card");
                stepsCard.Add(stepCard);

                var rowHead = Row();
                stepCard.Add(rowHead);
                var num = new Label((slot + 1).ToString("00"));
                num.AddToClassList("block-number");
                rowHead.Add(num);

                var nameField = new TextField { value = (string)stepObj["name"] ?? ("Step_" + (slot + 1)), isDelayed = true, name = "dynamic-step-name-" + slot };
                nameField.style.flexGrow = 1;
                nameField.tooltip = ConfigParameterHelp.Description("name", stepPath.Concat(new[] { "name" }).ToArray(), ConfigSchema.Child(stepItemSchema, "name"));
                BindDelayedText(nameField, entered => StudioEdit(selected, r => AssignAt(r, stepPath.Concat(new[] { "name" }).ToArray(), new JValue(entered)), false));
                rowHead.Add(nameField);

                string trigType = (string)stepObj["trigger"]?["type"] ?? "time";
                string trigSummary = string.Equals(trigType, "area", StringComparison.OrdinalIgnoreCase)
                    ? $"Area · {(string)stepObj["trigger"]?["shape"] ?? "box"}"
                    : $"Time · {ExperimentBlocks.Number(stepObj["trigger"]?["seconds"], 10):0.##} s";
                rowHead.Add(Pill(trigSummary, "accent"));

                int objCount = (stepObj["objects"] as JArray)?.Count ?? 0;
                rowHead.Add(Pill($"{objCount} {(objCount == 1 ? "object" : "objects")}", "muted-pill"));
                if (stepObj["pathGround"] is JObject pg && pg.HasValues)
                    rowHead.Add(Pill("Walking path", "warm-pill"));

                var up = IconButton("up", "Move step up", () => StudioEdit(selected, r =>
                {
                    var arr = r["steps"] as JArray;
                    if (arr == null || slot <= 0 || slot >= arr.Count) return;
                    var tok = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot - 1, tok);
                }));
                up.SetEnabled(slot > 0);
                rowHead.Add(up);

                var down = IconButton("down", "Move step down", () => StudioEdit(selected, r =>
                {
                    var arr = r["steps"] as JArray;
                    if (arr == null || slot < 0 || slot >= arr.Count - 1) return;
                    var tok = arr[slot]; arr.RemoveAt(slot); arr.Insert(slot + 1, tok);
                }));
                down.SetEnabled(slot < stepsArray.Count - 1);
                rowHead.Add(down);

                rowHead.Add(IconButton("copy", "Duplicate step", () => StudioEdit(selected, r =>
                {
                    var arr = r["steps"] as JArray;
                    arr?.Insert(slot + 1, arr[slot].DeepClone());
                })));
                var del = IconButton("trash", "Remove step", () => StudioEdit(selected, r =>
                {
                    var arr = r["steps"] as JArray;
                    if (arr != null && arr.Count > 1) arr.RemoveAt(slot);
                }));
                del.SetEnabled(stepsArray.Count > 1);
                rowHead.Add(del);

                BuildDynamicStepBody(stepCard, stepObj, stepItemSchema, stepPath, expandSteps);
            }
        }

        private void BuildDynamicStepBody(VisualElement holder, JObject stepObj, JObject stepSchema, string[] stepPath, bool isOpenByDefault)
        {
            string foldId = selected.Path + "|dyn|" + string.Join("/", stepPath);
            var fold = new Foldout
            {
                text = "Trigger, walking path & step objects",
                value = isOpenByDefault || expandedSections.Contains(foldId)
            };
            fold.AddToClassList("editor-disclosure");
            fold.RegisterValueChangedCallback(e =>
            {
                if (e.target != fold) return;
                if (e.newValue) expandedSections.Add(foldId); else expandedSections.Remove(foldId);
            });
            holder.Add(fold);

            // Trigger type selector
            string[] trigPath = stepPath.Concat(new[] { "trigger" }).ToArray();
            var trigSchema = ConfigSchema.Child(stepSchema, "trigger");
            var trigObj = stepObj["trigger"] as JObject ?? new JObject { ["type"] = "time", ["seconds"] = new JRaw("10") };
            string curTrigType = ((string)trigObj["type"] ?? "time").ToLowerInvariant();

            var trigBarRow = Row();
            trigBarRow.style.marginBottom = 6;
            trigBarRow.Add(new Label("Step advance trigger:") { style = { marginRight = 8 } });
            var trigBar = Row("segmented-bar");
            foreach (var (modeKey, modeLabel) in new[] { ("time", "Fixed Time (s)"), ("area", "Spatial Goal Zone") })
            {
                string chosen = modeKey;
                var btn = Button(modeLabel, () => StudioEdit(selected, r =>
                {
                    if (!(ConfigDocument.At(r, trigPath) is JObject t))
                    {
                        t = new JObject();
                        AssignAt(r, trigPath, t);
                    }
                    t["type"] = chosen;
                    if (chosen == "time" && t["seconds"] == null) t["seconds"] = new JRaw("10");
                    if (chosen == "area")
                    {
                        if (t["shape"] == null) t["shape"] = "cylinder";
                        if (t["radius"] == null) t["radius"] = new JRaw("2.5");
                        if (t["timeoutSeconds"] == null) t["timeoutSeconds"] = new JRaw("60");
                    }
                }), "segment-button");
                btn.EnableInClassList("is-selected", curTrigType == chosen);
                btn.tooltip = chosen == "time"
                    ? "Advance automatically after the configured duration in seconds."
                    : "Advance (or reset) when the animal enters or exits a 3D box/cylinder goal zone.";
                trigBar.Add(btn);
            }
            trigBarRow.Add(trigBar);
            fold.Add(trigBarRow);

            var trigGrid = new VisualElement();
            trigGrid.AddToClassList("settings-grid");
            fold.Add(trigGrid);
            string[] trigFields = curTrigType == "area"
                ? new[] { "shape", "areaTag", "radius", "height", "size", "timeoutSeconds", "advanceOnTrigger", "triggerOnExit" }
                : new[] { "seconds" };
            foreach (string key in trigFields)
                trigGrid.Add(Setting(selected, trigPath.Concat(new[] { key }).ToArray(), ConfigSchema.Child(trigSchema, key), trigObj, trigSchema));

            // Motion & Path corridor settings
            var motionGrid = new VisualElement();
            motionGrid.AddToClassList("settings-grid");
            fold.Add(motionGrid);
            foreach (string key in new[] { "closedLoopOrientation", "closedLoopPosition", "randomInitialRotation", "swapAfterSeconds" })
            {
                if (stepObj[key] != null || stepSchema["properties"]?[key] != null)
                    motionGrid.Add(Setting(selected, stepPath.Concat(new[] { key }).ToArray(), ConfigSchema.Child(stepSchema, key), stepObj, stepSchema));
            }

            if (stepObj["pathGround"] is JObject pathGroundObj)
            {
                var pgRow = Row();
                pgRow.style.flexWrap = Wrap.Wrap;
                pgRow.Add(Pill("Walking corridor (pathGround)", "accent"));
                foreach (var prop in pathGroundObj.Properties().ToList())
                {
                    string pName = prop.Name;
                    pgRow.Add(Setting(selected, stepPath.Concat(new[] { "pathGround", pName }).ToArray(),
                        new JObject { ["type"] = LosslessJson.Kind(prop.Value) }, pathGroundObj, new JObject()));
                }
                fold.Add(pgRow);
            }

            // Step Objects quick summary + drill-in button
            var objsRow = Row();
            objsRow.style.marginTop = 6;
            var stepObjs = stepObj["objects"] as JArray ?? new JArray();
            string objPreview = stepObjs.Count == 0
                ? "No visual objects in this step"
                : string.Join(", ", stepObjs.OfType<JObject>().Take(4).Select(o =>
                {
                    string t = (string)o["type"] ?? "object";
                    if (o["polar"] is JObject p) return $"{t} ({ExperimentBlocks.Number(p["angle"]):+0.#;-0.#;0}° @ {ExperimentBlocks.Number(p["radius"]):0.#})";
                    return t;
                })) + (stepObjs.Count > 4 ? $" +{stepObjs.Count - 4} more" : "");
            var objLabel = new Label("Objects: " + objPreview);
            objLabel.AddToClassList("quiet-hint");
            objLabel.style.flexGrow = 1;
            objsRow.Add(objLabel);

            var inspectObjs = StudioButton($"Edit step objects ({stepObjs.Count})", "object", () =>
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
            objsRow.Add(inspectObjs);
            fold.Add(objsRow);
        }
    }
}
