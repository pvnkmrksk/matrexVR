#!/usr/bin/env python3
"""Run production library persistence and embedded-model checks with Unity Mono."""
import argparse
import json
from pathlib import Path
import struct
import subprocess
import tempfile
from test_replay_scene_isolation import declaration

ROOT=Path(__file__).resolve().parents[1]
HARNESS=r'''
using System;using System.IO;using System.Linq;
class Regression {
 static int checks;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
 static void Main(string[] args){
  string folder=args[0],config=Path.Combine(folder,"Config"),source=Path.Combine(folder,"external.GLB");
  byte[] original=File.ReadAllBytes(source);
  string saved=CustomModelLibrary.Save(config,source,"My locust");
  Check(saved=="Models/Library/My locust.glb","Portable named relative reference");
  Check(CustomModelLibrary.Label(saved)=="Saved · My locust","Friendly picker name");
  Check(File.ReadAllBytes(Path.Combine(config,saved)).SequenceEqual(original),"Model is copied without modification");
  File.Delete(source);
  Check(File.Exists(Path.Combine(config,saved)),"Saved model survives deleting the original");
  bool duplicate=false;try{CustomModelLibrary.Save(config,saved,"my LOCUST");}catch(IOException){duplicate=true;}
  Check(duplicate&&File.ReadAllBytes(Path.Combine(config,saved)).SequenceEqual(original),"Duplicate names cannot overwrite saved models");
  string again=CustomModelLibrary.Save(config,saved,"Second locust");
  Check(File.Exists(Path.Combine(config,again)),"A relative library model can be reused");
  foreach(string name in new[]{"","../escape","a/b","a\\b","a:b",".","..",new string('a',81)}){
   bool invalid=false;try{CustomModelLibrary.Save(config,saved,name);}catch(ArgumentException){invalid=true;}
   Check(invalid,"Invalid name rejected: "+name);
  }
  File.WriteAllText(source,"invalid");bool rejected=false;try{CustomModelLibrary.Save(config,source,"Broken");}catch(Exception){rejected=true;}
  Check(rejected&&!File.Exists(Path.Combine(config,"Models/Library/Broken.glb")),"Invalid model publishes no library entry");
  Check(!Directory.GetFiles(Path.Combine(config,"Models/Library"),"*.tmp").Any(),"No partial saved files");
  Console.WriteLine("PASS: "+checks+" production custom-model library checks.");
 }
}
'''

def main():
 parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--unity',type=Path,required=True);args=parser.parse_args()
 mono=args.unity/'Data/MonoBleedingEdge/bin'
 method=declaration((ROOT/'Assets/Scripts/ExternalModelLibrary.cs').read_text(),'public static void ValidateEmbeddedGlb(')
 with tempfile.TemporaryDirectory(prefix='matrex-model-library-') as temp:
  folder=Path(temp);doc=json.dumps({'asset':{'version':'2.0'}}).encode();doc+=b' '*(-len(doc)%4)
  (folder/'external.GLB').write_bytes(struct.pack('<5I',0x46546c67,2,20+len(doc),len(doc),0x4e4f534a)+doc)
  (folder/'Newtonsoft.Json.dll').write_bytes((args.unity/'Data/Managed/Newtonsoft.Json.dll').read_bytes())
  (folder/'Preflight.cs').write_text('using System;using System.IO;using System.Linq;using System.Text;using Newtonsoft.Json.Linq;static class ExternalModelLibrary{'+method+'}')
  (folder/'Harness.cs').write_text(HARNESS)
  subprocess.run([str(mono/'mcs'),'-langversion:latest','-r:'+str(args.unity/'Data/MonoBleedingEdge/lib/mono/4.5/Facades/netstandard.dll'),'-r:'+str(folder/'Newtonsoft.Json.dll'),'-out:'+str(folder/'test.exe'),str(folder/'Preflight.cs'),str(folder/'Harness.cs'),str(ROOT/'Assets/Scripts/CustomModelLibrary.cs')],check=True)
  subprocess.run([str(mono/'mono'),str(folder/'test.exe'),str(folder)],check=True,timeout=20)
if __name__=='__main__':main()
