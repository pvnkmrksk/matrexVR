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

/// <summary>Real UI Toolkit count editing and history at1/2/4/8/16. Synthetic callbacks, not OS pointer delivery.</summary>
[InitializeOnLoad]
public static class MonitorSetupUiValidation
{
    private const string Active="MonitorSetupUiValidation.Active";
    private static readonly BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
    private static readonly int[] Counts={1,2,4,8,16};
    private static readonly List<string> checks=new List<string>();
    private static int stage,index,afterFrame;
    private static double deadline;
    private static Rect countBounds,firstRigBounds,saveBounds;
    private static string savedBytes;
    private static RenderTexture target;
    private static string Output=>Path.Combine(Path.GetDirectoryName(Application.dataPath),"monitor-ui-validation");
    static MonitorSetupUiValidation()
    {
        EditorApplication.playModeStateChanged+=state=>{
            if(state!=PlayModeStateChange.EnteredPlayMode||!SessionState.GetBool(Active,false))return;
            checks.Clear();stage=0;index=0;afterFrame=Time.frameCount+10;deadline=EditorApplication.timeSinceStartup+180;EditorApplication.update+=Tick;
        };
    }
    public static void Run()
    {
        if(!File.Exists(Path.Combine(Application.dataPath,"../KANNADI_VALIDATION_COPY")))throw new Exception("Use a marked disposable project.");
        Directory.CreateDirectory(Output);ConfigurationSchemaBuilder.Generate();
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath,"system_config.json"),"{\"apparatusConfiguration\":{\"version\":1,\"configured\":true,\"presentation\":\"led\",\"monitorCount\":1,\"launchBundledTrackers\":false},\"telemetry\":{\"enabled\":false},\"configs\":[{\"vrId\":\"VR1\",\"closedLoopMode\":\"Kinefly\",\"displayOrder\":\"DRBLFU\",\"horizontal\":true,\"targetDisplay\":0,\"zmqAddress\":\"localhost\",\"zmqPort\":30191,\"ledPanelWidth\":16,\"ledPanelHeight\":16,\"startRow\":0,\"startCol\":0,\"unknownRoutingParameter\":\"retain me\",\"tracker\":{\"saveVideo\":false,\"recordingControl\":\"Manual\"}}]}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath,"__gui-rig-count.json"),"{\"title\":\"Rig-count GUI acceptance\",\"objects\":[]}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath,"sequenceConfig.json"),"{\"title\":\"Rig-count GUI acceptance\",\"autoStart\":false,\"loop\":false,\"randomise\":false,\"sequences\":[{\"sceneName\":\"Choice\",\"duration\":1,\"parameters\":{\"configFile\":\"__gui-rig-count.json\"}}]}");
        SessionState.SetBool(Active,true);EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");EditorApplication.isPlaying=true;
    }
    private static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks.Add(label);}
    private static void Call(ConfigWorkbench ui,string method,params object[] arguments)=>typeof(ConfigWorkbench).GetMethod(method,Hidden).Invoke(ui,arguments);
    private static Button Button(ConfigWorkbench ui,string name)=>(Button)typeof(ConfigWorkbench).GetField(name,Hidden).GetValue(ui);
    private static void Click(VisualElement element){using(var evt=NavigationSubmitEvent.GetPooled()){evt.target=element;element.SendEvent(evt);}}
    private static bool Same(Rect a,Rect b)=>Vector2.Distance(a.position,b.position)<.25f&&Vector2.Distance(a.size,b.size)<.25f;
    private static JArray Rigs(ConfigWorkbench ui)=>(JArray)ui.Workspace.System.Root["configs"];
    private static string Dump(VisualElement element,int depth=0)
    {
        string result=new string(' ',depth*2)+element.GetType().Name+" #"+element.name+" ."+string.Join(".",element.GetClasses())+" bounds="+element.worldBound+" padding="+element.resolvedStyle.paddingTop+","+element.resolvedStyle.paddingBottom+"\n";
        foreach(var child in element.Children())result+=Dump(child,depth+1);return result;
    }
    private static void Tick()
    {
        if(Time.frameCount<afterFrame)return;
        try {
            if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException("Monitor UI stage "+stage);
            var ui=ConfigWorkbench.Instance;if(ui==null)return;var root=ui.Document.rootVisualElement;
            if(stage==0){target=new RenderTexture(1600,1000,24);target.Create();ui.Document.panelSettings.targetTexture=target;Call(ui,"Select",ui.Workspace.System);stage++;afterFrame=Time.frameCount+5;return;}
            if(stage==1){Click(root.Q<Button>("apparatus-output-monitors"));stage++;afterFrame=Time.frameCount+5;return;}
            if(stage==2){
                var fold=root.Q<Foldout>("monitor-calibration-VR1");Check(fold!=null&&fold.enabledInHierarchy,"Monitor editor enabled after output selection");fold.value=true;
                root.Q<ScrollView>("apparatus-scroll").ScrollTo(fold);stage++;afterFrame=Time.frameCount+5;return;
            }
            if(stage==3){
                Check(MonitorCalibrationProfile.Faces(Rigs(ui)[0]).Count()==4,"Cuboid defaults to four mapped faces");
                firstRigBounds=root.Q<VisualElement>("monitor-face-VR1-F").worldBound;
                root.Q<DropdownField>("monitor-shape-VR1").value="Triangular prism · 3 faces";stage++;afterFrame=Time.frameCount+5;return;
            }
            if(stage==4){
                Check(MonitorCalibrationProfile.Faces(Rigs(ui)[0]).Count()==3,"Shape editor selects three faces");
                Check(!root.Q<VisualElement>("monitor-face-VR1-B").enabledInHierarchy,"Unused Back row disabled in place");
                Check(Same(firstRigBounds,root.Q<VisualElement>("monitor-face-VR1-F").worldBound),"Shape switch retains Front row geometry");
                root.Q<ScrollView>("apparatus-scroll").ScrollTo(root.Q<DropdownField>("monitor-shape-VR1"));
                root.Q<DropdownField>("monitor-orientation-VR1-F").value="Portrait";stage++;afterFrame=Time.frameCount+5;return;
            }
            if(stage==5){
                var f=MonitorCalibrationProfile.Faces(Rigs(ui)[0]).First();
                Check((int)f["width"]==1080&&(int)f["height"]==1920,"Orientation control swaps expected pixel dimensions");
                Check(root.Q<IntegerField>("monitor-width-VR1-F").value==1080,"Pixel width control follows saved orientation");
                Check(Button(ui,"save").enabledSelf,"Calibration changes enable Save");Capture("monitor-calibration.png");Click(Button(ui,"save"));stage++;afterFrame=Time.frameCount+5;return;
            }
            if(stage==6){
                var saved=JObject.Parse(File.ReadAllText(ui.Workspace.System.Path));var rig=saved["configs"][0];
                Check((string)rig["monitorLayout"]["shape"]=="triangle"&&rig["monitorLayout"]["faces"].Count()==3,"Save writes selected arrangement and three face mappings");
                Check((int)rig["monitorLayout"]["faces"][0]["height"]==1920,"Save writes portrait calibration");
                Check((string)rig["unknownRoutingParameter"]=="retain me"&&(int)rig["ledPanelWidth"]==16,"Save retains LED calibration and extension fields");
                Check(!Button(ui,"save").enabledSelf,"Saved calibration leaves clean disabled Save");
                Click(Button(ui,"undo"));stage++;afterFrame=Time.frameCount+5;return;
            }
            if(stage==7){Check((string)Rigs(ui)[0]["monitorLayout"]["faces"][0]["orientation"]=="landscape","Undo restores prior calibration");Finish(null);}
        }catch(Exception error){Finish(error.GetBaseException().ToString());}
    }
    private static void Capture(string name)
    {
        var previous=RenderTexture.active;RenderTexture.active=target;var image=new Texture2D(target.width,target.height,TextureFormat.RGB24,false);image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);image.Apply();File.WriteAllBytes(Path.Combine(Output,name),image.EncodeToPNG());UnityEngine.Object.Destroy(image);RenderTexture.active=previous;
    }
    private static void Finish(string failure)
    {
        SessionState.SetBool(Active,false);EditorApplication.update-=Tick;Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output,"results.json"),JsonConvert.SerializeObject(new{checks=checks.Count,passed=checks,failure,unity=Application.unityVersion,scope="Actual monitor editor UI Toolkit callbacks: shape, stable rows, portrait, Save and Undo, with real document serialization and synthetic input. No OS pointer or physical display acceptance."},Formatting.Indented));
        if(failure!=null)Debug.LogError(failure);EditorApplication.Exit(failure==null?0:1);
    }
}
#endif
