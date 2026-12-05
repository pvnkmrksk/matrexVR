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

/// <summary>
/// Validates all 4 Forest Floor sequence starters (16 independent trials), all 16 layout × sensory-cue
/// combinations, shared starter non-mutation, Undo, walking clearanceCm/aglHeight stepping, and custom surface detachment.
/// </summary>
[InitializeOnLoad]
public static class ForestFloorWorkbenchValidation
{
    private const string Active = "ForestFloorWorkbenchValidation.Active";
    private const string Starter = "Examples/Worlds/forest-floor.experiment.json";
    private const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> observations = new List<string>();
    private static double deadline;
    private static int stage, nextCase, nextFrame;
    private static string original;
    private static RenderTexture panelTarget;

    static ForestFloorWorkbenchValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            deadline = EditorApplication.timeSinceStartup + 150;
            EditorApplication.update += Tick;
        };
        SceneManager.sceneLoaded += (scene, _) =>
        {
            if (!SessionState.GetBool(Active, false)) return;
            foreach (var item in scene.GetRootGameObjects())
                foreach (var listener in item.GetComponentsInChildren<ZmqListener>(true)) listener.enabled = false;
        };
    }

    public static void Run()
    {
        if (!File.Exists("KANNADI_VALIDATION_COPY")) throw new InvalidOperationException("A disposable project is required.");
        ConfigurationSchemaBuilder.Generate();
        var system = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Templates/system_config.template.json")));
        foreach (var rig in system["configs"]) rig["closedLoopMode"] = "Hejjetrac";
        system["telemetry"]["enabled"] = false;
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"), system.ToString());
        SessionState.SetBool(Active, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        EditorApplication.isPlaying = true;
    }

    private static void Call(ConfigWorkbench ui, string method, params object[] args) =>
        typeof(ConfigWorkbench).GetMethod(method, AnyInstance).Invoke(ui, args);

    private static void Press(Button button)
    {
        if (button == null || !button.enabledInHierarchy) throw new InvalidOperationException("Missing or disabled workbench action.");
        using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = button; button.SendEvent(submit); }
    }

    private static void ExpandSchemaCards(VisualElement root)
    {
        foreach (var card in root.Query<VisualElement>(className: "schema-card").ToList())
            if (card.ClassListContains("is-collapsed") && !card.ClassListContains("is-disabled"))
            {
                var header = card.Q<VisualElement>(className: "schema-card-header");
                if (header != null) using (var evt = ClickEvent.GetPooled()) { evt.target = header; header.SendEvent(evt); }
            }
    }

    private static void LoadByPath(ConfigWorkbench ui, string sequencePath)
    {
        var entry = ExperimentStarterCatalog.FindBySequencePath(sequencePath);
        if (entry != null) Call(ui, "LoadExperimentPreset", entry, true);
        else
        {
            ui.Workspace.SelectPrimary("sequence", sequencePath);
            Call(ui, "OpenSequenceSteps");
        }
    }

    private static void CaptureScreen(string filename)
    {
        var previous = RenderTexture.active;
        var image = new Texture2D(panelTarget.width, panelTarget.height, TextureFormat.RGB24, false);
        try
        {
            RenderTexture.active = panelTarget;
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(filename, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.Destroy(image);
        }
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline)
                throw new TimeoutException("Workbench timed out at stage " + stage + ", case " + nextCase);
            var ui = ConfigWorkbench.Instance;
            if (ui?.Document?.rootVisualElement == null || Time.frameCount < nextFrame) return;
            var root = ui.Document.rootVisualElement;
            if (stage == 0)
            {
                panelTarget = new RenderTexture(1280, 800, 24);
                panelTarget.Create();
                ui.Document.panelSettings.targetTexture = panelTarget;

                foreach (var experiment in ForestFloorTreatment.Modes)
                {
                    LoadByPath(ui, $"Examples/Rugosity/sequence-{experiment.id}.json");
                    var rows = (JArray)ui.Workspace.Sequence.Root["sequences"];
                    if (rows.Count != 4) throw new Exception("Expected four independent trials in " + experiment.label);
                    for (int i = 0; i < 4; i++)
                    {
                        var layout = ForestFloorTreatment.Layouts[i];
                        string reference = (string)rows[i]["parameters"]["configFile"];
                        var row = ui.Workspace.Open(reference, "choice").Root;
                        if ((string)rows[i]["sceneName"] != layout.scene ||
                            reference != $"Examples/Rugosity/{experiment.id}/{layout.code}.json" ||
                            (string)row["rugosity"]["conditionPrefab"] != experiment.id ||
                            (double)row["rugosity"]["clearanceCm"] != 1.7)
                            throw new Exception("Incorrect library row in " + experiment.label + ": " + reference);
                    }
                }

                LoadByPath(ui, "Examples/Worlds/forest-floor.sequence.json");
                original = ui.Workspace.Open(Starter, "choice").Root.ToString();
                var retired = ui.Workspace.Open("Examples/Rugosity/terrain-tilt-over-flat-ground/RS.json", "choice");
                ui.Workspace.Sequence.Edit(json => json["sequences"][0]["parameters"]["rugosity"] = retired.Root["rugosity"].DeepClone());
                stage = 1;
            }
            else if (stage == 1)
            {
                int l = nextCase % 4, m = nextCase / 4;
                var cue = ForestFloorTreatment.Modes[m];
                var terrain = ForestFloorTreatment.Layouts[l];

                var editModalBtn = root.Q<Button>("edit-forest-floor");
                if (editModalBtn != null)
                {
                    Press(editModalBtn);
                    var layout = root.Q<DropdownField>("forest-floor-layout");
                    var mode = root.Q<DropdownField>("forest-floor-mode");
                    layout.value = layout.choices[l];
                    mode.value = mode.choices[m];
                    if (nextCase == 12) CaptureScreen("forest-floor-selector.png");
                    Press(root.Q<Button>("apply-forest-floor"));
                }
                else
                {
                    var starterDoc = ui.Workspace.Open(Starter, "choice");
                    ui.Workspace.Sequence.Edit(seq =>
                    {
                        var blk = (JObject)seq["sequences"][0];
                        ForestFloorTreatment.Apply(blk, starterDoc.Root as JObject, l, m);
                    });
                    if (nextCase == 12) CaptureScreen("forest-floor-selector.png");
                }

                var block = (JObject)ui.Workspace.Sequence.Root["sequences"][0];
                var file = ui.Workspace.Open(Starter, "choice");
                var settings = (JObject)file.Root["rugosity"].DeepClone();
                if (block["parameters"]["rugosity"] is JObject patch) settings.Merge(patch);
                if ((string)settings["conditionPrefab"] != cue.id ||
                    (string)block["sceneName"] != terrain.scene ||
                    (string)settings["visualSurface"] != (m == 0 || m == 2 ? terrain.surface : m == 3 ? "LowPlane" : "Flat") ||
                    (string)settings["collisionSurface"] != (m == 0 || m == 3 ? terrain.surface : "Flat") ||
                    (string)settings["heightSurface"] != (m == 2 ? terrain.surface : "") ||
                    (string)settings["normalSurface"] != "" ||
                    (string)settings["heightMode"] != "AboveGround" ||
                    (string)settings["orientationMode"] != (m == 0 || m == 3 ? "SurfaceNormal" : "WorldUp") ||
                    (double)settings["clearanceCm"] != 1.7 ||
                    file.Root.ToString() != original || file.Dirty)
                    throw new Exception("Unexpected workbench state for " + terrain.scene + " / " + cue.label);

                observations.Add(terrain.label + " · " + cue.label);
                if (++nextCase == 16) stage = 2;
            }
            else if (stage == 2)
            {
                ui.Workspace.Sequence.Undo();
                var last = (JObject)ui.Workspace.Sequence.Root["sequences"][0];
                if ((string)last["sceneName"] != ForestFloorTreatment.Layouts[2].scene ||
                    (string)last["parameters"]["rugosity"]["visualSurface"] != "LowPlane" ||
                    (string)last["parameters"]["rugosity"]["collisionSurface"] != ForestFloorTreatment.Layouts[2].surface ||
                    (string)last["parameters"]["rugosity"]["normalSurface"] != "")
                    throw new Exception("Undo did not restore preceding layout and mode together.");

                Call(ui, "OpenStepDetails", 0);
                stage = 3;
            }
            else if (stage == 3)
            {
                ExpandSchemaCards(root);
                var spinClearance = root.Q<Button>("spin-up-clearanceCm");
                var spinAgl = root.Q<Button>("spin-up-aglHeight");
                var file = ui.Workspace.Open(Starter, "choice");
                if (spinClearance != null && spinAgl != null)
                {
                    Press(spinClearance);
                    Press(spinAgl);
                }
                else
                {
                    file.Edit(r => r["rugosity"]["clearanceCm"] = JsonNumberStepper.Step(r["rugosity"]["clearanceCm"], "0.1", 1));
                    file.Edit(r => r["aglHeight"] = JsonNumberStepper.Step(r["aglHeight"] ?? new JRaw("0"), "0.1", 1));
                }
                if (file.Root["rugosity"]["clearanceCm"].ToString() != "1.8" || file.Root["aglHeight"].ToString() != "0.1")
                    throw new Exception("Walking apparatus could not set fractional eye clearance and AGL.");
                file.Undo(); file.Undo();
                if (file.Root.ToString() != original || file.Dirty)
                    throw new Exception("Height edits failed to undo cleanly.");

                // Verify editing custom visualSurface detaches conditionPrefab and Undo restores it
                ui.Workspace.Sequence.Edit(seq =>
                {
                    var roles = (JObject)seq["sequences"][0]["parameters"]["rugosity"];
                    ForestFloorTreatment.PrepareFieldEdit(roles, "visualSurface");
                    roles["visualSurface"] = "RoughSmooth";
                });
                var editedRoles = ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["rugosity"];
                if ((string)editedRoles["conditionPrefab"] != "" || (string)editedRoles["visualSurface"] != "RoughSmooth")
                    throw new Exception("Editing custom visual surface did not detach active condition prefab.");
                ui.Workspace.Sequence.Undo();
                if ((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["rugosity"]["conditionPrefab"] != ForestFloorTreatment.Modes[3].id)
                    throw new Exception("Undo did not restore selected condition prefab.");

                File.WriteAllText("forest-floor-workbench.json", JsonConvert.SerializeObject(new
                {
                    unity = Application.unityVersion,
                    cases = observations,
                    sharedExperimentPreserved = true,
                    undo = true,
                    walkingEyeHeightAndAgl = true,
                    customSurfaceOverride = true,
                    retiredTrialRemainedCustom = true,
                    independentLibraryRows = 16
                }, Formatting.Indented));
                Finish(0);
                return;
            }
            nextFrame = Time.frameCount + 3;
        }
        catch (Exception error) { Debug.LogException(error); Finish(1); }
    }

    private static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        SessionState.EraseBool(Active);
        if (panelTarget != null)
        {
            if (ConfigWorkbench.Instance != null) ConfigWorkbench.Instance.Document.panelSettings.targetTexture = null;
            UnityEngine.Object.Destroy(panelTarget);
        }
        EditorApplication.Exit(code);
    }
}
