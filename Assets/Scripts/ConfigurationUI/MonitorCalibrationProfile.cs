using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
namespace ConfigurationUI {
 public static class MonitorCalibrationProfile {
  public static JObject Layout(JToken rig)=>rig?["monitorLayout"] as JObject;
  public static bool Enabled(JToken rig)=>DesktopApparatusProfile.Flag(Layout(rig)?["enabled"]);
  public static string Shape(JToken rig)=>(string)Layout(rig)?["shape"]??"cuboid";
  public static IEnumerable<JObject> Faces(JToken rig)=>(Layout(rig)?["faces"] as JArray??new JArray()).OfType<JObject>();
  public static void Ensure(JObject root,JObject rig,string shape="cuboid") {if(Layout(rig)==null)rig["monitorLayout"]=new JObject();SetShape(root,rig,Shape(rig)=="triangle"?"triangle":shape);}
  public static void SetShape(JObject root,JObject rig,string shape) {
   if(shape!="triangle"&&shape!="cuboid")throw new ArgumentException("Choose triangle or cuboid.");
   var layout=Layout(rig);if(layout==null){layout=new JObject();rig["monitorLayout"]=layout;}
   var old=Faces(rig).ToDictionary(f=>(string)f["face"],f=>(JObject)f.DeepClone());
   if(layout["inactiveBack"] is JObject back&&!old.ContainsKey("B"))old["B"]=(JObject)back.DeepClone();
   if(shape=="triangle"&&old.ContainsKey("B"))layout["inactiveBack"]=old["B"].DeepClone();
   var used=new HashSet<int>(DesktopApparatusProfile.Rigs(root).Where(r=>!ReferenceEquals(r,rig)).SelectMany(r=>Enabled(r)?Faces(r).Select(f=>DesktopApparatusProfile.Integer(f["targetDisplay"],0)):new[]{DesktopApparatusProfile.OutputDisplay(root,r)}));
   var result=new JArray();foreach(char c in NativeMonitorLayout.RequiredFaces(shape)) {
    string name=c.ToString();if(old.TryGetValue(name,out var saved)){result.Add(saved);used.Add(DesktopApparatusProfile.Integer(saved["targetDisplay"],0));continue;}
    int output=Enumerable.Range(0,8).FirstOrDefault(i=>!used.Contains(i));if(used.Contains(output))throw new ArgumentException("Unity supports eight native monitor outputs; no free output remains.");used.Add(output);
    result.Add(JObject.FromObject(new MonitorFaceConfig{face=name,targetDisplay=output}));
   }
   layout["enabled"]=true;layout["shape"]=shape;layout["faces"]=result;
   var marker=DesktopApparatusProfile.Marker(root);marker["monitorCount"]=Math.Max(DesktopApparatusProfile.MonitorCount(root),used.DefaultIfEmpty(0).Max()+1);
  }
  public static void SetFace(JObject rig,string face,int targetDisplay,int width,int height,string orientation,string displayName="") {
   var value=Faces(rig).FirstOrDefault(f=>(string)f["face"]==face)??throw new ArgumentException("Face is not active.");
   value["targetDisplay"]=targetDisplay;value["width"]=width;value["height"]=height;value["orientation"]=orientation;value["displayName"]=displayName;
  }
  public static List<string> Validate(JToken root,int? fallbackDisplay=null) {
   var errors=new List<string>();var occupied=new Dictionary<int,string>();
   foreach(var rig in DesktopApparatusProfile.Rigs(root)) {
    string id=(string)rig["vrId"];
    if(Enabled(rig)) {
     foreach(string e in NativeMonitorLayout.Validate(Layout(rig).ToObject<MonitorLayoutConfig>()))errors.Add(id+": "+e);
     foreach(var face in Faces(rig))if(DesktopApparatusProfile.Integer(face["targetDisplay"],-1)>=DesktopApparatusProfile.MonitorCount(root,fallbackDisplay))errors.Add(id+": monitor output exceeds the configured display count.");
    }
    var outputs=Enabled(rig)?Faces(rig).Select(f=>DesktopApparatusProfile.Integer(f["targetDisplay"],-1)).Distinct():new[]{DesktopApparatusProfile.OutputDisplay(root,rig,fallbackDisplay)};
    foreach(int output in outputs){if(occupied.TryGetValue(output,out var other))errors.Add(id+" and "+other+" share full-screen monitor output "+(output+1)+".");else occupied[output]=id;}
   }
   return errors;
  }
 }
}
