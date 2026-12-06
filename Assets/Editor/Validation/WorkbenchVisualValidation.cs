#if UNITY_EDITOR
using System;
using System.Collections;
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
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

/// <summary>
/// Flagship Universal Refined Dark v2 visual, typographic, contrast, and multi-DPI validation suite
/// (1920×1080, 2560×1440 @ 1.25×, 3840×2160 @ 2×, 1024×720):
/// verifies 4-area shell, 3-stage Experiment hierarchy (9 Modality Presets -> Sequence Steps -> Step Details),
/// WCAG AA >= 4.5:1 contrast, Inter kerning, square LED pixel previews, live 3D/sky previews, and zero jargon.
/// </summary>
[InitializeOnLoad]
public static class WorkbenchVisualValidation
{
    private const string Key = "WorkbenchVisualValidation.Active";
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>(), errors = new List<string>();
    private static readonly List<object> geometry = new List<object>();
    private static int stage, nextFrame;
    private static double deadline, hoverDeadline, previewDeadline;
    private static RenderTexture target;
    private static ConfigDocument experiment;
    private static string terrainBaseBeforeOverride, terrainSequenceBeforeOverride, appearanceBeforePreviewToggle;
    private static Texture2D originalModelPreview;
    private static Color32[] originalModelPixels;
    private static string Output => Path.Combine(Application.dataPath, "../workbench-visual-validation");

