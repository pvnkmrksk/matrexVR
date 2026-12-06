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
        private string ChoiceCatalogScene()
        {
            string fallback = selected.SchemaId == "dynamic-choice" ? "Choice_desync"
                : selected.SchemaId == "optomotor" ? "Optomotor"
                : selected.SchemaId == "kannadi" || selected.SchemaId == "swarm" ? "Kannadi"
                : selected.SchemaId == "rugosity" ? "TerrainCueLab" : "Choice";
            var matches = BuilderSteps.OfType<JObject>().Where(step =>
            {
                string reference = BlockReference(step);
                if (string.IsNullOrEmpty(reference)) return false;
                try { return Path.GetFullPath(ExperimentConfigFiles.Resolve(reference)) == selected.Path; }
                catch { return false; }
            }).ToArray();
            var current = Block(activeBlock);
            return (string)(matches.FirstOrDefault(step => ReferenceEquals(step, current)) ?? matches.FirstOrDefault())?["sceneName"] ?? fallback;
        }

        private bool TryChoiceCatalogControl(string[] parts, JToken value, Action<JToken> assign, out VisualElement control)
        {
            control = null;
            if (parts.Last() == "modelPath" || parts.Last() == "kannadiModelPath")
            {
                string modelCurrent = value?.Type == JTokenType.String ? value.ToString() : "";
                var modelPaths = new List<string> { "" };
                try
                {
                    if (Directory.Exists(RuntimePaths.ConfigRoot))
                    {
                        modelPaths.AddRange(Directory.EnumerateFiles(RuntimePaths.ConfigRoot, "*", SearchOption.AllDirectories)
                            .Where(p => string.Equals(Path.GetExtension(p), ".glb", StringComparison.OrdinalIgnoreCase))
                            .Take(4096)
                            .Select(p => Path.GetRelativePath(RuntimePaths.ConfigRoot, p).Replace('\\', '/'))
                            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase));
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }

                if (!modelPaths.Contains(modelCurrent)) modelPaths.Add(modelCurrent);
                var modelLabels = modelPaths.Select(CustomModelLibrary.Label).ToList();
                var modelPicker = new DropdownField(modelLabels, modelPaths.IndexOf(modelCurrent))
                {
                    name = "external-model-" + string.Join("-", parts),
                    tooltip = "Choose a .glb model from your Config library."
                };
                modelPicker.formatSelectedValueCallback = lbl =>
                    string.IsNullOrEmpty(lbl) ? "Library…"
                    : lbl.Contains('/') ? "Model · " + Path.GetFileNameWithoutExtension(lbl)
                    : lbl;
                var modelRow = new VisualElement();
                modelRow.AddToClassList("external-model-control");
                var topRow = new VisualElement();
                topRow.AddToClassList("external-model-top-row");
                modelPicker.AddToClassList("model-file-menu");

                var modelInput = new TextField
                {
                    value = modelCurrent,
                    isDelayed = true,
                    name = "external-model-path-" + string.Join("-", parts),
                    tooltip = "Model path relative to Config, or an existing absolute .glb path. Archived automatically with recordings."
                };
                modelInput.textEdition.placeholder = "Select or browse .glb model…";
                topRow.Add(modelPicker);

                void UseModel(string chosenPath)
                {
                    assign(new JValue(chosenPath));
                    RefreshBoundText(modelInput, chosenPath);
                    if (!modelPaths.Contains(chosenPath))
                    {
                        modelPaths.Add(chosenPath);
                        modelLabels.Add(CustomModelLibrary.Label(chosenPath));
                        modelPicker.choices = modelLabels;
                    }
                    modelPicker.SetValueWithoutNotify(CustomModelLibrary.Label(chosenPath));
                }

                var browse = IconButton("file", "Browse for a .glb file", () => BrowseFile("Open GLB model", "glb", UseModel));
                browse.name = "browse-external-model-" + string.Join("-", parts);
                topRow.Add(browse);

                var import = StudioButton("Blender…", "file", () => ShowBlenderImport(UseModel), "quiet");
                import.name = "open-blender-import-" + string.Join("-", parts);
                import.tooltip = "Convert and import a .blend file directly into Config/Models/Imported.";
                import.style.flexShrink = 0;
                topRow.Add(import);

                var saveModel = IconButton("save", "Save model into Config library…", () => ShowSaveModel(modelInput.value, UseModel));
                saveModel.name = "save-model-library-" + string.Join("-", parts);
                saveModel.style.flexShrink = 0;
                topRow.Add(saveModel);

                modelRow.Add(topRow);
                modelRow.Add(modelInput);

                BindViewState(saveModel, () => saveModel.SetEnabled(!string.IsNullOrWhiteSpace(ConfigDocument.At(selected.Root, parts)?.ToString())));
                BindViewState(modelInput, () => RefreshBoundText(modelInput, ConfigDocument.At(selected.Root, parts)?.ToString() ?? ""));
                BindViewState(modelPicker, () =>
                {
                    string currentPath = ConfigDocument.At(selected.Root, parts)?.ToString() ?? "";
                    if (!modelPaths.Contains(currentPath))
                    {
                        modelPaths.Add(currentPath);
                        modelLabels.Add(CustomModelLibrary.Label(currentPath));
                        modelPicker.choices = modelLabels;
                    }
                    modelPicker.SetValueWithoutNotify(CustomModelLibrary.Label(currentPath));
                });
                BindDelayedText(modelInput, text => assign(new JValue(text)));
                modelPicker.RegisterValueChangedCallback(e => Guard(() =>
                {
                    RequireApplied();
                    string chosen = modelPaths[modelLabels.IndexOf(e.newValue)];
                    assign(new JValue(chosen));
                    RefreshBoundText(modelInput, chosen);
                }));
                control = modelRow;
                return true;
            }

            bool kannadi = parts.Last() == "kannadiTilePrefab";
            if (!kannadi && !ChoiceAssetCatalog.IsObjectField(parts)) return false;
            var entries = ChoiceAssetCatalog.Load().Entries(kannadi ? "Kannadi" : ChoiceCatalogScene(), kannadi ? "type" : parts.Last());
            if (entries.Count == 0) return false;

            string current = value?.Type == JTokenType.String ? value.ToString() : "";
            var labels = entries.Select(entry => entry.Label).ToList();
            labels.Insert(0, kannadi ? "Choose built-in model…" : "Choose shape / prefab…");
            const string custom = "Custom registered name…";
            labels.Add(custom);

            string LabelFor(string name)
            {
                var owner = ConfigDocument.At(selected.Root, parts.Take(parts.Length - 1).ToArray()) as JObject;
                bool HasModelPath(string key) => owner?[key] is JValue mp && mp.Type == JTokenType.String && !string.IsNullOrWhiteSpace(mp.Value<string>());
                if ((kannadi && HasModelPath("kannadiModelPath")) || ((kannadi || parts.Last() == "type") && HasModelPath("modelPath")))
                    return labels[0];
                var entry = entries.FirstOrDefault(item => item.Name == name);
                if (entry != null) return entry.Label;
                if (string.IsNullOrEmpty(name)) return labels[0];
                string label = name + " · custom";
                if (!labels.Contains(label)) labels.Insert(labels.Count - 1, label);
                return label;
            }

            bool IsCustomName(string name) => !string.IsNullOrEmpty(name) && entries.All(item => item.Name != name);
            var document = selected;
            var row = Row("asset-picker-control");
            var picker = new DropdownField(labels, 0) { name = "choice-asset-" + string.Join("-", parts) };
            picker.SetValueWithoutNotify(LabelFor(current));
            row.Add(picker);

            var customInput = new TextField
            {
                value = IsCustomName(current) ? current : "",
                isDelayed = true,
                name = "choice-custom-inline-" + string.Join("-", parts)
            };
            customInput.AddToClassList("property-text");
            customInput.style.minWidth = 120;
            customInput.style.flexGrow = 1;
            customInput.style.marginLeft = 6;
            customInput.style.display = IsCustomName(current) ? DisplayStyle.Flex : DisplayStyle.None;
            customInput.textEdition.placeholder = "Registered asset name";
            BindDelayedText(customInput, entered =>
            {
                string trimmed = (entered ?? "").Trim();
                if (!string.IsNullOrEmpty(trimmed)) assign(new JValue(trimmed));
            });
            row.Add(customInput);

            void EditName()
            {
                RequireApplied();
                var dialog = OpenModal("Registered Asset Name", "Enter an exact scene-registered prefab or material name.");
                dialog.AddToClassList("small-dialog");
                var input = new TextField("JSON name")
                {
                    value = ConfigDocument.At(document.Root, parts)?.ToString() ?? "",
                    isDelayed = true,
                    name = "choice-custom-" + string.Join("-", parts)
                };
                dialog.Add(input);
                dialog.Add(StudioButton("Use name", "next", () => { RequireApplied(); assign(new JValue(input.value)); CloseModal(); }, "primary"));
                dialog.RegisterCallback<DetachFromPanelEvent>(_ => picker.SetValueWithoutNotify(LabelFor(ConfigDocument.At(document.Root, parts)?.ToString() ?? "")));
            }

            picker.RegisterValueChangedCallback(evt => Guard(() =>
            {
                RequireApplied();
                if (evt.newValue == custom)
                {
                    customInput.style.display = DisplayStyle.Flex;
                    customInput.Focus();
                    return;
                }
                var chosen = entries.FirstOrDefault(entry => entry.Label == evt.newValue);
                if (chosen != null)
                {
                    assign(new JValue(chosen.Name));
                    customInput.SetValueWithoutNotify("");
                    customInput.style.display = DisplayStyle.None;
                }
            }));

            var edit = IconButton("code", "Enter an exact registered asset name", EditName);
            edit.name = "edit-choice-name-" + string.Join("-", parts);
            row.Add(edit);
            BindViewState(picker, () =>
            {
                string latest = ConfigDocument.At(document.Root, parts)?.ToString() ?? "";
                picker.SetValueWithoutNotify(LabelFor(latest));
                bool showCustom = IsCustomName(latest);
                if (showCustom && customInput.panel?.focusController?.focusedElement != customInput)
                    customInput.SetValueWithoutNotify(latest);
                customInput.style.display = showCustom ? DisplayStyle.Flex : DisplayStyle.None;
            });
            control = row;
            return true;
        }

        private void AddChoiceCatalogAction(VisualElement target)
        {
            if (selected.SchemaId != "choice" && selected.SchemaId != "dynamic-choice") return;
            var action = StudioButton("Scene Assets", "file", ShowChoiceCatalog, "quiet");
            action.name = "show-choice-assets";
            action.tooltip = "Browse built-in objects and materials registered by the active Unity scene.";
            target.Add(action);
        }

        private void ShowChoiceCatalog()
        {
            string scene = ChoiceCatalogScene();
            var catalog = ChoiceAssetCatalog.Load();
            var dialog = OpenModal("Registered Scene Assets",
                "Assets registered by " + ExperimentBlocks.HumanSceneName(scene) + " (" + scene + ").");
            var scroll = new ScrollView { name = "choice-asset-catalog" };
            scroll.style.maxHeight = 420;
            dialog.Add(scroll);
            var columns = Row();
            columns.style.alignItems = Align.FlexStart;
            scroll.Add(columns);
            foreach (string role in new[] { "type", "material" })
            {
                var column = new VisualElement { style = { flexGrow = 1, flexBasis = 0, marginRight = 12 } };
                columns.Add(column);
                var entries = catalog.Entries(scene, role);
                var heading = new Label((role == "type" ? "Objects" : "Materials") + " · " + entries.Count);
                heading.AddToClassList("section-heading");
                column.Add(heading);
                foreach (var entry in entries)
                {
                    var name = new Label(entry.Label) { tooltip = entry.Source + "\n" + entry.Description };
                    name.AddToClassList("setting-title");
                    name.style.marginBottom = 6;
                    column.Add(name);
                }
                if (entries.Count == 0)
                    column.Add(new Label("This scene has no registered " + (role == "type" ? "configurable objects" : "material overrides") + "."));
            }
        }
    }
}
