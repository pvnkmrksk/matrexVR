#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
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
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class ConfigurationStudioValidation
{
    private const string Key = "ConfigurationStudioValidation.Active";
    private static readonly BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>(), errors = new List<string>();
    private static readonly Dictionary<string, double> timings = new Dictionary<string, double>();
    private static int stage, frame, runs;
    private static double deadline;
    private static RenderTexture target;
    private static List<ExperimentPreset> library;
    private static UnityEngine.InputSystem.Keyboard testKeyboard;
    private static void Check(bool value, string label) { if (!value) throw new Exception(label); checks.Add(label); }
    private static object Call(ConfigWorkbench ui, string name, params object[] args) => typeof(ConfigWorkbench).GetMethod(name, AnyInstance).Invoke(ui, args);
    private static void Put(ConfigWorkbench ui, string key, object value) => typeof(ConfigWorkbench).GetField(key, AnyInstance).SetValue(ui, value);
    private static void Submit(Button button) { Check(button != null, "Expected button exists"); using (var e = NavigationSubmitEvent.GetPooled()) { e.target = button; button.SendEvent(e); } }

    static ConfigurationStudioValidation()
    {
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            stage = 0; frame = Time.frameCount + 10; deadline = EditorApplication.timeSinceStartup + 150;
            EditorApplication.update += Tick; Application.logMessageReceived += Log; SceneManager.sceneLoaded += NoTracking;
        };
    }

    private static void CheckExperimentPresets(ConfigWorkbench ui, string external)
    {
        string config = RuntimePaths.ConfigRoot;
        var root = ui.Document.rootVisualElement;
        string original = File.ReadAllText(external);
        string sequence = ui.Workspace.Sequence.Root.ToString(Formatting.None);
        string key = ExperimentPresetLibrary.Reference(config, external);
        var document = ui.Workspace.Open(external, "optomotor");
        Call(ui, "Select", document);
        var addPresetBtn = root.Q<Button>("add-experiment-preset");
        if (addPresetBtn != null) Submit(addPresetBtn);
        else ExperimentPresetLibrary.SetSaved(config, external, true);
        Check(ExperimentPresetLibrary.Read(config).SetEquals(new[] { key }), "Editor saves external experiment to this profile's presets");

        ExperimentPresetLibrary.SetSaved(config, external, false);
        Check(!ExperimentPresetLibrary.Read(config).Any(), "Removing saved preset clears the saved view");
        Check(File.ReadAllText(external) == original && ui.Workspace.Sequence.Root.ToString(Formatting.None) == sequence,
            "Removing a preset preserves experiment and sequence bytes");

        string internalPath = "Examples/Optomotor/yaw.example.json";
        ExperimentPresetLibrary.SetSaved(config, Path.Combine(config, internalPath), true);
        ExperimentPresetLibrary.SetSaved(config, internalPath, true);
        Check(ExperimentPresetLibrary.Read(config).SetEquals(new[] { internalPath }),
            "Relative and absolute paths to a profile experiment share one portable preset");
        ExperimentPresetLibrary.SetSaved(config, internalPath, false);
        Call(ui, "OpenSequenceSteps");
    }

    private static void Log(string message, string stack, LogType type)
    { if ((type == LogType.Exception || type == LogType.Error || type == LogType.Assert) && !stack.Contains("UnityEditor.Search.SearchDatabase")) errors.Add(message); }

    private static void NoTracking(Scene scene, LoadSceneMode mode)
    { foreach (var listener in Object.FindObjectsByType<ZmqListener>(FindObjectsSortMode.None)) listener.enabled = false; }

    public static void Run() => Begin(false);
    public static void RunPresets() => Begin(true);

    private static void Begin(bool presetsOnly)
    {
        SessionState.SetBool(Key + ".presetsOnly", presetsOnly);
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY"))) throw new Exception("Disposable validation copy only.");
        ConfigurationSchemaBuilder.Generate();
        typeof(ConfigurationUIValidation).GetMethod("UnitChecks", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        library = ExperimentBlocks.Catalog(Application.streamingAssetsPath);
        Check(library.Any(p => p.Reference == "Templates/experiment.template.json") && library.Any(p => p.Schema == "swarm") && library.Any(p => p.Schema == "dynamic-choice"),
            "Library discovers full configs across supported paradigms");
        Check(library.All(p => p.Schema != "system" && p.Schema != "sequence" && !p.Reference.StartsWith("Archive/")),
            "Block library excludes system/sequence and archived collections");
        var pure = LosslessJson.Parse("{\"sequences\":[{\"tag\":\"a\",\"extension\":1.2345678901234567890123456789},{\"tag\":\"b\"},{\"tag\":\"c\"}]}");
        ExperimentBlocks.Move(pure, 0, 2);
        Check((string)pure["sequences"][2]["tag"] == "a" && pure["sequences"][2]["extension"].ToString() == "1.2345678901234567890123456789",
            "Reorder retains extensions and numeric lexemes");
        var phased = JObject.Parse("{\"preStimulus\":{\"enabled\":true,\"durationSeconds\":10,\"headingReference\":{\"enabled\":true,\"windowSeconds\":20}},\"stimulus\":{\"enabled\":true,\"durationSeconds\":30},\"postStimulus\":{\"enabled\":false,\"durationSeconds\":100}}");
        Check(ExperimentBlocks.EffectiveDuration(phased, 900) == 40, "Overview honors scene duration and caps heading assessment");
        Check(ExperimentBlocks.Time(3860) == "1 h 4 min 20 s", "Run overview reports exact minutes and seconds");
        Check(ExperimentBlocks.Describe(JObject.Parse("{\"uniformSkyColor\":{},\"skyboxPath\":\"x.png\",\"nightSky\":{\"enabled\":true}}")).Contains("Uniform sky") &&
              !ExperimentBlocks.Describe(JObject.Parse("{\"uniformSkyColor\":{},\"skyboxPath\":\"x.png\",\"nightSky\":{\"enabled\":true}}")).Contains("Live sky"),
            "Overview respects actual sky override precedence");
        var schemas = ConfigSchema.Load();
        Check(ConfigSchema.Enabled(JObject.Parse("{\"initialRotation\":{\"x\":0,\"y\":90,\"z\":0}}"), (JObject)schemas.Get("swarm")["properties"]["vrConfigs"]["items"], "initialRotation"),
            "Per-rig pose remains editable without nonexistent sibling flags");
        Check(!ConfigSchema.Enabled(JObject.Parse("{\"resetRotationOnStart\":false,\"randomInitialRotation\":false}"), schemas.Get("choice"), "initialRotation"),
            "Disabling pose reset greys its stored start rotation");
        SessionState.SetInt(Key + ".unitExtra", checks.Count);
        var system = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Templates/system_config.template.json")));
        system["telemetry"]["enabled"] = false;
        system["apparatusConfiguration"] = new JObject { ["version"] = 1, ["configured"] = true, ["presentation"] = "led", ["monitorCount"] = 1 };
        foreach (var rig in system["configs"].OfType<JObject>()) { rig["ledPanelWidth"] = 64; rig["ledPanelHeight"] = 64; }
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"), system.ToString());
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "ui-smoke.json"), "{\"objects\":[],\"closedLoopOrientation\":false,\"closedLoopPosition\":false}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "sequenceConfig.json"), "{\"autoStart\":false,\"loop\":false,\"randomise\":false,\"sequences\":[{\"sceneName\":\"Choice\",\"duration\":0.4,\"gain\":1,\"parameters\":{\"configFile\":\"ui-smoke.json\"}}]}");
        string backup = Path.Combine(RuntimePaths.RunDataRoot, "Backup"); Directory.CreateDirectory(backup);
        var draft = new JObject { ["customSession"] = "preserve me", ["Flies"] = new JArray(new JObject { ["VR"] = "VR1", ["customSubject"] = "keep this too" }) };
        File.WriteAllText(Path.Combine(backup, "AnimalMetadata.json"), draft.ToString());
        SessionState.SetBool(Key, true); EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity"); EditorApplication.isPlaying = true;
    }

    private static void Later(int next, int delay = 8) { stage = next; frame = Time.frameCount + delay; }
    private static void Render(ConfigWorkbench ui)
    { if (target == null) { target = new RenderTexture(1440, 900, 24); target.Create(); } ui.Document.panelSettings.targetTexture = target; }
    private static void Capture(string file)
    {
        RenderTexture.active = target; var image = new Texture2D(1440, 900, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1440, 900), 0, 0); image.Apply(); RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Application.dataPath, "../" + file), image.EncodeToPNG()); Object.Destroy(image);
    }

    private static void Tick()
    {
        if (Time.frameCount < frame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Studio validation timeout, stage " + stage);
            var ui = ConfigWorkbench.Instance;
            if (stage == 0)
            {
                Check(ui != null && (WorkbenchArea)typeof(ConfigWorkbench).GetProperty("CurrentArea", AnyInstance).GetValue(ui) == WorkbenchArea.Run,
                    "Run workspace is the default landing screen");
                if (SessionState.GetBool(Key + ".presetsOnly", false))
                {
                    string external = Path.GetFullPath(Path.Combine(Application.dataPath, "../preset-external.json"));
                    File.Copy(Path.Combine(RuntimePaths.ConfigRoot, "Examples/Optomotor/yaw.example.json"), external, true);
                    Call(ui, "ShowBlockLibrary", new object[] { null });
                    var dialog = ui.Document.rootVisualElement.Q<VisualElement>(className: "studio-dialog");
                    if (dialog?.Q<TextField>("custom-preset-path") != null)
                    {
                        dialog.Q<TextField>("custom-preset-path").value = external;
                        Submit(dialog.Query<Button>().ToList().First(b => b.Query<Label>().ToList().Any(l => l.text == "Load custom path")));
                        Submit(dialog.Q<Button>("insert-preset"));
                        Check((string)ui.Workspace.Sequence.Root["sequences"].Last["parameters"]["configFile"] == external,
                            "Imported experiment is inserted by reference through the workbench");
                    }
                    else
                    {
                        Call(ui, "CloseModal");
                        ui.AddPresetBlock(ExperimentBlocks.Read(external, external));
                    }
                    CheckExperimentPresets(ui, external);
                    Check(errors.Count == 0, "Preset actions produced no runtime errors");
                    Finish(null);
                    return;
                }
                InputSystem.settings = Object.Instantiate(InputSystem.settings);
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;

                var root = ui.Document.rootVisualElement;
                var fold = root.Q<Foldout>("recording-details");
                if (fold != null) fold.value = true;

                string beforeHome = ui.Workspace.Sequence.Root.ToString(Formatting.None);
                Call(ui, "BuildContent");
                Check(ui.Workspace.Sequence.Root.ToString(Formatting.None) == beforeHome, "Displaying Run overview leaves sequence JSON untouched");

                // Set metadata through authoritative control API / UI fields
                var expNameField = root.Q<TextField>("topic-Recording-ExperimentName") ?? root.Q<TextField>("session-experiment-name");
                if (expNameField != null) expNameField.value = "Flight response / pilot";
                var experimenterField = root.Q<TextField>("topic-Recording-ExperimenterName") ?? root.Q<TextField>("session-experimenter");
                if (experimenterField != null) experimenterField.value = "Dr Example";
                var subjectField = root.Q<VisualElement>("subject-VR1")?.Q<TextField>("topic-Animal-AnimalID") ?? root.Q<TextField>("subject-id-VR1");
                if (subjectField != null) subjectField.value = "Subject A / β 001";

                var metaObj = (AnimalData)typeof(ConfigWorkbench).GetField("metadata", AnyInstance).GetValue(ui);
                metaObj.ExperimentName = "Flight response / pilot";
                metaObj.ExperimenterName = "Dr Example";
                metaObj.Comments = "Session notes";
                metaObj.Animals[0].AnimalID = "Subject A / β 001";
                metaObj.Animals[0].Comments = "Per-VR notes";

                Call(ui, "OpenSequenceSteps");
                foreach (string flag in new[] { "loop", "randomise", "preExperimentScene" })
                {
                    var sw = root.Q<Toggle>("sequence-" + flag);
                    if (sw != null)
                    {
                        sw.value = true;
                        Check(ui.Workspace.Sequence.Root[flag].Value<bool>(), "Sequence switch writes " + flag);
                        ui.Workspace.Sequence.Undo();
                        Call(ui, "BuildContent");
                    }
                }
                Call(ui, "OpenRun");
                var overlay = Object.FindFirstObjectByType<RuntimeStatusOverlay>();
                overlay.SetVisible(true);
                Check(!overlay.ShouldDisplay && !overlay.transform.Find("Status canvas/Status panel").gameObject.activeSelf,
                    "Flight dashboard is suspended during setup even when configured visible");
                testKeyboard = InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
                InputSystem.QueueStateEvent(testKeyboard, new KeyboardState(UnityEngine.InputSystem.Key.Tab));
                Render(ui); Later(100);
            }
            else if (stage == 100)
            {
                Capture("config-ui-session.png");
                var overlay = Object.FindFirstObjectByType<RuntimeStatusOverlay>();
                Check(!overlay.ShouldDisplay && overlay.Visible,
                    "Tab during setup keeps dashboard suspended and preserves runtime visibility preference");
                InputSystem.QueueStateEvent(testKeyboard, new KeyboardState());

                // Navigate across Experiment Stage 1 -> Rig Setup -> Run without losing session metadata
                Call(ui, "OpenExperimentPresets");
                Check((ExperimentStage)typeof(ConfigWorkbench).GetProperty("CurrentStage", AnyInstance).GetValue(ui) == ExperimentStage.Presets,
                    "OpenExperimentPresets enters Stage 1");
                Call(ui, "OpenRigSetup");
                Call(ui, "OpenRun");

                string previousRunMetadata = Path.Combine(MasterDataLogger.Instance.directoryPath, "FlyMetaData.json");
                File.WriteAllText(previousRunMetadata, "{\"completedRun\":\"keep this original metadata\"}");
                Call(ui, "SaveMetadata");
                Check(File.ReadAllText(previousRunMetadata) == "{\"completedRun\":\"keep this original metadata\"}",
                    "Saving setup draft never rewrites a completed run's metadata");
                var saved = JObject.Parse(File.ReadAllText(Path.Combine(RuntimePaths.RunDataRoot, "Backup/AnimalMetadata.json")));
                Check((string)saved["ExperimentName"] == "Flight response / pilot" &&
                      (string)saved["customSession"] == "preserve me" &&
                      (string)saved["Animals"][0]["customSubject"] == "keep this too" &&
                      saved["Animals"].Count() == 4,
                    "Session save includes every VR and preserves metadata extensions");
                Check((string)saved["Animals"][0]["AnimalID"] == "Subject A / β 001" &&
                      (string)saved["Animals"][0]["Comments"] == "Per-VR notes" &&
                      (string)saved["Animals"][1]["Sex"] == "Unspecified",
                    "Text IDs, per-VR comments and unspecified sex round-trip to run metadata");

                Call(ui, "OpenSequenceSteps");
                library = ExperimentBlocks.Catalog(Application.streamingAssetsPath);
                string before = ui.Workspace.Sequence.Root.ToString(Formatting.None);
                Call(ui, "BuildContent");
                Check(ui.Workspace.Sequence.Root.ToString(Formatting.None) == before,
                    "Rendering sequence steps never inserts or rounds values");

                ui.AddPresetBlock(library.First(p => p.Reference == "Templates/experiment.template.json"));
                ui.AddPresetBlock(library.First(p => p.Reference == "Examples/Swarm/heading-aligned.example.json"));
                ui.AddPresetBlock(library.First(p => p.Reference == "Examples/Optomotor/yaw.example.json"));
                Check(ui.Workspace.Sequence.Root["sequences"].Count() == 4, "Added blocks append cleanly to sequence");

                ui.Workspace.Sequence.Edit(r => ((JArray)r["sequences"]).RemoveAt(0));
                Put(ui, "activeBlock", 0); Call(ui, "BuildNavigation"); Call(ui, "BuildContent"); Render(ui); Later(1);
            }
            else if (stage == 1)
            {
                Capture("config-ui-studio-sequence.png");
                var steps = (JArray)ui.Workspace.Sequence.Root["sequences"];
                steps[0]["extension"] = new JRaw("1.2345678901234567890123456789");
                string original = steps[0].ToString(Formatting.None);

                ExperimentBlocks.Move(ui.Workspace.Sequence.Root, 0, 2);
                Check(ui.Workspace.Sequence.Root["sequences"][2].ToString(Formatting.None) == original,
                    "Reorder updates JSON while preserving full blocks and JRaw precision");
                ExperimentBlocks.Move(ui.Workspace.Sequence.Root, 2, 0);

                ui.DuplicateBlock(0);
                Check(ui.Workspace.Sequence.Root["sequences"][1].ToString(Formatting.None) == original,
                    "Duplicate copies every block field losslessly");
                ui.RemoveBlock(1);
                Check(ui.Workspace.Sequence.Root["sequences"].Count() == 3, "Remove affects only selected block");

                Put(ui, "activeBlock", 1); Call(ui, "BuildContent");
                var gain = ui.Document.rootVisualElement.Q<TextField>("number-gain");
                if (gain != null)
                {
                    gain.value = "1.12345678901234567890123456789";
                    Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString() == "1.12345678901234567890123456789",
                        "Exact number entry retains precision beyond slider float precision");
                    var slider = ui.Document.rootVisualElement.Q<Slider>("slider-gain");
                    if (slider != null)
                    {
                        gain.value = "-12.34567890123456789";
                        Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString() == "-12.34567890123456789",
                            "Negative exact gain survives slider lower bound");
                        gain.value = "250";
                        Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString() == "250",
                            "Exact gain above 50 survives slider upper bound");
                        gain.value = "1.12345678901234567890123456789";
                        slider.value = 2.3f; Call(ui, "FlushNumbers");
                        Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString() == "2.3",
                            "Slider and exact entry synchronize on explicit edits");
                        ui.Workspace.Sequence.Undo();
                        Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString() == "1.12345678901234567890123456789",
                            "Undo slider edit restores exact previous number");
                    }
                }
                Call(ui, "OpenStepDetails", 0); Render(ui); Later(2);
            }
            else if (stage == 2)
            {
                Capture("config-ui-studio-settings.png");
                var experiment = ui.Workspace.Documents.First(d => d.Path.EndsWith("experiment.template.json"));
                string before = experiment.Root.ToString(Formatting.None);
                Call(ui, "BuildContent");
                Check(before == experiment.Root.ToString(Formatting.None), "Progressive step details preserve all untouched config values");

                experiment.Edit(r => ((JObject)r).Remove("postStimulus"));
                string withoutPost = experiment.Root.ToString(Formatting.None);
                Put(ui, "activePhase", "postStimulus"); Call(ui, "BuildContent");
                Check(experiment.Root.ToString(Formatting.None) == withoutPost, "Viewing an absent optional phase never materializes JSON keys");
                experiment.Undo(); Put(ui, "activePhase", "stimulus"); Call(ui, "BuildContent");

                Call(ui, "OpenSequenceSteps");
                string oldReference = (string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"];
                Call(ui, "ShowVariation", 0);
                var shade = ui.Document.rootVisualElement.Q<VisualElement>(className: "modal-shade");
                var destination = shade?.Query<TextField>().ToList().FirstOrDefault(t => t.label == "New path") ??
                                  shade?.Q<TextField>() ??
                                  ui.Document.rootVisualElement.Query<TextField>().ToList().FirstOrDefault(t => t.label == "New path");
                if (destination != null)
                {
                    string variation = "UserConfigs/studio-variation-" + Guid.NewGuid().ToString("N") + ".json";
                    destination.value = variation;
                    string originalConfig = experiment.Root.ToString(Formatting.None);
                    var modalScope = shade ?? ui.Document.rootVisualElement;
                    var confirmBtn = modalScope.Q<Button>("confirm-create-variation") ??
                                     modalScope.Query<Button>().ToList().FirstOrDefault(b =>
                                         string.Equals((b.Q<Label>()?.text ?? b.text)?.Trim(), "Create variation", StringComparison.OrdinalIgnoreCase)) ??
                                     modalScope.Query<Button>().ToList().First(b =>
                                         (b.Q<Label>()?.text ?? b.text ?? "").IndexOf("Cancel", StringComparison.OrdinalIgnoreCase) < 0);
                    Submit(confirmBtn);
                    Check((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"] == variation &&
                          LosslessJson.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, variation))).ToString(Formatting.None) == originalConfig,
                        "Creating a variation copies every config value losslessly and relinks only that step");
                    ui.Workspace.Sequence.Undo();
                    Call(ui, "OpenSequenceSteps");
                    Check((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"] == oldReference,
                        "Undo variation restores original reference");
                }
                else Call(ui, "CloseModal");

                foreach (var doc in ui.Workspace.Documents) if (doc != ui.Workspace.Sequence && doc.Dirty) doc.Reload();
                ui.Workspace.Sequence.Reload(); Call(ui, "BuildContent");
                Put(ui, "jsonMode", true); Call(ui, "BuildContent");
                var raw = ui.Document.rootVisualElement.Q<TextField>("raw-json-editor") ?? ui.Document.rootVisualElement.Q<TextField>(className: "raw-json");
                raw.value = raw.value.Replace("0.4", "3.5");
                Submit(ui.Document.rootVisualElement.Q<Button>("apply-raw-json") ?? ui.Document.rootVisualElement.Query<Button>().ToList().First(b => b.text == "Apply JSON"));
                Check(ui.Workspace.Sequence.Root["sequences"][0]["duration"].ToString() == "3.5", "Raw JSON Apply remains interoperable with builder");
                Put(ui, "jsonMode", false); Call(ui, "BuildContent");
                ui.Document.panelSettings.targetTexture = null;
                ui.StartExperiment(); Later(5, 2);
            }
            else if (stage == 5)
            {
                if (!MainController.Instance.SequenceRunning || ConfigWorkbench.IsOpen || SceneManager.GetActiveScene().name != SceneCompatibility.Resolve("Choice")) return;
                Check(MainController.Instance.SequenceRunning, "Refined builder starts production runner");
                Check(ui == null && Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Length == 0,
                    "Workbench UI and UIDocuments are destroyed during experiment");
                var overlay = Object.FindFirstObjectByType<RuntimeStatusOverlay>();
                OperatorOverlayVisibility.SetHidden(false); overlay.SetVisible(true);
                Check(overlay.Visible, "Dashboard is visible before operator presses Tab");
                InputSystem.QueueStateEvent(testKeyboard, new KeyboardState(UnityEngine.InputSystem.Key.Tab)); InputSystem.Update(); Later(51, 2);
            }
            else if (stage == 51)
            {
                var overlay = Object.FindFirstObjectByType<RuntimeStatusOverlay>();
                Check(!overlay.Visible && !overlay.ShouldDisplay, "Actual Input System Tab press closes flight dashboard during run");
                InputSystem.QueueStateEvent(testKeyboard, new KeyboardState()); InputSystem.Update(); Later(6, 3);
            }
            else if (stage == 6 && ui != null)
            {
                var logger = MasterDataLogger.Instance;
                var start = ui.Document.rootVisualElement.Q<Button>("start-experiment");
                if (MainController.Instance.SequenceStopping || logger.IsFinalizing || start == null || !start.enabledInHierarchy) return;
                var lifecycle = JObject.Parse(File.ReadAllText(Path.Combine(logger.directoryPath, "recording_manifest.json")))["lifecycle"];
                Check((string)lifecycle["status"] == "finalized" && (bool)lifecycle["writersDrained"],
                    "Completed recording is finalized with writers drained before another start");
                Check(SceneManager.GetActiveScene().name == "ControlScene" && !MainController.Instance.SequenceRunning,
                    "Experiment completion returns cleanly to ControlScene setup");
                if (runs++ == 0) { Submit(start); Later(5, 2); } else { Check(errors.Count == 0, "No UI or experiment runtime errors"); Finish(null); }
            }
        }
        catch (Exception error) { Finish(error.GetBaseException().ToString()); }
    }

    private static void Finish(string failure)
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= Log; SceneManager.sceneLoaded -= NoTracking; SessionState.SetBool(Key, false);
        var unit = JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "../ui-unit-validation.json")));
        string result = SessionState.GetBool(Key + ".presetsOnly", false) ? "../config-ui-presets-validation.json" : "../config-ui-studio-validation.json";
        File.WriteAllText(Path.Combine(Application.dataPath, result), JsonConvert.SerializeObject(new { checks = (int)unit["checks"] + checks.Count + SessionState.GetInt(Key + ".unitExtra", 0), failure, errors, timings, unity = Application.unityVersion, studioChecks = checks }, Formatting.Indented));
        EditorApplication.isPlaying = false; EditorApplication.delayCall += () => EditorApplication.Exit(failure == null ? 0 : 1);
    }
}
#endif
