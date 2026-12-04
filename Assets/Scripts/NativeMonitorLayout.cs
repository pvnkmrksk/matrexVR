using System;
using System.Collections.Generic;
using System.Linq;
[Serializable] public sealed class MonitorLayoutConfig {
 public bool enabled; public string shape="cuboid"; public List<MonitorFaceConfig> faces=new List<MonitorFaceConfig>();
}
[Serializable] public sealed class MonitorFaceConfig {
 public string face="F"; public int targetDisplay,width=1920,height=1080; public string orientation="landscape",displayName="";
}
/// <summary>Centered regular prism projections. Dimensions describe the OS output, not physical panel size.</summary>
public static class NativeMonitorLayout {
 public static string RequiredFaces(string shape)=>shape=="triangle"?"FLR":"FLRB";
 public static double HorizontalFieldOfView(string shape)=>shape=="triangle"?120:90;
 public static double YawDegrees(string shape,string face)=>face=="L"?-HorizontalFieldOfView(shape):face=="R"?HorizontalFieldOfView(shape):face=="B"?180:0;
 public static double VerticalFieldOfView(string shape,int width,int height)=>2*Math.Atan(Math.Tan(HorizontalFieldOfView(shape)*Math.PI/360)*height/width)*180/Math.PI;
 public static List<string> Validate(MonitorLayoutConfig layout) {
  var errors=new List<string>();if(layout==null||!layout.enabled)return errors;
  if(layout.shape!="triangle"&&layout.shape!="cuboid")errors.Add("Choose triangle or cuboid monitor geometry.");
  string required=RequiredFaces(layout.shape);var faces=layout.faces??new List<MonitorFaceConfig>();
  if(faces.Count!=required.Length||faces.Any(f=>f==null)||string.Concat(faces.Where(f=>f!=null).Select(f=>f.face).OrderBy(f=>f))!=new string(required.OrderBy(c=>c).ToArray()))errors.Add("Map each required monitor face exactly once.");
  foreach(var f in faces.Where(f=>f!=null)) {
   if(f.targetDisplay<0||f.targetDisplay>7)errors.Add("Native monitor output must be between 0 and 7.");
   if(f.width<1||f.height<1||f.width>32768||f.height>32768)errors.Add("Monitor dimensions must be 1–32768 pixels.");
   if(f.orientation!="landscape"&&f.orientation!="portrait"||f.orientation=="landscape"&&f.width<f.height||f.orientation=="portrait"&&f.height<f.width)errors.Add("Monitor orientation and dimensions must agree.");
  }
  if(faces.Where(f=>f!=null).Select(f=>f.targetDisplay).Distinct().Count()!=faces.Count)errors.Add("Monitor faces need separate outputs.");return errors;
 }
}
