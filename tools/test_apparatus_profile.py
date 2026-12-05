#!/usr/bin/env python3
"""Exercise the production apparatus JSON model without Unity, hardware or native apps."""
from pathlib import Path
from xml.sax.saxutils import escape
import os
import re
import subprocess
import tempfile

from _dotnet_test_env import find_dotnet, find_newtonsoft

ROOT = Path(__file__).resolve().parents[1]
PROGRAM = r'''
using System;
using System.Collections.Generic;
using System.Linq;
using ConfigurationUI;
using Newtonsoft.Json.Linq;

static class DisplaySummaryHelper
{
    public static string SummarizeDisplays(JObject systemRoot, int cliDisplayFallback)
    {
        var rigs = DesktopApparatusProfile.Rigs(systemRoot).ToList();
        if (rigs.Count == 0)
        {
            int fallback = DesktopApparatusProfile.OutputDisplay(systemRoot, null, cliDisplayFallback);
            return $"Display {fallback + 1} · no configured camera faces";
        }
        return string.Join("\n",
            rigs.GroupBy(r => DesktopApparatusProfile.OutputDisplay(systemRoot, r, cliDisplayFallback))
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    int faces = g.Sum(r => DesktopApparatusProfile.Order(r).Length);
                    return faces == 0
                        ? $"Display {g.Key + 1} · no configured camera faces"
                        : $"Display {g.Key + 1} · {faces} configured camera faces";
                }));
    }
}

static class Regression {
 static int checks;
 static void Check(bool value,string message){checks++;if(!value)throw new Exception(message);}
 static JObject Demo()=>JObject.Parse("{\"desktopQuickStart\":{\"version\":1,\"demo\":true},\"unknownRoot\":{\"keep\":9},\"configs\":[{\"vrId\":\"VR1\",\"speciesName\":\"Drosophila\",\"closedLoopMode\":\"Rekkefly\",\"desktopPreview\":true,\"displayOrder\":\"F\",\"ledPanelWidth\":3024,\"ledPanelHeight\":1898,\"startRow\":0,\"startCol\":0,\"horizontal\":true,\"zmqAddress\":\"127.0.0.1\",\"zmqPort\":9871,\"targetDisplay\":0,\"unknownRig\":\"keep\",\"tracker\":{\"configFile\":\"native-calibration.toml\"}}]}");
 static void Main(){
  Check(!DesktopApparatusProfile.IsConfigured(null),"null treated configured");
  Check(!DesktopApparatusProfile.IsConfigured(JObject.Parse("{\"apparatusConfiguration\":\"unknown future value\"}")),"malformed marker accepted");
  var legacyDisplay=Demo();((JObject)legacyDisplay["configs"][0]).Remove("targetDisplay");legacyDisplay["targetDisplay"]=2;
  Check(DesktopApparatusProfile.OutputDisplay(legacyDisplay,(JObject)legacyDisplay["configs"][0])==2&&DesktopApparatusProfile.MonitorCount(legacyDisplay)==3,"legacy display fallback differs between model and inventory");
  Check(DesktopApparatusProfile.OutputDisplay(legacyDisplay,(JObject)legacyDisplay["configs"][0],4)==4,"resolved CLI fallback ignored");
  legacyDisplay["configs"][0]["targetDisplay"]=0;
  Check(DesktopApparatusProfile.OutputDisplay(legacyDisplay,(JObject)legacyDisplay["configs"][0],4)==0,"explicit primary display loses to fallback");
  var summarySystem=JObject.Parse("{\"targetDisplay\":0,\"configs\":[{\"vrId\":\"VR1\",\"targetDisplay\":1,\"displayOrder\":\"DRBLFU\"},{\"vrId\":\"VR2\",\"targetDisplay\":1,\"displayOrder\":\"F\"},{\"vrId\":\"VR3\",\"displayOrder\":\"RBLF\"}]}");
  Check(DisplaySummaryHelper.SummarizeDisplays(summarySystem,0)=="Display 1 · 4 configured camera faces\nDisplay 2 · 7 configured camera faces","summary does not group actual outputs/count each display's faces in human numbering");
  Check(DisplaySummaryHelper.SummarizeDisplays(summarySystem,3)=="Display 2 · 7 configured camera faces\nDisplay 4 · 4 configured camera faces","summary ignores effective CLI fallback for omitted rig displays");
  Check(DisplaySummaryHelper.SummarizeDisplays(new JObject(),2)=="Display 3 · no configured camera faces","empty summary misreports fallback output or uses zero-based display numbering");
  ((JObject)legacyDisplay["configs"][0]).Remove("targetDisplay");DesktopApparatusProfile.Begin(legacyDisplay,"led",false);DesktopApparatusProfile.ResizeRigs(legacyDisplay,2);
  Check(DesktopApparatusProfile.MonitorCount(legacyDisplay)==3&&DesktopApparatusProfile.Validate(legacyDisplay).Count==0&&(int)legacyDisplay["configs"][1]["startRow"]==1,"legacy omitted display differs in setup validation or resize packing");
  var cliDisplay=Demo();((JObject)cliDisplay["configs"][0]).Remove("targetDisplay");cliDisplay["targetDisplay"]=1;
  DesktopApparatusProfile.Begin(cliDisplay,"led",false,0);
  Check(DesktopApparatusProfile.MonitorCount(cliDisplay,0)==1&&DesktopApparatusProfile.Validate(cliDisplay,0).Count==0,"CLI primary output rejected against global second-display fallback");
  Check(DesktopApparatusProfile.Validate(cliDisplay).Any(e=>e.Contains("exceeds the configured display count")),"CLI regression fixture no longer distinguishes the root fallback");
  cliDisplay["configs"][0]["targetDisplay"]=1;
  Check(DesktopApparatusProfile.Validate(cliDisplay,0).Any(e=>e.Contains("exceeds the configured display count")),"explicit per-rig output was hidden by CLI fallback during validation");
  ((JObject)cliDisplay["configs"][0]).Remove("targetDisplay");DesktopApparatusProfile.Complete(cliDisplay,0);
  Check(DesktopApparatusProfile.IsConfigured(cliDisplay),"hardware completion revalidated against the wrong display fallback");
  ((JObject)cliDisplay[DesktopApparatusProfile.MarkerName]).Remove("monitorCount");
  Check(DesktopApparatusProfile.MonitorCount(cliDisplay,3)==4,"display inventory ignored effective CLI fallback");
  var original=Demo();var copy=(JObject)original.DeepClone();var before=original.ToString();
  DesktopApparatusProfile.Begin(copy,"led",true);
  Check(original.ToString()==before,"source demo changed by clone transaction");
  Check(!DesktopApparatusProfile.IsConfigured(copy),"draft prematurely completed");
  Check(copy["desktopQuickStart"]==null,"hardware keeps demo marker");
  var rig=(JObject)copy["configs"][0];
  Check((int)rig["ledPanelWidth"]==128&&(int)rig["ledPanelHeight"]==128,"fresh LED defaults not 128");
  Check((string)rig["displayOrder"]=="DRBLFU"&&!(bool)rig["desktopPreview"],"fresh LED camera allowlist wrong");
  Check((string)rig["unknownRig"]=="keep"&&(int)copy["unknownRoot"]["keep"]==9,"unknown fields lost");
  Check((string)rig["tracker"]["configFile"]=="native-calibration.toml","existing native calibration changed");
  DesktopApparatusProfile.ResizeRigs(copy,4);
  var rows=DesktopApparatusProfile.Rigs(copy).ToList();
  Check(rows.Count==4,"VR count wrong");
  Check(rows.Select(r=>(string)r["vrId"]).Distinct().Count()==4,"VR identities collide");
  Check(rows.Select(r=>(int)r["zmqPort"]).Distinct().Count()==4,"new local inputs collide");
  Check(rows.Skip(1).All(r=>r["tracker"]==null),"new rigs reused another rig's calibration file");
  Check(rows.Select(r=>(int)r["startRow"]).SequenceEqual(new[]{0,1,2,3}),"new LED strips overlap");
  Check(DesktopApparatusProfile.Validate(copy).Count==0,"valid LED setup rejected");
  DesktopApparatusProfile.Complete(copy);
  Check(DesktopApparatusProfile.IsConfigured(copy),"completed marker absent");
  Check(DesktopApparatusProfile.ShouldPrepareCompanions(copy),"fresh setup does not opt into native trackers");
  Check(DesktopApparatusProfile.LocalNativeTracker(rows[0]),"an explicit calibration can be used for installed local tracking");
  Check(DesktopApparatusProfile.LocalNativeTracker(rows[1]),"eligible local modern rig omitted");
  rows[1]["zmqAddress"]="192.0.2.1";
  Check(!DesktopApparatusProfile.LocalNativeTracker(rows[1]),"remote tracker would spawn locally");
  rows[1]["zmqAddress"]="localhost";rows[1]["closedLoopMode"]="FicTrac";
  Check(!DesktopApparatusProfile.LocalNativeTracker(rows[1]),"legacy tracker replaced without operator choice");
  DesktopApparatusProfile.SetMovement(copy,"walking");
  Check(rows.All(r=>(string)r["closedLoopMode"]=="Hejjetrac"),"walking choice not reflected in system JSON");
  DesktopApparatusProfile.SetOrder(rows[0]," rblf ");
  Check(DesktopApparatusProfile.Order(rows[0])=="RBLF","four-face order normalization wrong");
  bool rejected=false;try{DesktopApparatusProfile.SetOrder(rows[0],"FF");}catch(ArgumentException){rejected=true;}
  Check(rejected&&DesktopApparatusProfile.Order(rows[0])=="RBLF","invalid order changed renderer layout");
  rows[1]["tracker"]=new JObject {["configFile"]="rig-2.txt"};
  rows[2]["tracker"]=new JObject {["configFile"]="rig-3.txt"};
  rows[2]["zmqPort"]=9872;
  Check(DesktopApparatusProfile.Validate(copy).Any(e=>e.Contains("same tracker endpoint")),"localhost aliases hid duplicate native bindings");
  copy[DesktopApparatusProfile.MarkerName][DesktopApparatusProfile.LaunchInstalledKey]=false;
  Check(!DesktopApparatusProfile.Validate(copy).Any(e=>e.Contains("same tracker endpoint"))&&DesktopApparatusProfile.SharedInputWarnings(copy).Count>0,"intentional external shared input was rejected or hidden");
  copy[DesktopApparatusProfile.MarkerName][DesktopApparatusProfile.LaunchInstalledKey]=true;rows[2]["zmqAddress"]="192.0.2.1";
  Check(!DesktopApparatusProfile.Validate(copy).Any(e=>e.Contains("same tracker endpoint")),"independent remote host incorrectly collides");
  DesktopApparatusProfile.ResizeRigs(copy,2);
  Check(DesktopApparatusProfile.Rigs(copy).Count()==2&&(string)copy["configs"][0]["tracker"]["configFile"]=="native-calibration.toml","resize lost retained calibration");
  var imported=Demo();imported.Remove("desktopQuickStart");var calibration=imported["configs"][0]["tracker"].ToString();
  DesktopApparatusProfile.Begin(imported,"led",false);
  Check((int)imported["configs"][0]["ledPanelWidth"]==3024,"imported geometry silently reset");
  Check(imported["configs"][0]["tracker"].ToString()==calibration,"imported calibration normalized");
  Check(!DesktopApparatusProfile.ShouldPrepareCompanions(imported),"imported external workflow auto-launches apps");
  DesktopApparatusProfile.SetPresentation(copy,"desktop");
  Check(DesktopApparatusProfile.Rigs(copy).All(r=>(bool)r["desktopPreview"]&&(string)r["displayOrder"]=="F"),"single-monitor preview does not render a single full view");
  Check(DesktopApparatusProfile.Validate(copy).Any(e=>e.Contains("separate output displays")),"multiple desktop VRs share a full-screen output without warning");
  copy["configs"][1]["targetDisplay"]=1;
  Check(DesktopApparatusProfile.Validate(copy).Any(e=>e.Contains("exceeds the configured display count")),"output index ignores declared display count");
  copy[DesktopApparatusProfile.MarkerName]["monitorCount"]=2;
  Check(!DesktopApparatusProfile.Validate(copy).Any(e=>e.Contains("separate output displays")||e.Contains("exceeds the configured display count")),"separate declared desktop outputs rejected");
  var remembered=Demo();DesktopApparatusProfile.Begin(remembered,"led",true);remembered["configs"][0]["displayOrder"]="BRFL";
  string same=remembered.ToString();DesktopApparatusProfile.SetPresentation(remembered,"led");Check(remembered.ToString()==same,"selected presentation click creates an unintended edit");
  DesktopApparatusProfile.SetPresentation(remembered,"desktop");DesktopApparatusProfile.SetPresentation(remembered,"desktop");DesktopApparatusProfile.SetPresentation(remembered,"led");
  Check((string)remembered["configs"][0]["displayOrder"]=="BRFL","monitor mode erased the retained calibrated LED face order");
  Check((string)remembered["configs"][0]["tracker"]["configFile"]=="native-calibration.toml"&&(string)remembered["configs"][0]["unknownRig"]=="keep","presentation roundtrip changed calibration or extension fields");
  var mixed=Demo();DesktopApparatusProfile.Begin(mixed,"led",true);mixed["configs"][0]["ledPanelHeight"]=128;DesktopApparatusProfile.ResizeRigs(mixed,2);mixed["configs"][1]["ledPanelHeight"]=64;mixed["configs"][1]["startRow"]=2;DesktopApparatusProfile.ResizeRigs(mixed,3);
  Check((int)mixed["configs"][2]["startRow"]>=3,"mixed panel sizes overlap after adding rig");
  Check(DesktopApparatusProfile.FaceName('U')=="Up"&&DesktopApparatusProfile.FaceName('D')=="Down","face labels differ from renderer letters");
  string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"matrex-starter-fork-"+Guid.NewGuid().ToString("N"));System.IO.Directory.CreateDirectory(folder);
  try {
   string reference="QuickStart/flying-night-sky-demo/night-sky.json",path=System.IO.Path.Combine(folder,reference);System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
   var environment=JObject.Parse("{\"closedLoopPosition\":false,\"autopilotEnabled\":true,\"objects\":[]}");System.IO.File.WriteAllText(path,environment.ToString());string originalBytes=System.IO.File.ReadAllText(path);
   var sequence=new JObject {["autoStart"]=false,["sequences"]=new JArray(new JObject {["sceneName"]="Choice_Selwyn",["duration"]=600,["parameters"]=new JObject {["configFile"]=reference}})};
   var fork=ApparatusStarterFiles.Fork(sequence,folder,(r,scene)=>environment,sequence,environment);
   Check(fork.FactoryStarter&&fork.CopiedSources.Count==1,"factory starter was not recognized");
   Check(System.IO.File.ReadAllText(path)==originalBytes,"fork rewrote the source demo experiment");
   var saved=JObject.Parse(System.IO.File.ReadAllText(fork.SequencePath));Check(((string)saved["sequences"][0]["parameters"]["configFile"]).StartsWith("Apparatus/Experiments/"),"daily sequence still references demo files");
   Check(ApparatusStarterFiles.Fingerprint(JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,fork.ExperimentReference))))==ApparatusStarterFiles.Fingerprint(environment),"fork changed experiment settings");
   var edited=(JObject)environment.DeepClone();edited["operatorSetting"]=17;string second=System.IO.Path.Combine(folder,"edited");System.IO.Directory.CreateDirectory(second);
   var customized=ApparatusStarterFiles.Fork(sequence,second,(r,scene)=>edited,sequence,environment);Check(!customized.FactoryStarter,"edited starter would receive automatic motion defaults");
   var importedSequence=(JObject)sequence.DeepClone();importedSequence["sequences"][0]["parameters"]["configFile"]="Experiments/operator-authored.json";string third=System.IO.Path.Combine(folder,"imported");System.IO.Directory.CreateDirectory(third);
   var external=ApparatusStarterFiles.Fork(importedSequence,third,(r,scene)=>throw new Exception("custom reference must not be read or copied"),sequence,environment);
   Check(external.CopiedSources.Count==0&&!external.FactoryStarter&&(string)JObject.Parse(System.IO.File.ReadAllText(external.SequencePath))["sequences"][0]["parameters"]["configFile"]=="Experiments/operator-authored.json","imported experiment references were rewritten");
  } finally { System.IO.Directory.Delete(folder,true); }

  Console.WriteLine("PASS: "+checks+" apparatus profile checks; no hardware or native apps launched.");
 }
}
'''


