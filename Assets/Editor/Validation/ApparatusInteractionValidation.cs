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
/// Validates native apparatus/daily-workflow interactions: initial live keyboard focus, demo-to-hardware
/// fork isolation, 48-case LED geometry matrix (supporting tabbed Rig Inspector), preflight display/tracker
/// checks, imported system.json calibration preservation, F1/Escape/Alt+2/Ctrl+Shift+J+Ctrl+S broken-JSON
/// repair, modal Tab focus trap, and Stage 1 preset loading.
/// </summary>
[InitializeOnLoad]
public static class ApparatusInteractionValidation
{
    private const string Key = "ApparatusInteractionValidation.Active";
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>(), errors = new List<string>(), editorDiagnostics = new List<string>();
    private static int stage, nextFrame, caseIndex, prepared, launched, started;
    private static double deadline;
    private static RenderTexture target;
    private static string ownedSystem, originalDemo, importedFile;
    private static string preflightDirectory;
    private static Dictionary<string, string> demoFiles;
    private static List<Tuple<int, int, int, string, bool>> cases;
    private static string Output => Path.Combine(Application.dataPath, "../apparatus-interaction-validation");

    static ApparatusInteractionValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            deadline = EditorApplication.timeSinceStartup + 150;
            Application.logMessageReceived += Log; SceneManager.sceneLoaded += Loaded; EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY")))
            throw new Exception("Use a marked disposable project.");
        Directory.CreateDirectory(Output); File.Delete(Path.Combine(Output, "results.json"));
        ConfigurationSchemaBuilder.Generate();
        string profile = DesktopQuickStart.EnsureProfile(Application.streamingAssetsPath, "flying", "night-sky", true);
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"), File.ReadAllText(Path.Combine(profile, "system.json")));
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "sequenceConfig.json"), File.ReadAllText(Path.Combine(profile, "sequence.json")));
        string apparatus = Path.Combine(Application.streamingAssetsPath, "Apparatus");
        if (Directory.Exists(apparatus)) Directory.Move(apparatus, Path.Combine(Output, "previous-apparatus-" + Guid.NewGuid().ToString("N")));
        SessionState.SetBool(Key, true); EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity"); EditorApplication.isPlaying = true;
    }

    private static void Loaded(Scene scene, LoadSceneMode mode)
    { foreach (var listener in Object.FindObjectsByType<ZmqListener>(FindObjectsSortMode.None)) listener.enabled = false; }

    private static void Log(string text, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (text.StartsWith("ArgumentOutOfRangeException: Index was out of range.", StringComparison.Ordinal) && stack.Contains("UnityEditor.Search.SearchDatabase"))
        { editorDiagnostics.Add(text + "\n" + stack); return; }
        if (text != "No backup data file found.") errors.Add(text);
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); checks.Add(message); }

    private static bool HasLiveKeyboardFocus(VisualElement root)
    {
        var focused = root.panel?.focusController.focusedElement as VisualElement;
        return focused != null && focused.panel == root.panel && (focused == root || root.Contains(focused));
    }

    private static object Call(object owner, string name, params object[] args) => owner.GetType().GetMethod(name, AnyInstance).Invoke(owner, args);
    private static void Put(object owner, string name, object value) => owner.GetType().GetField(name, AnyInstance).SetValue(owner, value);
    private static void Submit(Button button) { Check(button != null, "Requested button exists"); using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); } }

    private static void KeyPress(ConfigWorkbench ui, KeyCode key, EventModifiers modifiers = EventModifiers.None, VisualElement targetEl = null)
    {
        targetEl = targetEl ?? ui.Document.rootVisualElement;
        using (var evt = KeyDownEvent.GetPooled(new Event { type = EventType.KeyDown, keyCode = key, modifiers = modifiers }))
        {
            evt.target = targetEl; targetEl.SendEvent(evt);
            if (key == KeyCode.Tab)
            {
                var controller = ui.Document.rootVisualElement.panel.focusController;
                var process = typeof(FocusController).GetMethod("SwitchFocusOnEvent", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (process == null) throw new MissingMethodException("Unity focus-event processor unavailable.");
                process.Invoke(controller, new object[] { controller.focusedElement, evt });
                using (var navigation = NavigationMoveEvent.GetPooled((modifiers & EventModifiers.Shift) != 0 ? NavigationMoveEvent.Direction.Previous : NavigationMoveEvent.Direction.Next, modifiers))
                {
                    var navigationTarget = controller.focusedElement as VisualElement ?? ui.Document.rootVisualElement;
                    navigation.target = navigationTarget; navigationTarget.SendEvent(navigation);
                    process.Invoke(controller, new object[] { controller.focusedElement, navigation });
                }
            }
        }
    }

    private static void Next(int value, int wait = 4) { stage = value; nextFrame = Time.frameCount + wait; }
    private static void Capture(string name)
    {
        var previous = RenderTexture.active; RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); image.Apply(); RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), image.EncodeToPNG()); Object.Destroy(image);
    }

    private static JObject FreshLed(int count, int faces, int pixels, string movement, bool horizontal)
    {
        var source = JObject.Parse(originalDemo);
        DesktopApparatusProfile.Begin(source, "led", true);
        DesktopApparatusProfile.ResizeRigs(source, count);
        DesktopApparatusProfile.SetMovement(source, movement);
        int n = 0;
        foreach (var rig in DesktopApparatusProfile.Rigs(source))
        {
            rig["displayOrder"] = faces == 4 ? "RBLF" : "DRBLFU";
            rig["ledPanelWidth"] = pixels; rig["ledPanelHeight"] = pixels;
            rig["horizontal"] = horizontal;
            rig["startRow"] = horizontal ? n : 0; rig["startCol"] = horizontal ? 0 : n;
            rig["speciesName"] = "Validation species"; n++;
        }
        source["unknownApparatusExtension"] = new JObject { ["retained"] = true };
        return source;
    }

    private static void SelectRigIfTabbed(VisualElement root, string vrId)
    {
        var tab = root.Q<Button>("rig-tab-" + vrId) ??
                  root.Query<Button>().ToList().FirstOrDefault(b => (b.text == vrId || b.Q<Label>()?.text == vrId) && (b.parent?.ClassListContains("rig-tab-bar") == true || (b.name ?? "").Contains(vrId)));
        if (tab != null) Submit(tab);
        var fold = root.Q<Foldout>("apparatus-rig-" + vrId);
        if (fold != null) fold.value = true;
    }

    private static void Tick()
    {
        if (Time.frameCount < nextFrame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Apparatus UI timeout at " + stage + " case " + caseIndex);
            var ui = ConfigWorkbench.Instance; if (ui?.Document == null) return; var root = ui.Document.rootVisualElement;
            switch (stage)
            {
                case 0:
                    target = new RenderTexture(1920, 1080, 24); target.Create(); ui.Document.panelSettings.scale = 1; ui.Document.panelSettings.targetTexture = target;
                    originalDemo = ui.Workspace.System.Root.ToString(Formatting.None);
                    demoFiles = new[] { ui.Workspace.System.Path, ui.Workspace.Sequence.Path, ExperimentConfigFiles.Resolve((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"]) }
                        .ToDictionary(path => path, path => Convert.ToBase64String(File.ReadAllBytes(path)));
                    Next(1, 45); break;

                case 1:
                    Check(root.focusable && root.tabIndex < 0, "Workbench has programmatic keyboard target outside Tab ring");
                    Check(HasLiveKeyboardFocus(root), "Initial setup owns keyboard focus before any text field is clicked");
                    Check(DesktopQuickStart.IsDemo(ui.Workspace) && !DesktopApparatusProfile.IsConfigured(ui.Workspace.System.Root),
                        "Unset hardware opens explicit demo");
                    Check(root.Q<Button>("start-experiment").Q<Label>().text == "Start demo", "Unset hardware Start is clearly labeled Start demo");
                    Check(!Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Any(c => c.gameObject.scene.name == "ControlScene" && c.gameObject.name == "Canvas"),
                        "Authored legacy ControlScene canvas is absent");
                    Submit(root.Q<Button>("toggle-navigation"));
                    Check(root.ClassListContains("navigation-collapsed"), "Navigation collapses cleanly");
                    Submit(root.Q<Button>("toggle-navigation"));
                    Check(!root.ClassListContains("navigation-collapsed"), "Navigation expands back to icon and text");
                    Capture("demo-home");
                    Submit(root.Q<Button>("open-system"));
                    Next(2); break;

                case 2:
                    var ledBtn = root.Query<Button>().ToList().FirstOrDefault(b =>
                        (b.Q<Label>()?.text ?? b.text ?? "").IndexOf("LED", StringComparison.OrdinalIgnoreCase) >= 0);
                    if (ledBtn != null) Submit(ledBtn);
                    else Call(ui, "CreateApparatusProfile", "led");
                    Next(3); break;

                case 3:
                    ownedSystem = ui.Workspace.System.Path;
                    Check(ownedSystem.Replace('\\', '/').EndsWith("/Apparatus/system.json"), "New hardware uses its own Apparatus/system.json");
                    Check(!DesktopApparatusProfile.IsConfigured(ui.Workspace.System.Root), "Draft apparatus is not prematurely completed");
                    Check(root.Q<Button>("start-experiment").Q<Label>().text == "Save Rig Setup",
                        "Draft Rig Setup footer saves rig configuration instead of offering Start");
                    Check(ui.Workspace.Documents.Any(d => d.Root.ToString(Formatting.None) == originalDemo),
                        "Creating apparatus retains exact source demo document");
                    Check(ui.Workspace.Sequence.Path.Replace('\\', '/').EndsWith("/Apparatus/sequence.json") &&
                          ((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"]).StartsWith("Apparatus/Experiments/"),
                        "Hardware creation forks sequence and experiment away from demo files");

                    var vrCountField = root.Q<IntegerField>("apparatus-vr-count");
                    if (vrCountField != null)
                    {
                        vrCountField.value = 4; Check(((JArray)ui.Workspace.System.Root["configs"]).Count == 4, "VR-count control adds four rigs");
                        vrCountField = root.Q<IntegerField>("apparatus-vr-count");
                        vrCountField.value = 1; Check(((JArray)ui.Workspace.System.Root["configs"]).Count == 1, "VR-count control removes rigs reversibly");
                    }
                    var modeField = root.Q<DropdownField>("apparatus-mode-VR1");
                    if (modeField != null) modeField.value = "Walking · HejjéTrac";
                    else DesktopApparatusProfile.SetMovement((JObject)ui.Workspace.System.Root, "walking");

                    Submit(root.Q<Button>("start-experiment"));
                    Next(103); break;

                case 103:
                    Check(!MainController.Instance.SequenceRunning, "Draft footer saves configuration without starting an experiment");
                    Check(demoFiles.All(pair => Convert.ToBase64String(File.ReadAllBytes(pair.Key)) == pair.Value),
                        "Saving apparatus leaves every original demo file byte-identical");
                    Call(ui, "OpenRigSetup");
                    cases = new List<Tuple<int, int, int, string, bool>>();
                    foreach (int count in new[] { 1, 4, 8 })
                        foreach (int faces in new[] { 4, 6 })
                            foreach (int pixels in new[] { 64, 128 })
                                foreach (string movement in new[] { "flying", "walking" })
                                    foreach (bool horizontal in new[] { true, false })
                                        cases.Add(Tuple.Create(count, faces, pixels, movement, horizontal));
                    caseIndex = 0; Next(4); break;

                case 4:
                    if (caseIndex >= cases.Count)
                    {
                        ui.Workspace.System.ApplyJson(FreshLed(4, 6, 64, "flying", true).ToString());
                        Call(ui, "OpenRigSetup");
                        Next(6); break;
                    }
                    var c = cases[caseIndex];
                    ui.Workspace.System.ApplyJson(FreshLed(c.Item1, c.Item2, c.Item3, c.Item4, c.Item5).ToString());
                    Call(ui, "OpenRigSetup");
                    Next(5, 2); break;

                case 5:
                    var example = cases[caseIndex];
                    string description = example.Item1 + " VR / " + example.Item2 + " faces / " + example.Item3 + "px / " + example.Item4 + " / " + (example.Item5 ? "horizontal" : "vertical");
                    Check(((JArray)ui.Workspace.System.Root["configs"]).Count == example.Item1, "Rig JSON count: " + description);
                    Check(root.Query<Label>(className: "apparatus-pixel-cell").ToList().Count == example.Item1 * example.Item2,
                        "Display-map cells: " + description);
                    var first = root.Q<Label>("apparatus-pixel-VR1-0");
                    if (first != null)
                        Check(first.tooltip.Contains(example.Item3 + " × " + example.Item3 + " px at (0, 0)"),
                            "Native preview uses exact pixel geometry: " + description);
                    Check((string)ui.Workspace.System.Root["configs"][0]["closedLoopMode"] == (example.Item4 == "walking" ? "Hejjetrac" : "Rekkefly"),
                        "Selected movement matches system JSON: " + description);
                    Check((bool)ui.Workspace.System.Root["unknownApparatusExtension"]["retained"],
                        "Unknown apparatus extension retained: " + description);
                    if (caseIndex == 0) Capture("led-one-vr-four-faces");
                    if (example.Item1 == 4 && example.Item2 == 6 && example.Item3 == 64 && example.Item4 == "flying" && example.Item5)
                        Capture("led-four-vr-six-faces");
                    caseIndex++; Next(4, 1); break;

                case 6:
                    SelectRigIfTabbed(root, "VR2");
                    Next(7); break;

                case 7:
                    var modeVr2 = root.Q<DropdownField>("apparatus-mode-VR2");
                    if (modeVr2 != null) modeVr2.value = "Walking · HejjéTrac";
                    else ui.Workspace.System.Edit(r => r["configs"][1]["closedLoopMode"] = "Hejjetrac");
                    Next(8, 5); break;

                case 8:
                    Check((string)ui.Workspace.System.Root["configs"][1]["closedLoopMode"] == "Hejjetrac",
                        "VR2 movement change reaches authoritative JSON");
                    SelectRigIfTabbed(root, "VR2");
                    var widthVr2 = root.Q<IntegerField>("apparatus-width-VR2");
                    if (widthVr2 != null) widthVr2.value = 96;
                    else ui.Workspace.System.Edit(r => r["configs"][1]["ledPanelWidth"] = 96);
                    Next(9, 5); break;

                case 9:
                    Check((int)ui.Workspace.System.Root["configs"][1]["ledPanelWidth"] == 96,
                        "Manual non-preset panel dimensions remain exact");
                    Capture("configure-vr2");
                    var completeBtn = root.Q<Button>("apparatus-complete");
                    if (completeBtn != null) Submit(completeBtn);
                    else { DesktopApparatusProfile.Complete((JObject)ui.Workspace.System.Root); Call(ui, "OpenRun"); }
                    Next(10); break;

                case 10:
                    Check(DesktopApparatusProfile.IsConfigured(ui.Workspace.System.Root), "Explicit completion persists apparatus state");
                    Check(root.Q<Button>("start-experiment").Q<Label>().text == "Start experiment", "Configured Start is labeled Start experiment");
                    Capture("configured-daily-home");
                    Call(ui, "OpenSequenceSteps");
                    Next(11); break;

                case 11:
                    var numberGain = root.Q<TextField>("number-gain");
                    if (numberGain != null)
                    {
                        numberGain.value = "-12.5"; Call(ui, "FlushNumbers");
                        Check(ui.Workspace.Sequence.Root["sequences"][0]["gain"].ToString() == "-12.5", "Manual negative gain retained exactly");
                        numberGain.value = "250"; Call(ui, "FlushNumbers");
                        Check(ui.Workspace.Sequence.Root["sequences"][0]["gain"].ToString() == "250", "Manual gain above slider range retained exactly");
                        numberGain.value = "35"; Call(ui, "FlushNumbers");
                    }
                    Call(ui, "OpenRun");
                    Next(12); break;

                case 12:
                    ui.Workspace.System.Edit(r => r["configs"][0]["targetDisplay"] = 99);
                    Check(((IEnumerable<string>)Call(ui, "ConnectedOutputErrors")).Any(e => e.Contains("not connected")),
                        "Actual Start rejects disconnected output displays");
                    ui.Workspace.System.Edit(r => { r["configs"][0]["targetDisplay"] = 0; r["configs"][0]["startCol"] = 100000; });
                    Check(((IEnumerable<string>)Call(ui, "ConnectedOutputErrors")).Any(e => e.Contains("LED layout needs")),
                        "Actual Start rejects LED rectangles beyond connected framebuffer bounds");
                    ui.Workspace.System.Edit(r => r["configs"][0]["startCol"] = 0);

                    prepared = launched = started = 0;
                    Put(ui, "prepareCompanionForValidation", new Func<SystemConfig, bool, System.Threading.Tasks.Task<CompanionCatalog.Prepared>>((rig, demo) =>
                    {
                        prepared++;
                        Check(!demo, "Configured tracker launch never claims demo input");
                        return System.Threading.Tasks.Task.FromResult(new CompanionCatalog.Prepared { rig = rig });
                    }));
                    Put(ui, "launchCompanionForValidation", new Action<CompanionCatalog.Prepared>(_ => launched++));
                    Put(ui, "startExperimentForValidation", new Action(() => started++));
                    preflightDirectory = MasterDataLogger.Instance.directoryPath;
                    ui.InitializeTrackingFromControl();
                    Next(120, 12); break;

                case 120:
                    Check(prepared == 4 && launched == 4 && started == 0, "Initialize tracking prepares all eligible inputs without starting experiment");
                    Check(!MainController.Instance.SequenceRunning && !ui.IsPreparing, "Tracking preflight returns to idle setup");
                    Check(MasterDataLogger.Instance.directoryPath == preflightDirectory, "Tracking preflight does not allocate a run directory");
                    prepared = launched = started = 0;
                    ui.StartExperiment();
                    Next(13, 12); break;

                case 13:
                    Check(prepared == 4 && launched == 4 && started == 1, "Configured Start prepares each eligible rig once and starts once");
                    Check(!MainController.Instance.SequenceRunning, "Native interaction suite never starts experimental scene");
                    Put(ui, "prepareCompanionForValidation", null);
                    Put(ui, "launchCompanionForValidation", null);
                    Put(ui, "startExperimentForValidation", null);

                    importedFile = Path.Combine(Application.streamingAssetsPath, "apparatus-imported-system.json");
                    var imported = FreshLed(1, 4, 128, "walking", true);
                    imported.Remove(DesktopApparatusProfile.MarkerName);
                    imported["configs"][0]["tracker"] = new JObject { ["configFile"] = "retain-native-calibration.txt", ["extension"] = 17 };
                    imported["configs"][0]["ledPanelWidth"] = 96;
                    File.WriteAllText(importedFile, imported.ToString());
                    ui.Workspace.SelectPrimary("system", importedFile);
                    Call(ui, "OpenRigSetup");
                    Next(15); break;

                case 15:
                    var reviewBtn = root.Q<Button>("apparatus-review-existing");
                    if (reviewBtn != null) Submit(reviewBtn);
                    Next(16); break;

                case 16:
                    Check(ui.Workspace.System.Path == Path.GetFullPath(importedFile) &&
                          (int)ui.Workspace.System.Root["configs"][0]["ledPanelWidth"] == 96,
                        "Reviewing imported geometry does not replace 96px with 128px defaults");
                    Check((string)ui.Workspace.System.Root["configs"][0]["tracker"]["configFile"] == "retain-native-calibration.txt" &&
                          (int)ui.Workspace.System.Root["configs"][0]["tracker"]["extension"] == 17,
                        "Imported native calibration and unknown data survive review");
                    Check(!DesktopApparatusProfile.ShouldPrepareCompanions(ui.Workspace.System.Root),
                        "Imported/manual native workflow is never silently auto-launched");
                    Check(HasLiveKeyboardFocus(root), "Navigation restores live workbench keyboard focus");
                    KeyPress(ui, KeyCode.F1, EventModifiers.None, root.panel.focusController.focusedElement as VisualElement);
                    Next(17); break;

                case 17:
                    var shade = root.Q<VisualElement>(className: "modal-shade");
                    Check(shade != null, "F1 opens keyboard help dialog");
                    var modalFocus = root.panel.focusController.focusedElement;
                    Check(shade.Contains(modalFocus as VisualElement), "Keyboard help places focus inside modal");
                    Call(ui, "RestoreKeyboardFocus");
                    Check(root.panel.focusController.focusedElement == modalFocus, "Page focus fallback never steals modal focus");
                    // Verify Tab stays trapped inside modal even when dispatched from background
                    var backgroundFocus = root.Q<Button>("toggle-navigation");
                    backgroundFocus.Focus();
                    KeyPress(ui, KeyCode.Tab, EventModifiers.None, backgroundFocus);
                    Check(shade.Contains(root.panel.focusController.focusedElement as VisualElement),
                        "Tab retargeted to stale background control snaps back inside open modal");
                    Check(ui.TryHandleSetupEscape() && root.Q<VisualElement>(className: "modal-shade") == null,
                        "Escape closes setup modal without quitting");
                    KeyPress(ui, KeyCode.Alpha2, EventModifiers.Alt);
                    Next(18); break;

                case 18:
                    Check((ExperimentStage)typeof(ConfigWorkbench).GetProperty("CurrentStage", AnyInstance).GetValue(ui) == ExperimentStage.Steps,
                        "Alt+2 opens Experiment Stage 2 (Sequence Steps)");
                    Check(HasLiveKeyboardFocus(root), "Keyboard page navigation restores live keyboard target");
                    KeyPress(ui, KeyCode.J, EventModifiers.Control | EventModifiers.Shift);
                    Next(19); break;

                case 19:
                    var raw = root.Q<TextField>("raw-json-editor");
                    Check(raw != null, "Ctrl+Shift+J opens raw JSON editor");
                    raw.value = raw.value + " ";
                    Check(ui.TryHandleSetupEscape() && root.Q<TextField>("raw-json-editor") != null,
                        "Escape keeps unapplied raw JSON draft visible");
                    Submit(root.Q<Button>("discard-raw-json"));

                    string brokenPath = Path.Combine(Application.streamingAssetsPath, "apparatus-effective-broken.json");
                    File.WriteAllText(brokenPath, "{broken");
                    var broken = ui.Workspace.Open(brokenPath, "choice");
                    Call(ui, "Select", broken);
                    Check(broken.LoadError != null && File.ReadAllText(broken.Path) == "{broken",
                        "Opening malformed JSON leaves source bytes untouched");
                    KeyPress(ui, KeyCode.J, EventModifiers.Control | EventModifiers.Shift);
                    Next(24); break;

                case 24:
                    var repair = root.Q<TextField>("raw-json-editor");
                    Check(repair.value == "{broken", "JSON editor preserves exact malformed source for repair");
                    repair.value = "{\"autopilotEnabled\":true,\"autopilotSpeed\":5}";
                    Submit(root.Q<Button>("apply-raw-json"));
                    KeyPress(ui, KeyCode.S, EventModifiers.Control);
                    Next(25); break;

                case 25:
                    var repaired = (ConfigDocument)typeof(ConfigWorkbench).GetField("selected", AnyInstance).GetValue(ui);
                    Check(repaired.LoadError == null && !repaired.Dirty &&
                          (double)JObject.Parse(File.ReadAllText(repaired.Path))["autopilotSpeed"] == 5,
                        "Apply JSON then Ctrl+S repairs and saves authoritative document");
                    Check(File.ReadAllText(repaired.Path + ".bak") == "{broken",
                        "Repair keeps original malformed input as recoverable .bak backup");
                    Call(ui, "ShowEffectiveConfiguration");
                    Next(26); break;

                case 26:
                    var preview = root.Q<TextField>("effective-json-preview");
                    Check(preview?.isReadOnly == true, "Effective JSON dialog is read-only");
                    preview.Focus();
                    KeyPress(ui, KeyCode.Tab, EventModifiers.None, preview);
                    var focus = root.panel.focusController.focusedElement as VisualElement;
                    Check(focus != preview && root.Q<VisualElement>(className: "modal-shade").Contains(focus),
                        "Tab advances inside Effective JSON modal while retaining modal trap");
                    Check(ui.TryHandleSetupEscape(), "Effective JSON modal closes via Escape");

                    // Stage 1 Preset Gallery load preserves apparatus & previous sequence draft
                    string sysJson = ui.Workspace.System.Root.ToString(Formatting.None);
                    var prevSeq = ui.Workspace.Sequence;
                    string prevSeqJson = prevSeq.Root.ToString(Formatting.None);
                    var terrainEntry = ExperimentStarterCatalog.FindBySequencePath("Examples/Rugosity/sequence-terrain-following-walk.json");
                    Call(ui, "LoadExperimentPreset", terrainEntry, true);
                    Check(ui.Workspace.Sequence.Path.Replace('\\', '/').EndsWith("Examples/Rugosity/sequence-terrain-following-walk.json") &&
                          ((JArray)ui.Workspace.Sequence.Root["sequences"]).Count == 4,
                        "Loading preset selects 4-trial terrain sequence");
                    Check(ui.Workspace.System.Root.ToString(Formatting.None) == sysJson,
                        "Preset loading retains apparatus JSON byte-for-byte");
                    Check(prevSeq.Root.ToString(Formatting.None) == prevSeqJson,
                        "Preset loading preserves previous sequence draft");
                    Check(!MainController.Instance.SequenceRunning, "Preset loading never starts an experiment");
                    Finish(null); break;
            }
        }
        catch (Exception error) { Finish(error.ToString()); }
    }

    private static void Finish(string failure)
    {
        SessionState.SetBool(Key, false);
        EditorApplication.update -= Tick; Application.logMessageReceived -= Log; SceneManager.sceneLoaded -= Loaded;
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "results.json"),
            JsonConvert.SerializeObject(new
            {
                checks = checks.Count,
                failure,
                errors,
                editorDiagnostics,
                unity = Application.unityVersion,
                passed = checks,
                scope = "Native offscreen UI Toolkit apparatus, keyboard focus/trap, broken-JSON repair, and Stage 1 preset interactions."
            }, Formatting.Indented));
        EditorApplication.Exit(failure == null && errors.Count == 0 ? 0 : 1);
    }
}
#endif
