using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using Newtonsoft.Json.Linq;

namespace ConfigurationUI
{
    // Each named scene identifies an authored layout, even when both cues are flat.
    public static class ForestFloorTreatment
    {
        public static readonly (string code, string scene, string surface, string label)[] Layouts = {
            ("RR", "TerrainChoice_BothRough", "RoughRough", "Both rough"),
            ("RS", "TerrainChoice_RoughLeft_SmoothRight", "RoughSmooth", "Rough left, smooth right"),
            ("SR", "TerrainChoice_SmoothLeft_RoughRight", "SmoothRough", "Smooth left, rough right"),
            ("SS", "TerrainChoice_BothSmooth", "SmoothSmooth", "Both smooth")
        };

        public static readonly (string id, string label, string description, string visualSurface, bool navigation, bool terrainHeight, bool tilt)[] Modes = {
            ("terrain-following-walk", "Terrain-following walk", "Eye height and tilt follow the visible terrain.", null, true, true, true),
            ("flat-level-walk", "Flat level walk", "Eye height stays constant over the flat floor, and gaze stays level.", "Flat", false, false, false),
            ("level-gaze-over-terrain", "Level gaze over terrain", "Eye height follows the visible terrain over flat collision, and gaze stays level.", null, false, true, false),
            ("terrain-following-over-flat-ground", "Terrain-following over flat ground", "Contact, eye height and tilt follow the hidden terrain. The visible flat floor sits at the 1st percentile of this layout’s terrain heights.", "LowPlane", true, true, true)
        };

        public static int LayoutIndex(string scene) => Array.FindIndex(Layouts, layout => layout.scene == scene);

        public static bool IsRetiredPreset(string reference)
        {
            string path = "/" + reference?.Replace('\\','/');
            return Array.Exists(Layouts, layout => path.EndsWith(
                "/Examples/Rugosity/terrain-tilt-over-flat-ground/" + layout.code + ".json", StringComparison.Ordinal));
        }

        public static int PresetLayout(string reference)
        {
            if (string.IsNullOrWhiteSpace(reference)) return -1;
            string path = reference.Replace('\\','/');
            string folder = Path.GetFileName(Path.GetDirectoryName(path));
            if (!Modes.Any(mode => mode.id == folder) && !IsRetiredPreset(path)) return -1;
            return Array.FindIndex(Layouts, layout => layout.code == Path.GetFileNameWithoutExtension(path));
        }

        // An explicit custom role must take precedence over the selected prefab, including
        // one inherited from the sequence block's experiment file.
        public static void PrepareFieldEdit(JObject owner, string key)
        {
            if (!(owner?.Parent is JProperty group) || group.Name != "rugosity") return;
            if (key != "visualSurface" && key != "collisionSurface" && key != "heightSurface" &&
                key != "normalSurface" && key != "heightMode" && key != "orientationMode") return;
            bool bound = !string.IsNullOrEmpty((string)owner["conditionPrefab"]);
            var parameters = group.Parent as JObject;
            bool blockOverride = parameters?.Parent is JProperty blockParameters && blockParameters.Name == "parameters" &&
                blockParameters.Parent is JObject block && LayoutIndex((string)block["sceneName"]) >= 0;
            if (bound || blockOverride) owner["conditionPrefab"] = "";
        }

        private static IEnumerable<JObject> EffectiveSettings(JObject step, JObject config, string sceneSurface)
        {
            var payloads = ExperimentBlocks.Phased(config)
                ? new[] { "preStimulus", "stimulus", "postStimulus" }
                    .Where(key => config[key] is JObject phase && ExperimentBlocks.Flag(phase["enabled"], key == "stimulus"))
                    .Select(key => (JObject)config[key])
                : new[] { config };
            var merge = new JsonMergeSettings { MergeNullValueHandling = MergeNullValueHandling.Ignore };
            foreach (var payload in payloads)
            {
                var result = new JObject {
                    ["enabled"] = true, ["visualSurface"] = sceneSurface, ["collisionSurface"] = sceneSurface,
                    ["heightMode"] = "AboveGround", ["orientationMode"] = "SurfaceNormal"
                };
                if (payload?["rugosity"] is JObject source) result.Merge(source, merge);
                if (step["parameters"]?["rugosity"] is JObject patch) result.Merge(patch, merge);
                yield return result;
            }
        }

        private static string Surface(JObject settings, string key)
        {
            string surface = (string)settings[key];
            return string.IsNullOrEmpty(surface) ? (string)settings["collisionSurface"] : surface;
        }

        private static bool SettingEquals(JToken value, string name, string number) =>
            string.Equals((string)value, name, StringComparison.OrdinalIgnoreCase) || (string)value == number;

