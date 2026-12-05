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

/// <summary>Validates multi-monitor enclosure calibration (4-face cuboid -> 3-face prism, Portrait swap, Save, Undo, and lossless LED retention).</summary>
[InitializeOnLoad]
public static class MonitorSetupUiValidation
{
    private const string Active = "MonitorSetupUiValidation.Active";
    private static readonly BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>();
    private static int stage, afterFrame;
    private static double deadline;
    private static RenderTexture target;
    private static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), "monitor-ui-validation");

    static MonitorSetupUiValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            checks.Clear(); stage = 0; afterFrame = Time.frameCount + 10; deadline = EditorApplication.timeSinceStartup + 180; EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY")))
            throw new Exception("Use a marked disposable project.");
        Directory.CreateDirectory(Output); ConfigurationSchemaBuilder.Generate();
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"),
            "{\"apparatusConfiguration\":{\"version\":1,\"configured\":true,\"presentation\":\"led\",\"monitorCount\":1,\"launchBundledTrackers\":false},\"telemetry\":{\"enabled\":false},\"configs\":[{\"vrId\":\"VR1\",\"closedLoopMode\":\"Kinefly\",\"displayOrder\":\"DRBLFU\",\"horizontal\":true,\"targetDisplay\":0,\"zmqAddress\":\"localhost\",\"zmqPort\":30191,\"ledPanelWidth\":16,\"ledPanelHeight\":16,\"startRow\":0,\"startCol\":0,\"unknownRoutingParameter\":\"retain me\",\"tracker\":{\"saveVideo\":false,\"recordingControl\":\"Manual\"}}]}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "__gui-rig-count.json"), "{\"title\":\"Rig-count GUI acceptance\",\"objects\":[]}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "sequenceConfig.json"),
            "{\"title\":\"Rig-count GUI acceptance\",\"autoStart\":false,\"loop\":false,\"randomise\":false,\"sequences\":[{\"sceneName\":\"Choice\",\"duration\":1,\"parameters\":{\"configFile\":\"__gui-rig-count.json\"}}]}");
        SessionState.SetBool(Active, true); EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity"); EditorApplication.isPlaying = true;
    }

    private static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks.Add(label); }
    private static void Call(ConfigWorkbench ui, string method, params object[] arguments) => typeof(ConfigWorkbench).GetMethod(method, AnyInstance).Invoke(ui, arguments);
    private static Button PropBtn(ConfigWorkbench ui, string propName) => (Button)typeof(ConfigWorkbench).GetProperty(propName, AnyInstance).GetValue(ui);
    private static void Click(VisualElement element) { Check(element != null, "Requested control exists"); using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = element; element.SendEvent(evt); } }
    private static JArray Rigs(ConfigWorkbench ui) => (JArray)ui.Workspace.System.Root["configs"];

    private static void Tick()
    {
        if (Time.frameCount < afterFrame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Monitor UI stage " + stage);
            var ui = ConfigWorkbench.Instance; if (ui?.Document == null) return; var root = ui.Document.rootVisualElement;
            if (stage == 0)
            {
                target = new RenderTexture(1600, 1000, 24); target.Create(); ui.Document.panelSettings.targetTexture = target;
                Call(ui, "OpenRigSetup");
                stage = 1; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 1)
            {
                var monBtn = root.Q<Button>("apparatus-output-monitors") ??
                             root.Query<Button>().ToList().FirstOrDefault(b => (b.name ?? "").Contains("monitor") || b.Query<Label>().ToList().Any(l => l.text.Contains("Monitor")));
                if (monBtn != null) Click(monBtn);
                else ui.Workspace.System.Edit(r => DesktopApparatusProfile.SetPresentation((JObject)r, "monitors"));
                stage = 2; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 2)
            {
                var fold = root.Q<Foldout>("monitor-calibration-VR1");
                if (fold != null) fold.value = true;
                stage = 3; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 3)
            {
                Check(MonitorCalibrationProfile.Faces(Rigs(ui)[0]).Count() == 4, "Cuboid defaults to four mapped faces");
                var shape = root.Q<DropdownField>("monitor-shape-VR1");
                Check(shape != null, "Monitor shape selector mounted");
                shape.value = "Triangular prism · 3 faces";
                stage = 4; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 4)
            {
                Check(MonitorCalibrationProfile.Faces(Rigs(ui)[0]).Count() == 3, "Shape editor selects three faces");
                var backRow = root.Q<VisualElement>("monitor-face-VR1-B");
                Check(backRow == null || backRow.resolvedStyle.display == DisplayStyle.None || !backRow.enabledInHierarchy,
                    "Unused Back face row is cleanly hidden or disabled in 3-face prism mode");
                var orient = root.Q<DropdownField>("monitor-orientation-VR1-F");
                Check(orient != null, "Front monitor orientation selector mounted");
                orient.value = "Portrait";
                stage = 5; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 5)
            {
                var f = MonitorCalibrationProfile.Faces(Rigs(ui)[0]).First();
                Check((int)f["width"] == 1080 && (int)f["height"] == 1920, "Orientation control swaps expected pixel dimensions to 1080x1920");
                var widthField = root.Q<IntegerField>("monitor-width-VR1-F");
                if (widthField != null) Check(widthField.value == 1080, "Pixel width control follows Portrait orientation");
                Check(PropBtn(ui, "SaveButton").enabledSelf, "Calibration changes enable Save");
                Capture("monitor-calibration.png");
                Click(PropBtn(ui, "SaveButton"));
                stage = 6; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 6)
            {
                var saved = JObject.Parse(File.ReadAllText(ui.Workspace.System.Path));
                var rig = saved["configs"][0];
                Check((string)rig["monitorLayout"]["shape"] == "triangle" && rig["monitorLayout"]["faces"].Count() == 3,
                    "Save writes selected triangle arrangement and three face mappings");
                Check((int)rig["monitorLayout"]["faces"][0]["height"] == 1920, "Save writes portrait calibration");
                Check((string)rig["unknownRoutingParameter"] == "retain me" && (int)rig["ledPanelWidth"] == 16,
                    "Save retains LED calibration and unknown extension fields");
                Check(!PropBtn(ui, "SaveButton").enabledSelf, "Saved calibration leaves clean disabled Save");
                Click(PropBtn(ui, "UndoButton"));
                stage = 7; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 7)
            {
                Check((string)Rigs(ui)[0]["monitorLayout"]["faces"][0]["orientation"] == "landscape", "Undo restores prior calibration");
                Finish(null);
            }
        }
        catch (Exception error) { Finish(error.GetBaseException().ToString()); }
    }

    private static void Capture(string name)
    {
        var previous = RenderTexture.active; RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply();
        File.WriteAllBytes(Path.Combine(Output, name), image.EncodeToPNG()); UnityEngine.Object.Destroy(image); RenderTexture.active = previous;
    }

    private static void Finish(string failure)
    {
        SessionState.SetBool(Active, false); EditorApplication.update -= Tick; Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "results.json"),
            JsonConvert.SerializeObject(new
            {
                checks = checks.Count,
                passed = checks,
                failure,
                unity = Application.unityVersion,
                scope = "Monitor calibration UI Toolkit callbacks: shape, progressive face rows, portrait swap, Save, and Undo."
            }, Formatting.Indented));
        if (failure != null) Debug.LogError(failure);
        EditorApplication.Exit(failure == null ? 0 : 1);
    }
}
#endif
