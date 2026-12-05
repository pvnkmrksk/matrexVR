#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ConfigurationUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class PathPilotUiValidation
{
    const string Key = "PathPilotUiValidation.Active";
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static readonly List<string> checks = new(), errors = new();
    static int stage, frame;
    static double deadline;
    static string systemJson, systemPath, output;
    static RenderTexture target;
    static void Check(bool ok, string text) { if (!ok) throw new Exception(text); checks.Add(text); }
    static void Call(ConfigWorkbench ui, string method, params object[] args) => typeof(ConfigWorkbench).GetMethod(method, AnyInstance).Invoke(ui, args);
    static void Next(int value) { stage = value; frame = Time.frameCount + 10; }

    static PathPilotUiValidation()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
            {
                output = SessionState.GetString(Key + "Output", "");
                deadline = EditorApplication.timeSinceStartup + 80;
                EditorApplication.update += Tick;
                Application.logMessageReceived += Log;
            }
        };
    }

    static void Log(string m, string stack, LogType type)
    { if ((type == LogType.Error || type == LogType.Exception) && !stack.Contains("UnityEditor.Search.SearchDatabase") && m != "No backup data file found.") errors.Add(m); }

    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../ANT_PILOT_VALIDATION_COPY"))) throw new Exception("Isolated pilot only");
        ConfigurationSchemaBuilder.Generate();
        output = Path.GetFullPath(Path.Combine(Application.dataPath, "../validation-output/ui")); Directory.CreateDirectory(output);
        SessionState.SetString(Key + "Output", output); SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity"); EditorApplication.isPlaying = true;
    }

    static void Tick()
    {
        if (Time.frameCount < frame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("UI stage " + stage);
            if (errors.Count > 0) throw new Exception(errors[0]);
            var ui = ConfigWorkbench.Instance; if (ui?.Document == null) return; var root = ui.Document.rootVisualElement;
            switch (stage)
            {
                case 0:
                    target = new RenderTexture(1600, 1000, 24); target.Create(); ui.Document.panelSettings.targetTexture = target; ui.Document.panelSettings.scale = 1;
                    systemJson = ui.Workspace.System.Root.ToString(Formatting.None); systemPath = ui.Workspace.System.Path;
                    Call(ui, "OpenExperimentPresets");
                    Next(1); break;
                case 1:
                    var pilotEntry = ExperimentStarterCatalog.FindBySequencePath("Experiments/PathAnglePilot/sequence.json");
                    var histEntry = ExperimentStarterCatalog.FindBySequencePath("Experiments/HistoricalReplicationPreview/sequence.json");
                    Check(pilotEntry != null && histEntry != null, "ExperimentStarterCatalog exposes Ant Path-Angle Pilot and Historical Reproduction");
                    Capture("pilot-presets");
                    Call(ui, "LoadExperimentPreset", pilotEntry, true);
                    Next(2); break;
                case 2:
                    Check(ui.Workspace.Sequence.Path.Replace('\\', '/').EndsWith("Experiments/PathAnglePilot/sequence.json"), "Loads PathAnglePilot sequence");
                    Check(ui.Workspace.System.Path == systemPath && ui.Workspace.System.Root.ToString(Formatting.None) == systemJson,
                        "Preset load preserves apparatus path and exact settings");
                    Check(ui.Workspace.Validate().Count == 0, "Pilot passes production workspace validation");
                    Check(root.Query<Label>().ToList().Any(l => (l.text ?? "").Contains("3 h")), "Sequence Steps displays 3 h session duration");
                    Call(ui, "OpenRun");
                    Next(3); break;
                case 3:
                    Check(ui.Workspace.Sequence.Path.Replace('\\', '/').EndsWith("PathAnglePilot/sequence.json"), "Returning to Run retains pilot selection");
                    Capture("pilot-selected");
                    var hist = ExperimentStarterCatalog.FindBySequencePath("Experiments/HistoricalReplicationPreview/sequence.json");
                    Call(ui, "LoadExperimentPreset", hist, true);
                    Next(5); break;
                case 5:
                    Check(ui.Workspace.Sequence.Path.Replace('\\', '/').EndsWith("HistoricalReplicationPreview/sequence.json"), "Switches cleanly to Historical Reproduction");
                    Check(ui.Workspace.System.Root.ToString(Formatting.None) == systemJson, "Switching back preserves apparatus settings");
                    var catalog = ExperimentBlocks.Catalog(RuntimePaths.ConfigRoot);
                    Check(!catalog.Any(p => p.Reference == "Experiments/PathAnglePilot/appearance.json"), "Ground appearance is not offered as standalone block");
                    var pilot = catalog.Single(p => p.Reference == "Experiments/PathAnglePilot/design.json");
                    Check(pilot.Title == "Ant · path-angle pilot" && pilot.Duration == 10800, "Catalog names pilot and respects 3 h session duration");
                    Check((double)ExperimentBlocks.NewBlock(pilot)["duration"] > 10800, "Added pilot block leaves deadline ownership with pilot controller");
                    Finish(null); break;
            }
        }
        catch (Exception e) { Finish(e.ToString()); }
    }

    static void Capture(string name)
    {
        var old = RenderTexture.active; RenderTexture.active = target;
        var t = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        t.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); t.Apply();
        File.WriteAllBytes(Path.Combine(output, name + ".png"), t.EncodeToPNG()); RenderTexture.active = old; Object.Destroy(t);
    }

    static void Finish(string error)
    {
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick; Application.logMessageReceived -= Log;
        File.WriteAllText(Path.Combine(output, "results.json"), JsonConvert.SerializeObject(new { passed = error == null, error, checks, errors }, Formatting.Indented));
        EditorApplication.Exit(error == null ? 0 : 1);
    }
}
#endif
