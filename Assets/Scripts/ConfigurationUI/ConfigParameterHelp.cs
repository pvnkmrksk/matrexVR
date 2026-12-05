using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ConfigurationUI
{
    /// <summary>Operator descriptions shared by generated schemas, studio cards, and runtime tooltips.</summary>
    public static class ConfigParameterHelp
    {
        private static JObject catalog;

        public static string Description(string key, string[] path, JObject schema)
        {
            if (catalog == null) catalog = JObject.Parse(Resources.Load<TextAsset>("ConfigurationUI/field-help").text);
            string scoped = null;
            if (path != null)
            {
                foreach (string parent in path.Reverse().Skip(1))
                    if (catalog[parent + "." + key] != null) { scoped = (string)catalog[parent + "." + key]; break; }
            }
            string help = scoped ?? (string)schema?["x-ui"]?["help"] ?? (string)catalog[key];
            if (key == "closedLoopOrientation" || key == "closedLoopPosition")
            {
                help = key == "closedLoopOrientation"
                    ? "Couples the animal’s tracked steering (yaw) to virtual world rotation. Position is controlled independently by Track Position or Autopilot."
                    : "Couples the animal’s tracked forward/sideways movement to virtual world translation (centimetres in walking arenas, metres on outdoor terrain). Orientation remains independent.";
                help += ConfigSchema.Types(schema).Contains("number")
                    ? " Set true for 1× gain, false for open-loop (0×), or enter any signed numeric gain multiplier."
                    : " Switch ON for closed-loop feedback or OFF for open-loop presentation. The sequence block’s Gain scales yaw response.";
            }
            if (string.IsNullOrWhiteSpace(help))
                help = HumanFallback(key, schema);

            string unit = (string)schema?["x-ui"]?["unit"];
            string defaults = schema?["default"] == null ? "Scene or prefab default"
                : schema["default"].Type == JTokenType.Null ? "Unset / scene default"
                : schema["default"] is JContainer ? "Structured object defaults"
                : schema["default"].ToString();

            var meta = new List<string>();
            if (path != null && path.Length > 0)
                meta.Add("JSON: " + string.Join(".", path) + (string.IsNullOrEmpty(unit) ? "" : " · Unit: " + unit));
            if (schema?["minimum"] != null || schema?["maximum"] != null || schema?["exclusiveMinimum"] != null)
            {
                string min = schema["exclusiveMinimum"] != null ? ">" + schema["exclusiveMinimum"] : schema["minimum"]?.ToString() ?? "−∞";
                string max = schema["maximum"]?.ToString() ?? "+∞";
                meta.Add($"Valid range: {min} to {max}");
            }
            meta.Add("Omitted default: " + defaults);
            return help + "\n\n" + string.Join("\n", meta);
        }

        private static string HumanFallback(string key, JObject schema)
        {
            var types = ConfigSchema.Types(schema).ToList();
            if (schema?["enum"] is JArray choices && choices.Count > 0)
                return $"Selects one of the supported {key} modes ({string.Join(", ", choices.Where(c => c.Type == JTokenType.String).Take(6))}).";
            if (types.Contains("boolean"))
                return $"Enables or disables {key} for this stimulus condition without removing other saved settings.";
            if (types.Contains("array"))
                return $"Ordered list of {key} entries applied in this configuration.";
            if (types.Contains("number") || types.Contains("integer"))
                return $"Numeric setting for {key}. Exact decimal precision is preserved in JSON.";
            return $"Experiment parameter '{key}'. Custom values and unknown extensions are preserved losslessly when saving.";
        }
    }
}
