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

[InitializeOnLoad]
public static class BlenderImportWorkbenchValidation
{
    const string Key = "BlenderImportWorkbenchValidation";
    const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
    static int stage, frames, nextFrame;
    static double deadline;
    static ConfigDocument document;
    static string importedReference, savedReference;
    static RenderTexture target;
    static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../blender-workbench-validation"));
    static BlenderImportWorkbenchValidation()
    {
        EditorApplication.playModeStateChanged += state => {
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
        foreach (string key in new[]{"-blendSource", "-blenderExecutable", "-blendTexture"})
        { int i = Array.IndexOf(args, key); SessionState.SetString(Key + key, i >= 0 ? args[i + 1] : ""); }
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        EditorApplication.isPlaying = true;
    }
    static void Call(ConfigWorkbench ui, string method, params object[] args) => typeof(ConfigWorkbench).GetMethod(method, Hidden).Invoke(ui, args);
    static void Click(Button button)
    {
        if (button == null) throw new Exception("Missing import button.");
        using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = button; button.SendEvent(evt); }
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
                var population=Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog");
                var models=ChoiceAssetCatalog.Load().Entries("Kannadi","type");
                if(models.Count<53)throw new Exception("Built-in models are missing: "+models.Count);
                foreach(var entry in models)if(population.Find(entry.Name)==null)throw new Exception("Unresolvable built-in: "+entry.Name);
                var fallback=new ChoiceAssetCatalog(new JObject()).Entries("Kannadi","type");
                foreach(string name in population.names)if(!fallback.Any(entry=>entry.Name==name))throw new Exception("Fallback catalogue lost "+name);
                document = ui.Workspace.Open("Examples/Kannadi/external-glb.example.json", "kannadi");
                document.ApplyJson("{\"title\":\"Blender import validation\",\"populationMode\":\"Mirror\",\"kannadiTilePrefab\":\"SimulatedLocust\",\"kannadiModelPath\":\"\",\"numberOfRings\":0}");
                Call(ui, "Select", document);
                typeof(ConfigWorkbench).GetField("settingsTab", Hidden).SetValue(ui, "Appearance"); Call(ui, "BuildContent");
                target = new RenderTexture(1677, 900, 24); target.Create(); ui.Document.panelSettings.targetTexture = target;
                stage = 1; frames = 0; nextFrame = Time.frameCount + 3;
            }
            else if (stage == 1)
            {
                Click(root.Q<Button>("open-blender-import-kannadiModelPath"));
                stage = 2; frames = 0; nextFrame = Time.frameCount + 3;
            }
            else if (stage == 2)
            {
                root.Q<TextField>("blender-source").value = SessionState.GetString(Key + "-blendSource", "");
                root.Q<TextField>("blender-executable").value = SessionState.GetString(Key + "-blenderExecutable", "");
                root.Q<TextField>("blender-texture").value = SessionState.GetString(Key + "-blendTexture", "");
                Capture("import-dialog");
                Click(root.Q<Button>("import-blender-model")); stage = 3; frames = 0;
            }
            else if (stage == 3)
            {
                string path = (string)document.Root["kannadiModelPath"];
                if (string.IsNullOrEmpty(path)) return;
                if (!path.StartsWith("Models/Imported/") || !File.Exists(Path.Combine(RuntimePaths.ConfigRoot, path))) throw new Exception("Imported model was not assigned to the configuration.");
                var field = root.Q<TextField>("external-model-path-kannadiModelPath");
                if (field == null || field.value != path) throw new Exception("Model field did not refresh.");
                importedReference=path;
                var builtIn=root.Q<DropdownField>("choice-asset-kannadiTilePrefab");
                if(builtIn==null||!builtIn.enabledInHierarchy||builtIn.choices.Count<54)throw new Exception("Built-in selector is unavailable while a custom model is selected.");
                builtIn.value="SimulatedLocust";
                if(!string.IsNullOrEmpty((string)document.Root["kannadiModelPath"]))throw new Exception("Built-in selection did not clear the custom model.");
                document.Undo();Call(ui,"RefreshStudioValues");
                if((string)document.Root["kannadiModelPath"]!=importedReference)throw new Exception("One Undo did not restore the custom model.");
                stage = 4; frames = 0; nextFrame = Time.frameCount + 5;
            }
            else if (stage == 4 && frames > 15)
            {
                var preview = root.Q<VisualElement>("object-preview-kannadiModelPath");
                if (preview == null || !preview.Query<Label>().ToList().Exists(label => label.text == "Object preview · rendered sample")) return;
                if (preview.Q<Image>()?.image == null) throw new Exception("The imported preview is empty.");
                Capture("imported-avatar");
                Click(root.Q<Button>("save-model-library-kannadiModelPath"));
                stage=5;frames=0;nextFrame=Time.frameCount+3;
            }
            else if(stage==5)
            {
                root.Q<TextField>("saved-model-name").value="Validation Locusta "+Guid.NewGuid().ToString("N").Substring(0,6);
                Click(root.Q<Button>("confirm-save-model"));
                savedReference=(string)document.Root["kannadiModelPath"];
                if(!savedReference.StartsWith("Models/Library/"))throw new Exception("Saving did not select the library model.");
                File.Delete(Path.Combine(RuntimePaths.ConfigRoot,importedReference));
                string other=Path.Combine(RuntimePaths.ConfigRoot,"library-reuse.example.json");
                File.WriteAllText(other,"{\"populationMode\":\"Mirror\",\"kannadiTilePrefab\":\"SimulatedLocust\"}");
                document=ui.Workspace.Open("library-reuse.example.json","kannadi");Call(ui,"Select",document);
                typeof(ConfigWorkbench).GetField("settingsTab",Hidden).SetValue(ui,"Appearance");Call(ui,"BuildContent");
                var plainBuiltIn=root.Q<DropdownField>("choice-asset-kannadiTilePrefab");
                plainBuiltIn.value="Locust_black";
                if(document.Root["kannadiModelPath"]!=null||document.Root["modelPath"]!=null)throw new Exception("Choosing a built-in introduced unused model paths.");
                var library=root.Q<DropdownField>("external-model-kannadiModelPath");
                string label=CustomModelLibrary.Label(savedReference);
                if(!library.choices.Contains(label))throw new Exception("Saved model is missing from another experiment's picker.");
                library.value=label;
                if((string)document.Root["kannadiModelPath"]!=savedReference)throw new Exception("Saved model could not be reused.");
                stage=6;frames=0;nextFrame=Time.frameCount+5;
            }
            else if(stage==6)
            {
                var preview=root.Q<VisualElement>("object-preview-kannadiModelPath");
                if(!preview.Query<Label>().ToList().Exists(label=>label.text=="Object preview · rendered sample"))return;
                Capture("saved-model-reused");document.Save();
                if((string)JObject.Parse(File.ReadAllText(document.Path))["kannadiModelPath"]!=savedReference)throw new Exception("Saved model reference was not persisted.");
                File.WriteAllText(Path.Combine(Output,"results.json"),new JObject{["passed"]=true,["model"]=savedReference,["builtInsRestored"]=true,["builtInSwitchUndo"]=true,["savedModelReusedInAnotherExperiment"]=true,["originalImportDeleted"]=true}.ToString());
                Finish(0);
            }
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(Output,"results.json"),new JObject{["passed"]=false,["stage"]=stage,["error"]=error.ToString()}.ToString());
            Debug.LogException(error); Finish(1);
        }
    }
    static void Capture(string name)
    {
        var previous = RenderTexture.active; RenderTexture.active = target;
        var pixels = new Texture2D(target.width,target.height,TextureFormat.RGB24,false);
        pixels.ReadPixels(new Rect(0,0,target.width,target.height),0,0); pixels.Apply(); RenderTexture.active=previous;
        File.WriteAllBytes(Path.Combine(Output,name+".png"),pixels.EncodeToPNG()); UnityEngine.Object.Destroy(pixels);
    }
    static void Finish(int code) { SessionState.SetBool(Key,false);EditorApplication.update-=Tick;EditorApplication.Exit(code); }
}
#endif
