using System;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    public sealed partial class ConfigWorkbench
    {
        private WorkbenchTooltips tooltipController;

        private void UpdateFrameRate()
        {
            var timing = fps.Latest;
            if (frameRate == null) return;
            int sync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            string pacing = sync > 0 ? $"VSync /{sync}" : target > 0 ? $"cap {target}" : "uncapped";
            frameRate.text = timing == null ? $"— FPS  ·  {pacing}" : $"{timing.framesPerSecond:0} FPS  ·  {pacing}";
            frameRate.tooltip = timing == null
                ? $"Click to adjust the frame-rate cap or VSync.\nCurrent target: {target} FPS · VSync: {sync}. Waiting for the first timing window."
                : $"Measured frame rate: {timing.framesPerSecond:0.0} FPS\nFrame interval mean / peak: {timing.frameMeanMs:0.0} / {timing.framePeakMs:0.0} ms\n" +
                  $"Target: {target} FPS · VSync: {sync}\n" +
                  (timing.processCpuMsPerFrame.HasValue ? $"Process CPU work: {timing.processCpuMsPerFrame:0.00} ms/frame across Unity threads ({timing.processCpuPercentOfOneCore:0}% of one core).\n" : "") +
                  "Click to open frame-pacing settings in Hardware & Rigs.";
        }

        private void InstallHoverHelp()
        {
            tooltipController = WorkbenchTooltips.Attach(root);
        }

        private void HideHoverHelp()
        {
            tooltipController?.Hide();
        }

        // Materialize only the path the operator edits. Viewing inherited defaults
        // never writes those values into the original lossless document.
        private static void AssignAt(JToken root, string[] parts, JToken value)
        {
            JToken parent = root;
            for (int i = 0; i < parts.Length - 1; i++)
            {
                if (parent is JArray array) parent = array[int.Parse(parts[i])];
                else
                {
                    var obj = (JObject)parent;
                    if (!(obj[parts[i]] is JContainer)) obj[parts[i]] = new JObject();
                    parent = obj[parts[i]];
                }
            }
            if (parent is JObject owner)
            {
                string key = parts[parts.Length - 1];
                if (!JToken.DeepEquals(owner[key], value)) ForestFloorTreatment.PrepareFieldEdit(owner, key);
                owner[key] = value;
            }
            else ((JArray)parent)[int.Parse(parts[parts.Length - 1])] = value;
        }
    }
}
