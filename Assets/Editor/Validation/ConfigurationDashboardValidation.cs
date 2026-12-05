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
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

/// <summary>
/// Validates the 4-destination shell (Run, Experiment, Recordings, Rig Setup), Retina 3024×1964 @ 2× scaling,
/// AnimalMetadata + legacy Flies sync, inherited default non-materialization, hover help, raw JSON safety,
/// and asynchronous companion preparation failure/recovery guards.
/// </summary>
[InitializeOnLoad]
public static class ConfigurationDashboardValidation
{
    private const string Key = "ConfigurationDashboardValidation.Active";
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>(), errors = new List<string>();
    private static int stage, frame;
    private static double deadline;
    private static RenderTexture target;
    private static Rect navigation;
    private static string originalSystem, originalSequence, originalExperiment, originalSystemPath, originalSequencePath;
    private static ConfigDocument experiment;
    private static System.Threading.Tasks.TaskCompletionSource<CompanionCatalog.Prepared> preparation;
    private static int prepareCalls, launchCalls, startCalls;
    private static string preparationSystemJson;
    private static bool trackerWasRunning;
    private static JToken originalTargetDisplay;
    private static void Check(bool ok, string text) { if (!ok) throw new Exception(text); checks.Add(text); }
    private static object Call(object obj, string method, params object[] args) => obj.GetType().GetMethod(method, AnyInstance).Invoke(obj, args);
    private static void Put(object obj, string field, object value) => obj.GetType().GetField(field, AnyInstance).SetValue(obj, value);
    private static void Submit(Button button) { Check(button != null, "Expected button exists"); using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); } }

    static ConfigurationDashboardValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            deadline = EditorApplication.timeSinceStartup + 180;
            Application.logMessageReceived += Log; SceneManager.sceneLoaded += Loaded; EditorApplication.update += Tick;
        };
    }

    private static void Log(string text, string stack, LogType type)
    { if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && text != "No backup data file found." && !stack.Contains("UnityEditor.Search.SearchDatabase")) errors.Add(text); }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    { foreach (var listener in Object.FindObjectsByType<ZmqListener>(FindObjectsSortMode.None)) listener.enabled = false; }

    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY"))) throw new Exception("Disposable project only.");
        ConfigurationSchemaBuilder.Generate();
        var system = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Templates/system_config.template.json")));
        system["targetDisplay"] = 0; system.Remove("telemetry"); system.Remove("statusOverlay");
        DesktopApparatusProfile.Complete(system, 0);
        var animals = new AnimalData { ExperimentName = "Bogong night sky", ExperimenterName = "Validation", Comments = "Synthetic preview session" };
        int animalNumber = 0;
        foreach (var rig in ((JArray)system["configs"]).OfType<JObject>())
        {
            rig["speciesName"] = "Agrotis infusa";
            animals.Animals.Add(new AnimalMetadata { VR = (string)rig["vrId"], AnimalID = "Animal " + (++animalNumber).ToString("00"), SpeciesName = "Agrotis infusa", Sex = "Unspecified", AgeDays = "" });
        }
        string backup = Path.Combine(RuntimePaths.RunDataRoot, "Backup"); Directory.CreateDirectory(backup);
        File.WriteAllText(Path.Combine(backup, "AnimalMetadata.json"), JsonConvert.SerializeObject(animals, Formatting.Indented));
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"), system.ToString());
        var sequence = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Examples/Swarm/selwyn-milky-way-swarm-cycle.sequence.json")));
        sequence["autoStart"] = false;
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "sequenceConfig.json"), sequence.ToString());
        SessionState.SetBool(Key, true); EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity"); EditorApplication.isPlaying = true;
    }

    private static void Next(int next, int wait = 5) { stage = next; frame = Time.frameCount + wait; }
    private static void Capture(string name)
    {
        RenderTexture.active = target; var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply(); RenderTexture.active = null;
        var folder = Path.Combine(Application.dataPath, "../dashboard-captures"); Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), image.EncodeToPNG()); Object.Destroy(image);
    }

    private static void CheckShellLayout(ConfigWorkbench ui, string page)
    {
        var root = ui.Document.rootVisualElement;
        var nav = root.Q<VisualElement>("setup-navigation");
        Check(nav != null && nav.resolvedStyle.display == DisplayStyle.Flex &&
              Mathf.Abs(nav.worldBound.x - navigation.x) < .5f && Mathf.Abs(nav.worldBound.width - navigation.width) < 1f,
            "Fixed 4-destination rail position on " + page);
        foreach (string name in new[] { "back-to-session", "open-sequence", "open-recorded-replay", "open-system" })
            Check(root.Query<Button>(name).ToList().Count == 1 && nav.Contains(root.Q<Button>(name)),
                "Single left-rail destination " + name + " on " + page);
        Check(nav.Query<Button>().ToList().Count(b => b.ClassListContains("nav-active")) == 1,
            "Exactly one active rail destination on " + page);
        Check(root.Q<Button>("open-experiments") == null && root.Q<Foldout>("navigation-files") == null,
            "Legacy 6-way file-maze items removed on " + page);
        Check(root.Q<Label>("setup-frame-rate").worldBound.xMax <= target.width && root.Q<Label>("setup-frame-rate").text.Contains("FPS"),
            "Frame rate integrated into header on " + page);
        Check(Object.FindFirstObjectByType<fps>()?.OverlayVisible == false, "Separate FPS canvas suspended on " + page);
    }

    private static void Tick()
    {
        if (Time.frameCount < frame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Dashboard timeout at " + stage);
            var ui = ConfigWorkbench.Instance; if (ui?.Document == null) return; var root = ui.Document.rootVisualElement;
            if (stage == 0)
            {
                target = new RenderTexture(1920, 1080, 24); target.Create(); ui.Document.panelSettings.scale = 1; ui.Document.panelSettings.targetTexture = target;
                originalSystem = ui.Workspace.System.Root.ToString(Formatting.None);
                originalSequence = ui.Workspace.Sequence.Root.ToString(Formatting.None);
                originalSystemPath = ui.Workspace.System.Path;
                originalSequencePath = ui.Workspace.Sequence.Path;
                Next(1, 30);
            }
            else if (stage == 1)
            {
                navigation = root.Q<VisualElement>("setup-navigation").worldBound;
                CheckShellLayout(ui, "Run");
                Check(root.style.unityFontDefinition.value.fontAsset != null && root.style.unityFontDefinition.value.fontAsset.name.Contains("Inter"),
                    "Bundled Inter uses native TextCore SDF font asset");
                foreach (string icon in new[] { "house", "user", "play", "monitor", "sliders-horizontal", "square", "file-text", "trash" })
                    Check(Resources.Load<Texture2D>("ConfigurationUI/Icons/" + icon) != null, "Bundled Lucide icon loads: " + icon);

                var fold = root.Q<Foldout>("recording-details");
                if (fold != null) fold.value = true;

                // Verify metadata edit & legacy Flies alias preservation
                var meta = (AnimalData)typeof(ConfigWorkbench).GetField("metadata", AnyInstance).GetValue(ui);
                meta.Animals[0].AnimalID = "Animal A / β 001";
                Call(ui, "SaveMetadata");
                var saved = JObject.Parse(File.ReadAllText(Path.Combine(RuntimePaths.RunDataRoot, "Backup/AnimalMetadata.json")));
                Check((string)saved["Animals"][0]["AnimalID"] == "Animal A / β 001" && (string)saved["Animals"][0]["SpeciesName"] == "Agrotis infusa",
                    "Session controls save canonical animal ID and species");
                Check(JToken.DeepEquals(saved["Animals"], saved["Flies"]) && (string)saved["Flies"][0]["FlyID"] == "Animal A / β 001",
                    "Session save retains equivalent legacy Flies/FlyID metadata aliases");
                Check(MainController.Instance.CurrentAnimalMetadata.Animals[0].AnimalID == "Animal A / β 001",
                    "Saved animal metadata is immediately available to context heartbeats");
                Capture("session-1920");
                Submit(root.Q<Button>("open-sequence"));
                Next(2);
            }
            else if (stage == 2)
            {
                CheckShellLayout(ui, "Sequence Steps");
                Check(root.Q<Button>("open-sequence").ClassListContains("nav-active"), "Experiment rail item highlighted on Steps");
                Capture("sequence-1920");
                Call(ui, "OpenExperimentPresets");
                Next(3);
            }
            else if (stage == 3)
            {
                CheckShellLayout(ui, "Experiment Presets");
                Check(root.Q<Button>("open-sequence").ClassListContains("nav-active"), "Experiment rail item stays highlighted on Stage 1 Presets");
                Capture("presets-1920");
                Submit(root.Q<Button>("open-system"));
                Next(4);
            }
            else if (stage == 4)
            {
                CheckShellLayout(ui, "Rig Setup");
                Check(root.Q<Button>("open-system").ClassListContains("nav-active"), "Rig Setup rail item highlighted");
                Check(ui.Workspace.System.Root.ToString(Formatting.None) == originalSystem,
                    "Viewing Rig Setup and inherited monitoring defaults never materializes JSON");
                Capture("system-1920");

                var step = ui.Workspace.Sequence.Root["sequences"][2];
                experiment = ui.Workspace.Open((string)step["parameters"]["configFile"], "choice");
                originalExperiment = experiment.Root.ToString(Formatting.None);
                Call(ui, "Select", experiment);
                Next(7);
            }
            else if (stage == 7)
            {
                CheckShellLayout(ui, "Step Details");
                Check(root.Q<Button>("open-sequence").ClassListContains("nav-active"),
                    "Experiment rail item stays highlighted in Stage 3 Step Details");
                Capture("step-details-1920");

                var hoverTarget = root.Q<Button>("open-system");
                using (var evt = PointerMoveEvent.GetPooled(new Event { type = EventType.MouseMove, mousePosition = hoverTarget.worldBound.center }))
                { evt.target = hoverTarget; hoverTarget.SendEvent(evt); }
                Next(8, 80);
            }
            else if (stage == 8)
            {
                Check(root.Q<VisualElement>("runtime-hover-help").resolvedStyle.display == DisplayStyle.Flex,
                    "Pointer hover displays runtime help card");
                Capture("hover-help-1920");
                Check(ui.Workspace.Sequence.Root.ToString(Formatting.None) == originalSequence, "Navigation leaves sequence unchanged");

                Put(ui, "jsonMode", true); Call(ui, "BuildContent");
                var draft = (JObject)experiment.Root.DeepClone();
                draft["futureExactData"] = new JRaw("1.2345678901234567890123456789");
                root.Q<TextField>("raw-json-editor").value = draft.ToString(Formatting.Indented);
                Next(9);
            }
            else if (stage == 9)
            {
                float footer = root.Q<VisualElement>(className: "footer").worldBound.y;
                foreach (string action in new[] { "apply-raw-json", "discard-raw-json" })
                {
                    var button = root.Q<Button>(action);
                    Check(button.worldBound.height > 0 && button.worldBound.y >= 48 && button.worldBound.yMax <= footer,
                        "Long JSON keeps action visible above footer: " + action);
                }
                Check(root.Q<TextField>("raw-json-editor").verticalScrollerVisibility == ScrollerVisibility.Auto,
                    "Raw JSON scrolls inside bounded editor");
                Capture("raw-json-1920");
                Submit(root.Q<Button>("apply-raw-json"));
                Check(experiment.Root["futureExactData"].ToString() == "1.2345678901234567890123456789",
                    "Raw JSON Apply preserves unknown exact numeric text");
                experiment.RevertToSaved();
                experiment.Undo();
                Check(experiment.Root["futureExactData"].ToString() == "1.2345678901234567890123456789",
                    "Undo restores reverted exact JSON draft");
                experiment.Undo();
                Check(experiment.Root.ToString(Formatting.None) == originalExperiment,
                    "Raw JSON and Undo round-trip leaves original experiment unchanged");
                Put(ui, "jsonMode", false);
                Call(ui, "OpenRun");

                // Retina 2× backing scale check (3024×1964 physical -> 1512×982 logical)
                target.Release(); Object.Destroy(target);
                target = new RenderTexture(3024, 1964, 24); target.Create();
                ui.Document.panelSettings.targetTexture = target; ui.Document.panelSettings.scale = 2;
                Next(13, 45);
            }
            else if (stage == 13)
            {
                Check(Mathf.Abs(root.resolvedStyle.width - 1512) < 2 && Mathf.Abs(root.resolvedStyle.height - 982) < 2,
                    "Retina backing maps 3024×1964 physical pixels to 1512×982 logical UI points");
                Check(root.Q<Button>("start-experiment").worldBound.yMax <= 982,
                    "Primary CTA remains visible at native Mac Retina logical size");
                Capture("start-retina-3024");
                foreach (var schema in ui.Workspace.Schemas.Catalog.Properties())
                    HelpCoverage((JObject)schema.Value, Array.Empty<string>());

                // Async companion preparation guard checks
                Call(ui, "ChooseQuickStart", "flying", "forest", false);
                var source = ui.Workspace.System.Root["configs"][0];
                Check(source["targetDisplay"] is JRaw && source["sphereDiameter"] is JRaw,
                    "QuickStart uses lossless integer and fractional workspace tokens");
                preparationSystemJson = ui.Workspace.System.Root.ToString(Formatting.None);
                trackerWasRunning = TrackerProcessManager.IsRunning("VR1");
                preparation = new System.Threading.Tasks.TaskCompletionSource<CompanionCatalog.Prepared>();
                prepareCalls = launchCalls = startCalls = 0;
                Put(ui, "prepareCompanionForValidation", new Func<SystemConfig, bool, System.Threading.Tasks.Task<CompanionCatalog.Prepared>>((rig, demo) =>
                {
                    prepareCalls++;
                    Check(rig.targetDisplay == 0 && Mathf.Abs(rig.sphereDiameter - 2.6f) < .001f && rig.zmqPort == 9871,
                        "Start converts lossless integer and float fields to runtime tracker model");
                    Check(rig.desktopPreview && rig.closedLoopMode == ClosedLoopMode.Rekkefly && !demo,
                        "Live Start preserves backend and desktop preview while keeping demo input separate");
                    return preparation.Task;
                }));
                Put(ui, "launchCompanionForValidation", new Action<CompanionCatalog.Prepared>(_ => launchCalls++));
                Put(ui, "startExperimentForValidation", new Action(() => startCalls++));
                Submit(root.Q<Button>("start-experiment"));
                Check(ui.IsPreparing && !root.Q<Button>("start-experiment").enabledSelf,
                    "Start immediately paints guarded preparation state");
                ui.StartExperiment();
                Next(16, 5);
            }
            else if (stage == 16)
            {
                Check(prepareCalls == 1 && launchCalls == 0 && startCalls == 0 && ui.IsPreparing,
                    "Repeated Start stays one pending preparation and never launches early");
                preparation.SetResult(new CompanionCatalog.Prepared());
                Next(17, 5);
            }
            else if (stage == 17)
            {
                Check(launchCalls == 1 && startCalls == 1 && !ui.IsPreparing,
                    "Successful preparation launches and starts once, then clears busy state");
                Check(root.Q<Button>("start-experiment").enabledSelf && root.Q<VisualElement>(className: "body").enabledSelf && root.Q("setup-navigation").enabledSelf,
                    "Completed preparation restores setup controls");
                Check(ui.Workspace.System.Root.ToString(Formatting.None) == preparationSystemJson && ui.Workspace.System.Root["configs"][0]["targetDisplay"] is JRaw,
                    "Runtime conversion leaves lossless workspace JSON unchanged");
                Put(ui, "prepareCompanionForValidation", new Func<SystemConfig, bool, System.Threading.Tasks.Task<CompanionCatalog.Prepared>>((rig, demo) =>
                    System.Threading.Tasks.Task.FromException<CompanionCatalog.Prepared>(new InvalidOperationException("Synthetic preparation failure"))));
                Submit(root.Q<Button>("start-experiment"));
                Next(18, 5);
            }
            else if (stage == 18)
            {
                Check(!ui.IsPreparing && root.Q<Button>("start-experiment").enabledSelf && root.Q<VisualElement>(className: "body").enabledSelf,
                    "Failed asynchronous preparation restores Start button and workspace");
                Check(root.Q<Label>(className: "status").text == "Synthetic preparation failure" && root.Q<Label>(className: "status").ClassListContains("error"),
                    "Preparation failure shows actionable visible error");
                Check(launchCalls == 1 && startCalls == 1, "Failed preparation never launches tracker or experiment");
                originalTargetDisplay = ui.Workspace.System.Root["configs"][0]["targetDisplay"].DeepClone();
                ui.Workspace.System.Root["configs"][0]["targetDisplay"] = new JRaw("2147483648");
                Call(ui, "BeginCompanionPreparation", true);
                Next(19, 5);
            }
            else if (stage == 19)
            {
                Check(!ui.IsPreparing && root.Q<VisualElement>(className: "body").enabledSelf && root.Q("setup-navigation").enabledSelf,
                    "Conversion exceptions before awaiting also restore disabled workspace regions");
                Check(root.Q<Label>(className: "status").ClassListContains("error") && launchCalls == 1 && startCalls == 1,
                    "Invalid runtime integer reports failure without launching");
                ui.Workspace.System.Root["configs"][0]["targetDisplay"] = originalTargetDisplay;
                Call(ui, "UpdateStatus", (object)null);
                Check(root.Q<Button>("start-experiment").enabledSelf, "Correcting failed conversion makes Start available again");
                Put(ui, "prepareCompanionForValidation", null);
                Put(ui, "launchCompanionForValidation", null);
                Put(ui, "startExperimentForValidation", null);
                Check(TrackerProcessManager.IsRunning("VR1") == trackerWasRunning && !MainController.Instance.SequenceRunning,
                    "Start-path validation uses no tracker, camera or experimental scene");
                Check(ui.Workspace.System.Root.ToString(Formatting.None) == preparationSystemJson,
                    "Start failure regression restores exact original lossless system document");
                Finish(null);
            }
        }
        catch (Exception error) { Finish(error.ToString()); }
    }

    private static void HelpCoverage(JObject schema, string[] path)
    {
        foreach (var property in (schema["properties"] as JObject ?? new JObject()).Properties())
        {
            var parts = path.Concat(new[] { property.Name }).ToArray();
            var child = (JObject)property.Value;
            var help = ConfigParameterHelp.Description(property.Name, parts, child);
            Check(!help.StartsWith("Configuration parameter for this experiment"), "Described schema parameter " + string.Join(".", parts));
            HelpCoverage(child, parts);
            if (child["items"] is JObject item) HelpCoverage(item, parts);
        }
    }

    private static void Finish(string failure)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick;
        File.WriteAllText(Path.Combine(Application.dataPath, "../config-ui-dashboard-validation.json"),
            JsonConvert.SerializeObject(new { checks = checks.Count, failure, errors, unity = Application.unityVersion, passed = checks }, Formatting.Indented));
        Application.logMessageReceived -= Log;
        SceneManager.sceneLoaded -= Loaded;
        EditorApplication.Exit(failure == null && errors.Count == 0 ? 0 : 1);
    }
}
#endif
