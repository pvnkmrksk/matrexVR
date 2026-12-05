using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private string ActiveSequenceDisplayTitle()
        {
            string explicitTitle = Workspace?.Sequence?.Root?["title"]?.Type == JTokenType.String
                ? Workspace.Sequence.Root["title"].ToString()
                : null;
            return ExperimentStarterCatalog.ResolveSequenceTitle(
                Workspace?.Sequence?.Path,
                explicitTitle,
                ExperimentBlocks.CleanTitle(Workspace?.Sequence?.Path, Workspace?.Sequence?.Root as JObject, BuilderSteps));
        }

        internal void CreateBlankExperiment()
        {
            RequireApplied();
            CloseModal();
            LeaveRecordingLibrary();

            string userDir = Path.Combine(RuntimePaths.ConfigRoot, "UserConfigs");
            Directory.CreateDirectory(userDir);

            int index = 1;
            string seqPath;
            do
            {
                seqPath = Path.Combine(userDir, $"custom-experiment-{index:00}.sequence.json");
                index++;
            } while (File.Exists(seqPath));

            string defaultStimulus = "Examples/Worlds/flat-base.experiment.json";
            string resolvedStimulus = ExperimentConfigFiles.Resolve(defaultStimulus);
            if (!File.Exists(resolvedStimulus))
                defaultStimulus = "Templates/choice.template.json";

            var blankSequence = new JObject
            {
                ["title"] = $"Custom Experiment {index - 1:00}",
                ["autoStart"] = false,
                ["loop"] = false,
                ["loopStartIndex"] = 0,
                ["randomise"] = false,
                ["randomSeedMode"] = "Fixed",
                ["randomSeed"] = 1,
                ["sequences"] = new JArray(
                    new JObject
                    {
                        ["title"] = "Step 01 · Open Arena",
                        ["sceneName"] = "Choice",
                        ["duration"] = 60,
                        ["gain"] = 1,
                        ["autoTrim"] = false,
                        ["reloadScene"] = true,
                        ["parameters"] = new JObject
                        {
                            ["configFile"] = defaultStimulus
                        }
                    })
            };

            File.WriteAllText(seqPath, blankSequence.ToString(Formatting.Indented) + "\n", new System.Text.UTF8Encoding(false));
            Workspace.SelectPrimary("sequence", seqPath);
            activeBlock = 0;
            Select(Workspace.Sequence);
            UpdateStatus($"Created blank experiment '{blankSequence["title"]}' with 1 starter step.");
        }

        internal void LinkCurrentDocumentToSequence(bool replaceAllSteps = false)
        {
            if (selected == null || selected == Workspace.Sequence || selected == Workspace.System) return;
            RequireApplied();
            string relRef = ExperimentPresetLibrary.Reference(RuntimePaths.ConfigRoot, selected.Path);
            var preset = ExperimentBlocks.Read(relRef, selected.Path);
            Workspace.Sequence.Edit(root =>
            {
                if (!(root["sequences"] is JArray steps))
                {
                    steps = new JArray();
                    root["sequences"] = steps;
                }
                if (replaceAllSteps) steps.Clear();
                steps.Add(ExperimentBlocks.NewBlock(preset, preset.Scene));
            });
            activeBlock = ProtocolSelectionModel.SelectAfterAppend(BuilderSteps.Count);
            Select(selected);
            UpdateStatus(replaceAllSteps
                ? $"Replaced sequence with '{ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject)}'."
                : $"Added '{ExperimentBlocks.CleanTitle(selected.Path, selected.Root as JObject)}' as Step {activeBlock + 1:00}.");
        }

        private List<ExperimentStarterEntry> DiscoverUserSequenceEntries()
        {
            var custom = new List<ExperimentStarterEntry>();
            string userDir = Path.Combine(RuntimePaths.ConfigRoot, "UserConfigs");
            if (!Directory.Exists(userDir)) return custom;

            foreach (string file in Directory.EnumerateFiles(userDir, "*.json", SearchOption.TopDirectoryOnly).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var parsed = LosslessJson.Parse(File.ReadAllText(file)) as JObject;
                    if (!(parsed?["sequences"] is JArray steps)) continue;
                    string rel = Path.GetRelativePath(RuntimePaths.ConfigRoot, file).Replace('\\', '/');
                    string firstScene = (string)(steps.OfType<JObject>().FirstOrDefault()?["sceneName"]) ?? "Choice";
                    string title = ExperimentBlocks.CleanTitle(rel, parsed, steps);
                    custom.Add(new ExperimentStarterEntry(
                        "user-" + Path.GetFileNameWithoutExtension(file),
                        "Saved Presets",
                        0,
                        title,
                        $"Saved user sequence in {rel}.",
                        firstScene,
                        rel,
                        $"{steps.Count} {(steps.Count == 1 ? "step" : "steps")}"));
                }
                catch
                {
                    // Malformed user JSON stays accessible through Open JSON without breaking the gallery.
                }
            }
            return custom;
        }

        private void ShowSequenceLibrary()
        {
            RequireApplied();
            var starters = ExperimentStarterCatalog.All.Concat(DiscoverUserSequenceEntries()).ToList();
            var dialog = OpenModal("Choose an Experiment Preset", "Pick one of the 9 publication modalities or a ready-made study sequence. Your rig setup and other drafts are preserved.");
            dialog.AddToClassList("small-dialog");
            dialog.AddToClassList("sequence-starter-dialog");

            var chooser = new DropdownField(
                "Experiment preset",
                starters.Select(p => p.ModalityNumber > 0 ? $"[M{p.ModalityNumber}] {p.Title}" : p.Title).ToList(),
                0)
            {
                name = "sequence-starter-choice",
                tooltip = "Choose a complete experiment sequence. Loading opens Stage ② (Sequence Steps) for review before starting."
            };
            dialog.Add(chooser);

            var description = SessionLabel("", "apparatus-copy");
            description.name = "sequence-starter-description";
            dialog.Add(description);

            var timing = SessionLabel("", "sequence-starter-timing");
            timing.name = "sequence-starter-timing";
            dialog.Add(timing);

            var reference = SessionLabel("", "sequence-starter-reference");
            reference.name = "sequence-starter-reference";
            dialog.Add(reference);

            var actions = Row("sequence-starter-actions");
            dialog.Add(actions);

            var galleryBtn = StudioButton("Visual Gallery (①)…", "overview", () =>
            {
                CloseModal();
                OpenExperimentPresets();
            }, "quiet");
            galleryBtn.name = "sequence-starter-gallery";
            actions.Add(galleryBtn);

            var custom = StudioButton("Open JSON…", "file", () =>
                BrowseFile("Open sequence configuration", "json", p => OpenConfiguration("sequence", p)), "quiet");
            custom.name = "sequence-starter-custom";
            actions.Add(custom);

            var load = StudioButton("Load & view steps (②)", "sequence", () =>
            {
                RequireApplied();
                var preset = starters[Math.Clamp(chooser.index, 0, starters.Count - 1)];
                LoadExperimentPreset(preset, advanceToSteps: true);
            }, "primary");
            load.name = "sequence-starter-load";
            actions.Add(load);

            void Refresh()
            {
                var preset = starters[Math.Clamp(chooser.index, 0, starters.Count - 1)];
                description.text = preset.Subtitle;
                reference.text = $"{ExperimentBlocks.HumanSceneName(preset.SceneName)} · {preset.SequencePath}";
                reference.tooltip = preset.SequencePath;
                try
                {
                    var document = Workspace.Open(preset.SequencePath, "sequence");
                    if (document.LoadError != null) throw new IOException(document.LoadError);
                    var blocks = document.Root["sequences"] as JArray ?? new JArray();
                    double seconds = blocks.OfType<JObject>().Sum(block =>
                    {
                        string file = (string)(block["parameters"]?["design"] ?? block["parameters"]?["configFile"]);
                        var config = string.IsNullOrEmpty(file)
                            ? null
                            : Workspace.Open(file, ConfigSchema.ForScene((string)block["sceneName"])).Root as JObject;
                        return ExperimentBlocks.EffectiveDuration(config, ExperimentBlocks.Number(block["duration"]));
                    });
                    timing.text = $"{ExperimentBlocks.Time(seconds)} · {blocks.Count} {(blocks.Count == 1 ? "step" : "steps")}";
                    load.SetEnabled(true);
                }
                catch (Exception error)
                {
                    timing.text = "Unavailable: " + error.Message;
                    load.SetEnabled(false);
                }
            }

            chooser.RegisterValueChangedCallback(_ => Refresh());
            Refresh();
        }
    }
}
