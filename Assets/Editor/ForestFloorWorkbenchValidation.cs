using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ConfigurationUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

[InitializeOnLoad]
public static class ForestFloorWorkbenchValidation
{
    private const string Active = "ForestFloorWorkbenchValidation.Active";
    private const string Starter = "Examples/Worlds/forest-floor.experiment.json";
    private static readonly List<string> observations = new List<string>();
    private static double deadline;
    private static int stage, nextCase, nextFrame;
    private static string original;
    private static RenderTexture panelTarget;
    private static bool capturedSelector;

    static ForestFloorWorkbenchValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            deadline = EditorApplication.timeSinceStartup + 150;
            EditorApplication.update += Tick;
        };
        SceneManager.sceneLoaded += (scene, _) => {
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

    private static void Press(Button button)
    {
        if (button == null || !button.enabledInHierarchy) throw new InvalidOperationException("Missing or disabled workbench action.");
        using (var submit = NavigationSubmitEvent.GetPooled()) { submit.target = button; button.SendEvent(submit); }
    }

    private static void Load(VisualElement root, string title)
    {
        Press(root.Q<Button>("back-to-session"));
        Press(root.Q<Button>("session-load-sequence"));
        var picker = root.Q<DropdownField>("sequence-starter-choice");
        picker.value = picker.choices.Single(choice => choice == title);
        Press(root.Q<Button>("sequence-starter-load"));
    }

    private static void CaptureSelector()
    {
        var previous=RenderTexture.active;
        var image=new Texture2D(panelTarget.width,panelTarget.height,TextureFormat.RGB24,false);
        try
        {
            RenderTexture.active=panelTarget;
            image.ReadPixels(new Rect(0,0,image.width,image.height),0,0);
            image.Apply();
            File.WriteAllBytes("forest-floor-selector.png",image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active=previous;
            UnityEngine.Object.Destroy(image);
        }
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Workbench timed out at stage "+stage+", case "+nextCase);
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
                    Load(root,"Forest floor · "+experiment.label);
                    var rows=(JArray)ui.Workspace.Sequence.Root["sequences"];
                    if(rows.Count!=4)throw new Exception("Expected four independent trials in "+experiment.label);
                    for(int i=0;i<4;i++)
                    {
                        var layout=ForestFloorTreatment.Layouts[i];
                        string reference=(string)rows[i]["parameters"]["configFile"];
                        var row=ui.Workspace.Open(reference,"choice").Root;
                        if((string)rows[i]["sceneName"]!=layout.scene ||
                            reference!=$"Examples/Rugosity/{experiment.id}/{layout.code}.json" ||
                            (string)row["rugosity"]["conditionPrefab"]!=experiment.id || (double)row["rugosity"]["clearanceCm"]!=1.7)
                            throw new Exception("Incorrect library row in "+experiment.label+": "+reference);
                    }
                }
                Load(root,"World examples · Forest floor");
                original = ui.Workspace.Open(Starter, "choice").Root.ToString();
                // Simulate opening an older visual-only row, whose eye height stayed flat.
                ui.Workspace.Sequence.Edit(json => json["sequences"][0]["parameters"]["rugosity"] = new JObject {
                    ["conditionPrefab"] = "", ["visualSurface"] = "RoughSmooth", ["collisionSurface"] = "Flat"
                });
                stage++;
            }
            else if (stage == 5)
            {
                CaptureSelector();
                var shade=root.Q<VisualElement>(className:"modal-shade");
                Press(shade.Query<Button>().ToList().Single(button=>button.text=="Close"));
                capturedSelector=true;
                stage=1;
            }
            else if (stage == 1)
            {
                var button = root.Q<Button>("edit-forest-floor");
                if (button == null) return; // Wait for the virtualized block card to mount.
                Press(button);
                var layout = root.Q<DropdownField>("forest-floor-layout");
                var mode = root.Q<DropdownField>("forest-floor-mode");
                int l = nextCase % 4, m = nextCase / 4;
                if (layout.choices.Count != 4 || !mode.choices.SequenceEqual(new[] {"Terrain-following walk","Flat level walk","Level gaze over terrain","Terrain tilt over flat ground"}))
                    throw new Exception("Expected four layouts and four named experiments.");
                if (nextCase == 0 && (root.Q<Button>("apply-forest-floor").enabledInHierarchy ||
                    !root.Q<Label>("forest-floor-condition-description").text.Contains("custom")))
                    throw new Exception("Custom settings must survive until a numbered condition is selected.");
                layout.value = layout.choices[l];
                mode.value = mode.choices[m];
                if (root.Q<Label>("forest-floor-condition-description").text != ForestFloorTreatment.Modes[m].description)
                    throw new Exception("Missing condition description.");
                if(nextCase==0 && !capturedSelector)
                {
                    stage=5;nextFrame=Time.frameCount+8;
                    return;
                }
                Press(root.Q<Button>("apply-forest-floor"));
                var block = (JObject)ui.Workspace.Sequence.Root["sequences"][0];
                var cue = ForestFloorTreatment.Modes[m];
                var terrain = ForestFloorTreatment.Layouts[l];
                var file = ui.Workspace.Open(Starter, "choice");
                var settings = (JObject)file.Root["rugosity"].DeepClone();
                if (block["parameters"]["rugosity"] is JObject patch) settings.Merge(patch);
                if ((string)settings["conditionPrefab"] != cue.id || (string)block["sceneName"] != terrain.scene || (string)settings["visualSurface"] != (m == 0 || m == 2 ? terrain.surface : "Flat") ||
                    (string)settings["collisionSurface"] != (m == 0 ? terrain.surface : "Flat") ||
                    (string)settings["heightSurface"] != (m == 2 ? terrain.surface : "") ||
                    (string)settings["normalSurface"] != (m == 3 ? terrain.surface : "") || (string)settings["heightMode"] != "AboveGround" ||
                    (string)settings["orientationMode"] != (m == 0 || m == 3 ? "SurfaceNormal" : "WorldUp") ||
                    (double)settings["clearanceCm"] != 1.7 || file.Root.ToString() != original || file.Dirty)
                    throw new Exception("Unexpected workbench state for "+terrain.scene+" / "+cue.label);
                observations.Add(terrain.label+" · "+cue.label);
                if (++nextCase == 16) stage++;
            }
            else if (stage == 2)
            {
                ui.Workspace.Sequence.Undo();
                var last = (JObject)ui.Workspace.Sequence.Root["sequences"][0];
                if ((string)last["sceneName"] != ForestFloorTreatment.Layouts[2].scene ||
                    (string)last["parameters"]["rugosity"]["visualSurface"] != "Flat" ||
                    (string)last["parameters"]["rugosity"]["collisionSurface"] != "Flat" ||
                    (string)last["parameters"]["rugosity"]["normalSurface"] != ForestFloorTreatment.Layouts[2].surface)
                    throw new Exception("Undo did not restore the preceding layout and mode together.");
                Press(root.Query<Button>().ToList().First(b => b.tooltip == "Edit config"));
                Press(root.Query<Button>().ToList().First(b => b.tooltip == "Motion"));
                stage++;
            }
            else if(stage == 3)
            {
                Press(root.Q<Button>("spin-up-clearanceCm"));
                Press(root.Q<Button>("spin-up-aglHeight"));
                var file = ui.Workspace.Open(Starter, "choice");
                if (file.Root["rugosity"]["clearanceCm"].ToString() != "1.8" || file.Root["aglHeight"].ToString() != "0.1")
                    throw new Exception("Walking apparatus could not set fractional eye clearance and AGL from Motion.");
                file.Undo(); file.Undo();
                if (file.Root.ToString() != original || file.Dirty) throw new Exception("Height edits failed to undo cleanly.");
                Press(root.Q<Button>("edit-sequence-terrain-overrides"));
                stage++;
            }
            else
            {
                var field=root.Query<VisualElement>(className:"field-row").ToList()
                    .FirstOrDefault(row=>row.Query<Label>().ToList().Any(label=>label.text=="visualSurface"))?.Q<TextField>();
                if(field==null)return;
                field.value="RoughSmooth";
                var roles=ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["rugosity"];
                if((string)roles["conditionPrefab"]!="" || (string)roles["visualSurface"]!="RoughSmooth")
                    throw new Exception("Editing a custom visual surface did not detach the active condition prefab.");
                ui.Workspace.Sequence.Undo();
                if((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["rugosity"]["conditionPrefab"]!=ForestFloorTreatment.Modes[3].id)
                    throw new Exception("Undo did not restore the selected prefab.");
                File.WriteAllText("forest-floor-workbench.json", JsonConvert.SerializeObject(new {
                    unity = Application.unityVersion, cases = observations, sharedExperimentPreserved = true, undo = true, walkingEyeHeightAndAgl = true, customSurfaceOverride = true, independentLibraryRows = 16
                }, Formatting.Indented));
                Finish(0);
                return;
            }
            nextFrame = Time.frameCount + 2;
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
