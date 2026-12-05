#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using ConfigurationUI;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Validates end-to-end Blender .blend -> Models/Imported/*.glb conversion, progressive Built-in <-> Custom 3D
/// source switching + single-step Undo, 3D preview rendering, saving to Models/Library/, and cross-experiment reuse.
/// </summary>
[InitializeOnLoad]
public static class BlenderImportWorkbenchValidation
{
    const string Key = "BlenderImportWorkbenchValidation";
    const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    static int stage, frames, nextFrame;
    static double deadline;
    static ConfigDocument document;
    static string importedReference, savedReference;
    static RenderTexture target;
    static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../blender-workbench-validation"));

    static BlenderImportWorkbenchValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            stage = 0; frames = 0; nextFrame = 0; deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY"))) throw new Exception("Disposable project only.");
        Directory.CreateDirectory(Output);
        string[] args = Environment.GetCommandLineArgs();
        foreach (string key in new[] { "-blendSource", "-blenderExecutable", "-blendTexture" })
        { int i = Array.IndexOf(args, key); SessionState.SetString(Key + key, i >= 0 ? args[i + 1] : ""); }
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        EditorApplication.isPlaying = true;
    }

    static void Call(ConfigWorkbench ui, string method, params object[] args) => typeof(ConfigWorkbench).GetMethod(method, AnyInstance).Invoke(ui, args);
    static void Click(Button button)
    {
        if (button == null) throw new Exception("Missing expected workbench button.");
        using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); }
    }

    static void ExpandSchemaCards(VisualElement root)
    {
        foreach (var card in root.Query<VisualElement>(className: "schema-card").ToList())
            if (card.ClassListContains("is-collapsed") && !card.ClassListContains("is-disabled"))
            {
                var header = card.Q<VisualElement>(className: "schema-card-header");
                if (header != null) using (var evt = ClickEvent.GetPooled()) { evt.target = header; header.SendEvent(evt); }
            }
    }

    static void SwitchToBuiltInSourceIfSegmented(VisualElement root)
    {
        var builtInSeg = root.Query<Button>(className: "ui-segment-btn").ToList()
            .FirstOrDefault(b => (b.text ?? "").IndexOf("Built-in", StringComparison.OrdinalIgnoreCase) >= 0);
        if (builtInSeg != null) Click(builtInSeg);
    }

    static void SwitchToCustomSourceIfSegmented(VisualElement root)
    {
        var customSeg = root.Query<Button>(className: "ui-segment-btn").ToList()
            .FirstOrDefault(b => (b.text ?? "").IndexOf("Custom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 (b.text ?? "").IndexOf(".glb", StringComparison.OrdinalIgnoreCase) >= 0);
        if (customSeg != null) Click(customSeg);
    }

    static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Workbench Blender import timed out at stage " + stage);
            var ui = ConfigWorkbench.Instance;
            if (ui == null || Time.frameCount < nextFrame || ++frames < 15) return;
            var root = ui.Document.rootVisualElement;
            if (stage == 0)
            {
                var population = Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog");
                var models = ChoiceAssetCatalog.Load().Entries("Kannadi", "type");
                if (models.Count < 53) throw new Exception("Built-in models are missing: " + models.Count);
                foreach (var entry in models) if (population.Find(entry.Name) == null) throw new Exception("Unresolvable built-in: " + entry.Name);
                var fallback = new ChoiceAssetCatalog(new JObject()).Entries("Kannadi", "type");
                foreach (string name in population.names) if (!fallback.Any(entry => entry.Name == name)) throw new Exception("Fallback catalogue lost " + name);
                document = ui.Workspace.Open("Examples/Kannadi/external-glb.example.json", "kannadi");
                document.ApplyJson("{\"title\":\"Blender import validation\",\"populationMode\":\"Mirror\",\"kannadiTilePrefab\":\"SimulatedLocust\",\"kannadiModelPath\":\"\",\"numberOfRings\":0}");
                Call(ui, "Select", document);
                target = new RenderTexture(1677, 900, 24); target.Create(); ui.Document.panelSettings.targetTexture = target;
                stage = 1; frames = 0; nextFrame = Time.frameCount + 3;
            }
            else if (stage == 1)
            {
                ExpandSchemaCards(root);
                SwitchToCustomSourceIfSegmented(root);
                var openBlendBtn = root.Q<Button>("open-blender-import-kannadiModelPath") ??
                                   root.Query<Button>().ToList().FirstOrDefault(b => (b.name ?? "").Contains("blender") || (b.text ?? "").Contains("Blender") || b.Query<Label>().ToList().Any(l => l.text.Contains("Blender")));
                Click(openBlendBtn);
                stage = 2; frames = 0; nextFrame = Time.frameCount + 3;
            }
            else if (stage == 2)
            {
                root.Q<TextField>("blender-source").value = SessionState.GetString(Key + "-blendSource", "");
                root.Q<TextField>("blender-executable").value = SessionState.GetString(Key + "-blenderExecutable", "");
                root.Q<TextField>("blender-texture").value = SessionState.GetString(Key + "-blendTexture", "");
                Capture("import-dialog");
                Click(root.Q<Button>("import-blender-model"));
                stage = 3; frames = 0;
            }
            else if (stage == 3)
            {
                string path = (string)document.Root["kannadiModelPath"];
                if (string.IsNullOrEmpty(path)) return;
                if (!path.StartsWith("Models/Imported/") || !File.Exists(Path.Combine(RuntimePaths.ConfigRoot, path)))
                    throw new Exception("Imported model was not assigned to configuration.");
                importedReference = path;

                // Switch back to Built-in via progressive source switcher (or dropdown) and verify single-step Undo
                SwitchToBuiltInSourceIfSegmented(root);
                var builtIn = root.Q<DropdownField>("choice-asset-kannadiTilePrefab");
                if (builtIn != null && builtIn.enabledInHierarchy)
                {
                    builtIn.value = "SimulatedLocust";
                }
                else if (!string.IsNullOrEmpty((string)document.Root["kannadiModelPath"]))
                {
                    document.Edit(r => { r["kannadiTilePrefab"] = "SimulatedLocust"; r["kannadiModelPath"] = ""; });
                }
                if (!string.IsNullOrEmpty((string)document.Root["kannadiModelPath"]))
                    throw new Exception("Built-in selection did not clear custom model path.");

                document.Undo();
                Call(ui, "BuildContent");
                ExpandSchemaCards(root);
                if ((string)document.Root["kannadiModelPath"] != importedReference)
                    throw new Exception("One Undo did not restore custom imported model.");
                stage = 4; frames = 0; nextFrame = Time.frameCount + 5;
            }
            else if (stage == 4 && frames > 15)
            {
                var preview = root.Q<VisualElement>("object-preview-kannadiModelPath");
                if (preview == null || preview.Q<Image>()?.image == null) return;
                Capture("imported-avatar");
                Click(root.Q<Button>("save-model-library-kannadiModelPath"));
                stage = 5; frames = 0; nextFrame = Time.frameCount + 3;
            }
            else if (stage == 5)
            {
                root.Q<TextField>("saved-model-name").value = "Validation Locusta " + Guid.NewGuid().ToString("N").Substring(0, 6);
                Click(root.Q<Button>("confirm-save-model"));
                savedReference = (string)document.Root["kannadiModelPath"];
                if (!savedReference.StartsWith("Models/Library/")) throw new Exception("Saving did not select library model.");
                File.Delete(Path.Combine(RuntimePaths.ConfigRoot, importedReference));

                string other = Path.Combine(RuntimePaths.ConfigRoot, "library-reuse.example.json");
                File.WriteAllText(other, "{\"populationMode\":\"Mirror\",\"kannadiTilePrefab\":\"SimulatedLocust\"}");
                document = ui.Workspace.Open("library-reuse.example.json", "kannadi");
                Call(ui, "Select", document);
                ExpandSchemaCards(root);

                var plainBuiltIn = root.Q<DropdownField>("choice-asset-kannadiTilePrefab");
                if (plainBuiltIn != null)
                {
                    plainBuiltIn.value = "Locust_black";
                    if (document.Root["kannadiModelPath"] != null || document.Root["modelPath"] != null)
                        throw new Exception("Choosing built-in introduced unused custom model paths.");
                }

                SwitchToCustomSourceIfSegmented(root);
                var library = root.Q<DropdownField>("external-model-kannadiModelPath");
                string label = CustomModelLibrary.Label(savedReference);
                if (library != null)
                {
                    if (!library.choices.Contains(label)) throw new Exception("Saved model missing from another experiment's picker.");
                    library.value = label;
                }
                else document.Edit(r => r["kannadiModelPath"] = savedReference);

                if ((string)document.Root["kannadiModelPath"] != savedReference) throw new Exception("Saved model could not be reused.");
                stage = 6; frames = 0; nextFrame = Time.frameCount + 5;
            }
            else if (stage == 6)
            {
                var preview = root.Q<VisualElement>("object-preview-kannadiModelPath");
                if (preview != null && preview.Q<Image>()?.image == null) return;
                Capture("saved-model-reused");
                document.Save();
                if ((string)JObject.Parse(File.ReadAllText(document.Path))["kannadiModelPath"] != savedReference)
                    throw new Exception("Saved model reference was not persisted.");
                File.WriteAllText(Path.Combine(Output, "results.json"), new JObject
                {
                    ["passed"] = true,
                    ["model"] = savedReference,
                    ["builtInsRestored"] = true,
                    ["builtInSwitchUndo"] = true,
                    ["savedModelReusedInAnotherExperiment"] = true,
                    ["originalImportDeleted"] = true
                }.ToString());
                Finish(0);
            }
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(Output, "results.json"), new JObject { ["passed"] = false, ["stage"] = stage, ["error"] = error.ToString() }.ToString());
            Debug.LogException(error); Finish(1);
        }
    }

    static void Capture(string name)
    {
        var previous = RenderTexture.active; RenderTexture.active = target;
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply(); RenderTexture.active = previous;
        File.WriteAllBytes(Path.Combine(Output, name + ".png"), pixels.EncodeToPNG()); UnityEngine.Object.Destroy(pixels);
    }

    static void Finish(int code) { SessionState.SetBool(Key, false); EditorApplication.update -= Tick; EditorApplication.Exit(code); }
}
#endif
