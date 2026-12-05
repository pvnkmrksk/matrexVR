using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        // Labels are presentation only. Dropdown values, sequence JSON and
        // recorded scene identities continue to use the actual Unity names.
        private static string SceneCaption(string scene)
        {
            var layoutLabel = ForestFloorTreatment.Layouts.FirstOrDefault(layout => layout.scene == scene).label;
            if (!string.IsNullOrEmpty(layoutLabel)) return layoutLabel;
            return ExperimentBlocks.HumanSceneName(scene);
        }

        private static string SceneOptionCaption(string scene)
        {
            if (scene == "TerrainChoice_RoughLeft_SmoothRight") return "Rough / smooth";
            if (scene == "TerrainChoice_SmoothLeft_RoughRight") return "Smooth / rough";
            return SceneCaption(scene);
        }

        private string BlockCaption(JObject step)
        {
            if (step?["title"]?.Type == JTokenType.String && !string.IsNullOrWhiteSpace(step["title"].ToString()))
                return step["title"].ToString().Trim();
            string scene = (string)step?["sceneName"], reference = BlockReference(step);
            JObject config = null;
            if (!string.IsNullOrWhiteSpace(reference))
            {
                try
                {
                    config = Workspace.Documents.FirstOrDefault(d => d.Path == Path.GetFullPath(ExperimentConfigFiles.Resolve(reference)))?.Root as JObject;
                }
                catch { }
            }
            int authoredLayout = ForestFloorTreatment.LayoutIndex(scene);
            if (authoredLayout >= 0 && ForestFloorTreatment.PresetLayout(reference ?? "") >= 0)
            {
                int treatment = ForestFloorTreatment.ModeIndex(step, config, authoredLayout);
                return (treatment < 0 ? "Custom forest floor" : ForestFloorTreatment.Modes[treatment].label) + " · " + ForestFloorTreatment.Layouts[authoredLayout].code;
            }
            if (config != null && !string.IsNullOrWhiteSpace(reference))
                return ExperimentBlocks.CleanTitle(reference, config);
            return scene != null && scene.StartsWith("TerrainChoice_", StringComparison.Ordinal)
                ? "Terrain Choice · " + SceneCaption(scene)
                : ExperimentBlocks.CleanTitle(reference, config);
        }

        private void ShowForestFloorTreatment(int index)
        {
            RequireApplied();
            var step = Block(index);
            var config = BlockDocument(index)?.Root as JObject;
            int layout = ForestFloorTreatment.LayoutIndex((string)step["sceneName"]);
            if (layout < 0) return;
            int mode = ForestFloorTreatment.ModeIndex(step, config, layout);
            var dialog = OpenModal("Forest-Floor Surface & Sensory Cues",
                "Select the left/right runway terrain strips and the sensory cue isolation condition.");
            dialog.AddToClassList("small-dialog");

            var layouts = new DropdownField(ForestFloorTreatment.Layouts.Select(item => item.label).ToList(), layout)
            {
                name = "forest-floor-layout"
            };
            layouts.style.width = 240;
            dialog.Add(WorkbenchComponents.FormRow("Runway layout", layouts, "Left and right terrain strips from the start line."));

            var names = ForestFloorTreatment.Modes.Select(item => item.label).ToList();
            var modes = new DropdownField(names, Math.Max(0, mode)) { name = "forest-floor-mode" };
            modes.style.width = 240;
            if (mode < 0) modes.SetValueWithoutNotify("");
            dialog.Add(WorkbenchComponents.FormRow("Sensory cue condition", modes, "Visual, collision, eye-height, and gaze-tilt coupling.", isLast: true));

            var description = SessionLabel("", "apparatus-copy");
            description.name = "forest-floor-condition-description";
            description.style.marginTop = 8;
            dialog.Add(description);

            var apply = StudioButton("Apply Condition", "next", () =>
            {
                int nextLayout = layouts.index, nextMode = modes.index;
                CloseModal();
                if (nextLayout != layout || nextMode != mode)
                    StudioEdit(Workspace.Sequence, r => ForestFloorTreatment.Apply((JObject)r["sequences"][index], config, nextLayout, nextMode));
            }, "primary");
            apply.name = "apply-forest-floor";

            void Describe(int modeIdx)
            {
                description.text = modeIdx < 0
                    ? "This step uses custom surface roles. Choose a preset condition above to replace them."
                    : ForestFloorTreatment.Modes[modeIdx].description;
                apply.SetEnabled(modeIdx >= 0);
            }
            modes.RegisterValueChangedCallback(_ => Describe(modes.index));
            Describe(mode);
            dialog.Add(apply);
        }

        private static string BlockDescription(JObject step, JObject config)
        {
            JObject presented = config;
            if (config != null && step?["parameters"]?["rugosity"] is JObject overrides)
            {
                presented = (JObject)config.DeepClone();
                var payload = ExperimentBlocks.Payload(presented);
                var terrain = payload["rugosity"] as JObject;
                if (terrain == null) { terrain = new JObject(); payload["rugosity"] = terrain; }
                terrain.Merge(overrides, new JsonMergeSettings { MergeArrayHandling = MergeArrayHandling.Replace, MergeNullValueHandling = MergeNullValueHandling.Ignore });
            }
            int layout = ForestFloorTreatment.LayoutIndex((string)step?["sceneName"]);
            int mode = ForestFloorTreatment.ModeIndex(step, config, layout);
            string condition = mode < 0 ? "" : ForestFloorTreatment.Modes[mode].label + " · ";
            return condition + ExperimentBlocks.Describe(presented)
                .Replace("RoughSmooth", "rough left / smooth right")
                .Replace("SmoothRough", "smooth left / rough right")
                .Replace("SmoothSmooth", "both smooth")
                .Replace("RoughRough", "both rough")
                .Replace("LowPlane", "lowered flat floor");
        }

        private void AddSequenceOverrideNotice(VisualElement parent)
        {
            if (selected == Workspace.Sequence || selected == Workspace.System) return;
            var matches = BuilderSteps.OfType<JObject>().Select((step, index) => new { step, index })
                .Where(item => BlockDocument(item.index)?.Path == selected.Path).ToList();
            var context = matches.FirstOrDefault(item => item.index == activeBlock) ?? matches.FirstOrDefault();
            if (context == null || !(context.step["parameters"]?["rugosity"] is JObject overrides)) return;
            var source = ExperimentBlocks.Payload(selected.Root as JObject)?["rugosity"] as JObject;
            string Role(string key) => overrides[key]?.ToString() ?? source?[key]?.ToString() ?? "Scene default";
            string Friendly(string value) => value
                .Replace("RoughSmooth", "rough left / smooth right")
                .Replace("SmoothRough", "smooth left / rough right")
                .Replace("SmoothSmooth", "both smooth")
                .Replace("RoughRough", "both rough")
                .Replace("LowPlane", "lowered flat floor");

            var note = new VisualElement { name = "sequence-terrain-overrides" };
            note.AddToClassList("sequence-override-note");
            parent.Add(note);
            note.Add(SessionLabel("Sequence Step Overrides · Step " + (context.index + 1).ToString("00"), "sequence-override-title"));
            var roles = Row("sequence-override-roles");
            note.Add(roles);
            var visual = Pill("Visual: " + Friendly(Role("visualSurface")), "accent");
            visual.name = "sequence-override-visual";
            roles.Add(visual);
            var collision = Pill("Navigation: " + Friendly(Role("collisionSurface")), "accent");
            collision.name = "sequence-override-navigation";
            roles.Add(collision);
            note.Add(SessionLabel("This sequence step supplies per-step rugosity overrides in sequence.json -> sequences[].parameters.rugosity, taking priority over the base stimulus file.", "sequence-override-copy"));
            var edit = StudioButton("Inspect Step Overrides", "sequence", () =>
            {
                RequireApplied();
                activeBlock = context.index;
                selected = Workspace.Sequence;
                homeMode = metadataMode = experimentIndexMode = jsonMode = false;
                advancedMode = true;
                path.Clear();
                path.AddRange(new[] { "sequences", context.index.ToString(), "parameters", "rugosity" });
                BuildNavigation();
                BuildContent();
            }, "quiet");
            edit.name = "edit-sequence-terrain-overrides";
            note.Add(edit);
        }
    }
}
