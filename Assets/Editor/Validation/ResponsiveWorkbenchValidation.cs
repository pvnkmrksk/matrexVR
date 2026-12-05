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

/// <summary>
/// Validates Universal Dark v2 progressive-reveal screens across practical desktop & laptop viewports
/// (1280×800, 1440×900, 1600×1000, 1920×1080): 3-level Experiment hierarchy, clean progressive source
/// switching (hiding inactive Built-in vs Custom .glb controls), 3D/sky previews, zero jargon, and zero overflow.
/// </summary>
[InitializeOnLoad]
public static class ResponsiveWorkbenchValidation
{
    private const string Active = "ResponsiveWorkbenchValidation.Active";
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>();
    private static readonly Vector2Int[] Sizes =
    {
        new Vector2Int(1280, 800),
        new Vector2Int(1440, 900),
        new Vector2Int(1600, 1000),
        new Vector2Int(1920, 1080)
    };
    private static readonly string[] Views =
    {
        "Run",
        "Presets",
        "Steps",
        "ChoiceDetails",
        "PopulationDetails",
        "RigSetup",
        "Recordings"
    };
    private static int sizeIndex, viewIndex, stage, afterFrame;
    private static double deadline, previewDeadline;
    private static RenderTexture target;
    private static bool baseline;
    private static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), baseline ? "responsive-workbench-before" : "responsive-workbench-validation");

    static ResponsiveWorkbenchValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            baseline = SessionState.GetBool(Active + ".Baseline", false);
            typeof(ConfigWorkbench).GetField("forceRuntimeColorControls", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, !baseline);
            sizeIndex = 0; viewIndex = 0; stage = 0; checks.Clear();
            afterFrame = Time.frameCount + 12;
            deadline = EditorApplication.timeSinceStartup + 240;
            EditorApplication.update += Tick;
        };
    }

    public static void RunBaseline() { SessionState.SetBool(Active + ".Baseline", true); Run(); }
    public static void RunValidation() { SessionState.SetBool(Active + ".Baseline", false); Run(); }

    private static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY")))
            throw new Exception("Use a marked disposable project.");
        ConfigurationSchemaBuilder.Generate();
        ChoiceAssetCatalogBuilder.Generate();
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"),
            "{\"apparatusConfiguration\":{\"version\":1,\"configured\":true,\"presentation\":\"led\",\"monitorCount\":1,\"launchBundledTrackers\":false},\"telemetry\":{\"enabled\":false},\"configs\":[{\"vrId\":\"VR1\",\"closedLoopMode\":\"Kinefly\",\"displayOrder\":\"DRBLFU\",\"horizontal\":true,\"targetDisplay\":0,\"zmqAddress\":\"localhost\",\"zmqPort\":30191,\"ledPanelWidth\":16,\"ledPanelHeight\":16,\"startRow\":0,\"startCol\":0,\"tracker\":{\"saveVideo\":false,\"recordingControl\":\"Manual\"}}]}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "__responsive-gui.json"),
            "{\"title\":\"Object and landscape experiment\",\"durationSeconds\":30,\"closedLoopOrientation\":true,\"closedLoopPosition\":true,\"autopilotEnabled\":false,\"autopilotSpeed\":0.4,\"uniformSkyColor\":null,\"skyboxPath\":\"\",\"sun\":{\"enabled\":true,\"intensity\":1},\"objects\":[{\"type\":\"Cube\",\"modelPath\":\"Models/Examples/RiggedSimple.glb\",\"material\":\"White\",\"position\":{\"x\":0,\"y\":0,\"z\":3},\"rotation\":{\"x\":0,\"y\":0,\"z\":0},\"scale\":{\"x\":1,\"y\":1,\"z\":1}}]}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "__responsive-population.json"),
            "{\"title\":\"Kannadi body appearance\",\"populationMode\":\"Mirror\",\"kannadiModelPath\":\"Models/Examples/SimulatedLocust.glb\",\"kannadiTilePrefab\":\"SimulatedLocust\",\"modelAppearance\":{\"enabled\":true,\"color\":{\"r\":0.2,\"g\":0.4,\"b\":0.8,\"a\":1}}}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "sequenceConfig.json"),
            "{\"title\":\"Responsive GUI\",\"autoStart\":false,\"loop\":false,\"randomise\":false,\"sequences\":[{\"sceneName\":\"Choice\",\"duration\":30,\"parameters\":{\"configFile\":\"__responsive-gui.json\"}},{\"sceneName\":\"Kannadi\",\"duration\":30,\"parameters\":{\"configFile\":\"__responsive-population.json\"}}]}");
        SessionState.SetBool(Active, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        EditorApplication.isPlaying = true;
    }

    private static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks.Add(label); }
    private static object Call(ConfigWorkbench ui, string method, params object[] args) =>
        typeof(ConfigWorkbench).GetMethod(method, AnyInstance).Invoke(ui, args);
    private static T Prop<T>(ConfigWorkbench ui, string name) =>
        (T)typeof(ConfigWorkbench).GetProperty(name, AnyInstance).GetValue(ui);

    private static void Render(ConfigWorkbench ui, Vector2Int size)
    {
        if (target != null) { ui.Document.panelSettings.targetTexture = null; target.Release(); UnityEngine.Object.Destroy(target); }
        target = new RenderTexture(size.x, size.y, 24);
        target.Create();
        ui.Document.panelSettings.scale = 1;
        ui.Document.panelSettings.targetTexture = target;
    }

    private static bool IsVisible(VisualElement el)
    {
        for (var cur = el; cur != null; cur = cur.parent)
            if (cur.resolvedStyle.display == DisplayStyle.None || cur.resolvedStyle.visibility == Visibility.Hidden)
                return false;
        return el.worldBound.width > 0.5f && el.worldBound.height > 0.5f;
    }

    private static void ExpandSchemaCards(VisualElement root)
    {
        foreach (var card in root.Query<VisualElement>(className: "schema-card").ToList())
        {
            if (card.ClassListContains("is-collapsed") && !card.ClassListContains("is-disabled"))
            {
                var header = card.Q<VisualElement>(className: "schema-card-header");
                if (header != null)
                {
                    using (var evt = ClickEvent.GetPooled()) { evt.target = header; header.SendEvent(evt); }
                }
            }
        }
        foreach (var item in root.Query<VisualElement>(className: "schema-item-card").ToList())
        {
            if (item.ClassListContains("is-collapsed"))
            {
                var header = item.Q<VisualElement>(className: "schema-item-header");
                if (header != null)
                {
                    using (var evt = ClickEvent.GetPooled()) { evt.target = header; header.SendEvent(evt); }
                }
            }
        }
    }

    private static void OpenView(ConfigWorkbench ui)
    {
        string view = Views[viewIndex];
        if (view == "Run") Call(ui, "OpenRun");
        else if (view == "Presets") Call(ui, "OpenExperimentPresets");
        else if (view == "Steps") Call(ui, "OpenSequenceSteps");
        else if (view == "ChoiceDetails") Call(ui, "OpenStepDetails", 0);
        else if (view == "PopulationDetails") Call(ui, "OpenStepDetails", 1);
        else if (view == "RigSetup") Call(ui, "OpenRigSetup");
        else if (view == "Recordings") Call(ui, "OpenRecordings");
    }

    private static void AssertResponsiveInvariants(ConfigWorkbench ui, Vector2Int size, string label)
    {
        var root = ui.Document.rootVisualElement;
        var nav = root.Q<VisualElement>("setup-navigation");
        Check(nav != null && IsVisible(nav), label + " renders left navigation rail");
        int activeRailCount = nav.Query<Button>().ToList().Count(b => b.ClassListContains("nav-active"));
        Check(activeRailCount == 1, label + " highlights exactly one active top-level navigation item (got " + activeRailCount + ")");

        var startBtn = Prop<Button>(ui, "StartButton") ?? root.Q<Button>("start-experiment");
        Check(startBtn != null && IsVisible(startBtn) && startBtn.worldBound.width >= 96 && startBtn.worldBound.height >= 28,
            label + " keeps primary footer CTA visible");
        Check(startBtn.worldBound.xMin >= 0 && startBtn.worldBound.xMax <= size.x + 1f && startBtn.worldBound.yMax <= size.y + 1f,
            label + " keeps primary CTA inside window bounds");

        string view = Views[viewIndex];
        if (view != "Recordings")
        {
            var saveBtn = Prop<Button>(ui, "SaveButton") ?? root.Q<Button>("save-changes");
            Check(saveBtn != null && IsVisible(saveBtn) && saveBtn.worldBound.xMax <= size.x + 1f,
                label + " keeps Save changes inside window bounds");
        }

        if (view == "Presets" || view == "Steps" || view == "ChoiceDetails" || view == "PopulationDetails")
        {
            var stepper = root.Q<VisualElement>("experiment-hierarchy-stepper");
            Check(stepper != null && IsVisible(stepper), label + " renders 3-stage Experiment hierarchy stepper");
        }

        // Zero-jargon & horizontal bounds gate across all visible v2 form rows and cards
        foreach (var lbl in root.Query<Label>().ToList().Where(IsVisible))
        {
            string t = lbl.text ?? "";
            Check(t != "Unset · null" && t != "Inherited / scene default",
                label + " exposes zero raw JSON-null pills (" + t + ")");
        }
        var dupSky = root.Q<DropdownField>("sky-background-mode");
        Check(dupSky == null || !IsVisible(dupSky), label + " omits duplicate sky-background-mode dropdown");

        foreach (var formRow in root.Query<VisualElement>(className: "ui-form-row").ToList().Where(IsVisible))
        {
            Check(formRow.worldBound.xMax <= size.x + 2f,
                label + " form row stays inside window width: " + formRow.name);
            var lhs = formRow.Q<VisualElement>(className: "ui-form-label");
            var rhs = formRow.Q<VisualElement>(className: "ui-form-control");
            if (lhs != null && rhs != null && IsVisible(lhs) && IsVisible(rhs) &&
                Mathf.Abs(lhs.worldBound.center.y - rhs.worldBound.center.y) < 12f)
            {
                Check(lhs.worldBound.xMax <= rhs.worldBound.xMin + 2f,
                    label + " 2-column form label and control never overlap: " + formRow.name);
            }
        }
    }

    private static void Tick()
    {
        if (Time.frameCount < afterFrame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Responsive GUI stage " + stage + " at " + Views[viewIndex]);
            var ui = ConfigWorkbench.Instance;
            if (ui?.Document == null) return;

            if (stage == 0)
            {
                Render(ui, Sizes[sizeIndex]);
                OpenView(ui);
                stage = 1;
                afterFrame = Time.frameCount + 8;
                return;
            }
            var root = ui.Document.rootVisualElement;
            string label = Sizes[sizeIndex].x + "x" + Sizes[sizeIndex].y + " " + Views[viewIndex];

            if (stage == 1)
            {
                if (Views[viewIndex] == "ChoiceDetails" || Views[viewIndex] == "PopulationDetails")
                    ExpandSchemaCards(root);
                stage = 2;
                previewDeadline = EditorApplication.timeSinceStartup + 8;
                afterFrame = Time.frameCount + 10;
                return;
            }

            // Wait for 3D previews if mounted on ChoiceDetails / PopulationDetails
            if (Views[viewIndex] == "ChoiceDetails" || Views[viewIndex] == "PopulationDetails")
            {
                string previewId = Views[viewIndex] == "ChoiceDetails"
                    ? "object-preview-objects-0-modelPath"
                    : "object-preview-kannadiModelPath";
                var preview = root.Q<VisualElement>(previewId);
                if (preview != null && IsVisible(preview) && preview.Q<Image>()?.image == null &&
                    EditorApplication.timeSinceStartup < previewDeadline)
                    return;
                if (preview != null && IsVisible(preview))
                    Check(preview.Q<Image>()?.image != null, label + " renders live 3D GLB preview thumbnail");

                // Progressive source disclosure: when Custom .glb is active, built-in shape control is either hidden or cleanly switched
                string builtInSettingId = Views[viewIndex] == "ChoiceDetails" ? "setting-objects-0-type" : "setting-kannadiTilePrefab";
                var legacyBuiltInCard = root.Q<VisualElement>(builtInSettingId);
                if (legacyBuiltInCard != null && IsVisible(legacyBuiltInCard))
                    Check(!legacyBuiltInCard.enabledInHierarchy, label + " never leaves competing active built-in card alongside custom GLB");
            }

            if (Views[viewIndex] == "Presets" && sizeIndex == 0)
            {
                Check(Prop<ExperimentStage>(ui, "CurrentStage") == ExperimentStage.Presets, "Presets opens Stage 1");
                Check(root.Query<Button>(className: "preset-gallery-card").ToList().Count >= 9,
                    label + " renders the 9 featured publication modality cards");
            }
            if (Views[viewIndex] == "Steps" && sizeIndex == 0)
            {
                Check(Prop<ExperimentStage>(ui, "CurrentStage") == ExperimentStage.Steps, "Steps opens Stage 2");
            }
            if (Views[viewIndex] == "ChoiceDetails" && sizeIndex == 0)
            {
                Check(Prop<ExperimentStage>(ui, "CurrentStage") == ExperimentStage.StepDetails, "StepDetails opens Stage 3");
                // Exercise runtime hex color dialog if color swatch is exposed
                var swatch = root.Q<Button>("color-objects-0-appearance-color") ??
                             root.Query<Button>().ToList().FirstOrDefault(b => b.name != null && b.name.StartsWith("color-", StringComparison.Ordinal) && IsVisible(b));
                if (swatch != null && stage == 2)
                {
                    using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = swatch; swatch.SendEvent(evt); }
                    stage = 3;
                    afterFrame = Time.frameCount + 6;
                    return;
                }
            }
            if (stage == 3)
            {
                var hex = root.Q<TextField>("runtime-color-hex");
                if (hex != null)
                {
                    hex.value = "#26A633";
                    var apply = root.Q<Button>("apply-runtime-color");
                    Check(apply != null && apply.worldBound.xMin >= 0 && apply.worldBound.xMax <= Sizes[sizeIndex].x + 1f &&
                          apply.worldBound.yMax <= Sizes[sizeIndex].y + 1f,
                        label + " keeps runtime color Apply button inside window");
                    Capture(label.Replace(' ', '-') + "-color");
                    using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = apply; apply.SendEvent(evt); }
                }
                stage = 4;
                afterFrame = Time.frameCount + 6;
                return;
            }

            AssertResponsiveInvariants(ui, Sizes[sizeIndex], label);
            Capture(label.Replace(' ', '-'));

            if (++viewIndex < Views.Length)
            {
                OpenView(ui);
                stage = 1;
                afterFrame = Time.frameCount + 8;
                return;
            }
            viewIndex = 0;
            if (++sizeIndex < Sizes.Length)
            {
                stage = 0;
                afterFrame = Time.frameCount + 2;
                return;
            }
            Finish(null);
        }
        catch (Exception error)
        {
            Finish(error.GetBaseException().ToString());
        }
    }

    private static void Capture(string name)
    {
        Directory.CreateDirectory(Output);
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        image.Apply();
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), image.EncodeToPNG());
        UnityEngine.Object.Destroy(image);
        RenderTexture.active = previous;
    }

    private static void Finish(string failure)
    {
        SessionState.SetBool(Active, false);
        EditorApplication.update -= Tick;
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "results.json"),
            JsonConvert.SerializeObject(new
            {
                checks = checks.Count,
                passed = checks,
                failure,
                unity = Application.unityVersion,
                scope = "Universal Dark v2 UI Toolkit rendering across 1280x800, 1440x900, 1600x1000, and 1920x1080 across all 4 areas and 3 Experiment stages."
            }, Formatting.Indented));
        if (failure != null) Debug.LogError(failure);
        EditorApplication.Exit(failure == null ? 0 : 1);
    }
}
#endif
