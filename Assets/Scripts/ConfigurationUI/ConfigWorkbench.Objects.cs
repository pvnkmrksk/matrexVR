using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private bool buildingObjectCard;
        private bool appearancePreviews=true;
        private readonly HashSet<string> expandedClutterCollections=new HashSet<string>();
        private int? pendingScrollToObjectIndex;

        private void JumpToObjectCard(int objectIndex)
        {
            if (selected != null && objectIndex >= 2)
                expandedClutterCollections.Add(selected.Path);
            pendingScrollToObjectIndex = objectIndex;
            settingsTab = "Appearance";
            BuildContent();
        }

        private static VisualElement AddAppearancePreviewSlot(VisualElement parent)
        {
            var slot=new VisualElement();
            slot.AddToClassList("object-preview-slot");
            parent.Add(slot);
            return slot;
        }
        private void BuildObjectCollection(VisualElement target,JObject payload,JObject schema,string[] prefix)
        {
            var section=new VisualElement();section.AddToClassList("object-collection");target.Add(section);
            var header=Row("section-heading");section.Add(header);header.Add(new WorkbenchIcon("object"));header.Add(new Label("Objects"));
            string[] collectionPath=prefix.Concat(new[]{"objects"}).ToArray();var arraySchema=ConfigSchema.Child(schema,"objects");var itemSchema=ConfigSchema.Child(arraySchema,"",true);
            void AppendObjectPreset(string presetType, JObject scaleOverride = null, JObject positionOverride = null)
            {
                StudioEdit(selected, root =>
                {
                    if (!(ConfigDocument.At(root, collectionPath) is JArray)) AssignAt(root, collectionPath, new JArray());
                    var value = ConfigSchema.NewValue(itemSchema) as JObject ?? new JObject();
                    value["enabled"] = true;
                    value["modelPath"] = "";
                    value["type"] = presetType;
                    if (scaleOverride != null) value["scale"] = scaleOverride;
                    if (positionOverride != null) value["position"] = positionOverride;
                    ((JArray)ConfigDocument.At(root, collectionPath)).Add(value);
                });
            }
            var add=StudioButton("Add object","plus",()=>AppendObjectPreset("Cube"),"quiet");
            add.name="add-scene-object";
            add.tooltip="Add a configurable 3D object or custom .glb asset to this scene.";
            header.Add(add);

            var addBar=StudioButton("+ Bar","plus",()=>AppendObjectPreset("Cylinder",
                new JObject{["x"]=new JRaw("2"),["y"]=new JRaw("20"),["z"]=new JRaw("2")},
                new JObject{["x"]=new JRaw("0"),["y"]=new JRaw("0"),["z"]=new JRaw("20")}),"quiet");
            addBar.tooltip="Add a vertical bar / cylinder target ahead of the animal (+Z).";
            header.Add(addBar);

            var addDot=StudioButton("+ Dot / Sphere","plus",()=>AppendObjectPreset("Sphere",
                new JObject{["x"]=new JRaw("2"),["y"]=new JRaw("2"),["z"]=new JRaw("2")},
                new JObject{["x"]=new JRaw("0"),["y"]=new JRaw("2"),["z"]=new JRaw("20")}),"quiet");
            addDot.tooltip="Add a spherical dot target ahead of the animal (+Z).";
            header.Add(addDot);

            var objects=payload["objects"] as JArray??new JArray();
            if(objects.Count==0){var empty=new Label("No discrete objects in this phase. Add a Bar, Dot/Sphere, built-in scene prefab, or custom .glb model.");empty.AddToClassList("quiet-hint");section.Add(empty);}

            bool isClutter = objects.Count > 8;
            bool clutterExpanded = selected != null && expandedClutterCollections.Contains(selected.Path);
            if (isClutter && clutterExpanded)
            {
                var collapseBar = Row("clutter-summary-card");
                collapseBar.Add(Pill($"{objects.Count} objects expanded", "accent"));
                var collapseBtn = StudioButton("Collapse scenery list (show first 2)", "up", () =>
                {
                    expandedClutterCollections.Remove(selected.Path);
                    RebuildPreservingView();
                }, "quiet");
                collapseBar.Add(collapseBtn);
                section.Add(collapseBar);
            }

            int visibleCount = isClutter && !clutterExpanded ? 2 : objects.Count;
            for(int index=0;index<visibleCount;index++)
            {
                if(!(objects[index] is JObject owner))continue;
                int item=index;string[] objectPath=collectionPath.Concat(new[]{item.ToString()}).ToArray();
                var card=new VisualElement{name="scene-object-"+item};card.AddToClassList("scene-object-card");section.Add(card);
                var heading=Row("object-heading");card.Add(heading);heading.Add(new WorkbenchIcon("object"));
                ArenaGeometryMath.ResolveObjectPlanarPose(owner, out _, out _, out _, out double objRadius, out double objAngle, out _, out _);
                string typeSummary = !string.IsNullOrWhiteSpace((string)owner["modelPath"])
                    ? Path.GetFileNameWithoutExtension((string)owner["modelPath"]) + " (.glb)"
                    : ((string)owner["type"] ?? "Object");
                var name=new Label($"Object {item+1} · {typeSummary}");name.AddToClassList("object-name");heading.Add(name);
                heading.Add(Pill($"{objAngle:+0.#;-0.#;0}° · r={objRadius:0.##}", "muted-pill"));
                var enabled=StateSwitch(ExperimentBlocks.Flag(owner["enabled"],true),on=>StudioEdit(selected,root=>AssignAt(root,objectPath.Concat(new[]{"enabled"}).ToArray(),new JValue(on)),false),"flag-objects-"+item+"-enabled");enabled.text="Enabled";heading.Add(enabled);
                heading.Add(IconButton("copy","Duplicate object",()=>StudioEdit(selected,root=>((JArray)ConfigDocument.At(root,collectionPath)).Insert(item+1,ConfigDocument.At(root,objectPath).DeepClone()))));
                heading.Add(IconButton("trash","Remove object",()=>StudioEdit(selected,root=>((JArray)ConfigDocument.At(root,collectionPath)).RemoveAt(item))));
                var body=new VisualElement();card.Add(body);BindViewState(body,()=>body.SetEnabled(ExperimentBlocks.Flag(ConfigDocument.At(selected.Root,objectPath)?["enabled"],true)));
                BindViewState(enabled,()=>enabled.SetValueWithoutNotify(ExperimentBlocks.Flag(ConfigDocument.At(selected.Root,objectPath)?["enabled"],true)));
                var visual=Row("object-visual-row");body.Add(visual);var controls=new VisualElement();controls.AddToClassList("object-main-controls");visual.Add(controls);
                buildingObjectCard=true;
                try
                {
                    foreach(string key in new[]{"type","modelPath"})controls.Add(Setting(selected,objectPath.Concat(new[]{key}).ToArray(),ConfigSchema.Child(itemSchema,key),owner,itemSchema));
                    BuildObjectAppearance(controls,owner,itemSchema,objectPath);
                }
                finally{buildingObjectCard=false;}
                if(appearancePreviews) AddObjectPreview(AddAppearancePreviewSlot(visual),selected,objectPath.Concat(new[]{"modelPath"}).ToArray());

                string detailKey = selected.Path + "|object-details-" + item;
                if (pendingScrollToObjectIndex == item) expandedSections.Add(detailKey);
                var details=new Foldout{name="object-details-"+item,text="Position, size & animation",value=expandedSections.Contains(detailKey)};
                details.AddToClassList("editor-disclosure");
                details.RegisterValueChangedCallback(e =>
                {
                    if (e.target != details) return;
                    if (e.newValue) expandedSections.Add(detailKey); else expandedSections.Remove(detailKey);
                });
                body.Add(details);

                // Polar <-> Cartesian live helper bar inside placement foldout
                var polarBar = Row();
                polarBar.style.marginBottom = 6;
                var polarSummary = new Label();
                polarSummary.AddToClassList("quiet-hint");
                polarSummary.style.flexGrow = 1;
                polarBar.Add(polarSummary);
                BindViewState(polarSummary, () =>
                {
                    var curObj = ConfigDocument.At(selected.Root, objectPath) as JObject;
                    if (curObj == null) return;
                    ArenaGeometryMath.ResolveObjectPlanarPose(curObj, out double cx, out double cy, out double cz, out double cr, out double ca, out _, out _);
                    polarSummary.text = $"Polar equivalent: distance r = {cr:0.###}, angle θ = {ca:+0.##;-0.##;0}° (0°=+Z North, +90°=+X East), height y = {cy:0.###}  |  XYZ = ({cx:0.##}, {cy:0.##}, {cz:0.##})";
                });
                var setPolarBtn = StudioButton("Place by Polar (r, θ°)…", "motion", () => ShowPolarPlacementDialog(objectPath), "quiet");
                setPolarBtn.tooltip = "Position this object by radial distance and azimuth angle (0° = North/+Z, +90° = East/+X, −90° = West/−X).";
                polarBar.Add(setPolarBtn);
                details.Add(polarBar);

                buildingObjectCard=true;
                try
                {
                    var grid=new VisualElement();grid.AddToClassList("settings-grid");details.Add(grid);
                    foreach(string key in new[]{"position","polar","scale","targetSizeMeters","visualAngleDegrees","rotation","groundOnTerrain","enableCollider","animationClip","animationSpeed"})
                        if(owner[key]!=null||itemSchema["properties"]?[key]!=null)grid.Add(Setting(selected,objectPath.Concat(new[]{key}).ToArray(),ConfigSchema.Child(itemSchema,key),owner,itemSchema));
                    var advanced=new Foldout {text="Built-in materials & other parameters",value=false};advanced.AddToClassList("editor-disclosure");details.Add(advanced);
                    var extras=new VisualElement();extras.AddToClassList("settings-grid");advanced.Add(extras);
                    foreach(string key in DisplayKeys(owner,itemSchema).Except(new[]{"enabled","type","modelPath","appearance","position","polar","scale","targetSizeMeters","visualAngleDegrees","rotation","groundOnTerrain","enableCollider","animationClip","animationSpeed"}))
                        extras.Add(Setting(selected,objectPath.Concat(new[]{key}).ToArray(),ConfigSchema.Child(itemSchema,key),owner,itemSchema));
                }
                finally{buildingObjectCard=false;}

                if (pendingScrollToObjectIndex == item)
                {
                    pendingScrollToObjectIndex = null;
                    card.schedule.Execute(() => card.GetFirstAncestorOfType<ScrollView>()?.ScrollTo(card)).StartingIn(30);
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
                info.Add(new Label($"Showing first 2 of {objects.Count} objects · {objects.Count - 2} repeated scenery items grouped ({string.Join(", ", groups.Take(4))})")
                {
                    style = { unityFontStyleAndWeight = UnityEngine.FontStyle.Bold }
                });
                var sub = new Label("Grouped automatically so large forest/clutter scenes stay responsive. All items remain intact in JSON.");
                sub.AddToClassList("quiet-hint");
                info.Add(sub);
                summaryCard.Add(info);
                var expandBtn = StudioButton($"Show all {objects.Count} object cards", "down", () =>
                {
                    expandedClutterCollections.Add(selected.Path);
                    RebuildPreservingView();
                }, "quiet");
                expandBtn.name = "expand-clutter-objects";
                summaryCard.Add(expandBtn);
                section.Add(summaryCard);
            }
        }

        private void ShowPolarPlacementDialog(string[] objectPath)
        {
            RequireApplied();
            var cur = ConfigDocument.At(selected.Root, objectPath) as JObject ?? new JObject();
            ArenaGeometryMath.ResolveObjectPlanarPose(cur, out _, out double curY, out _, out double curR, out double curAngle, out _, out _);
            var dialog = OpenModal("Place Object by Polar Coordinates",
                "Angle θ is measured clockwise from +Z (0° = North/ahead, +90° = East/right, −90° = West/left).");
            dialog.AddToClassList("small-dialog");
            var rField = new TextField("Radial distance (r)") { name = "polar-dialog-radius", value = curR > 0 ? curR.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) : "20" };
            var aField = new TextField("Azimuth angle θ (°)") { name = "polar-dialog-angle", value = curAngle.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) };
            var hField = new TextField("Vertical height (y)") { name = "polar-dialog-height", value = curY.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) };
            dialog.Add(rField); dialog.Add(aField); dialog.Add(hField);
            var faceOrigin = new Toggle("Rotate yaw to face (0, 0)") { value = false };
            dialog.Add(faceOrigin);
            var apply = StudioButton("Apply placement", "motion", () =>
            {
                if (!double.TryParse(rField.value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double r) || r < 0)
                    throw new ArgumentException("Enter a non-negative radial distance.");
                if (!double.TryParse(aField.value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double ang))
                    throw new ArgumentException("Enter a valid angle in degrees.");
                if (!double.TryParse(hField.value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double h))
                    throw new ArgumentException("Enter a valid height.");
                var (nx, ny, nz) = ArenaGeometryMath.PolarToCartesian(r, ang, h);
                StudioEdit(selected, root =>
                {
                    var targetObj = ConfigDocument.At(root, objectPath) as JObject;
                    if (targetObj == null) return;
                    if (targetObj["polar"] is JObject pol)
                    {
                        pol["radius"] = new JRaw(r.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                        pol["angle"] = new JRaw(ang.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                        pol["height"] = new JRaw(h.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        targetObj["position"] = new JObject
                        {
                            ["x"] = new JRaw(nx.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture)),
                            ["y"] = new JRaw(ny.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture)),
                            ["z"] = new JRaw(nz.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture))
                        };
                    }
                    if (faceOrigin.value)
                    {
                        double inwardYaw = ((ang + 180.0) % 360.0 + 360.0) % 360.0;
                        if (inwardYaw > 180.0) inwardYaw -= 360.0;
                        if (targetObj["rotation"] is JObject rot)
                            rot["y"] = new JRaw(Math.Round(inwardYaw, 4).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
                        else
                            targetObj["mu"] = new JRaw(Math.Round(inwardYaw, 4).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
                    }
                }, false);
                CloseModal();
            }, "primary");
            dialog.Add(apply);
        }
        private void BuildPopulationAppearance(VisualElement target,JObject payload,JObject schema,string[] prefix)
        {
            bool mirror=selected.SchemaId=="kannadi"&&!string.Equals((string)payload["populationMode"],"Swarm",StringComparison.OrdinalIgnoreCase);
            if(!mirror && payload["swarm"] is JObject nested)
            {
                payload=nested;
                schema=ConfigSchema.Child(schema,"swarm");
                prefix=prefix.Concat(new[]{"swarm"}).ToArray();
            }
            string file=mirror?"kannadiModelPath":"modelPath",builtin=mirror?"kannadiTilePrefab":"agentVisual";
            if(schema["properties"]?[file]==null&&schema["properties"]?[builtin]==null)return;
            var heading=Row("section-heading");heading.Add(new WorkbenchIcon("object"));heading.Add(new Label(mirror?"Tracked animal model":"Generated swarm model"));target.Add(heading);
            var row=Row("object-visual-row");target.Add(row);var controls=new VisualElement();controls.AddToClassList("object-main-controls");row.Add(controls);
            buildingObjectCard=true;
            try
            {
                foreach(string key in new[]{builtin,file,"modelAppearance"})if(schema["properties"]?[key]!=null)controls.Add(Setting(selected,prefix.Concat(new[]{key}).ToArray(),ConfigSchema.Child(schema,key),payload,schema));
                if(!mirror && schema["properties"]?["bogongVisual"]!=null)
                {var details=new Foldout{text="Bogong visual settings",value=false};details.AddToClassList("editor-disclosure");controls.Add(details);details.Add(Setting(selected,prefix.Concat(new[]{"bogongVisual"}).ToArray(),ConfigSchema.Child(schema,"bogongVisual"),payload,schema));}
            }
            finally{buildingObjectCard=false;}
            if(appearancePreviews) AddObjectPreview(AddAppearancePreviewSlot(row),selected,prefix.Concat(new[]{file}).ToArray());
        }
        private void BuildObjectAppearance(VisualElement target,JObject owner,JObject ownerSchema,string[] objectPath)
        {
            var schema=ConfigSchema.Child(ownerSchema,"appearance");if(schema["properties"]==null)return;
            BuildSurfaceControls(target,schema,objectPath.Concat(new[]{"appearance"}).ToArray());
        }
        private void BuildSurfaceControls(VisualElement target,JObject schema,string[] appearancePath)
        {
            JObject Value()=>ConfigDocument.At(selected.Root,appearancePath) as JObject??JObject.FromObject(new ModelAppearanceConfig());
            void Edit(Action<JObject> action)=>StudioEdit(selected,root=>{
                if(!(ConfigDocument.At(root,appearancePath) is JObject))AssignAt(root,appearancePath,JObject.FromObject(new ModelAppearanceConfig()));
                action((JObject)ConfigDocument.At(root,appearancePath));
            },false);
            if(schema["properties"]?["textureVariants"]!=null) BuildTextureVariantPicker(target,selected,appearancePath);
            var row=Row("object-color-row");target.Add(row);
            var enabled=StateSwitch(ExperimentBlocks.Flag(Value()["enabled"]),on=>Edit(value=>value["enabled"]=on),"appearance-enabled-"+string.Join("-",appearancePath.Take(appearancePath.Length-1)));enabled.text="Override color";row.Add(enabled);
            BindViewState(enabled,()=>enabled.SetValueWithoutNotify(ExperimentBlocks.Flag(Value()["enabled"])));
            var color=ColorControl(selected,appearancePath.Concat(new[]{"color"}).ToArray(),Value()["color"] as JObject??JObject.FromObject(new ColorConfig{r=1,g=1,b=1,a=1}));row.Add(color);
            BindViewState(color,()=>color.SetEnabled(ExperimentBlocks.Flag(Value()["enabled"])));
            var detail=new Foldout {text="Surface details",value=false};detail.AddToClassList("surface-details");target.Add(detail);
            var grid=new VisualElement();grid.AddToClassList("settings-grid");detail.Add(grid);
            foreach(string key in new[]{"keepTexture","metallic","smoothness"})grid.Add(Setting(selected,appearancePath.Concat(new[]{key}).ToArray(),ConfigSchema.Child(schema,key),Value(),schema));
            BindViewState(grid,()=>grid.SetEnabled(ExperimentBlocks.Flag(Value()["enabled"])));
        }

        private void BuildTextureVariantPicker(VisualElement target,ConfigDocument document,string[] appearancePath)
        {
            var row=Row("texture-variant-picker");target.Add(row);
            var available=new List<string>();
            string Caption(string value)=>string.IsNullOrEmpty(value)?"Original model texture":
                available.Contains(value,StringComparer.OrdinalIgnoreCase)?value:value+" · unavailable";
            var picker=new DropdownField("Texture variant",new List<string>{""},0) {
                name="model-texture-variant-"+string.Join("-",appearancePath),
                tooltip="A named image replaces the model's base-color texture. Original uses the current Keep texture setting."
            };
            picker.formatSelectedValueCallback=Caption;
            picker.formatListItemCallback=Caption;
            row.Add(picker);
            picker.RegisterValueChangedCallback(change=>Guard(()=>{
                RequireApplied();
                StudioEdit(document,root=>AssignAt(root,appearancePath.Concat(new[]{"selectedTextureVariant"}).ToArray(),new JValue(change.newValue)),false);
            }));
            var edit=StudioButton("Edit variants","image",()=>ShowTextureVariants(document,appearancePath),"quiet");
            edit.name="edit-model-textures-"+string.Join("-",appearancePath);
            row.Add(edit);
            BindViewState(picker,()=>{
                var appearance=ConfigDocument.At(document.Root,appearancePath) as JObject;
                var choices=appearance?["textureVariants"] as JArray;
                available=choices?.OfType<JObject>().Where(entry=>entry["name"]?.Type==JTokenType.String)
                    .Select(entry=>(string)entry["name"]).Where(name=>!string.IsNullOrWhiteSpace(name))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList()??new List<string>();
                var values=new List<string>{""};
                values.AddRange(available);
                string saved=appearance?["selectedTextureVariant"]?.Type==JTokenType.String?(string)appearance["selectedTextureVariant"]:"";
                string current=available.FirstOrDefault(name=>string.Equals(name,saved,StringComparison.OrdinalIgnoreCase))??saved;
                if(!values.Contains(current))values.Add(current);
                if(!picker.choices.SequenceEqual(values))picker.choices=values;
                picker.SetValueWithoutNotify(current);
                picker.SetEnabled(values.Count>1);
            });
        }

        private void ShowTextureVariants(ConfigDocument document,string[] appearancePath)
        {
            RequireApplied();
            var appearance=ConfigDocument.At(document.Root,appearancePath) as JObject;
            var variants=appearance?["textureVariants"]?.DeepClone() as JArray??new JArray();
            string selectedName=appearance?["selectedTextureVariant"]?.Type==JTokenType.String?(string)appearance["selectedTextureVariant"]:"";
            var selectedEntry=string.IsNullOrEmpty(selectedName)?null:variants.OfType<JObject>().FirstOrDefault(entry=>
                entry["name"]?.Type==JTokenType.String&&string.Equals((string)entry["name"],selectedName,StringComparison.OrdinalIgnoreCase));
            string originalEntryName=(string)selectedEntry?["name"];
            var dialog=OpenModal("Texture variants","Name each PNG or JPEG. Use a path relative to the configuration directory, or browse to a file.");
            dialog.name="texture-variants-dialog";
            var list=new ScrollView {horizontalScrollerVisibility=ScrollerVisibility.Hidden};
            list.AddToClassList("texture-variant-list");dialog.Add(list);
            var actions=Row();actions.AddToClassList("texture-variant-actions");dialog.Add(actions);
            void RenderRows()
            {
                list.Clear();
                for(int index=0;index<variants.Count;index++)
                {
                    int slot=index;
                    var entry=variants[slot] as JObject;
                    if(entry==null){entry=new JObject();variants[slot]=entry;}
                    var item=Row("texture-variant-entry");list.Add(item);
                    var name=new TextField("Name") {name="texture-variant-name-"+slot,value=entry["name"]?.ToString()??""};
                    name.AddToClassList("texture-variant-name");item.Add(name);
                    name.RegisterValueChangedCallback(change=>entry["name"]=change.newValue);
                    var path=new TextField("Image file") {name="texture-variant-path-"+slot,value=entry["texturePath"]?.ToString()??""};
                    path.AddToClassList("texture-variant-path");item.Add(path);
                    path.RegisterValueChangedCallback(change=>entry["texturePath"]=change.newValue);
                    var fileTypes=new List<string>{"png","jpg","jpeg"};
                    int formatIndex=fileTypes.IndexOf(Path.GetExtension(path.value).TrimStart('.').ToLowerInvariant());
                    var format=new DropdownField(fileTypes,Math.Max(0,formatIndex)) {tooltip="Choose the filter for the native image picker."};
                    format.AddToClassList("texture-variant-format");item.Add(format);
                    var browse=IconButton("file","Browse for texture image",()=>BrowseFile("Open model texture",format.value,chosen=>path.value=chosen));
                    browse.name="browse-texture-variant-"+slot;item.Add(browse);
                    item.Add(IconButton("trash","Remove texture variant "+(slot+1),()=>{variants.RemoveAt(slot);RenderRows();}));
                }
            }
            var add=StudioButton("Add variant","plus",()=>{
                variants.Add(new JObject {["name"]="",["texturePath"]=""});RenderRows();
                list.Q<TextField>("texture-variant-name-"+(variants.Count-1))?.Focus();
            },"quiet");
            add.name="add-texture-variant";
            actions.Add(add);
            var apply=StudioButton("Apply variants","next",()=>{
                var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach(JObject entry in variants)
                {
                    string name=(string)entry["name"];
                    if(string.IsNullOrWhiteSpace(name)||name!=name.Trim()||!names.Add(name))
                        throw new ArgumentException("Give each texture variant a unique name without leading or trailing spaces.");
                    ModelTextureLibrary.ValidateReference((string)entry["texturePath"]);
                }
                string renamed=variants.Any(entry=>ReferenceEquals(entry,selectedEntry))?(string)selectedEntry["name"]:"";
                StudioEdit(document,root=>{
                    AssignAt(root,appearancePath.Concat(new[]{"textureVariants"}).ToArray(),variants.DeepClone());
                    if(selectedEntry!=null&&renamed!=originalEntryName)
                        AssignAt(root,appearancePath.Concat(new[]{"selectedTextureVariant"}).ToArray(),new JValue(renamed));
                },false);
                CloseModal();
            },"primary");
            apply.name="apply-texture-variants";
            actions.Add(apply);
            RenderRows();
        }
    }
}