def main():
    dotnet = find_dotnet()
    if not dotnet:
        raise SystemExit("A local .NET SDK is required.")
    newtonsoft = find_newtonsoft(ROOT)
    if newtonsoft is None:
        raise SystemExit("Open the project in Unity once so Library/PackageCache contains Newtonsoft.Json.dll.")
    version = max(map(int, re.findall(r"^(\d+)\.", subprocess.check_output([dotnet, "--list-sdks"], text=True), re.M)))

    with tempfile.TemporaryDirectory(prefix="matrex-apparatus-model-") as folder:
        temporary = Path(folder)
        environment = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
        (temporary / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>")
        (temporary / "Program.cs").write_text(PROGRAM, encoding="utf-8")
        project = temporary / "Regression.csproj"
        compile_files = [
            ROOT / "Assets/Scripts/ConfigurationUI/DesktopApparatusProfile.cs",
            ROOT / "Assets/Scripts/NativeMonitorLayout.cs",
            ROOT / "Assets/Scripts/ConfigurationUI/MonitorCalibrationProfile.cs",
            ROOT / "Assets/Scripts/ConfigurationUI/ApparatusStarterFiles.cs",
            ROOT / "Assets/Scripts/ConfigurationUI/LosslessJson.cs",
        ]
        includes = "".join(f'<Compile Include="{escape(str(p))}" />' for p in compile_files)
        project.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f"<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>"
            f'<ItemGroup><Reference Include="Newtonsoft.Json"><HintPath>{escape(str(newtonsoft))}</HintPath></Reference>{includes}</ItemGroup>'
            f"</Project>"
        )
        result = subprocess.run(
            [dotnet, "build", str(project), "--configfile", str(temporary / "NuGet.Config"), "-p:UseSharedCompilation=false", "-v:q"],
            env=environment,
            capture_output=True,
            text=True,
        )
        if result.returncode:
            raise SystemExit(result.stdout + result.stderr)
        subprocess.run([dotnet, str(temporary / f"bin/Debug/net{version}.0/Regression.dll")], env=environment, check=True)


if __name__ == "__main__":
    main()
