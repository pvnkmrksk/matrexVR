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
        private bool buildingObjectCard;
        private bool appearancePreviews = true;
        private readonly HashSet<string> expandedClutterCollections = new HashSet<string>();
        private readonly HashSet<string> customGlbSourceSelections = new HashSet<string>();
        private int? pendingScrollToObjectIndex;

        private void JumpToObjectCard(int objectIndex)
        {
            if (selected != null)
            {
                if (objectIndex >= 2)
                    expandedClutterCollections.Add(selected.Path);
                expandedSections.Remove(selected.Path + "|card|scene-objects:closed");
                expandedSections.Add(selected.Path + "|card|scene-objects");
                expandedSections.Remove(selected.Path + "|item|scene-object-" + objectIndex + ":closed");
                expandedSections.Add(selected.Path + "|item|scene-object-" + objectIndex);
            }
            pendingScrollToObjectIndex = objectIndex;
            BuildContent();
        }

        private static VisualElement AddAppearancePreviewSlot(VisualElement parent)
        {
            var slot = new VisualElement();
            slot.AddToClassList("object-preview-compact");
            parent.Add(slot);
            return slot;
        }

        private void BuildObjectCollection(VisualElement target, JObject payload, JObject schema, string[] prefix)
        {
            string[] collectionPath = prefix.Concat(new[] { "objects" }).ToArray();
            var arraySchema = ConfigSchema.Child(schema, "objects");
            var itemSchema = ConfigSchema.Child(arraySchema, "", true);

            void AppendObjectPreset(string presetType, JObject scaleOverride = null, JObject positionOverride = null)
            {
                StudioEdit(selected, root =>
                {
                    if (!(ConfigDocument.At(root, collectionPath) is JArray))
                        AssignAt(root, collectionPath, new JArray());
                    var value = ConfigSchema.NewValue(itemSchema) as JObject ?? new JObject();
                    value["enabled"] = true;
                    value["modelPath"] = "";
                    value["type"] = presetType;
                    if (scaleOverride != null) value["scale"] = scaleOverride;
                    if (positionOverride != null) value["position"] = positionOverride;
                    ((JArray)ConfigDocument.At(root, collectionPath)).Add(value);
                });
            }

            var headerActions = Row();
            var addBar = StudioButton("+ Bar", "plus", () => AppendObjectPreset(
                "Cylinder",
                new JObject { ["x"] = new JRaw("2"), ["y"] = new JRaw("20"), ["z"] = new JRaw("2") },
                new JObject { ["radius"] = new JRaw("20"), ["angle"] = new JRaw("0"), ["height"] = new JRaw("0"), ["x"] = JValue.CreateNull(), ["y"] = JValue.CreateNull(), ["z"] = JValue.CreateNull() }),
                "quiet");
            addBar.tooltip = "Add a vertical bar / cylinder target ahead of the animal (0° North).";
            headerActions.Add(addBar);

            var addDot = StudioButton("+ Sphere", "plus", () => AppendObjectPreset(
                "Sphere",
                new JObject { ["x"] = new JRaw("2"), ["y"] = new JRaw("2"), ["z"] = new JRaw("2") },
                new JObject { ["radius"] = new JRaw("20"), ["angle"] = new JRaw("0"), ["height"] = new JRaw("2"), ["x"] = JValue.CreateNull(), ["y"] = JValue.CreateNull(), ["z"] = JValue.CreateNull() }),
                "quiet");
            addDot.tooltip = "Add a spherical target ahead of the animal (0° North).";
            headerActions.Add(addDot);

            var add = StudioButton("+ Add Object", "plus", () => AppendObjectPreset("Cube"), "primary");
            add.name = "add-scene-object";
            add.tooltip = "Append a configurable 3D object or custom .glb model to objects[].";
            headerActions.Add(add);

            var objects = payload["objects"] as JArray ?? new JArray();
            var card = PersistentSchemaCard(
                target,
                "scene-objects",
                "Scene Objects & 3D Models",
                "objects[]",
                defaultExpanded: objects.Count > 0 || selected.SchemaId == "choice",
                icon: "object",
                headerActions: headerActions,
                wide: true,
                name: "object-collection-card");

            BindViewState(card.Root, () =>
            {
                int count = (ConfigDocument.At(selected.Root, collectionPath) as JArray)?.Count ?? 0;
                card.SetSummary(count == 0 ? "0 objects (environment only)" : $"{count} {(count == 1 ? "object" : "objects")}");
            });

            if (objects.Count == 0)
            {
                var empty = new Label("No discrete objects in this phase. Choose + Bar, + Sphere, or + Add Object to place built-in shapes, scene prefabs, or custom .glb models.");
                empty.AddToClassList("quiet-hint");
                card.Body.Add(empty);
                return;
            }

            bool isClutter = objects.Count > 8;
            bool clutterExpanded = selected != null && expandedClutterCollections.Contains(selected.Path);
            if (isClutter && clutterExpanded)
            {
                var collapseBar = Row("clutter-summary-card");
                collapseBar.Add(Pill($"{objects.Count} objects expanded", "accent"));
                var collapseBtn = StudioButton("Collapse repeated scenery (show first 2)", "up", () =>
                {
                    expandedClutterCollections.Remove(selected.Path);
                    RebuildPreservingView();
                }, "quiet");
                collapseBar.Add(collapseBtn);
                card.Body.Add(collapseBar);
            }

            int visibleCount = isClutter && !clutterExpanded ? 2 : objects.Count;
            bool defaultExpandItems = objects.Count <= 2;

            for (int index = 0; index < visibleCount; index++)
            {
                if (!(objects[index] is JObject owner)) continue;
                int item = index;
                string[] objectPath = collectionPath.Concat(new[] { item.ToString(CultureInfo.InvariantCulture) }).ToArray();
                bool itemEnabled = ExperimentBlocks.Flag(owner["enabled"], true);

                var itemHandle = PersistentAccordionItem(
                    card.Body,
                    "scene-object-" + item,
                    item,
                    $"Object {(item + 1):00}",
                    "",
                    defaultExpanded: defaultExpandItems || item == 0 || pendingScrollToObjectIndex == item,
                    onMoveUp: item > 0 ? (Action)(() => StudioEdit(selected, root =>
                    {
                        var arr = ConfigDocument.At(root, collectionPath) as JArray;
                        if (arr == null || item <= 0 || item >= arr.Count) return;
                        var tok = arr[item]; arr.RemoveAt(item); arr.Insert(item - 1, tok);
                    })) : null,
                    onMoveDown: item < objects.Count - 1 ? (Action)(() => StudioEdit(selected, root =>
                    {
                        var arr = ConfigDocument.At(root, collectionPath) as JArray;
                        if (arr == null || item < 0 || item >= arr.Count - 1) return;
                        var tok = arr[item]; arr.RemoveAt(item); arr.Insert(item + 1, tok);
                    })) : null,
                    onDuplicate: () => StudioEdit(selected, root =>
                        ((JArray)ConfigDocument.At(root, collectionPath)).Insert(item + 1, ConfigDocument.At(root, objectPath).DeepClone())),
                    onRemove: () => StudioEdit(selected, root =>
                        ((JArray)ConfigDocument.At(root, collectionPath)).RemoveAt(item)),
                    isEnabled: itemEnabled,
                    onToggleEnabled: on => StudioEdit(selected, root =>
                        AssignAt(root, objectPath.Concat(new[] { "enabled" }).ToArray(), new JValue(on)), false),
                    name: "scene-object-" + item);

                void RefreshObjectHeader()
                {
                    var curObj = ConfigDocument.At(selected.Root, objectPath) as JObject;
                    if (curObj == null) return;
                    ArenaGeometryMath.ResolveObjectPlanarPose(curObj, out _, out double cy, out _, out double cr, out double ca, out double cw, out bool en);
                    string srcName = !string.IsNullOrWhiteSpace((string)curObj["modelPath"])
                        ? Path.GetFileNameWithoutExtension((string)curObj["modelPath"]) + " (.glb)"
                        : ((string)curObj["type"] ?? "Object");
                    itemHandle.TitleLabel.text = srcName + (en ? "" : " · Off");
                    itemHandle.SummaryLabel.text = $"θ = {ca:+0.#;-0.#;0}° · r = {cr:0.##} · h = {cy:0.##} · w ≈ {cw:0.##}";
                }
                BindViewState(itemHandle.Root, RefreshObjectHeader);
                BindViewState(itemHandle.Body, () =>
                    itemHandle.Body.SetEnabled(ExperimentBlocks.Flag(ConfigDocument.At(selected.Root, objectPath)?["enabled"], true)));

                var split = new VisualElement();
                split.AddToClassList("object-card-split");
                itemHandle.Body.Add(split);

                var formCol = new VisualElement();
                formCol.AddToClassList("object-card-form");
                split.Add(formCol);

                buildingObjectCard = true;
                try
                {
                    // 1. Unified Object Source Switcher [Built-in Shape | Custom 3D Model (.glb)]
                    string sourceStateKey = selected.Path + "|src|" + string.Join("/", objectPath);
                    bool hasGlbPath = !string.IsNullOrWhiteSpace((string)owner["modelPath"]);
                    bool useGlbTab = hasGlbPath || customGlbSourceSelections.Contains(sourceStateKey);

                    var sourceSeg = WorkbenchComponents.SegmentedControl(
                        new[] { "Built-in Shape / Prefab", "Custom 3D Model (.glb)" },
                        useGlbTab ? 1 : 0,
                        choice =>
                        {
                            if (choice == 0)
                            {
                                customGlbSourceSelections.Remove(sourceStateKey);
                                if (!string.IsNullOrWhiteSpace((string)ConfigDocument.At(selected.Root, objectPath)?["modelPath"]))
                                {
                                    StudioEdit(selected, root =>
                                        AssignAt(root, objectPath.Concat(new[] { "modelPath" }).ToArray(), new JValue("")), true);
                                }
                                else
                                {
                                    RebuildPreservingView();
                                }
                            }
                            else
                            {
                                customGlbSourceSelections.Add(sourceStateKey);
                                RebuildPreservingView();
                            }
                        },
                        $"object-source-{item}");
                    formCol.Add(WorkbenchComponents.FormRow(
                        "Object source",
                        sourceSeg,
                        "Choose a registered scene shape/prefab or import a custom .glb 3D model.",
                        objectPath));

                    if (!useGlbTab)
                    {
                        string[] typeParts = objectPath.Concat(new[] { "type" }).ToArray();
                        var typeSchema = ConfigSchema.Child(itemSchema, "type");
                        if (!TryChoiceCatalogControl(typeParts, owner["type"], v => StudioEdit(selected, r => AssignAt(r, typeParts, v), false), out var typeCtrl))
                        {
                            var tf = new TextField { value = (string)owner["type"] ?? "Cube", isDelayed = true };
                            tf.style.width = 210;
                            BindDelayedText(tf, entered => StudioEdit(selected, r => AssignAt(r, typeParts, new JValue(entered)), false));
                            typeCtrl = tf;
                        }
                        formCol.Add(WorkbenchComponents.FormRow(
                            "Built-in shape / prefab",
                            typeCtrl,
                            "Registered geometry or scene prefab name.",
                            typeParts,
                            typeSchema));
                    }
                    else
                    {
                        string[] modelParts = objectPath.Concat(new[] { "modelPath" }).ToArray();
                        var modelSchema = ConfigSchema.Child(itemSchema, "modelPath");
                        if (TryChoiceCatalogControl(modelParts, owner["modelPath"], v => StudioEdit(selected, r => AssignAt(r, modelParts, v), false), out var glbCtrl))
                        {
                            formCol.Add(WorkbenchComponents.FormRow(
                                "Custom .glb file",
                                glbCtrl,
                                "Relative to Config/StreamingAssets or imported from Blender (archived with run).",
                                modelParts,
                                modelSchema));
                        }
                    }

                    // 2. Unified Position Row [Polar (r, θ°, h) | XYZ] (zero duplicate modal button!)
                    BuildObjectPositionRow(formCol, owner, itemSchema, objectPath);

                    // 3. Unified Sizing Mode Row [Scale (X, Y, Z) | Physical (m) | Visual Angle (°)]
                    BuildObjectSizingRows(formCol, owner, itemSchema, objectPath, item);

                    // 4. Surface & Color
                    BuildObjectAppearance(formCol, owner, itemSchema, objectPath);

                    // 5. Progressive Orientation, Grounding & Animation
                    BuildObjectAdvancedDisclosure(formCol, owner, itemSchema, objectPath, item);
                }
                finally
                {
                    buildingObjectCard = false;
                }

                if (appearancePreviews)
                    AddObjectPreview(AddAppearancePreviewSlot(split), selected, objectPath.Concat(new[] { "modelPath" }).ToArray());

                if (pendingScrollToObjectIndex == item)
                {
                    pendingScrollToObjectIndex = null;
                    itemHandle.Root.schedule.Execute(() => itemHandle.Root.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(itemHandle.Root)).StartingIn(30);
                }
            }

            if (isClutter && !clutterExpanded)
            {
                var groups = objects.Skip(2).OfType<JObject>()
                    .GroupBy(o => !string.IsNullOrWhiteSpace((string)o["modelPath"]) ? Path.GetFileName((string)o["modelPath"]) : ((string)o["type"] ?? "Object"))
                    .Select(g => $"{g.Key} × {g.Count()}");
                var summaryCard = Row("clutter-summary-card");
                summaryCard.name = "clutter-summary-card";
                var info = new VisualElement { style = { flexGrow = 1 } };
                info.Add(new Label($"Scenery Summary: {objects.Count - 2} repeated items collapsed ({string.Join(", ", groups.Take(4))})")
                {
                    style = { unityFontStyleAndWeight = FontStyle.Bold }
                });
                var sub = new Label("First 2 objects are shown above. All scenery items remain 100% intact in JSON.");
                sub.AddToClassList("quiet-hint");
                info.Add(sub);
                summaryCard.Add(info);
                var expandBtn = StudioButton($"Expand All {objects.Count} Objects", "down", () =>
                {
                    expandedClutterCollections.Add(selected.Path);
                    RebuildPreservingView();
                }, "quiet");
                expandBtn.name = "expand-clutter-objects";
                summaryCard.Add(expandBtn);
                card.Body.Add(summaryCard);
            }
        }

        private void BuildObjectPositionRow(VisualElement container, JObject owner, JObject itemSchema, string[] objectPath)
        {
            string[] posParts = objectPath.Concat(new[] { "position" }).ToArray();
            var posSchema = ConfigSchema.Child(itemSchema, "position");
            var shownPos = ConfigSchema.EffectiveValue(owner["position"], posSchema) as JObject ?? new JObject();

            var holder = Row();
            holder.style.flexWrap = Wrap.Wrap;
            var modeSlot = Row();
            holder.Add(modeSlot);
            BuildDualPositionControls(holder, modeSlot, selected, posParts, posSchema, shownPos);

            container.Add(WorkbenchComponents.FormRow(
                "Arena position",
                holder,
                "Polar (r = distance, θ° = clockwise from +Z North, h = height) or Cartesian XYZ.",
                posParts,
                posSchema));
        }

        private void BuildObjectSizingRows(VisualElement container, JObject owner, JObject itemSchema, string[] objectPath, int slot)
        {
            bool hasTargetMeters = owner["targetSizeMeters"] != null && owner["targetSizeMeters"].Type != JTokenType.Null;
            bool hasVisualAngle = !hasTargetMeters && owner["visualAngleDegrees"] != null && owner["visualAngleDegrees"].Type != JTokenType.Null;
            int sizeMode = hasTargetMeters ? 1 : hasVisualAngle ? 2 : 0;

            bool supportsMeters = itemSchema["properties"]?["targetSizeMeters"] != null || hasTargetMeters;
            bool supportsAngle = itemSchema["properties"]?["visualAngleDegrees"] != null || hasVisualAngle;

            if (supportsMeters || supportsAngle)
            {
                var sizeSeg = WorkbenchComponents.SegmentedControl(
                    new[] { "Scale (X, Y, Z)", "Physical Size (m)", "Visual Angle (°)" },
                    sizeMode,
                    next => StudioEdit(selected, r =>
                    {
                        var curObj = ConfigDocument.At(r, objectPath) as JObject;
                        if (curObj == null) return;
                        if (next == 0)
                        {
                            if (curObj["targetSizeMeters"] != null) curObj["targetSizeMeters"] = JValue.CreateNull();
                            if (curObj["visualAngleDegrees"] != null) curObj["visualAngleDegrees"] = JValue.CreateNull();
                            if (!(curObj["scale"] is JObject))
                                curObj["scale"] = new JObject { ["x"] = new JRaw("1"), ["y"] = new JRaw("1"), ["z"] = new JRaw("1") };
                        }
                        else if (next == 1)
                        {
                            if (curObj["visualAngleDegrees"] != null) curObj["visualAngleDegrees"] = JValue.CreateNull();
                            if (curObj["targetSizeMeters"] == null || curObj["targetSizeMeters"].Type == JTokenType.Null)
                                curObj["targetSizeMeters"] = new JRaw("1");
                        }
                        else
                        {
                            if (curObj["targetSizeMeters"] != null) curObj["targetSizeMeters"] = JValue.CreateNull();
                            if (curObj["visualAngleDegrees"] == null || curObj["visualAngleDegrees"].Type == JTokenType.Null)
                                curObj["visualAngleDegrees"] = new JRaw("10");
                        }
                    }, true),
                    $"object-sizing-mode-{slot}");
                container.Add(WorkbenchComponents.FormRow(
                    "Sizing mode",
                    sizeSeg,
                    "Scale local axes directly, normalize bounding-box metres, or subtend a target visual angle.",
                    objectPath));
            }

            if (sizeMode == 1)
            {
                string[] mParts = objectPath.Concat(new[] { "targetSizeMeters" }).ToArray();
                var mSchema = ConfigSchema.Child(itemSchema, "targetSizeMeters");
                container.Add(WorkbenchComponents.FormRow(
                    "Target physical size",
                    NumericInput(owner["targetSizeMeters"] ?? new JRaw("1"), mSchema, "targetSizeMeters", "m",
                        v => StudioEdit(selected, r => AssignAt(r, mParts, v), false)),
                    "Uniformly scales largest bounding-box dimension to this size in metres.",
                    mParts,
                    mSchema));
            }
            else if (sizeMode == 2)
            {
                string[] aParts = objectPath.Concat(new[] { "visualAngleDegrees" }).ToArray();
                var aSchema = ConfigSchema.Child(itemSchema, "visualAngleDegrees");
                container.Add(WorkbenchComponents.FormRow(
                    "Subtended visual angle",
                    NumericInput(owner["visualAngleDegrees"] ?? new JRaw("10"), aSchema, "visualAngleDegrees", "°",
                        v => StudioEdit(selected, r => AssignAt(r, aParts, v), false)),
                    "Apparent angular width from the arena origin.",
                    aParts,
                    aSchema));
            }
            else
            {
                string[] sParts = objectPath.Concat(new[] { "scale" }).ToArray();
                var sSchema = ConfigSchema.Child(itemSchema, "scale");
                var sObj = ConfigSchema.EffectiveValue(owner["scale"], sSchema) as JObject ?? new JObject { ["x"] = 1, ["y"] = 1, ["z"] = 1 };
                string[] axes = { "x", "y", "z" };
                var vec = Vector3Input(
                    axes.Select(a => sObj[a] ?? new JRaw("1")).ToList(),
                    new[] { "X", "Y", "Z" },
                    axes.Select(a => ConfigSchema.Child(sSchema, a)).ToList(),
                    axes,
                    (idx, val) => StudioEdit(selected, r =>
                    {
                        if (!(ConfigDocument.At(r, sParts) is JObject curS))
                        {
                            curS = (JObject)sObj.DeepClone();
                            AssignAt(r, sParts, curS);
                        }
                        curS[axes[idx]] = val;
                    }, false),
                    68f);
                container.Add(WorkbenchComponents.FormRow(
                    "Object scale",
                    vec,
                    "Dimensions / scale factors along X (width), Y (height), and Z (depth).",
                    sParts,
                    sSchema));
            }
        }

        private void BuildObjectAdvancedDisclosure(VisualElement container, JObject owner, JObject itemSchema, string[] objectPath, int slot)
        {
            string discKey = selected.Path + "|object-details-" + slot;
            var disc = WorkbenchComponents.AdvancedDisclosure(
                "Orientation, grounding & animation",
                expandedSections.Contains(discKey),
                next => { if (next) expandedSections.Add(discKey); else expandedSections.Remove(discKey); },
                "object-details-" + slot);

            if (itemSchema["properties"]?["rotation"] != null || owner["rotation"] is JObject)
            {
                string[] rParts = objectPath.Concat(new[] { "rotation" }).ToArray();
                var rSchema = ConfigSchema.Child(itemSchema, "rotation");
                var rObj = ConfigSchema.EffectiveValue(owner["rotation"], rSchema) as JObject ?? new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 };
                string[] axes = { "x", "y", "z" };
                var rotVec = Vector3Input(
                    axes.Select(a => rObj[a] != null && rObj[a].Type != JTokenType.Null ? rObj[a] : new JRaw("0")).ToList(),
                    new[] { "Pitch", "Yaw", "Roll" },
                    axes.Select(a => ConfigSchema.Child(rSchema, a)).ToList(),
                    axes,
                    (idx, val) => StudioEdit(selected, r =>
                    {
                        if (!(ConfigDocument.At(r, rParts) is JObject curR))
                        {
                            curR = new JObject { ["x"] = new JRaw("0"), ["y"] = new JRaw("0"), ["z"] = new JRaw("0") };
                            AssignAt(r, rParts, curR);
                        }
                        if (curR["x"] == null || curR["x"].Type == JTokenType.Null) curR["x"] = new JRaw("0");
                        if (curR["y"] == null || curR["y"].Type == JTokenType.Null) curR["y"] = new JRaw("0");
                        if (curR["z"] == null || curR["z"].Type == JTokenType.Null) curR["z"] = new JRaw("0");
                        curR[axes[idx]] = val;
                    }, false),
                    66f);
                disc.Add(WorkbenchComponents.FormRow("Orientation (Euler °)", rotVec, null, rParts, rSchema));
            }
            else if (itemSchema["properties"]?["mu"] != null || owner["mu"] != null)
            {
                disc.Add(BuildCleanSchemaPropertyRow(selected, objectPath.Concat(new[] { "mu" }).ToArray(),
                    ConfigSchema.Child(itemSchema, "mu"), owner, itemSchema));
            }

            foreach (string flagKey in new[] { "groundOnTerrain", "enableCollider" })
            {
                if (owner[flagKey] != null || itemSchema["properties"]?[flagKey] != null)
                    disc.Add(BuildCleanSchemaPropertyRow(selected, objectPath.Concat(new[] { flagKey }).ToArray(),
                        ConfigSchema.Child(itemSchema, flagKey), owner, itemSchema));
            }

            // Animation clip with clean "Default clip" placeholder
            if (itemSchema["properties"]?["animationClip"] != null || owner["animationClip"] != null)
            {
                string[] clipParts = objectPath.Concat(new[] { "animationClip" }).ToArray();
                var clipSchema = ConfigSchema.Child(itemSchema, "animationClip");
                var clipCtrl = BoundOptionalText(
                    selected,
                    clipParts,
                    "Default clip",
                    entered => StudioEdit(selected, r => AssignAt(r, clipParts, new JValue(entered.Trim())), false),
                    () => StudioEdit(selected, r =>
                    {
                        var curObj = ConfigDocument.At(r, objectPath) as JObject;
                        if (curObj != null)
                        {
                            if (owner["animationClip"] == null) curObj.Remove("animationClip");
                            else curObj["animationClip"] = "";
                        }
                    }, false),
                    $"object-anim-clip-{slot}",
                    ConfigParameterHelp.Description("animationClip", clipParts, clipSchema));
                disc.Add(WorkbenchComponents.FormRow(
                    "Animation clip",
                    clipCtrl,
                    "Leave empty to play the model's first embedded clip.",
                    clipParts,
                    clipSchema));
            }

            if (itemSchema["properties"]?["animationSpeed"] != null || owner["animationSpeed"] != null)
            {
                string[] spdParts = objectPath.Concat(new[] { "animationSpeed" }).ToArray();
                var spdSchema = ConfigSchema.Child(itemSchema, "animationSpeed");
                disc.Add(WorkbenchComponents.FormRow(
                    "Animation speed",
                    NumericInput(ConfigSchema.EffectiveValue(owner["animationSpeed"], spdSchema) ?? new JRaw("1"), spdSchema, "animationSpeed", "×",
                        v => StudioEdit(selected, r => AssignAt(r, spdParts, v), false)),
                    "Playback rate multiplier (1× = authored speed, 0× = static pose).",
                    spdParts,
                    spdSchema));
            }

            // Any extra/legacy object keys (e.g. material, numberOfInstances, speed for locust bands)
            var handled = new HashSet<string>
            {
                "enabled", "type", "modelPath", "appearance", "position", "polar",
                "scale", "targetSizeMeters", "visualAngleDegrees", "rotation", "mu",
                "groundOnTerrain", "enableCollider", "animationClip", "animationSpeed"
            };
            var remaining = DisplayKeys(owner, itemSchema).Where(k => !handled.Contains(k)).ToList();
            for (int r = 0; r < remaining.Count; r++)
            {
                string extraKey = remaining[r];
                disc.Add(BuildCleanSchemaPropertyRow(selected, objectPath.Concat(new[] { extraKey }).ToArray(),
                    ConfigSchema.Child(itemSchema, extraKey), owner, itemSchema, r == remaining.Count - 1));
            }

            container.Add(disc);
        }

        private void BuildPopulationAppearance(VisualElement target, JObject payload, JObject schema, string[] prefix)
        {
            bool mirror = (selected.SchemaId == "kannadi" && !string.Equals((string)payload["populationMode"], "Swarm", StringComparison.OrdinalIgnoreCase))
                || (selected.SchemaId=="swarm"&&string.Equals((string)payload["populationMode"],"Mirror",StringComparison.OrdinalIgnoreCase));
            if (!mirror && payload["swarm"] is JObject nested)
            {
                payload = nested;
                schema = ConfigSchema.Child(schema, "swarm");
                prefix = prefix.Concat(new[] { "swarm" }).ToArray();
            }
            string file = mirror ? "kannadiModelPath" : "modelPath";
            string builtin = mirror ? "kannadiTilePrefab" : "agentVisual";
            if (schema["properties"]?[file] == null && schema["properties"]?[builtin] == null) return;

            var card = PersistentSchemaCard(
                target,
                mirror ? "mirror-visuals" : "swarm-visuals",
                mirror ? "Tracked Animal Visuals" : "Agent Visuals & 3D Model",
                mirror ? "kannadiTilePrefab · kannadiModelPath" : "agentVisual · modelPath",
                defaultExpanded: true,
                icon: "object",
                wide: true,
                name: "population-appearance-card");

            var split = new VisualElement();
            split.AddToClassList("object-card-split");
            card.Body.Add(split);

            var controls = new VisualElement();
            controls.AddToClassList("object-card-form");
            split.Add(controls);

            string stateKey = selected.Path + "|pop-glb|" + string.Join("/", prefix);
            bool hasCustomGlb = !string.IsNullOrWhiteSpace((string)payload[file]);
            bool isBogong = !mirror && string.Equals((string)payload["agentVisual"], "Bogong", StringComparison.OrdinalIgnoreCase);

            buildingObjectCard = true;
            try
            {
                if (mirror)
                {
                    bool useGlb = hasCustomGlb || customGlbSourceSelections.Contains(stateKey);
                    var seg = WorkbenchComponents.SegmentedControl(
                        new[] { "Built-in Animal Model", "Custom 3D Model (.glb)" },
                        useGlb ? 1 : 0,
                        idx =>
                        {
                            if (idx == 0)
                            {
                                customGlbSourceSelections.Remove(stateKey);
                                if (!string.IsNullOrWhiteSpace((string)ConfigDocument.At(selected.Root, prefix)?[file]))
                                    StudioEdit(selected, r => AssignAt(r, prefix.Concat(new[] { file }).ToArray(), new JValue("")), true);
                                else RebuildPreservingView();
                            }
                            else
                            {
                                customGlbSourceSelections.Add(stateKey);
                                RebuildPreservingView();
                            }
                        },
                        "mirror-visual-source");
                    controls.Add(WorkbenchComponents.FormRow("Model source", seg, "Choose a bundled animal prefab or an imported .glb model.", prefix));

                    if (!useGlb)
                    {
                        string[] bParts = prefix.Concat(new[] { builtin }).ToArray();
                        controls.Add(BuildCleanSchemaPropertyRow(selected, bParts, ConfigSchema.Child(schema, builtin), payload, schema, labelOverride: "Built-in animal prefab"));
                    }
                    else
                    {
                        string[] fParts = prefix.Concat(new[] { file }).ToArray();
                        if (TryChoiceCatalogControl(fParts, payload[file], v => StudioEdit(selected, r => AssignAt(r, fParts, v), false), out var glbCtrl))
                            controls.Add(WorkbenchComponents.FormRow("Custom .glb model", glbCtrl, "Archived with the recording.", fParts, ConfigSchema.Child(schema, file)));
                    }

                    if (schema["properties"]?["modelAppearance"] != null)
                        BuildSurfaceControls(controls, ConfigSchema.Child(schema, "modelAppearance"), prefix.Concat(new[] { "modelAppearance" }).ToArray());
                }
                else
                {
                    // Swarm visual mode: [Built-in Prefab | Procedural Bogong | Custom .glb]
                    bool useGlb = !isBogong && (hasCustomGlb || customGlbSourceSelections.Contains(stateKey));
                    int modeIdx = isBogong ? 1 : useGlb ? 2 : 0;
                    var seg = WorkbenchComponents.SegmentedControl(
                        new[] { "Built-in Prefab", "Procedural Bogong", "Custom .glb" },
                        modeIdx,
                        idx =>
                        {
                            if (idx == 0)
                            {
                                customGlbSourceSelections.Remove(stateKey);
                                StudioEdit(selected, r =>
                                {
                                    AssignAt(r, prefix.Concat(new[] { "agentVisual" }).ToArray(), new JValue("ScenePrefab"));
                                    if (!string.IsNullOrWhiteSpace((string)ConfigDocument.At(r, prefix)?[file]))
                                        AssignAt(r, prefix.Concat(new[] { file }).ToArray(), new JValue(""));
                                }, true);
                            }
                            else if (idx == 1)
                            {
                                customGlbSourceSelections.Remove(stateKey);
                                StudioEdit(selected, r => AssignAt(r, prefix.Concat(new[] { "agentVisual" }).ToArray(), new JValue("Bogong")), true);
                            }
                            else
                            {
                                customGlbSourceSelections.Add(stateKey);
                                StudioEdit(selected, r => AssignAt(r, prefix.Concat(new[] { "agentVisual" }).ToArray(), new JValue("ScenePrefab")), true);
                            }
                        },
                        "swarm-visual-source");
                    controls.Add(WorkbenchComponents.FormRow("Agent visual mode", seg,
                        "Built-in locust/scene mesh, GPU-flapping Bogong moth/dot, or custom .glb asset.",
                        prefix.Concat(new[] { "agentVisual" }).ToArray(), ConfigSchema.Child(schema, "agentVisual")));

                    if (modeIdx == 1 && schema["properties"]?["bogongVisual"] != null)
                    {
                        BuildBogongVisualRows(controls, payload, ConfigSchema.Child(schema, "bogongVisual"), prefix.Concat(new[] { "bogongVisual" }).ToArray());
                    }
                    else if (modeIdx == 2)
                    {
                        string[] fParts = prefix.Concat(new[] { file }).ToArray();
                        if (TryChoiceCatalogControl(fParts, payload[file], v => StudioEdit(selected, r => AssignAt(r, fParts, v), false), out var glbCtrl))
                            controls.Add(WorkbenchComponents.FormRow("Custom .glb model", glbCtrl, "Archived with the recording.", fParts, ConfigSchema.Child(schema, file)));
                        if (schema["properties"]?["modelAppearance"] != null)
                            BuildSurfaceControls(controls, ConfigSchema.Child(schema, "modelAppearance"), prefix.Concat(new[] { "modelAppearance" }).ToArray());
                    }
                    else
                    {
                        if (schema["properties"]?["modelAppearance"] != null)
                            BuildSurfaceControls(controls, ConfigSchema.Child(schema, "modelAppearance"), prefix.Concat(new[] { "modelAppearance" }).ToArray());
                    }
                }
            }
            finally
            {
                buildingObjectCard = false;
            }

            if (appearancePreviews)
                AddObjectPreview(AddAppearancePreviewSlot(split), selected, prefix.Concat(new[] { file }).ToArray());

            BindViewState(card.Root, () =>
            {
                var cur = ConfigDocument.At(selected.Root, prefix) as JObject ?? payload;
                string glb = (string)cur[file];
                if (!mirror && string.Equals((string)cur["agentVisual"], "Bogong", StringComparison.OrdinalIgnoreCase))
                    card.SetSummary("Procedural Bogong (" + ((string)cur["bogongVisual"]?["shape"] ?? "Moth") + ")");
                else if (!string.IsNullOrWhiteSpace(glb))
                    card.SetSummary(Path.GetFileName(glb));
                else
                    card.SetSummary((string)cur[builtin] ?? "Built-in prefab");
            });
        }

        private void BuildBogongVisualRows(VisualElement container, JObject swarmPayload, JObject bogongSchema, string[] bogongPath)
        {
            var bv = swarmPayload["bogongVisual"] as JObject ?? (ConfigSchema.NewValue(bogongSchema) as JObject ?? new JObject());
            string curShape = (string)ConfigSchema.EffectiveValue(bv["shape"], ConfigSchema.Child(bogongSchema, "shape")) ?? "Moth";
            bool isMoth = string.Equals(curShape, "Moth", StringComparison.OrdinalIgnoreCase);

            var shapeSeg = WorkbenchComponents.SegmentedControl(
                new[] { "Flapping Moth", "Circular Dot" },
                isMoth ? 0 : 1,
                idx => StudioEdit(selected, r => AssignAt(r, bogongPath.Concat(new[] { "shape" }).ToArray(), new JValue(idx == 0 ? "Moth" : "Dot")), true),
                "bogong-shape-segment");
            container.Add(WorkbenchComponents.FormRow("Bogong shape", shapeSeg, "GPU-flapping moth silhouette or circular dot patch.",
                bogongPath.Concat(new[] { "shape" }).ToArray(), ConfigSchema.Child(bogongSchema, "shape")));

            string[] primaryKeys = isMoth
                ? new[] { "sizeMode", "color", "bodyLengthMetres", "bodyDiameterMetres", "wingSpanMetres", "flapFrequencyHz", "wingOpacity", "angularSizeDegrees" }
                : new[] { "sizeMode", "color", "size", "angularSizeDegrees" };

            foreach (string k in primaryKeys)
            {
                if (bv[k] != null || bogongSchema["properties"]?[k] != null)
                    container.Add(BuildCleanSchemaPropertyRow(selected, bogongPath.Concat(new[] { k }).ToArray(),
                        ConfigSchema.Child(bogongSchema, k), bv, bogongSchema));
            }

            var adv = WorkbenchComponents.AdvancedDisclosure("Subpixel visibility & flicker", false, name: "bogong-advanced-disclosure");
            foreach (string k in new[] { "subpixelVisibility", "flickerFrequencyHz", "flickerDutyCycle" })
            {
                if (bv[k] != null || bogongSchema["properties"]?[k] != null)
                    adv.Add(BuildCleanSchemaPropertyRow(selected, bogongPath.Concat(new[] { k }).ToArray(),
                        ConfigSchema.Child(bogongSchema, k), bv, bogongSchema));
            }
            container.Add(adv);
        }

        private void BuildObjectAppearance(VisualElement target, JObject owner, JObject ownerSchema, string[] objectPath)
        {
            var schema = ConfigSchema.Child(ownerSchema, "appearance");
            if (schema["properties"] == null) return;
            BuildSurfaceControls(target, schema, objectPath.Concat(new[] { "appearance" }).ToArray());
        }

        private void BuildSurfaceControls(VisualElement target, JObject schema, string[] appearancePath)
        {
            JObject Value() => ConfigDocument.At(selected.Root, appearancePath) as JObject ?? JObject.FromObject(new ModelAppearanceConfig());
            void Edit(Action<JObject> action) => StudioEdit(selected, root =>
            {
                if (!(ConfigDocument.At(root, appearancePath) is JObject))
                    AssignAt(root, appearancePath, JObject.FromObject(new ModelAppearanceConfig()));
                action((JObject)ConfigDocument.At(root, appearancePath));
            }, false);

            if (schema["properties"]?["textureVariants"] != null)
                BuildTextureVariantPicker(target, selected, appearancePath);

            var colorControls = Row();
            var enabled = StateSwitch(
                ExperimentBlocks.Flag(Value()["enabled"]),
                on => Edit(value => value["enabled"] = on),
                "appearance-enabled-" + string.Join("-", appearancePath.Take(appearancePath.Length - 1)));
            enabled.style.marginRight = 10;
            BindViewState(enabled, () => enabled.SetValueWithoutNotify(ExperimentBlocks.Flag(Value()["enabled"])));
            colorControls.Add(enabled);

            var color = ColorControl(
                selected,
                appearancePath.Concat(new[] { "color" }).ToArray(),
                Value()["color"] as JObject ?? JObject.FromObject(new ColorConfig { r = 1, g = 1, b = 1, a = 1 }));
            BindViewState(color, () => color.SetEnabled(ExperimentBlocks.Flag(Value()["enabled"])));
            colorControls.Add(color);

            target.Add(WorkbenchComponents.FormRow(
                "Surface color override",
                colorControls,
                "Tint or replace the model's albedo color.",
                appearancePath,
                schema));

            var detail = WorkbenchComponents.AdvancedDisclosure("Surface metallic, smoothness & base texture", false,
                name: "surface-details-" + string.Join("-", appearancePath));
            var detailRows = new VisualElement();
            string[] surfKeys = { "keepTexture", "metallic", "smoothness" };
            for (int i = 0; i < surfKeys.Length; i++)
            {
                string key = surfKeys[i];
                detailRows.Add(BuildCleanSchemaPropertyRow(selected, appearancePath.Concat(new[] { key }).ToArray(),
                    ConfigSchema.Child(schema, key), Value(), schema, i == surfKeys.Length - 1));
            }
            BindViewState(detailRows, () => detailRows.SetEnabled(ExperimentBlocks.Flag(Value()["enabled"])));
            detail.Add(detailRows);
            target.Add(detail);
        }

        private void BuildTextureVariantPicker(VisualElement target, ConfigDocument document, string[] appearancePath)
        {
            var row = Row("texture-variant-picker");
            var available = new List<string>();
            string Caption(string value) => string.IsNullOrEmpty(value)
                ? "Original model texture"
                : available.Contains(value, StringComparer.OrdinalIgnoreCase) ? value : value + " · unavailable";

            var picker = new DropdownField("", new List<string> { "" }, 0)
            {
                name = "model-texture-variant-" + string.Join("-", appearancePath),
                tooltip = "Select a named replacement base-color texture, or keep the original model texture."
            };
            picker.style.width = 188;
            picker.formatSelectedValueCallback = Caption;
            picker.formatListItemCallback = Caption;
            row.Add(picker);

            picker.RegisterValueChangedCallback(change => Guard(() =>
            {
                RequireApplied();
                StudioEdit(document, root => AssignAt(root, appearancePath.Concat(new[] { "selectedTextureVariant" }).ToArray(), new JValue(change.newValue)), false);
            }));

            var edit = StudioButton("Variants…", "image", () => ShowTextureVariants(document, appearancePath), "quiet");
            edit.name = "edit-model-textures-" + string.Join("-", appearancePath);
            row.Add(edit);

            BindViewState(picker, () =>
            {
                var appearance = ConfigDocument.At(document.Root, appearancePath) as JObject;
                var choices = appearance?["textureVariants"] as JArray;
                available = choices?.OfType<JObject>().Where(entry => entry["name"]?.Type == JTokenType.String)
                    .Select(entry => (string)entry["name"]).Where(name => !string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList() ?? new List<string>();
                var values = new List<string> { "" };
                values.AddRange(available);
                string saved = appearance?["selectedTextureVariant"]?.Type == JTokenType.String ? (string)appearance["selectedTextureVariant"] : "";
                string current = available.FirstOrDefault(name => string.Equals(name, saved, StringComparison.OrdinalIgnoreCase)) ?? saved;
                if (!values.Contains(current)) values.Add(current);
                if (!picker.choices.SequenceEqual(values)) picker.choices = values;
                picker.SetValueWithoutNotify(current);
                picker.SetEnabled(values.Count > 1);
            });

            target.Add(WorkbenchComponents.FormRow(
                "Texture variant",
                row,
                "Swap named UV albedo textures on this model.",
                appearancePath.Concat(new[] { "selectedTextureVariant" }).ToArray()));
        }

        private void ShowTextureVariants(ConfigDocument document, string[] appearancePath)
        {
            RequireApplied();
            var appearance = ConfigDocument.At(document.Root, appearancePath) as JObject;
            var variants = appearance?["textureVariants"]?.DeepClone() as JArray ?? new JArray();
            string selectedName = appearance?["selectedTextureVariant"]?.Type == JTokenType.String ? (string)appearance["selectedTextureVariant"] : "";
            var selectedEntry = string.IsNullOrEmpty(selectedName) ? null : variants.OfType<JObject>().FirstOrDefault(entry =>
                entry["name"]?.Type == JTokenType.String && string.Equals((string)entry["name"], selectedName, StringComparison.OrdinalIgnoreCase));
            string originalEntryName = (string)selectedEntry?["name"];
            var dialog = OpenModal("Texture variants", "Name each PNG or JPEG. Use a path relative to the configuration directory, or browse to a file.");
            dialog.name = "texture-variants-dialog";
            var list = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            list.AddToClassList("texture-variant-list");
            dialog.Add(list);
            var actions = Row();
            actions.AddToClassList("texture-variant-actions");
            dialog.Add(actions);

            void RenderRows()
            {
                list.Clear();
                for (int index = 0; index < variants.Count; index++)
                {
                    int slot = index;
                    var entry = variants[slot] as JObject;
                    if (entry == null) { entry = new JObject(); variants[slot] = entry; }
                    var item = Row("texture-variant-entry");
                    list.Add(item);
                    var name = new TextField("Name") { name = "texture-variant-name-" + slot, value = entry["name"]?.ToString() ?? "" };
                    name.AddToClassList("texture-variant-name");
                    item.Add(name);
                    name.RegisterValueChangedCallback(change => entry["name"] = change.newValue);
                    var texPath = new TextField("Image file") { name = "texture-variant-path-" + slot, value = entry["texturePath"]?.ToString() ?? "" };
                    texPath.AddToClassList("texture-variant-path");
                    item.Add(texPath);
                    texPath.RegisterValueChangedCallback(change => entry["texturePath"] = change.newValue);
                    var fileTypes = new List<string> { "png", "jpg", "jpeg" };
                    int formatIndex = fileTypes.IndexOf(Path.GetExtension(texPath.value).TrimStart('.').ToLowerInvariant());
                    var format = new DropdownField(fileTypes, Math.Max(0, formatIndex)) { tooltip = "Choose the filter for the native image picker." };
                    format.AddToClassList("texture-variant-format");
                    item.Add(format);
                    var browse = IconButton("file", "Browse for texture image", () => BrowseFile("Open model texture", format.value, chosen => texPath.value = chosen));
                    browse.name = "browse-texture-variant-" + slot;
                    item.Add(browse);
                    item.Add(IconButton("trash", "Remove texture variant " + (slot + 1), () => { variants.RemoveAt(slot); RenderRows(); }));
                }
            }

            var add = StudioButton("Add variant", "plus", () =>
            {
                variants.Add(new JObject { ["name"] = "", ["texturePath"] = "" });
                RenderRows();
                list.Q<TextField>("texture-variant-name-" + (variants.Count - 1))?.Focus();
            }, "quiet");
            add.name = "add-texture-variant";
            actions.Add(add);

            var apply = StudioButton("Apply variants", "next", () =>
            {
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (JObject entry in variants)
                {
                    string name = (string)entry["name"];
                    if (string.IsNullOrWhiteSpace(name) || name != name.Trim() || !names.Add(name))
                        throw new ArgumentException("Give each texture variant a unique name without leading or trailing spaces.");
                    ModelTextureLibrary.ValidateReference((string)entry["texturePath"]);
                }
                string renamed = variants.Any(entry => ReferenceEquals(entry, selectedEntry)) ? (string)selectedEntry["name"] : "";
                StudioEdit(document, root =>
                {
                    AssignAt(root, appearancePath.Concat(new[] { "textureVariants" }).ToArray(), variants.DeepClone());
                    if (selectedEntry != null && renamed != originalEntryName)
                        AssignAt(root, appearancePath.Concat(new[] { "selectedTextureVariant" }).ToArray(), new JValue(renamed));
                }, false);
                CloseModal();
            }, "primary");
            apply.name = "apply-texture-variants";
            actions.Add(apply);
            RenderRows();
        }
    }
}
