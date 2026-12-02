#!/usr/bin/env python3
"""Exercise the production converter process, cancellation and GLB preflight with Unity's Mono.

The fake Blender tests process orchestration, not Blender's exporter or rendering.
Use BlenderImportValidation.Run in a disposable Unity project for real conversion/import.
"""
import argparse
import json
from pathlib import Path
import os
import struct
import subprocess
import tempfile
from test_replay_scene_isolation import declaration

ROOT = Path(__file__).resolve().parents[1]
HARNESS = r'''
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
class Regression {
 sealed class CancelOnResume : SynchronizationContext {
  private readonly CancellationTokenSource cancellation;
  public CancelOnResume(CancellationTokenSource cancellation) { this.cancellation=cancellation; }
  public override void Post(SendOrPostCallback resume,object state) {
   cancellation.Cancel();
   ThreadPool.QueueUserWorkItem(_=>resume(state));
  }
 }
 static int checks;
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
 static void Main(string[] args){Run(args[0]).GetAwaiter().GetResult();}
 static async Task Run(string folder){
  string source=Path.Combine(folder,"model 'quoted' with spaces.blend"), root=Path.Combine(folder,"profile"), script="# fixture";
  File.WriteAllText(source,"original source");
  string ok=Path.Combine(folder,"success"), fail=Path.Combine(folder,"failure"), slow=Path.Combine(folder,"slow"), invalid=Path.Combine(folder,"invalid");
  string output=await BlenderModelImporter.ConvertAsync(ok,source,"",root,script,CancellationToken.None);
  Check(File.Exists(output)&&output.EndsWith(".glb"),"Conversion publishes a portable GLB");
  Check(File.ReadAllText(source)=="original source","Source remains unchanged");
  string second=await BlenderModelImporter.ConvertAsync(ok,source,"",root,script,CancellationToken.None);
  Check(second!=output&&File.Exists(output),"Reimports never overwrite an existing model");
  int baseline=Directory.GetFiles(root,"*.glb",SearchOption.AllDirectories).Length;
  foreach(string executable in new[]{fail,invalid}){
   bool rejected=false;try{await BlenderModelImporter.ConvertAsync(executable,source,"",root,script,CancellationToken.None);}catch(Exception e){rejected=e.Message.Contains(executable==fail?"fixture conversion error":"Invalid GLB");}
   Check(rejected,"Failed/invalid export reports the relevant error");
  }
  bool timedOut=false;try{await BlenderModelImporter.ConvertAsync(slow,source,"",root,script,CancellationToken.None,100);}catch(TimeoutException){timedOut=true;}
  Check(timedOut,"A stalled process times out");
  using(var cancel=new CancellationTokenSource()){
   cancel.CancelAfter(150);bool cancelled=false;
   try{await BlenderModelImporter.ConvertAsync(slow,source,"",root,script,cancel.Token);}catch(OperationCanceledException){cancelled=true;}
   Check(cancelled,"Cancel interrupts the conversion process");
  }
  using(var cancel=new CancellationTokenSource()){
   var previous=SynchronizationContext.Current;
   Task<string> publishing;
   try {
    SynchronizationContext.SetSynchronizationContext(new CancelOnResume(cancel));
    publishing=BlenderModelImporter.ConvertAsync(ok,source,"",root,script,cancel.Token);
   } finally { SynchronizationContext.SetSynchronizationContext(previous); }
   bool cancelled=false;
   try{await publishing;}catch(OperationCanceledException){cancelled=true;}
   Check(cancelled,"Cancellation after the worker finishes stops publication");
  }
  Check(Directory.GetFiles(root,"*.glb",SearchOption.AllDirectories).Length==baseline,"Failures publish no model");
  Check(Directory.GetFiles(root,"*.tmp",SearchOption.AllDirectories).Length==0,"Failures leave no partial import files");
  foreach(string executable in new[]{"",Path.Combine(folder,"absent")}){
   bool rejected=false;try{await BlenderModelImporter.ConvertAsync(executable,source,"",root,script,CancellationToken.None);}catch(ArgumentException e){rejected=e.Message.Contains("Blender was not found");}
   Check(rejected,"Missing Blender has actionable guidance");
  }
  Console.WriteLine("PASS: "+checks+" production Blender conversion process checks (no renderer claim).");
 }
}
'''


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--unity', type=Path, required=True, help='Unity Editor installation root containing Data')
    args = parser.parse_args()
    mono = args.unity / 'Data/MonoBleedingEdge/bin'
    newtonsoft = args.unity / 'Data/Managed/Newtonsoft.Json.dll'
    production = (ROOT/'Assets/Scripts/ExternalModelLibrary.cs').read_text()
    preflight = declaration(production, 'public static void ValidateEmbeddedGlb(')
    with tempfile.TemporaryDirectory(prefix='matrex-blender-test-') as directory:
        folder = Path(directory)
        doc = json.dumps({'asset': {'version': '2.0'}}).encode()
        doc += b' ' * (-len(doc) % 4)
        (folder/'fixture.glb').write_bytes(struct.pack('<5I',0x46546c67,2,20+len(doc),len(doc),0x4e4f534a)+doc)
        shared = '#!/usr/bin/python3\nimport sys,pathlib,time\nargs=sys.argv[sys.argv.index("--")+1:]\nassert len(args)==3 and pathlib.Path(args[0]).name=="model \'quoted\' with spaces.blend"\n'
        scripts = {'success': 'pathlib.Path(args[1]).write_bytes((pathlib.Path(__file__).parent/"fixture.glb").read_bytes())',
                   'failure': 'sys.stderr.write("fixture conversion error\\n");sys.exit(2)',
                   'invalid': 'pathlib.Path(args[1]).write_bytes(b"invalid")', 'slow': 'time.sleep(30)'}
        for name, body in scripts.items():
            path=folder/name;path.write_text(shared+body+'\n');path.chmod(0o755)
        (folder/'Newtonsoft.Json.dll').write_bytes(newtonsoft.read_bytes())
        (folder/'Regression.cs').write_text('using System;using System.IO;using System.Linq;using System.Text;using Newtonsoft.Json.Linq;\nstatic class ExternalModelLibrary {'+preflight+'}\n')
        (folder/'Harness.cs').write_text(HARNESS)
        subprocess.run([str(mono/'mcs'), '-langversion:latest', '-r:'+str(args.unity/'Data/MonoBleedingEdge/lib/mono/4.5/Facades/netstandard.dll'), '-r:'+str(folder/'Newtonsoft.Json.dll'), '-out:'+str(folder/'test.exe'), str(folder/'Regression.cs'), str(folder/'Harness.cs'),str(ROOT/'Assets/Scripts/BlenderModelImporter.cs')],check=True)
        subprocess.run([str(mono/'mono'),str(folder/'test.exe'),str(folder)],check=True,timeout=30)

if __name__ == '__main__':
    main()
