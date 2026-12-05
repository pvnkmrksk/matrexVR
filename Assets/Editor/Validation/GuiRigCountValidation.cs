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

/// <summary>Validates UI Toolkit VR rig-count scaling (1/2/4/8/16), unique endpoint allocation, lossless calibration retention, and Save/Undo/Redo history.</summary>
[InitializeOnLoad]
public static class GuiRigCountValidation
{
    private const string Active = "GuiRigCountValidation.Active";
    private static readonly BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly int[] Counts = { 1, 2, 4, 8, 16 };
    private static readonly List<string> checks = new List<string>();
    private static int stage, index, afterFrame;
    private static double deadline;
    private static string savedBytes;
    private static RenderTexture target;
    private static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), "gui-rig-count-validation");

    static GuiRigCountValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            checks.Clear(); stage = 0; index = 0; afterFrame = Time.frameCount + 10; deadline = EditorApplication.timeSinceStartup + 180; EditorApplication.update += Tick;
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
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("GUI rig-count stage " + stage);
            var ui = ConfigWorkbench.Instance; if (ui?.Document == null) return; var root = ui.Document.rootVisualElement;
            if (stage == 0)
            {
                target = new RenderTexture(1600, 1000, 24); target.Create(); ui.Document.panelSettings.targetTexture = target;
                Call(ui, "OpenRigSetup");
                stage = 2; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 2)
            {
                int count = Counts[index];
                var field = root.Q<IntegerField>("apparatus-vr-count");
                Check(field != null, "Rig Setup exposes apparatus-vr-count IntegerField");
                field.Focus();
                field.value = count;
                stage = 3; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 3)
            {
                int count = Counts[index];
                var rigs = Rigs(ui);
                Check(rigs.Count == count, "Numeric count control creates exactly " + count + " VR configurations");
                Check(rigs.Values<JObject>().Select(rig => (string)rig["vrId"]).SequenceEqual(Enumerable.Range(1, count).Select(id => "VR" + id)),
                    count + " rigs have consecutive unique routing IDs");
                Check(rigs.Values<JObject>().Select(rig => rig["zmqAddress"] + ":" + rig["zmqPort"]).Distinct().Count() == count,
                    count + " rigs have distinct tracker endpoints");
                Check((string)rigs[0]["displayOrder"] == "DRBLFU" && (int)rigs[0]["ledPanelWidth"] == 16 && (string)rigs[0]["unknownRoutingParameter"] == "retain me",
                    count + " rig edit retains original calibration and unknown fields");

                // Verify active rig calibration controls (whether rendered via tabbed Rig Inspector or rig foldouts)
                Check(root.Q<TextField>("apparatus-order-VR1") != null && root.Q<IntegerField>("apparatus-port-VR1") != null,
                    "Active VR1 calibration and tracker port controls mounted at count " + count);

                var countField = root.Q<IntegerField>("apparatus-vr-count");
                var input = countField.Q<VisualElement>(className: "unity-base-field__input");
                var text = input.Q<TextElement>();
                Check(text != null && text.worldBound.height >= text.resolvedStyle.fontSize &&
                      text.worldBound.yMin >= input.worldBound.yMin - 1f && text.worldBound.yMax <= input.worldBound.yMax + 1f,
                    count + " rig apparatus-vr-count text fits unclipped inside its input");

                Capture("rig-count-" + count + ".png");
                if (++index < Counts.Length) { stage = 2; afterFrame = Time.frameCount + 2; return; }
                Check(PropBtn(ui, "SaveButton").enabledSelf, "Changed rig count enables Save");
                Click(PropBtn(ui, "SaveButton"));
                stage = 4; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 4)
            {
                Check(!ui.Workspace.Documents.Any(document => document.Dirty) && !PropBtn(ui, "SaveButton").enabledSelf,
                    "Saving all sixteen rigs produces clean disabled Save state");
                savedBytes = File.ReadAllText(ui.Workspace.System.Path);
                Check(JObject.Parse(savedBytes)["configs"].Count() == 16, "Saved system JSON contains all sixteen rigs");
                Click(PropBtn(ui, "UndoButton"));
                stage = 5; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 5)
            {
                Check(Rigs(ui).Count == 8 && root.Q<IntegerField>("apparatus-vr-count").value == 8,
                    "Undo restores previous eight-rig UI and document");
                Check(File.ReadAllText(ui.Workspace.System.Path) == savedBytes,
                    "Undo never overwrites saved configuration bytes on disk");
                Check(PropBtn(ui, "SaveButton").enabledSelf, "Undo after Save marks document dirty");
                Click(PropBtn(ui, "RedoButton"));
                stage = 6; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 6)
            {
                Check(Rigs(ui).Count == 16 && root.Q<IntegerField>("apparatus-vr-count").value == 16,
                    "Redo restores sixteen-rig UI and document");
                Check(!ui.Workspace.Documents.Any(document => document.Dirty) && !PropBtn(ui, "SaveButton").enabledSelf,
                    "Redo to saved state leaves Save disabled");
                Check(ui.Workspace.Validate().Count == 0, "All sixteen saved configurations pass workspace validation");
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
                scope = "UI Toolkit VR count scaling at 1/2/4/8/16, Save/Undo/Redo callbacks, and real document serialization."
            }, Formatting.Indented));
        if (failure != null) Debug.LogError(failure);
        EditorApplication.Exit(failure == null ? 0 : 1);
    }
}
#endif