    static WorkbenchVisualValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            deadline = EditorApplication.timeSinceStartup + 240;
            Application.logMessageReceived += Log;
            SceneManager.sceneLoaded += Loaded;
            EditorApplication.update += Tick;
        };
    }

    public static void Run() => Begin(false);
    public static void RunParameterLayout() => Begin(true);

    private static void Begin(bool parameterLayout)
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY")))
            throw new Exception("Use a marked disposable project.");
        Directory.CreateDirectory(Output);
        File.Delete(Path.Combine(Output, "results.json"));
        ConfigurationSchemaBuilder.Generate();
        string profile = DesktopQuickStart.EnsureProfile(Application.streamingAssetsPath, "flying", "night-sky", true);
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"), File.ReadAllText(Path.Combine(profile, "system.json")));
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "sequenceConfig.json"), File.ReadAllText(Path.Combine(profile, "sequence.json")));
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "visual-motion.example.json"),
            "{\"title\":\"Visual Motion Check\",\"closedLoopOrientation\":true,\"closedLoopPosition\":false,\"autopilotEnabled\":true,\"autopilotSpeed\":7,\"walkingPositionGain\":0.01,\"windSpeed\":0,\"windDirection\":0,\"resetPositionOnStart\":false,\"resetRotationOnStart\":true,\"randomInitialRotation\":true}");
        if (parameterLayout) WriteAppearanceFixture();
        SessionState.SetBool(Key + ".ParameterLayout", parameterLayout);
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        EditorApplication.isPlaying = true;
    }

    private static void WriteAppearanceFixture()
    {
        string assets = Application.streamingAssetsPath;
        void WriteTexture(string name, int width, int height, Color32 color)
        {
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            try
            {
                image.SetPixels32(Enumerable.Repeat(color, width * height).ToArray());
                image.Apply();
                File.WriteAllBytes(Path.Combine(assets, name), image.EncodeToPNG());
            }
            finally { Object.DestroyImmediate(image); }
        }
        WriteTexture("visual-amber.png", 4, 4, new Color32(255, 64, 8, 255));
        WriteTexture("visual-blue.png", 4, 4, new Color32(8, 48, 255, 255));
        WriteTexture("visual-panorama.png", 8, 4, new Color32(52, 134, 218, 255));
        var config = new JObject
        {
            ["title"] = "Visual Appearance Fixture",
            ["objects"] = new JArray(new JObject
            {
                ["enabled"] = true,
                ["type"] = "Cube",
                ["modelPath"] = "Models/Examples/SimulatedLocust.glb",
                ["appearance"] = new JObject
                {
                    ["textureVariants"] = new JArray(
                        new JObject { ["name"] = "Warm", ["texturePath"] = "visual-amber.png", ["_fixture"] = "retain" },
                        new JObject { ["name"] = "Cool", ["texturePath"] = "visual-blue.png" })
                }
            }),
            ["skyboxPath"] = "visual-panorama.png"
        };
        File.WriteAllText(Path.Combine(assets, "visual-appearance.example.json"), config.ToString(Formatting.None));
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    { foreach (var listener in Object.FindObjectsByType<ZmqListener>(FindObjectsSortMode.None)) listener.enabled = false; }

    private static void Log(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (message == "No backup data file found." || stack.Contains("UnityEditor.Search.SearchDatabase")) return;
        errors.Add(message);
    }

    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks.Add(message); }
    private static object Call(ConfigWorkbench ui, string name, params object[] args) =>
        typeof(ConfigWorkbench).GetMethod(name, AnyInstance).Invoke(ui, args);
    private static T Prop<T>(ConfigWorkbench ui, string name) =>
        (T)typeof(ConfigWorkbench).GetProperty(name, AnyInstance).GetValue(ui);
    private static void Next(int value, int wait = 12) { stage = value; nextFrame = Time.frameCount + wait; }
    private static void Submit(Button button)
    {
        Check(button != null, "Requested button exists");
        using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); }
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
            if (card.ClassListContains("is-collapsed") && !card.ClassListContains("is-disabled"))
            {
                var header = card.Q<VisualElement>(className: "schema-card-header");
                if (header != null) using (var evt = ClickEvent.GetPooled()) { evt.target = header; header.SendEvent(evt); }
            }
        foreach (var item in root.Query<VisualElement>(className: "schema-item-card").ToList())
            if (item.ClassListContains("is-collapsed"))
            {
                var header = item.Q<VisualElement>(className: "schema-item-header");
                if (header != null) using (var evt = ClickEvent.GetPooled()) { evt.target = header; header.SendEvent(evt); }
            }
    }

    private static void Render(ConfigWorkbench ui, int width, int height, float scale)
    {
        if (target != null) { ui.Document.panelSettings.targetTexture = null; target.Release(); Object.Destroy(target); }
        target = new RenderTexture(width, height, 24);
        target.Create();
        ui.Document.panelSettings.scale = scale;
        ui.Document.panelSettings.targetTexture = target;
    }

    private static void Capture(string name)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        pixels.Apply();
        RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), pixels.EncodeToPNG());
        Object.Destroy(pixels);
    }

    private static void Shell(ConfigWorkbench ui)
    {
        var root = ui.Document.rootVisualElement;
        float width = root.resolvedStyle.width, height = root.resolvedStyle.height;
        Check(width >= 1900 && height >= 1060, "Full HD logical workspace retained");
        Color bg = root.resolvedStyle.backgroundColor;
        Check(bg.r < 0.12f && bg.g < 0.14f && bg.b < 0.18f, "Universal Refined Dark canvas background active");
        foreach (var bar in new[] { "header", "footer" })
        {
            var element = root.Q<VisualElement>(className: bar);
            Check(element.worldBound.height <= 65, bar + " uses at most 64 logical pixels");
            foreach (var button in element.Query<Button>().ToList().Where(IsVisible))
                Check(button.worldBound.xMin >= -1 && button.worldBound.xMax <= width + 1,
                    bar + " action stays inside screen: " + button.name);
        }
        var nav = root.Q<VisualElement>("setup-navigation");
        Check(nav.worldBound.width <= 236, "4-destination rail leaves wide workspace");
        Check(nav.Query<Button>().ToList().Count(b => b.ClassListContains("nav-active")) == 1,
            "Left rail highlights exactly one destination");
        Check(root.Q<Button>("start-experiment").worldBound.height <= 42, "Primary CTA is a crisp desktop button");
        foreach (var label in root.Query<Label>().ToList().Where(x => x.ClassListContains("title") || x.ClassListContains("start-title")))
            Check(Mathf.Abs(label.resolvedStyle.letterSpacing) <= .6f, "Heading uses optical or natural font spacing");
    }

    private static void AssertFullWidthUtilization(ConfigWorkbench ui, string screenName)
    {
        var root = ui.Document.rootVisualElement;
        if (Mathf.Abs(root.resolvedStyle.width - 1920f) > 5f) return;
        float maxContentRight = root.Query<VisualElement>().ToList()
            .Where(el => IsVisible(el) && !el.ClassListContains("workbench") && !el.ClassListContains("main") &&
                         !el.ClassListContains("header") && !el.ClassListContains("footer") && !el.ClassListContains("body") &&
                         el.worldBound.height >= 24f && el.worldBound.yMin >= 50f && el.worldBound.yMax <= 1030f)
            .Select(el => el.worldBound.xMax)
            .DefaultIfEmpty(0f)
            .Max();
        Check(maxContentRight >= 1820f, screenName + " uses full 1920px desktop width without right-side void (xMax=" + maxContentRight.ToString("0") + ")");
    }

    private static void Typography()
    {
        var font = (UnityEngine.TextCore.Text.FontAsset)typeof(ConfigWorkbench).Assembly
            .GetType("ConfigurationUI.WorkbenchTypography")
            .GetField("regular", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        Check(font != null && font.getFontFeatures, "Inter retains dynamic OpenType font features");
        Check(font.regularStyleSpacing == 0 && font.boldStyleSpacing == 0, "Font weight injects zero synthetic spacing");
        var pairs = font.fontFeatureTable.GetType().GetField("m_GlyphPairAdjustmentRecords", BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(font.fontFeatureTable) as ICollection;
        Check(pairs != null && pairs.Count > 0, "Inter retains imported kerning pairs");
    }

    private static void SquarePreviews(ConfigWorkbench ui)
    {
        var root = ui.Document.rootVisualElement;
        var cells = root.Query<Label>(className: "apparatus-pixel-cell").ToList().Where(IsVisible).ToList();
        Check(cells.Count == 6, "Display map contains all six configured 128 × 128 faces");
        foreach (var cell in cells)
        {
            var bounds = cell.worldBound;
            Check(bounds.width > 0 && Mathf.Abs(bounds.width - bounds.height) < .5f,
                "128 × 128 output pixels remain square: " + cell.name);
            geometry.Add(new { control = cell.name, width = bounds.width, height = bounds.height });
        }
    }

    private static void ShowDisplay(ConfigWorkbench ui)
    {
        var system = (JObject)ui.Workspace.System.Root.DeepClone();
        DesktopApparatusProfile.Begin(system, "led", true);
        DesktopApparatusProfile.ResizeRigs(system, 1);
        var rig = (JObject)system["configs"][0];
        rig["displayOrder"] = "DRBLFU";
        rig["ledPanelWidth"] = 128;
        rig["ledPanelHeight"] = 128;
        rig["startRow"] = 0; rig["startCol"] = 0; rig["horizontal"] = true;
        rig["targetDisplay"] = 1;
        DesktopApparatusProfile.Marker(system)["monitorCount"] = 2;
        ui.Workspace.System.ApplyJson(system.ToString());
        Call(ui, "OpenRigSetup");
    }

    private static void ValidateFormRowsAndZeroJargon(ConfigWorkbench ui)
    {
        var root = ui.Document.rootVisualElement;
        float maxRight = root.worldBound.xMax + 2f;
        foreach (var lbl in root.Query<Label>().ToList().Where(IsVisible))
        {
            string t = lbl.text ?? "";
            Check(t != "Unset · null" && t != "Inherited / scene default", "Zero raw null/schema jargon pill: " + t);
        }
        foreach (var row in root.Query<VisualElement>(className: "ui-form-row").ToList().Where(IsVisible))
        {
            Check(row.worldBound.xMax <= maxRight, "FormRow stays inside workspace: " + row.name);
            var title = row.Q<Label>(className: "ui-form-label-title");
            if (title != null && title.text.Length >= 6)
                Check(title.worldBound.width >= 40, "FormRow label retains readable width: " + row.name);
        }
    }

    private static void VerifyPresetGallery(ConfigWorkbench ui)
    {
        var original = ui.Workspace.Sequence;
        string systemPath = ui.Workspace.System.Path, systemJson = ui.Workspace.System.Root.ToString();
        original.Edit(json => json["_visualDraftProbe"] = true);

        foreach (var modality in ExperimentStarterCatalog.ModalityPresets)
        {
            Call(ui, "LoadExperimentPreset", modality, true);
            Check(Prop<ExperimentStage>(ui, "CurrentStage") == ExperimentStage.Steps,
                "Loading modality preset advances to Stage 2 (Sequence Steps): " + modality.Title);
            Check(ui.Workspace.Sequence.Path == Path.GetFullPath(ExperimentConfigFiles.Resolve(modality.SequencePath)),
                "Modality preset resolves exact sequence path: " + modality.SequencePath);
            Check(((JArray)ui.Workspace.Sequence.Root["sequences"]).Count >= 1,
                "Loaded modality sequence has steps: " + modality.Title);
            Check(ui.Workspace.System.Path == systemPath && ui.Workspace.System.Root.ToString() == systemJson,
                "Loading modality preset preserves exact apparatus configuration");
            Check(ui.Workspace.Documents.Contains(original) && original.Dirty && (bool)original.Root["_visualDraftProbe"],
                "Previous sequence draft remains intact in workspace");
            Check(!MainController.Instance.SequenceRunning, "Loading preset never starts acquisition");
        }
        original.Undo();
        ui.Workspace.SelectPrimary("sequence", original.Path);
        Call(ui, "OpenRun");
    }

    private static double Light(Color color)
    {
        double Channel(float value) => value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
        return .2126 * Channel(color.r) + .7152 * Channel(color.g) + .0722 * Channel(color.b);
    }

    private static void Contrast(Color text, Color background, string label)
    {
        double a = Light(text), b = Light(background);
        Check((Math.Max(a, b) + .05) / (Math.Min(a, b) + .05) >= 4.5, label + " has >= 4.5:1 WCAG AA contrast");
    }

    private static void Hover(VisualElement targetEl)
    {
        Check(targetEl != null, "Hover target exists");
        hoverDeadline = EditorApplication.timeSinceStartup + .9;
        using (var evt = PointerOverEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = targetEl.worldBound.center })) { evt.target = targetEl; targetEl.SendEvent(evt); }
        using (var evt = PointerEnterEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = targetEl.worldBound.center })) { evt.target = targetEl; targetEl.SendEvent(evt); }
        using (var evt = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = targetEl.worldBound.center })) { evt.target = targetEl; targetEl.SendEvent(evt); }
    }

    private static void HoverCard(ConfigWorkbench ui)
    {
        var root = ui.Document.rootVisualElement;
        var card = root.Q<VisualElement>("runtime-hover-help");
        Check(card.resolvedStyle.display == DisplayStyle.Flex, "Pointer hover displays contextual help card");
        Check(card.worldBound.xMin >= 0 && card.worldBound.yMin >= 0 &&
              card.worldBound.xMax <= root.worldBound.xMax && card.worldBound.yMax <= root.worldBound.yMax,
            "Hover help stays inside workspace");
        foreach (string name in new[] { "runtime-hover-help-title", "runtime-hover-help-body", "runtime-hover-help-facts" })
        {
            var label = root.Q<Label>(name);
            if (label.resolvedStyle.display == DisplayStyle.None) continue;
            Contrast(label.resolvedStyle.color, card.resolvedStyle.backgroundColor, name);
        }
    }

    private static Texture2D ReadyPreview(ConfigWorkbench ui, string name)
    {
        var pane = ui.Document.rootVisualElement.Q<VisualElement>(name);
        var image = pane?.Q<Image>()?.image as Texture2D;
        if (image == null && EditorApplication.timeSinceStartup >= previewDeadline)
            throw new Exception("Preview did not render: " + name + " · " + pane?.Q<Label>()?.text);
        return image;
    }

    private static void MakeLibraryFixtures()
    {
        string folder = Path.Combine(Output, "recordings");
        Directory.CreateDirectory(folder);
        string[] titles = { "Terrain · matched relief", "Swarm entrainment · animal 04", "Night sky · calibration" };
        for (int i = 0; i < titles.Length; i++)
        {
            string run = Path.Combine(folder, "20261027_10000" + i);
            Directory.CreateDirectory(run);
            File.WriteAllText(Path.Combine(run, "system_config.json"), "{\"configs\":[{\"vrId\":\"VR1\",\"closedLoopMode\":\"Rekkefly\"}]}");
            File.WriteAllText(Path.Combine(run, "sequenceConfig.json"), "{\"title\":\"" + titles[i] + "\",\"sequences\":[{\"sceneName\":\"Choice\",\"duration\":120,\"parameters\":{\"configFile\":\"choice.json\"}}]}");
            File.WriteAllText(Path.Combine(run, "choice.json"), "{\"objects\":[]}");
            File.WriteAllText(Path.Combine(run, "AnimalMetadata.json"), new JObject { ["ExperimentName"] = titles[i], ["Animals"] = new JArray(new JObject { ["VR"] = "VR1", ["AnimalID"] = "Animal 04" }) }.ToString());
            File.WriteAllText(Path.Combine(run, "poses.csv"), "Current Time,VR,Scene,CurrentStep,ConfigFile,CurrentTrial,GameObjectPosX,GameObjectPosY,GameObjectPosZ,GameObjectRotX,GameObjectRotY,GameObjectRotZ\n2026-10-27 10:00:00.000,VR1,Choice,0,choice.json,0,1,2,3,0,40,0\n2026-10-27 10:00:01.000,VR1,Choice,0,choice.json,0,2,2,3,0,42,0\n");
        }
    }

    private static void Tick()
    {
        if (Time.frameCount < nextFrame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Visual validation timeout at stage " + stage);
            var ui = ConfigWorkbench.Instance;
            if (ui?.Document == null) return;
            var root = ui.Document.rootVisualElement;

            switch (stage)
            {
                case 0:
                    Render(ui, 1920, 1080, 1);
                    if (SessionState.GetBool(Key + ".ParameterLayout", false))
                    {
                        experiment = ui.Workspace.Open("Examples/Kannadi/tight-mixed.example.json", "kannadi");
                        Call(ui, "Select", experiment);
                        Next(90, 40);
                    }
                    else Next(1, 45);
                    break;

                // ParameterLayout mode: Swarm groups + 3D GLB texture variants + Panorama sky preview
                case 90:
                {
                    ExpandSchemaCards(root);
                    Capture("swarm-groups-inline-1920x1080");
                    ValidateFormRowsAndZeroJargon(ui);
                    Render(ui, 1024, 720, 1);
                    Next(91, 12);
                    break;
                }
                case 91:
                {
                    Capture("swarm-groups-inline-1024x720");
                    Render(ui, 1920, 1080, 1);
                    experiment = ui.Workspace.Open("visual-appearance.example.json", "choice");
                    Call(ui, "Select", experiment);
                    Next(93, 12);
                    break;
                }
                case 93:
                    ExpandSchemaCards(root);
                    previewDeadline = EditorApplication.timeSinceStartup + 30;
                    Next(94, 12);
                    break;
                case 94:
                {
                    var image = ReadyPreview(ui, "object-preview-objects-0-modelPath");
                    if (image == null) return;
                    originalModelPreview = image;
                    originalModelPixels = image.GetPixels32();
                    Capture("appearance-split-model-1920x1080");
                    var picker = root.Q<DropdownField>("model-texture-variant-objects-0-appearance");
                    if (picker != null)
                    {
                        Check(picker.choices.Contains("Warm") && picker.choices.Contains("Cool"),
                            "Texture picker lists configured variants");
                        var editBtn = root.Q<Button>("edit-model-textures-objects-0-appearance");
                        if (editBtn != null) { Submit(editBtn); Next(95); break; }
                        picker.value = "Cool";
                        previewDeadline = EditorApplication.timeSinceStartup + 30;
                        Next(96);
                        break;
                    }
                    Next(97);
                    break;
                }
                case 95:
                {
                    var dialog = root.Q<VisualElement>("texture-variants-dialog");
                    var name = dialog.Q<TextField>("texture-variant-name-0");
                    name.value = "Amber";
                    Check((string)experiment.Root["objects"][0]["appearance"]["textureVariants"][0]["name"] == "Warm",
                        "Texture editor does not mutate configuration before Apply");
                    Capture("texture-variant-editor-1920x1080");
                    Submit(dialog.Q<Button>("apply-texture-variants"));
                    Check((string)experiment.Root["objects"][0]["appearance"]["textureVariants"][0]["name"] == "Amber" &&
                          (string)experiment.Root["objects"][0]["appearance"]["textureVariants"][0]["_fixture"] == "retain",
                        "Apply saves variant name and retains unknown fields");
                    root.Q<DropdownField>("model-texture-variant-objects-0-appearance").value = "Cool";
                    previewDeadline = EditorApplication.timeSinceStartup + 30;
                    Next(96);
                    break;
                }
                case 96:
                {
                    var image = ReadyPreview(ui, "object-preview-objects-0-modelPath");
                    if (image == null || ReferenceEquals(image, originalModelPreview))
                    {
                        if (EditorApplication.timeSinceStartup >= previewDeadline)
                            throw new Exception("Selected texture did not refresh model preview");
                        return;
                    }
                    Check(!image.GetPixels32().SequenceEqual(originalModelPixels),
                        "Selecting replacement texture visibly updates 3D model preview");
                    Capture("appearance-selected-texture-1920x1080");
                    previewDeadline = EditorApplication.timeSinceStartup + 30;
                    Next(97);
                    break;
                }
                case 97:
                    if (root.Q<VisualElement>("sky-rendered-preview") != null && ReadyPreview(ui, "sky-rendered-preview") == null) return;
                    Capture("appearance-split-panorama-1920x1080");
                    appearanceBeforePreviewToggle = experiment.Root.ToString(Formatting.None);
                    var previewToggle = root.Q<Toggle>("show-appearance-previews");
                    if (previewToggle != null) previewToggle.value = false;
                    Next(98);
                    break;
                case 98:
                    Check(experiment.Root.ToString(Formatting.None) == appearanceBeforePreviewToggle,
                        "Preview visibility never mutates experiment JSON");
                    Check(!MainController.Instance.SequenceRunning, "Parameter-layout validation never starts acquisition");
                    Finish(null);
                    break;

                // Main Visual & Multi-DPI Tour
                case 1:
                    Shell(ui);
                    Typography();
                    AssertFullWidthUtilization(ui, "Run (Demo)");
                    Capture("home-1920x1080");
                    Call(ui, "OpenExperimentPresets");
                    Next(7);
                    break;
                case 7:
                    Shell(ui);
                    Check(Prop<ExperimentStage>(ui, "CurrentStage") == ExperimentStage.Presets, "Stage 1 Presets gallery active");
                    AssertFullWidthUtilization(ui, "Experiment Stage 1 Presets");
                    Capture("experiment-stage1-presets-1920x1080");
                    VerifyPresetGallery(ui);
                    ShowDisplay(ui);
                    Next(2);
                    break;
                case 2:
                    Shell(ui);
                    SquarePreviews(ui);
                    AssertFullWidthUtilization(ui, "Rig Setup");
                    Capture("apparatus-1920x1080");
                    experiment = ui.Workspace.Open("visual-motion.example.json", "choice");
                    Call(ui, "Select", experiment);
                    Next(3);
                    break;
                case 3:
                    ExpandSchemaCards(root);
                    Shell(ui);
                    ValidateFormRowsAndZeroJargon(ui);
                    AssertFullWidthUtilization(ui, "Experiment Stage 3 Motion");
                    Capture("step-details-motion-1920x1080");
                    Render(ui, 3840, 2160, 2);
                    Next(4);
                    break;
                case 4:
                    Shell(ui);
                    Capture("step-details-motion-3840x2160");
                    ShowDisplay(ui);
                    Next(5);
                    break;
                case 5:
                    SquarePreviews(ui);
                    Capture("apparatus-3840x2160");
                    Render(ui, 2560, 1440, 1.25f);
                    Next(6);
                    break;
                case 6:
                    Shell(ui);
                    SquarePreviews(ui);
                    Capture("apparatus-2560x1440");
                    Render(ui, 1920, 1080, 1);
                    var system = (JObject)ui.Workspace.System.Root.DeepClone();
                    DesktopApparatusProfile.Complete(system);
                    ui.Workspace.System.ApplyJson(system.ToString());
                    Call(ui, "OpenRun");
                    Next(8);
                    break;
                case 8:
                    Shell(ui);
                    AssertFullWidthUtilization(ui, "Run (Configured)");
                    Capture("configured-home-1920x1080");
                    ui.Workspace.SelectPrimary("sequence", "Examples/Sequences/kannadi-entrainment-social.sequence.json");
                    Call(ui, "OpenSequenceSteps");
                    Next(10);
                    break;
                case 10:
                    Shell(ui);
                    Check(Prop<ExperimentStage>(ui, "CurrentStage") == ExperimentStage.Steps, "Stage 2 Sequence Steps active");
                    AssertFullWidthUtilization(ui, "Experiment Stage 2 Steps");
                    Capture("experiment-stage2-steps-1920x1080");
                    Call(ui, "OpenStepDetails", 0);
                    Next(12);
                    break;
                case 12:
                    ExpandSchemaCards(root);
                    Shell(ui);
                    ValidateFormRowsAndZeroJargon(ui);
                    AssertFullWidthUtilization(ui, "Experiment Stage 3 Swarm");
                    Capture("experiment-stage3-swarm-1920x1080");
                    experiment = ui.Workspace.Open("Examples/Flight/selwyn-live-sky.example.json", "choice");
                    Call(ui, "Select", experiment);
                    Next(13);
                    break;
                case 13:
                    ExpandSchemaCards(root);
                    ValidateFormRowsAndZeroJargon(ui);
                    Capture("sky-progressive-1920x1080");
                    Call(ui, "ShowRuntimeColorDialog", new Color(.25f, .45f, .65f), false, new Action<Color>(_ => { }));
                    Next(14);
                    break;
                case 14:
                    Capture("color-dialog-1920x1080");
                    Call(ui, "CloseModal");
                    Call(ui, "ShowEffectiveConfiguration");
                    Next(15);
                    break;
                case 15:
                    Capture("effective-json-dialog-1920x1080");
                    Call(ui, "CloseModal");
                    typeof(ConfigWorkbench).GetField("jsonMode", AnyInstance).SetValue(ui, true);
                    Call(ui, "BuildContent");
                    Next(17);
                    break;
                case 17:
                    Capture("raw-json-1920x1080");
                    typeof(ConfigWorkbench).GetField("jsonMode", AnyInstance).SetValue(ui, false);
                    experiment = ui.Workspace.Open("visual-motion.example.json", "choice");
                    Call(ui, "Select", experiment);
                    Next(18);
                    break;
                case 18:
                    ExpandSchemaCards(root);
                    var hoverTarget = root.Q<VisualElement>("row-closedLoopOrientation") ??
                                      root.Q<VisualElement>("setting-closedLoopOrientation") ??
                                      root.Q<Button>("open-sequence");
                    Hover(hoverTarget);
                    Next(20, 60);
                    break;
                case 20:
                    if (EditorApplication.timeSinceStartup < hoverDeadline) return;
                    HoverCard(ui);
                    Capture("parameter-hover-1920x1080");
                    Call(ui, "HideHoverHelp");
                    Hover(root.Q<Button>("start-experiment"));
                    Next(21, 60);
                    break;
                case 21:
                    if (EditorApplication.timeSinceStartup < hoverDeadline) return;
                    var primary = root.Q<Button>("start-experiment");
                    Contrast(primary.Q<Label>().resolvedStyle.color, primary.resolvedStyle.backgroundColor, "Primary CTA label");
                    Capture("primary-button-hover-1920x1080");
                    Call(ui, "HideHoverHelp");
                    Call(ui, "ShowKeyboardHelp");
                    Next(24);
                    break;
                case 24:
                    Capture("keyboard-help-dialog-1920x1080");
                    Call(ui, "CloseModal");
                    MakeLibraryFixtures();
                    Call(ui, "OpenRecordings");
                    typeof(ConfigWorkbench).GetField("libraryRoot", AnyInstance).SetValue(ui, Path.Combine(Output, "recordings"));
                    Call(ui, "BuildContent");
                    Call(ui, "StartLibraryScan");
                    Next(25, 80);
                    break;
                case 25:
                    var list = root.Q<ListView>("recording-library-list");
                    if (list != null)
                    {
                        Check(list.itemsSource.Count == 3, "Recording library discovers three synthetic runs");
                        list.SetSelection(0);
                    }
                    Next(26);
                    break;
                case 26:
                    AssertFullWidthUtilization(ui, "Recordings");
                    Capture("recording-library-1920x1080");
                    ui.Workspace.SelectPrimary("sequence", "Examples/Rugosity/sequence-treatment-visual-flat_navigation-terrain.json");
                    Call(ui, "OpenSequenceSteps");
                    Next(34);
                    break;
                case 34:
                    Check(((JArray)ui.Workspace.Sequence.Root["sequences"]).Count == 4, "Terrain sequence exposes four trials");
                    Capture("terrain-navigation-only-sequence-1920x1080");
                    terrainSequenceBeforeOverride = ui.Workspace.Sequence.Root.ToString();
                    experiment = ui.Workspace.Open("Examples/Rugosity/terrain-treatment.json", "choice");
                    terrainBaseBeforeOverride = experiment.Root.ToString();
                    Call(ui, "OpenStepDetails", 1);
                    Next(35);
                    break;
                case 35:
                    ExpandSchemaCards(root);
                    Check(experiment.Root.ToString() == terrainBaseBeforeOverride,
                        "Inspecting step details with sequence overrides never mutates shared base JSON");
                    Check(ui.Workspace.Sequence.Root.ToString() == terrainSequenceBeforeOverride,
                        "Inspecting step details preserves exact sequence JSON");
                    ValidateFormRowsAndZeroJargon(ui);
                    Capture("terrain-navigation-only-overrides-1920x1080");
                    Check(!MainController.Instance.SequenceRunning, "Visual checks never start acquisition");
                    Finish(null);
                    break;
            }
        }
        catch (Exception error)
        {
            Finish(error.ToString());
        }
    }

    private static void Finish(string failure)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Log;
        SceneManager.sceneLoaded -= Loaded;
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "results.json"),
            JsonConvert.SerializeObject(new
            {
                checks = checks.Count,
                failure,
                errors,
                geometry,
                passed = checks,
                unity = Application.unityVersion,
                scope = "Universal Dark v2 offscreen UI Toolkit rendering across Full HD, QHD @ 1.25x, 4K @ 2x, and 1024x720."
            }, Formatting.Indented));
        EditorApplication.Exit(failure == null && errors.Count == 0 ? 0 : 1);
    }
}
#endif
