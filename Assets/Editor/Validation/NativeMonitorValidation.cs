#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ConfigurationUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
public static class NativeMonitorValidation {
 public static void Run() {
  if(!File.Exists("KANNADI_VALIDATION_COPY"))throw new Exception("Disposable project required.");
  var passed=new List<string>();void Check(bool ok,string text){if(!ok)throw new Exception(text);passed.Add(text);}
  var output=Path.GetFullPath("monitor-validation");Directory.CreateDirectory(output);
  GameObject host=null;RenderTexture texture=null;string failure=null;
  try {
   ConfigurationSchemaBuilder.Generate();
   var root=JObject.Parse("{\"targetDisplay\":0,\"apparatusConfiguration\":{\"version\":1,\"presentation\":\"led\",\"monitorCount\":1},\"extension\":7,\"configs\":[{\"vrId\":\"VR1\",\"displayOrder\":\"BRFL\",\"ledPanelWidth\":64,\"ledPanelHeight\":128,\"startCol\":2,\"startRow\":3,\"zmqAddress\":\"localhost\",\"zmqPort\":9871,\"targetDisplay\":0,\"tracker\":{\"configFile\":\"native.toml\"}}]}");
   string original=root.ToString();DesktopApparatusProfile.SetPresentation(root,"monitors");var rig=(JObject)root["configs"][0];
   Check(MonitorCalibrationProfile.Enabled(rig),"Monitor mode is explicit and enabled");
   Check(MonitorCalibrationProfile.Validate(root).Count==0,"Four distinct default outputs validate");
   rig["monitorLayout"]["extension"]=31;
   host=new GameObject("Monitor test rig");var child=new GameObject("Main Camera F");child.transform.SetParent(host.transform,false);var front=child.AddComponent<Camera>();front.enabled=false;front.clearFlags=CameraClearFlags.SolidColor;front.backgroundColor=Color.cyan;
   var setter=host.AddComponent<ViewportSetter>();var inventory=new Dictionary<int,Vector2Int>();
   ViewportSetter.SimulatedMonitorDimensions=i=>inventory.TryGetValue(i,out var size)?(Vector2Int?)size:null;
   texture=new RenderTexture(96,64,24);texture.Create();
   foreach(string shape in new[]{"cuboid","triangle"})foreach(bool portrait in new[]{false,true}) {
    MonitorCalibrationProfile.SetShape(root,rig,shape);
    foreach(var f in MonitorCalibrationProfile.Faces(rig).ToList())MonitorCalibrationProfile.SetFace(rig,(string)f["face"],(int)f["targetDisplay"],portrait?1080:1920,portrait?1920:1080,portrait?"portrait":"landscape");
    var config=rig.ToObject<SystemConfig>();inventory.Clear();foreach(var f in config.monitorLayout.faces)inventory[f.targetDisplay]=new Vector2Int(f.width,f.height);
    setter.ApplyConfiguration(config);setter.ApplyConfiguration(config);
    var cameras=host.GetComponentsInChildren<Camera>(true);
    Check(cameras.Count(c=>c.enabled)==config.monitorLayout.faces.Count,shape+" active camera count "+portrait);
    foreach(var f in config.monitorLayout.faces) {
     var camera=cameras.Single(c=>c.name=="Main Camera "+f.face);
     Check(camera.targetDisplay==f.targetDisplay&&camera.rect==new Rect(0,0,1,1),shape+f.face+" explicit full-output routing "+portrait);
     Check(Mathf.Abs(camera.aspect-f.width/(float)f.height)<.001f,shape+f.face+" aspect "+portrait);
     Check(Quaternion.Angle(camera.transform.localRotation,Quaternion.Euler(0,(float)NativeMonitorLayout.YawDegrees(shape,f.face),0))<.01f,shape+f.face+" repeated apply does not accumulate yaw "+portrait);
     Check(Mathf.Abs(camera.fieldOfView-(float)NativeMonitorLayout.VerticalFieldOfView(shape,f.width,f.height))<.001f,shape+f.face+" calibrated projection "+portrait);
     camera.targetTexture=texture;camera.Render();camera.targetTexture=null;
    }
    int missing=config.monitorLayout.faces.Last().targetDisplay;inventory.Remove(missing);setter.ApplyConfiguration(config);
    Check(!cameras.Single(c=>c.name=="Main Camera "+config.monitorLayout.faces.Last().face).enabled,shape+" disconnected face is off "+portrait);
    var last=config.monitorLayout.faces.Last();inventory[missing]=new Vector2Int(last.width+1,last.height);setter.ApplyConfiguration(config);
    Check(!cameras.Single(c=>c.name=="Main Camera "+last.face).enabled,shape+" changed resolution is off "+portrait);
    inventory[missing]=new Vector2Int(last.width,last.height);setter.ApplyConfiguration(config);
    Check(cameras.Single(c=>c.name=="Main Camera "+last.face).enabled,shape+" reconnect restores face "+portrait);
   }
   MonitorCalibrationProfile.SetShape(root,rig,"cuboid");Check((int)rig["monitorLayout"]["extension"]==31,"Unknown calibration fields retained");
   var invalid=rig.ToObject<SystemConfig>().monitorLayout;invalid.faces[1].targetDisplay=invalid.faces[0].targetDisplay;Check(NativeMonitorLayout.Validate(invalid).Count>0,"Duplicate full-screen outputs rejected");
   invalid.faces[1].targetDisplay=8;Check(NativeMonitorLayout.Validate(invalid).Count>0,"Unsupported output index rejected");
   DesktopApparatusProfile.SetPresentation(root,"led");Check((string)rig["displayOrder"]=="BRFL"&&(int)rig["ledPanelWidth"]==64&&(int)rig["startCol"]==2&&(string)rig["tracker"]["configFile"]=="native.toml"&&(int)root["extension"]==7,"LED geometry, tracker calibration and extensions survive mode switch");
   setter.ApplyConfiguration(rig.ToObject<SystemConfig>());Check(Quaternion.Angle(front.transform.localRotation,Quaternion.identity)<.01f&&Mathf.Abs(front.fieldOfView-90)<.01f,"LED camera rotation and lens restored");
   string json=root.ToString();Check(JObject.Parse(json).ToString()==json,"Saved calibration survives JSON round trip");
  } catch(Exception e){failure=e.ToString();Debug.LogError(e);} finally {
   ViewportSetter.SimulatedMonitorDimensions=null;if(texture!=null){texture.Release();UnityEngine.Object.DestroyImmediate(texture);}if(host!=null)UnityEngine.Object.DestroyImmediate(host);
   File.WriteAllText(Path.Combine(output,"results.json"),JsonConvert.SerializeObject(new{passed=passed.Count,checks=passed,failure,scope="Actual Unity cameras and render calls with Editor-only simulated output inventory; no physical multi-monitor scanout or OS pointer acceptance."},Formatting.Indented));
  }
  EditorApplication.Exit(failure==null?0:1);
 }
}
#endif
