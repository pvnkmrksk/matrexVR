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
using Object=UnityEngine.Object;

[InitializeOnLoad]
public static class ConfigurationStudioValidation
{
    private const string Key="ConfigurationStudioValidation.Active";
    private static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly List<string> checks=new List<string>(),errors=new List<string>();
    private static readonly Dictionary<string,double> timings=new Dictionary<string,double>();
    private static int stage,frame,runs;
    private static double deadline;
    private static RenderTexture target;
    private static List<ExperimentPreset> library;
    private static UnityEngine.InputSystem.Keyboard testKeyboard;
    private static void Check(bool value,string label) { if(!value) throw new Exception(label); checks.Add(label); }
    private static void Call(ConfigWorkbench ui,string name,params object[] args) => typeof(ConfigWorkbench).GetMethod(name,Private).Invoke(ui,args);
    private static void Put(ConfigWorkbench ui,string key,object value) => typeof(ConfigWorkbench).GetField(key,Private).SetValue(ui,value);
    private static void Submit(Button button) { using(var e=NavigationSubmitEvent.GetPooled()) { e.target=button; button.SendEvent(e); } }
    static ConfigurationStudioValidation()
    {
        EditorApplication.playModeStateChanged+=s=>{
            if(s!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key,false)) return;
            stage=0; frame=Time.frameCount+10; deadline=EditorApplication.timeSinceStartup+150;
            EditorApplication.update+=Tick; Application.logMessageReceived+=Log; SceneManager.sceneLoaded+=NoTracking;
        };
    }
    private static void CheckExperimentPresets(ConfigWorkbench ui,string external)
    {
        string config=RuntimePaths.ConfigRoot;
        var root=ui.Document.rootVisualElement;
        string original=File.ReadAllText(external);
        string sequence=ui.Workspace.Sequence.Root.ToString(Formatting.None);
        string key=ExperimentPresetLibrary.Reference(config,external);
        var document=ui.Workspace.Open(external,"optomotor");Call(ui,"Select",document);
        Submit(root.Q<Button>("add-experiment-preset"));
        Check(ExperimentPresetLibrary.Read(config).SetEquals(new[]{key}),"Editor saves an external experiment to this profile's presets");
        Submit(root.Q<Button>("open-experiment-presets"));
        var dialog=root.Q<VisualElement>(className:"studio-dialog");
        var list=dialog.Q<ListView>("preset-list");
        var items=(IList)list.itemsSource;
        Check(items.Count==1 && ((ExperimentPreset)items[0]).Reference==key,"Reopened preset picker lists the saved reference once");
        list.SetSelection(0);Submit(dialog.Q<Button>("insert-preset"));
        var latest=(JObject)ui.Workspace.Sequence.Root["sequences"].Last;
        Check((string)latest["parameters"]["configFile"]==key,"Saved preset adds a normal reusable experiment block");
        string withSavedBlock=ui.Workspace.Sequence.Root.ToString(Formatting.None);
        Submit(root.Q<Button>("open-experiment-presets"));dialog=root.Q<VisualElement>(className:"studio-dialog");
        list=dialog.Q<ListView>("preset-list");list.SetSelection(0);Submit(dialog.Q<Button>("remove-experiment-preset"));
        Check(list.itemsSource.Count==0 && !ExperimentPresetLibrary.Read(config).Any(),"Removing the selected preset clears the saved view");
        Check(File.ReadAllText(external)==original && ui.Workspace.Sequence.Root.ToString(Formatting.None)==withSavedBlock,"Removing a preset preserves the experiment and sequence");
        ui.Workspace.Sequence.Undo();
        Check(ui.Workspace.Sequence.Root.ToString(Formatting.None)==sequence,"Using a saved preset preserves ordinary sequence undo");
        Call(ui,"CloseModal");Call(ui,"Select",ui.Workspace.Sequence);
        string internalPath="Examples/Optomotor/yaw.example.json";
        ExperimentPresetLibrary.SetSaved(config,Path.Combine(config,internalPath),true);
        ExperimentPresetLibrary.SetSaved(config,internalPath,true);
        Check(ExperimentPresetLibrary.Read(config).SetEquals(new[]{internalPath}),"Relative and absolute paths to a profile experiment share one portable preset");
        ExperimentPresetLibrary.SetSaved(config,internalPath,false);
    }
    private static void Log(string message,string stack,LogType type)
    { if((type==LogType.Exception || type==LogType.Error || type==LogType.Assert) && !stack.Contains("UnityEditor.Search.SearchDatabase")) errors.Add(message); }
    private static void NoTracking(Scene scene,LoadSceneMode mode)
    { foreach(var listener in Object.FindObjectsByType<ZmqListener>(FindObjectsSortMode.None)) listener.enabled=false; }
    public static void Run() => Begin(false);
    public static void RunPresets() => Begin(true);
    private static void Begin(bool presetsOnly)
    {
        SessionState.SetBool(Key+".presetsOnly",presetsOnly);
        if(!File.Exists(Path.Combine(Application.dataPath,"../KANNADI_VALIDATION_COPY"))) throw new Exception("Disposable validation copy only.");
        ConfigurationSchemaBuilder.Generate();
        typeof(ConfigurationUIValidation).GetMethod("UnitChecks",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
        library=ExperimentBlocks.Catalog(Application.streamingAssetsPath);
        Check(library.Any(p=>p.Reference=="Templates/experiment.template.json") && library.Any(p=>p.Schema=="swarm") && library.Any(p=>p.Schema=="dynamic-choice"),"Library discovers full configs across supported paradigms");
        Check(library.All(p=>p.Schema!="system" && p.Schema!="sequence" && !p.Reference.StartsWith("Archive/")),"Block library excludes system/sequence and archived collections");
        var pure=LosslessJson.Parse("{\"sequences\":[{\"tag\":\"a\",\"extension\":1.2345678901234567890123456789},{\"tag\":\"b\"},{\"tag\":\"c\"}]}");
        ExperimentBlocks.Move(pure,0,2); Check((string)pure["sequences"][2]["tag"]=="a" && pure["sequences"][2]["extension"].ToString()=="1.2345678901234567890123456789","Reorder retains extensions and numeric lexemes");
        var phased=JObject.Parse("{\"preStimulus\":{\"enabled\":true,\"durationSeconds\":10,\"headingReference\":{\"enabled\":true,\"windowSeconds\":20}},\"stimulus\":{\"enabled\":true,\"durationSeconds\":30},\"postStimulus\":{\"enabled\":false,\"durationSeconds\":100}}");
        Check(ExperimentBlocks.EffectiveDuration(phased,900)==40,"Overview honors scene duration and caps heading assessment");
        Check(ExperimentBlocks.Time(3860)=="1 h 4 min 20 s","Run overview reports exact minutes and seconds");
        Check(ExperimentBlocks.Describe(JObject.Parse("{\"uniformSkyColor\":{},\"skyboxPath\":\"x.png\",\"nightSky\":{\"enabled\":true}}")).Contains("Uniform sky") && !ExperimentBlocks.Describe(JObject.Parse("{\"uniformSkyColor\":{},\"skyboxPath\":\"x.png\",\"nightSky\":{\"enabled\":true}}")).Contains("Live sky"),"Overview respects actual sky override precedence");
        var schemas=ConfigSchema.Load();
        Check(ConfigSchema.Enabled(JObject.Parse("{\"initialRotation\":{\"x\":0,\"y\":90,\"z\":0}}"),(JObject)schemas.Get("swarm")["properties"]["vrConfigs"]["items"],"initialRotation"),"Per-rig pose remains editable without nonexistent sibling flags");
        Check(!ConfigSchema.Enabled(JObject.Parse("{\"resetRotationOnStart\":false,\"randomInitialRotation\":false}"),schemas.Get("choice"),"initialRotation"),"Disabling pose reset greys its stored start rotation");
        SessionState.SetInt(Key+".unitExtra",checks.Count);
        var system=JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,"Templates/system_config.template.json"))); system["telemetry"]["enabled"]=false;
        system["apparatusConfiguration"]=new JObject {["version"]=1,["configured"]=true,["presentation"]="led",["monitorCount"]=1};
        // A batchmode Game View reports 640 × 480. Keep the four six-face strips inside that display.
        foreach(var rig in system["configs"].OfType<JObject>()) {rig["ledPanelWidth"]=64;rig["ledPanelHeight"]=64;}
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath,"system_config.json"),system.ToString());
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath,"ui-smoke.json"),"{\"objects\":[],\"closedLoopOrientation\":false,\"closedLoopPosition\":false}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath,"sequenceConfig.json"),"{\"autoStart\":false,\"loop\":false,\"randomise\":false,\"sequences\":[{\"sceneName\":\"Choice\",\"duration\":0.4,\"gain\":1,\"parameters\":{\"configFile\":\"ui-smoke.json\"}}]}");
        string backup=Path.Combine(RuntimePaths.RunDataRoot,"Backup"); Directory.CreateDirectory(backup);
        var draft=new JObject {["customSession"]="preserve me",["Flies"]=new JArray(new JObject {["VR"]="VR1",["customSubject"]="keep this too"})};
        File.WriteAllText(Path.Combine(backup,"AnimalMetadata.json"),draft.ToString());
        SessionState.SetBool(Key,true); EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity"); EditorApplication.isPlaying=true;
    }
    private static void Later(int next,int delay=8) { stage=next; frame=Time.frameCount+delay; }
    private static void Render(ConfigWorkbench ui)
    { if(target==null) { target=new RenderTexture(1440,900,24); target.Create(); } ui.Document.panelSettings.targetTexture=target; }
    private static void Capture(string file)
    { RenderTexture.active=target; var image=new Texture2D(1440,900,TextureFormat.RGB24,false); image.ReadPixels(new Rect(0,0,1440,900),0,0); image.Apply(); RenderTexture.active=null; File.WriteAllBytes(Path.Combine(Application.dataPath,"../"+file),image.EncodeToPNG()); Object.Destroy(image); }
    private static void Tick()
    {
        if(Time.frameCount<frame) return;
        try
        {
            if(EditorApplication.timeSinceStartup>deadline) throw new Exception("Studio validation timeout, stage "+stage);
            var ui=ConfigWorkbench.Instance;
            if(stage==0)
            {
                Check(ui!=null && ui.Document.rootVisualElement.Q<ListView>("session-plan")!=null,"Simple session setup is the default screen");
                if(SessionState.GetBool(Key+".presetsOnly",false))
                {
                    string external=Path.GetFullPath(Path.Combine(Application.dataPath,"../preset-external.json"));
                    File.Copy(Path.Combine(RuntimePaths.ConfigRoot,"Examples/Optomotor/yaw.example.json"),external,true);
                    // Exercise the file picked by Browse rather than bypassing the block picker.
                    Call(ui,"ShowBlockLibrary",new object[]{null});
                    var dialog=ui.Document.rootVisualElement.Q<VisualElement>(className:"studio-dialog");
                    dialog.Q<TextField>("custom-preset-path").value=external;
                    Submit(dialog.Query<Button>().ToList().First(b=>b.Query<Label>().ToList().Any(l=>l.text=="Load custom path")));
                    Submit(dialog.Q<Button>("insert-preset"));
                    Check((string)ui.Workspace.Sequence.Root["sequences"].Last["parameters"]["configFile"]==external,"Imported experiment is inserted by reference through the workbench");
                    CheckExperimentPresets(ui,external);
                    Check(errors.Count==0,"Preset actions produced no runtime errors");Finish(null);return;
                }
                // Batchmode has no focused Game View. Route synthetic devices to the
                // player exactly as a focused release window would, in memory only.
                InputSystem.settings=Object.Instantiate(InputSystem.settings);
                InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                var root=ui.Document.rootVisualElement;
                Check(root.Query<VisualElement>(className:"subject-card").ToList().Count==4,"Landing screen displays all four configured VR subjects");
                root.Q<Foldout>("recording-details").value=true;
                var cards=root.Query<VisualElement>(className:"subject-card").ToList();
                Check(cards.All(card=>card.Q<DropdownField>("topic-Animal-Sex").value=="Unspecified" && card.Q<TextField>("topic-Animal-AgeDays").value==""),"All four subjects default to unspecified sex and age");
                string beforeHome=ui.Workspace.Sequence.Root.ToString(Formatting.None); Call(ui,"BuildContent");
                Check(ui.Workspace.Sequence.Root.ToString(Formatting.None)==beforeHome,"Displaying session overview leaves sequence JSON untouched");
                root.Q<TextField>("topic-Recording-ExperimentName").value="Flight response / pilot";
                root.Q<TextField>("topic-Recording-ExperimenterName").value="Dr Example";
                root.Q<TextField>("topic-Recording-Comments").value="Session notes";
                root.Q<VisualElement>("subject-VR1").Q<TextField>("topic-Animal-AnimalID").value="Subject A / β 001";
                root.Q<VisualElement>("subject-VR1").Q<TextField>("topic-Animal-Comments").value="Per-VR notes";
                Submit(root.Q<Button>("open-sequence"));
                foreach(string flag in new[]{"autoStart","loop","randomise","preExperimentScene"})
                {
                    root.Q<Toggle>("sequence-"+flag).value=true;
                    Check(ui.Workspace.Sequence.Root[flag].Value<bool>() && root.Q<Toggle>("sequence-"+flag).ClassListContains("is-on"),"Sequence switch writes "+flag+" and visibly lights ON");
                    ui.Workspace.Sequence.Undo(); Call(ui,"BuildContent");
                }
                Submit(root.Q<Button>("back-to-session"));
                Check(root.Q<VisualElement>("subject-VR1").Q<TextField>("topic-Animal-AnimalID").value=="Subject A / β 001","Flag toggles preserve in-progress subject labels");
                var overlay=Object.FindFirstObjectByType<RuntimeStatusOverlay>(); overlay.SetVisible(true);
                Check(!overlay.ShouldDisplay && !overlay.transform.Find("Status canvas/Status panel").gameObject.activeSelf,"Flight dashboard is suspended during setup even when configured visible");
                testKeyboard=InputSystem.AddDevice<UnityEngine.InputSystem.Keyboard>();
                InputSystem.QueueStateEvent(testKeyboard,new KeyboardState(UnityEngine.InputSystem.Key.Tab));
                Render(ui); Later(100);
            }
            else if(stage==100)
            {
                Capture("config-ui-session.png");
                var root=ui.Document.rootVisualElement;
                var overlay=Object.FindFirstObjectByType<RuntimeStatusOverlay>();
                Check(!overlay.ShouldDisplay && overlay.Visible,"Tab during setup keeps the dashboard suspended and preserves runtime visibility preference");
                InputSystem.QueueStateEvent(testKeyboard,new KeyboardState());
                Check(root.Q<VisualElement>("subject-VR4").Q<TextField>("topic-Animal-AnimalID").worldBound.xMax<=1440 && root.Q<VisualElement>("setup-navigation").resolvedStyle.display==DisplayStyle.Flex,"Subject cards fit alongside the persistent workspace navigation");
                Submit(root.Q<Button>("open-experiments"));
                Check(root.Query<Button>(className:"experiment-link").ToList().Count==1,"Experiment configs screen lists only configs referenced by this sequence");
                Submit(root.Q<Button>("back-to-session"));
                Check(root.Q<TextField>("topic-Recording-ExperimentName").value=="Flight response / pilot" && root.Q<VisualElement>("subject-VR1").Q<TextField>("topic-Animal-Comments").value=="Per-VR notes","Back to session retains session and per-VR comments");
                Submit(root.Q<Button>("open-system")); Submit(root.Q<Button>("back-to-session"));
                Check(root.Q<VisualElement>("subject-VR1").Q<TextField>("topic-Animal-AnimalID").value=="Subject A / β 001","System navigation retains flexible text subject IDs");
                ui.Workspace.System.Edit(r=>((JObject)r).Remove("telemetry"));
                string headline=(string)typeof(ConfigWorkbench).GetMethod("SystemHeadline",Private).Invoke(ui,null);
                Check(headline.Contains("Telemetry → 127.0.0.1:9880") && headline.Contains("6 panels per VR"),"System summary reports actual runtime telemetry defaults and panels per VR");
                ui.Workspace.System.Undo();
                string previousRunMetadata=Path.Combine(MasterDataLogger.Instance.directoryPath,"FlyMetaData.json");
                File.WriteAllText(previousRunMetadata,"{\"completedRun\":\"keep this original metadata\"}");
                Call(ui,"SaveMetadata");
                Check(File.ReadAllText(previousRunMetadata)=="{\"completedRun\":\"keep this original metadata\"}","Saving setup draft never rewrites a completed run's metadata");
                var saved=JObject.Parse(File.ReadAllText(Path.Combine(RuntimePaths.RunDataRoot,"Backup/AnimalMetadata.json")));
                Check((string)saved["ExperimentName"]=="Flight response / pilot" && (string)saved["customSession"]=="preserve me" && (string)saved["Animals"][0]["customSubject"]=="keep this too" && saved["Animals"].Count()==4,"Session save includes every VR and preserves metadata extensions");
                Check((string)saved["Animals"][0]["AnimalID"]=="Subject A / β 001" && (string)saved["Animals"][0]["Comments"]=="Per-VR notes" && (string)saved["Animals"][1]["Sex"]=="Unspecified","Text IDs, per-VR comments and unspecified sex round-trip to run metadata");
                Submit(root.Q<Button>("open-sequence"));
                Check(root.Q<ListView>(className:"block-list")!=null && new[]{"autoStart","loop","randomise","preExperimentScene"}.All(flag=>root.Q<Toggle>("sequence-"+flag)!=null),"Sequence editor retains all four operator switches");
                library=ExperimentBlocks.Catalog(Application.streamingAssetsPath);
                string before=ui.Workspace.Sequence.Root.ToString(Formatting.None); Call(ui,"BuildContent"); Check(ui.Workspace.Sequence.Root.ToString(Formatting.None)==before,"Rendering builder controls never inserts or rounds values");
                // Add blocks through the same GUI library button and selection event the experimenter uses.
                Call(ui,"ShowBlockLibrary",new object[]{null});
                var list=ui.Document.rootVisualElement.Q<ListView>("preset-list"); var source=(IList)list.itemsSource;
                int found=Enumerable.Range(0,source.Count).First(i=>((ExperimentPreset)source[i]).Reference=="Templates/experiment.template.json"); list.SetSelection(found);
                Check(ui.Document.rootVisualElement.Q<Label>("preset-title")!=null,"Library selection shows config effects and timing before insertion");
                Submit(ui.Document.rootVisualElement.Q<Button>("insert-preset"));
                Check(ui.Workspace.Sequence.Root["sequences"].Count()==2 && (string)ui.Workspace.Sequence.Root["sequences"][1]["parameters"]["configFile"]=="Templates/experiment.template.json","Actual library Add button inserts a referenced complete config");
                Check(ui.Document.rootVisualElement.Query<Button>(className:"nav-file").ToList().Any(b=>b.userData is ConfigDocument document && document.Path==Path.Combine(RuntimePaths.ConfigRoot,"Templates/experiment.template.json")),"Newly referenced experiment appears in navigation immediately");
                ui.AddPresetBlock(library.First(p=>p.Reference=="Examples/Swarm/heading-aligned.example.json"));
                string custom=Path.Combine(Application.dataPath,"../studio-custom-yaw.json"); File.Copy(Path.Combine(Application.streamingAssetsPath,"Examples/Optomotor/yaw.example.json"),custom,true);
                Call(ui,"ShowBlockLibrary",new object[]{null}); ui.Document.rootVisualElement.Q<TextField>("custom-preset-path").value=custom;
                Submit(ui.Document.rootVisualElement.Query<Button>().ToList().First(b=>b.Query<Label>().ToList().Any(l=>l.text=="Load custom path")));
                Submit(ui.Document.rootVisualElement.Q<Button>("insert-preset"));
                Check((string)ui.Workspace.Sequence.Root["sequences"][3]["parameters"]["configFile"]==custom,"Custom absolute paths load and insert through the real library UI");
                CheckExperimentPresets(ui,custom);
                ui.Workspace.Sequence.Edit(r=>((JArray)r["sequences"]).RemoveAt(0)); Put(ui,"activeBlock",0); Call(ui,"BuildNavigation"); Call(ui,"BuildContent"); Render(ui); Later(1);
            }
            else if(stage==1)
            {
                Capture("config-ui-studio-sequence.png");
                ui.Workspace.Sequence.Edit(r=>r["randomise"]=true);
                Call(ui,"ShowSessionHome"); Render(ui); Later(101);
            }
            else if(stage==101)
            {
                Capture("config-ui-session.png");
                Check(ui.Document.rootVisualElement.Q<ScrollView>(className:"session-scroll").contentViewport.worldBound.yMax<ui.Document.rootVisualElement.Q<VisualElement>(className:"footer").worldBound.y,"Smaller session viewport clips scrolling content above the fixed footer");
                Check(ui.Document.rootVisualElement.Query<Label>().ToList().Any(l=>l.text.Contains("Random order")),"Session plan reflects sequence order without duplicating sequence controls");
                ui.Workspace.Sequence.Undo(); Call(ui,"Select",ui.Workspace.Sequence);
                Check(ui.Document.rootVisualElement.Query<WorkbenchIcon>().ToList().Count>8,"Native vector icons render throughout builder");
                var steps=(JArray)ui.Workspace.Sequence.Root["sequences"]; steps[0]["extension"]=new JRaw("1.2345678901234567890123456789");
                string original=steps[0].ToString(Formatting.None);
                var list=ui.Document.rootVisualElement.Q<ListView>(className:"block-list");
                var move=list.viewController.GetType().GetMethod("Move",BindingFlags.Instance|BindingFlags.Public);
                Check(move!=null,"Native ListView reorder controller exposes Move"); move.Invoke(list.viewController,new object[]{0,2});
                Check(ui.Workspace.Sequence.Root["sequences"][2].ToString(Formatting.None)==original,"Native drag reorder event updates JSON while preserving full blocks");
                ui.Workspace.Sequence.Undo(); Call(ui,"BuildContent");
                ui.DuplicateBlock(0); Check(ui.Workspace.Sequence.Root["sequences"][1].ToString(Formatting.None)==original,"Duplicate copies every block field losslessly"); ui.RemoveBlock(1); Check(ui.Workspace.Sequence.Root["sequences"].Count()==3,"Remove affects only selected block");
                Put(ui,"activeBlock",1); Call(ui,"BuildContent");
                var gain=ui.Document.rootVisualElement.Q<TextField>("number-gain"); gain.value="1.12345678901234567890123456789";
                Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString()=="1.12345678901234567890123456789","Exact number entry retains precision beyond slider float precision");
                var slider=ui.Document.rootVisualElement.Q<Slider>("slider-gain");
                Check(slider.lowValue==0 && slider.highValue==50,"Gain slider offers the routine 0–50 range");
                gain.value="-12.34567890123456789";
                Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString()=="-12.34567890123456789" && slider.value==0,"Negative exact gain survives the slider's lower bound");
                gain.value="250";
                Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString()=="250" && slider.value==50,"Exact gain above50 survives the recommended slider range");
                gain.value="1.12345678901234567890123456789";
                slider.value=2.3f; Call(ui,"FlushNumbers");
                Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString()=="2.3","Slider and exact entry synchronize on explicit edits");
                ui.Workspace.Sequence.Undo(); Check(ui.Workspace.Sequence.Root["sequences"][1]["gain"].ToString()=="1.12345678901234567890123456789","Undo slider edit restores the exact previous number");
                Call(ui,"EditBlock",0); Put(ui,"settingsTab","Motion"); Call(ui,"BuildContent"); Render(ui); Later(2);
            }
            else if(stage==2)
            {
                Capture("config-ui-studio-settings.png");
                var toggle=ui.Document.rootVisualElement.Q<Toggle>("flag-stimulus-autopilotEnabled");
                Check(toggle!=null && toggle.ClassListContains("is-on"),"Movement switch displays an illuminated ON state");
                toggle.value=false;
                Check(ui.Workspace.Documents.First(d=>d.Path.EndsWith("experiment.template.json")).Root["stimulus"]["autopilotEnabled"].Value<bool>()==false,"Actual styled switch updates experiment config");
                Check(!ui.Document.rootVisualElement.Q<VisualElement>("setting-stimulus-autopilotSpeed").enabledInHierarchy,"Autopilot OFF greys its dependent speed immediately");
                ui.Workspace.Documents.First(d=>d.Path.EndsWith("experiment.template.json")).Undo(); Call(ui,"BuildContent");
                string before=ui.Workspace.Documents.First(d=>d.Path.EndsWith("experiment.template.json")).Root.ToString(Formatting.None); Call(ui,"BuildContent"); Check(before==ui.Workspace.Documents.First(d=>d.Path.EndsWith("experiment.template.json")).Root.ToString(Formatting.None),"Grouped editors preserve all untouched config values");
                var experiment=ui.Workspace.Documents.First(d=>d.Path.EndsWith("experiment.template.json"));
                experiment.Edit(r=>((JObject)r).Remove("postStimulus")); string withoutPost=experiment.Root.ToString(Formatting.None);
                Put(ui,"activePhase","postStimulus"); Call(ui,"BuildContent");
                Check(experiment.Root.ToString(Formatting.None)==withoutPost,"Viewing an absent optional phase does not create JSON settings");
                Check(ui.Document.rootVisualElement.Q<Label>("config-effects").text.Contains("inactive"),"Absent/disabled phase overview does not claim its settings are active");
                experiment.Undo(); Put(ui,"activePhase","stimulus"); Call(ui,"BuildContent");
                Call(ui,"Select",ui.Workspace.Sequence); Call(ui,"ShowBlockLibrary",new object[]{null});
                var list=ui.Document.rootVisualElement.Q<ListView>("preset-list"); var source=(IList)list.itemsSource;
                list.SetSelection(Enumerable.Range(0,source.Count).First(i=>((ExperimentPreset)source[i]).Reference=="Examples/Swarm/heading-aligned.example.json")); Render(ui); Later(3);
            }
            else if(stage==3)
            {
                Capture("config-ui-studio-library.png"); Call(ui,"CloseModal");
                Call(ui,"Select",ui.Workspace.System);
                ui.Document.rootVisualElement.Q<TextField>("number-vSyncCount").value="1";
                Check(!ui.Document.rootVisualElement.Q<VisualElement>("setting-targetFrameRate").enabledInHierarchy && ui.Document.rootVisualElement.Q<Label>("system-sync").text.Contains("overridden"),"Numeric vSync changes immediately grey FPS controls and update the system overview");
                Render(ui); Later(30);
            }
            else if(stage==30)
            {
                Capture("config-ui-studio-system.png"); ui.Workspace.System.Undo(); Call(ui,"Select",ui.Workspace.Sequence);
                var steps=(JArray)ui.Workspace.Sequence.Root["sequences"]; string extension=steps[0]["extension"].ToString(); string gain=steps[0]["gain"].ToString();
                ui.AddPresetBlock(library.First(p=>p.Reference=="Examples/Optomotor/yaw.example.json"),null,0);
                Check((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"]=="Examples/Optomotor/yaw.example.json" && ui.Workspace.Sequence.Root["sequences"][0]["extension"].ToString()==extension && ui.Workspace.Sequence.Root["sequences"][0]["gain"].ToString()==gain,"Replacing a config changes its reference and preserves existing block tuning/extensions");
                ui.Workspace.Sequence.Undo();
                string oldReference=(string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"];
                Call(ui,"ShowVariation",0); var destination=ui.Document.rootVisualElement.Query<TextField>().ToList().First(t=>t.label=="New path");
                string variation="UserConfigs/studio-variation-"+Guid.NewGuid().ToString("N")+".json"; destination.value=variation;
                string originalConfig=ui.Workspace.Documents.First(d=>d.Path.EndsWith("experiment.template.json")).Root.ToString(Formatting.None);
                Submit(ui.Document.rootVisualElement.Query<Button>().ToList().First(b=>b.Query<Label>().ToList().Any(l=>l.text=="Create variation")));
                Check((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"]==variation && LosslessJson.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath,variation))).ToString(Formatting.None)==originalConfig,"Creating a variation copies every config value and relinks only that block");
                ui.Workspace.Sequence.Undo(); Call(ui,"Select",ui.Workspace.Sequence); Check((string)ui.Workspace.Sequence.Root["sequences"][0]["parameters"]["configFile"]==oldReference,"Undo variation restores the original reference");
                // Benchmark native cards, rather than only the advanced JSON list.
                var many=(JArray)ui.Workspace.Sequence.Root["sequences"]; var first=many[0].DeepClone(); while(many.Count<10000) many.Add(first.DeepClone());
                var watch=Stopwatch.StartNew(); Call(ui,"BuildContent"); watch.Stop(); timings["mount10000BlockCardsMs"]=watch.Elapsed.TotalMilliseconds; Render(ui); Later(4);
            }
            else if(stage==4)
            {
                int count=ui.Document.rootVisualElement.Query<VisualElement>(className:"block-card").ToList().Count;
                Check(count>0 && count<20,"10,000 native block cards mount fewer than 20 visual cards (actual "+count+")");
                foreach(var doc in ui.Workspace.Documents) if(doc!=ui.Workspace.Sequence && doc.Dirty) doc.Reload();
                ui.Workspace.Sequence.Reload(); Call(ui,"BuildContent");
                // Raw JSON is still the full fidelity escape hatch.
                Put(ui,"jsonMode",true); Call(ui,"BuildContent"); var raw=ui.Document.rootVisualElement.Q<TextField>(className:"raw-json"); raw.value=raw.value.Replace("0.4","3.5");
                Submit(ui.Document.rootVisualElement.Query<Button>().ToList().First(b=>b.text=="Apply JSON")); Check(ui.Workspace.Sequence.Root["sequences"][0]["duration"].ToString()=="3.5","Raw JSON Apply remains interoperable with builder");
                Put(ui,"jsonMode",false); Call(ui,"BuildContent"); ui.Document.panelSettings.targetTexture=null; ui.StartExperiment(); Later(5,2);
            }
            else if(stage==5)
            {
                // Start first finalizes the previous recording asynchronously, then tears down the workbench.
                if(!MainController.Instance.SequenceRunning || ConfigWorkbench.IsOpen || SceneManager.GetActiveScene().name!=SceneCompatibility.Resolve("Choice")) return;
                Check(MainController.Instance.SequenceRunning,"Refined builder starts the production runner");
                Check(ui==null && Object.FindObjectsByType<UIDocument>(FindObjectsSortMode.None).Length==0,"Refined UI and its modal/schedulers are absent during experiment");
                var overlay=Object.FindFirstObjectByType<RuntimeStatusOverlay>();
                // The global Tab preference survives a return to setup and is independent of the dashboard switch.
                OperatorOverlayVisibility.SetHidden(false);overlay.SetVisible(true);
                Check(overlay.Visible,"Dashboard is visible before the operator presses Tab");
                InputSystem.QueueStateEvent(testKeyboard,new KeyboardState(UnityEngine.InputSystem.Key.Tab)); InputSystem.Update(); Later(51,2);
            }
            else if(stage==51)
            {
                var overlay=Object.FindFirstObjectByType<RuntimeStatusOverlay>();
                Check(!overlay.Visible && !overlay.ShouldDisplay,"Actual Input System Tab press closes flight dashboard during a run"+
                    (overlay.Visible?" [running="+MainController.Instance.SequenceRunning+", setup="+ConfigWorkbench.IsOpen+", current="+(UnityEngine.InputSystem.Keyboard.current==testKeyboard)+", enabled="+testKeyboard.enabled+", held="+testKeyboard.tabKey.isPressed+", pressed="+testKeyboard.tabKey.wasPressedThisFrame+", focused="+Application.isFocused+", mode="+InputSystem.settings.updateMode+"]":""));
                InputSystem.QueueStateEvent(testKeyboard,new KeyboardState()); InputSystem.Update(); Later(6,3);
            }
            else if(stage==6 && ui!=null)
            {
                var logger=MasterDataLogger.Instance;
                var start=ui.Document.rootVisualElement.Q<Button>("start-experiment");
                if(MainController.Instance.SequenceStopping || logger.IsFinalizing || start==null || !start.enabledInHierarchy) return;
                var lifecycle=JObject.Parse(File.ReadAllText(Path.Combine(logger.directoryPath,"recording_manifest.json")))["lifecycle"];
                Check((string)lifecycle["status"]=="finalized" && (bool)lifecycle["writersDrained"],"Completed recording is finalized with its writers drained before another start");
                Check(SceneManager.GetActiveScene().name=="ControlScene" && !MainController.Instance.SequenceRunning && ui.Document.rootVisualElement.Q<ListView>("session-plan")!=null,"Experiment completion returns to simple session setup");
                Check(ui.Document.rootVisualElement.Q<VisualElement>("subject-VR1").Q<TextField>("topic-Animal-AnimalID").value=="Subject A / β 001","Run completion reloads saved session labels");
                if(runs++==0) { Submit(start); Later(5,2); } else { Check(errors.Count==0,"No UI or experiment runtime errors"); Finish(null); }
            }
        }
        catch(Exception error) { Finish(error.GetBaseException().ToString()); }
    }
    private static void Finish(string failure)
    {
        EditorApplication.update-=Tick; Application.logMessageReceived-=Log; SceneManager.sceneLoaded-=NoTracking; SessionState.SetBool(Key,false);
        var unit=JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath,"../ui-unit-validation.json")));
        string result=SessionState.GetBool(Key+".presetsOnly",false)?"../config-ui-presets-validation.json":"../config-ui-studio-validation.json";
        File.WriteAllText(Path.Combine(Application.dataPath,result),JsonConvert.SerializeObject(new {checks=(int)unit["checks"]+checks.Count+SessionState.GetInt(Key+".unitExtra",0),failure,errors,timings,unity=Application.unityVersion,studioChecks=checks},Formatting.Indented));
        EditorApplication.isPlaying=false; EditorApplication.delayCall+=()=>EditorApplication.Exit(failure==null?0:1);
    }
}
#endif