        public static int ModeIndex(JObject step, JObject config, int layout)
        {
            if (layout < 0) return -1;
            string surface = Layouts[layout].surface;
            int? result = null;
            foreach (var settings in EffectiveSettings(step, config, surface))
            {
                if (!ExperimentBlocks.Flag(settings["enabled"])) return -1;
                string prefab = (string)settings["conditionPrefab"];
                int mode;
                if (!string.IsNullOrEmpty(prefab)) mode = Array.FindIndex(Modes, item => item.id == prefab);
                else if (!SettingEquals(settings["heightMode"], "AboveGround", "0")) return -1;
                else mode = Array.FindIndex(Modes, item =>
                    (string)settings["visualSurface"] == (item.visualSurface ?? surface) &&
                    (string)settings["collisionSurface"] == (item.navigation ? surface : "Flat") &&
                    Surface(settings, "heightSurface") == (item.terrainHeight ? surface : "Flat") &&
                    (item.tilt
                        ? SettingEquals(settings["orientationMode"], "SurfaceNormal", "1") && Surface(settings, "normalSurface") == surface
                        : SettingEquals(settings["orientationMode"], "WorldUp", "0")));
                if (mode < 0 || (result.HasValue && result.Value != mode)) return -1;
                result = mode;
            }
            return result ?? -1;
        }

        public static void Apply(JObject step, JObject config, int layout, int mode)
        {
            var next = Layouts[layout];
            var cues = Modes[mode];
            int previous = LayoutIndex((string)step["sceneName"]);
            if (previous >= 0 && step["_comment"]?.Type == JTokenType.String && (string)step["_comment"] == Layouts[previous].surface)
                step["_comment"] = next.surface;
            step["sceneName"] = next.scene;
            if (!(step["parameters"] is JObject parameters)) step["parameters"] = parameters = new JObject();
            if (!(parameters["rugosity"] is JObject patch)) parameters["rugosity"] = patch = new JObject();
            patch["conditionPrefab"] = cues.id;
            patch["visualSurface"] = cues.visualSurface ?? next.surface;
            patch["collisionSurface"] = cues.navigation ? next.surface : "Flat";
            patch["heightSurface"] = cues.terrainHeight && !cues.navigation ? next.surface : "";
            patch["normalSurface"] = cues.tilt && !cues.navigation ? next.surface : "";
            patch["heightMode"] = "AboveGround";
            patch["orientationMode"] = cues.tilt ? "SurfaceNormal" : "WorldUp";
            patch["heightSmoothingCm"] = cues.terrainHeight ? 1.5 : 0;
            patch["normalRadiusCm"] = cues.tilt ? 1 : 0;
            patch["normalSamples"] = cues.tilt ? 8 : 5;
            patch["tiltResponse"] = cues.tilt ? 6 : 0;
            if (EffectiveSettings(step, config, next.surface).Any(settings => !ExperimentBlocks.Flag(settings["enabled"])))
                patch["enabled"] = true;
        }

        public static void ReplaceExperiment(JObject step, ExperimentPreset preset, string scene)
        {
            if (PresetLayout(preset.Reference) >= 0 && step["parameters"]?["rugosity"] is JObject previous)
            {
                // Selecting another complete experiment restores that file's cues.
                // Keep row-local clearance, texture, unknown extensions and timing.
                foreach (string key in new[] {"enabled","conditionPrefab","visualSurface","collisionSurface","heightSurface","normalSurface","heightMode","orientationMode","heightSmoothingCm","normalRadiusCm","normalSamples","tiltResponse"})
                    previous.Remove(key);
                step["sceneName"] = preset.Scene;
            }
            else if (LayoutIndex((string)step["sceneName"]) < 0) step["sceneName"] = preset.Scene;
            ChangeScene(step,preset.Config,scene);
        }

        public static void ChangeScene(JObject step, JObject config, string scene)
        {
            string current = (string)step["sceneName"];
            if (scene == current) return;
            int layout = LayoutIndex(scene);
            int previous = LayoutIndex(current);
            // A lab experiment explicitly inserted into a forest-floor scene can reuse
            // its existing treatment. An arbitrary Choice experiment has no such cues.
            if (layout >= 0 && current == "TerrainCueLab")
                previous = Array.FindIndex(Layouts, item => ModeIndex(step, config, LayoutIndex(item.scene)) >= 0);
            int mode = ModeIndex(step, config, previous);
            if (layout >= 0 && mode >= 0) Apply(step, config, layout, mode);
            else step["sceneName"] = scene;
        }
    }
}
