#!/usr/bin/env python3
"""Exercise production desktop profile initialization without Unity or native apps."""
from pathlib import Path
from xml.sax.saxutils import escape
import json
import os
import re
import shutil
import subprocess
import tempfile


ROOT = Path(__file__).resolve().parents[1]
STUBS = r'''
using System;
using System.IO;
using Newtonsoft.Json.Linq;
namespace UnityEngine {
    public enum RuntimeInitializeLoadType { SubsystemRegistration }
    public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType kind) {} }
    public static class Application { public static bool isEditor; public static string streamingAssetsPath, persistentDataPath, dataPath; }
    public struct Resolution { public int width, height; }
    public static class Screen { public static Resolution currentResolution = new Resolution {width=3024,height=1964}; }
    public static class Debug { public static void LogWarning(string message) { Console.Error.WriteLine(message); } }
    public struct Vector3 {
        public float x,y,z;
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3 {x=a.x-b.x,y=a.y-b.y,z=a.z-b.z};
    }
    public sealed class TerrainData { public Vector3 size; }
    public sealed class Transform { public Vector3 position; }
    public sealed class Terrain {
        public static Terrain[] activeTerrains = new Terrain[0];
        public TerrainData terrainData; public Transform transform;
        public float SampleHeight(Vector3 position) => 0;
    }
}
namespace ConfigurationUI {
    public sealed class Document { public JObject Root; public string Path; }
    public sealed class ConfigWorkspace {
        public Document System;
        public void SelectPrimary(string kind,string path) {}
        public void RefreshReferences() {}
    }
}
public static class Regression {
    static void Check(bool value,string message) { if(!value)throw new Exception(message); }
    static void CheckDefault(string install, string assets, string persistent, string kind)
    {
        bool mac = kind != "windows-linux";
        string data = mac ? Path.Combine(install, "MATREX VR.app", "Contents") : Path.Combine(install, "MATREX VR_Data");
        Directory.CreateDirectory(data);
        Directory.CreateDirectory(persistent);
        UnityEngine.Application.dataPath = data;
        UnityEngine.Application.persistentDataPath = persistent;
        UnityEngine.Application.streamingAssetsPath = assets;
        string local = Path.Combine(install, "Config");
        string legacy = Path.Combine(persistent, "Config");
        string external = Path.Combine(persistent, "external.json");
        File.WriteAllText(external, "{}");
        Directory.CreateDirectory(Path.Combine(legacy, "Desktop"));
        File.WriteAllText(Path.Combine(legacy, "system_config.json"), "{\"legacyCalibration\":1}");
        File.WriteAllText(Path.Combine(legacy, "sequenceConfig.json"), "{\"legacySequence\":1}");
        File.WriteAllText(Path.Combine(legacy, "custom.json"), "{\"custom\":1}");
        string remembered = Path.Combine(legacy, "Desktop", "workspace.json");
        string original = new JObject { ["systemFile"] = Path.Combine(legacy, "custom.json"), ["sequenceFile"] = external }.ToString();
        File.WriteAllText(remembered, original);
        if (kind == "existing") {
            Directory.CreateDirectory(local);
            File.WriteAllText(Path.Combine(local, "system_config.json"), "{\"portableCalibration\":7}");
        }
        if (kind == "protected") {
            File.WriteAllText(local, "prevent directory creation");
            File.WriteAllText(Path.Combine(install, "RunData"), "prevent directory creation");
        }
        string active = RuntimePaths.ConfigRoot;
        if (kind == "protected")
            Check(active.StartsWith(Path.Combine(persistent,"Installations") + Path.DirectorySeparatorChar) &&
                Path.GetDirectoryName(active) == Path.GetDirectoryName(RuntimePaths.RunDataRoot), "protected fallback must be scoped to this build");
        else Check(active == local && RuntimePaths.RunDataRoot == Path.Combine(install,"RunData"), "wrong portable defaults");
        Check(DesktopQuickStart.InitialSelection(out var system, out var sequence), "missing initial desktop selection");
        if (kind == "existing") {
            Check(File.ReadAllText(Path.Combine(active,"system_config.json")) == "{\"portableCalibration\":7}", "local calibration overwritten");
            Check(!File.Exists(Path.Combine(active,"custom.json")), "existing local profile was mixed with shared settings");
            Check(system == Path.Combine(active, "system_config.json") && sequence == Path.Combine(active,"sequenceConfig.json"), "existing portable defaults did not open");
        } else {
            Check(File.ReadAllText(Path.Combine(active,"system_config.json")) == "{\"legacyCalibration\":1}", "lost previous calibration");
            Check(File.ReadAllText(Path.Combine(active,"sequenceConfig.json")) == "{\"legacySequence\":1}", "lost previous sequence");
            Check(system == Path.Combine(active,"custom.json") && sequence == external, "imported workspace did not resolve correctly");
            Check(File.ReadAllText(remembered) == original, "previous workspace changed");
        }
        DesktopQuickStart.RememberWorkspace(Path.Combine(active,"system_config.json"), external);
        var saved = JObject.Parse(File.ReadAllText(Path.Combine(active,"Desktop","workspace.json")));
        Check((string)saved["systemFile"] == "system_config.json" && (string)saved["sequenceFile"] == external, "workspace paths must survive moving the build");
        Console.WriteLine(kind + ": native default, calibration and workspace passed");
    }
    public static void Main(string[] args) {
        if(args[0]=="--profile-default-test") { CheckDefault(args[1],args[2],args[3],args[4]); return; }
        string profile=args[1], assets=args[5], kind=args[6];
        string installations=Path.Combine(Path.GetDirectoryName(profile),"installations-"+kind);
        string macData=Path.Combine(installations,"first","MATREX VR.app","Contents");
        string macRuns=RuntimePaths.DefaultRecordingRoot(macData,profile,false);
        Check(macRuns==Path.Combine(installations,"first","RunData"),"Mac data must be in RunData beside the bundle");
        string secondRuns=RuntimePaths.DefaultRecordingRoot(Path.Combine(installations,"second","MATREX VR.app","Contents"),profile,false);
        Check(macRuns!=secondRuns,"two installations must not share recording libraries");
        string windowsRuns=RuntimePaths.DefaultRecordingRoot(Path.Combine(installations,"windows","MATREX VR_Data"),profile,false);
        Check(windowsRuns==Path.Combine(installations,"windows","RunData"),"Windows/Linux data must be in RunData beside the player");
        string oldNamedRoot=Path.Combine(installations,"first","MATREX VR RunData");
        string previousProfileRoot=Path.Combine(profile,"RunData");
        Directory.CreateDirectory(oldNamedRoot);
        Directory.CreateDirectory(previousProfileRoot);
        string oldRecording=Path.Combine(oldNamedRoot,"saved.csv");File.WriteAllText(oldRecording,"original bytes");
        string[] library=RuntimePaths.FindReplayLibraryRoots(macRuns,null,macData,profile,false);
        Check(Array.IndexOf(library,macRuns)==0,"active RunData must lead replay discovery");
        Check(Array.IndexOf(library,oldNamedRoot)>=0,"replay must discover old named recording folders without making them the new target");
        Check(Array.IndexOf(library,previousProfileRoot)>=0,"replay must discover older shared profile recordings");
        Check(File.ReadAllText(oldRecording)=="original bytes","discovery modified the old recording");
        string protectedParent=Path.Combine(installations,"protected");Directory.CreateDirectory(protectedParent);
        File.WriteAllText(Path.Combine(protectedParent,"RunData"),"read-only-install simulation");
        string protectedData=Path.Combine(protectedParent,"MATREX VR.app","Contents");
        string fallback=RuntimePaths.DefaultRecordingRoot(protectedData,profile,false);
        Check(fallback.StartsWith(Path.Combine(profile,"Installations")),"unwritable installation must have a scoped fallback");
        Check(fallback==RuntimePaths.DefaultRecordingRoot(protectedData,profile,false),"fallback installation identity must be stable");
        Check(RuntimePaths.DefaultRecordingRoot(macData,profile,true)==Path.Combine(macData,"RunData"),"Editor recording path must stay unchanged");
        UnityEngine.Application.isEditor=kind=="editor";
        UnityEngine.Application.streamingAssetsPath=assets;
        UnityEngine.Application.persistentDataPath=Path.GetDirectoryName(profile);
        UnityEngine.Application.dataPath=Path.GetDirectoryName(assets);
        Check(RuntimePaths.ConfigRoot==Path.GetFullPath(profile),"wrong config root");
        Check(RuntimePaths.RunDataRoot==Path.GetFullPath(args[3]),"wrong recording root");
        string guide=Path.Combine(args[3],"README.md");
        Check(File.Exists(guide)==(kind!="editor"),"standalone RunData must contain the bundled guide");
        if(kind!="editor") {
            Check(File.ReadAllText(guide)=="recording guide\n","RunData guide differs from the bundled bytes");
            File.WriteAllText(guide,"existing operator guide");
            RuntimePaths.CopyRunDataReadme(args[3]);
            Check(File.ReadAllText(guide)=="existing operator guide","existing RunData guide was overwritten");
        }
        string system=File.ReadAllText(Path.Combine(profile,"system_config.json"));
        string sequence=File.ReadAllText(Path.Combine(profile,"sequenceConfig.json"));
        if(kind=="fresh") {
            Check(JObject.Parse(system)["desktopQuickStart"] is JObject,"new profile lacks ready desktop configuration");
            Check(JObject.Parse(sequence)["sequences"] is JArray rows && rows.Count==1,"new profile lacks starter sequence");
            Check(File.Exists(Path.Combine(profile,"QuickStart/flying-night-sky-demo/night-sky.json")),"starter world missing");
        } else {
            if(kind=="sequence-only"||kind=="both"||kind=="editor")Check(sequence=="{\"operatorSequence\":true}\n","operator sequence was changed");
            if(kind=="system-only"||kind=="both"||kind=="editor")Check(system=="{\"operatorSystem\":true}\n","operator system was changed");
            Check(!File.Exists(Path.Combine(profile,"QuickStart/flying-night-sky-demo/system.json")),"existing/partial profile unexpectedly reseeded");
        }
        Check(!File.Exists(Path.Combine(profile,"ignored.meta")),"Unity metadata copied into writable profile");
        Console.WriteLine(kind+": production profile initialization passed");
    }
}
'''


def main():
    dotnet = (shutil.which("dotnet") or ("/usr/local/share/dotnet/dotnet" if Path("/usr/local/share/dotnet/dotnet").is_file() else None))
    if not dotnet:
        raise SystemExit('A local .NET SDK is required.')
    sdk = subprocess.check_output([dotnet, '--list-sdks'], text=True)
    version = max(map(int, re.findall(r'^(\d+)\.', sdk, re.M)))
    newtonsoft = __import__("_dotnet_test_env").find_newtonsoft(ROOT)
    with tempfile.TemporaryDirectory(prefix='matrex-desktop-profile-') as folder:
        temporary = Path(folder)
        env = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1')
        (temporary / 'NuGet.Config').write_text('<configuration><packageSources><clear /></packageSources></configuration>')
        (temporary / 'Stubs.cs').write_text(STUBS)
        sources = ['Assets/Scripts/RuntimePaths.cs', 'Assets/Scripts/DesktopQuickStart.cs']
        items = ''.join(f'<Compile Include="{escape(str(ROOT / source))}" />' for source in sources)
        project = temporary / 'Regression.csproj'
        project.write_text(f'<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup><ItemGroup><Reference Include="Newtonsoft.Json"><HintPath>{escape(str(newtonsoft))}</HintPath></Reference>{items}</ItemGroup></Project>')
        result = subprocess.run([dotnet, 'build', str(project), '--configfile', str(temporary / 'NuGet.Config'), '-p:UseSharedCompilation=false', '-v:q'], env=env, capture_output=True, text=True)
        if result.returncode:
            raise SystemExit(result.stdout + result.stderr)
        assets = temporary / 'bundled'
        (assets / 'Templates').mkdir(parents=True)
        (assets / 'Templates/system_config.template.json').write_text('{"template":true}\n')
        (assets / 'system_config.json').write_text('{"bundledSystem":true}\n')
        (assets / 'sequenceConfig.json').write_text('{"bundledSequence":true}\n')
        (assets / 'RunData_README.md').write_text('recording guide\n')
        (assets / 'ignored.meta').write_text('Unity import metadata\n')
        rugosity = Path('Examples/Rugosity')
        active = 'terrain-following-over-flat-ground'
        retired = 'terrain-tilt-over-flat-ground'
        for slug in (active, retired):
            folder = assets / rugosity / slug
            folder.mkdir(parents=True)
            source = ROOT / 'Assets/StreamingAssets' / rugosity
            shutil.copyfile(source / f'sequence-{slug}.json', assets / rugosity / f'sequence-{slug}.json')
            for code in ('RR', 'RS', 'SR', 'SS'):
                shutil.copyfile(source / slug / f'{code}.json', folder / f'{code}.json')
        dll = temporary / f'bin/Debug/net{version}.0/Regression.dll'
        for kind in ('mac', 'windows-linux', 'protected', 'existing'):
            subprocess.run([dotnet, str(dll), '--profile-default-test', str(temporary / kind / 'Extracted Build'),
                            str(assets), str(temporary / kind / 'UserProfile'), kind], env=env, check=True)
        for kind in ('fresh', 'sequence-only', 'system-only', 'both', 'editor', 'forest-upgrade'):
            profile = temporary / kind
            profile.mkdir()
            if kind in ('system-only', 'both', 'editor'):
                (profile / 'system_config.json').write_text('{"operatorSystem":true}\n')
            if kind in ('sequence-only', 'both', 'editor'):
                (profile / 'sequenceConfig.json').write_text('{"operatorSequence":true}\n')
            if kind == 'forest-upgrade':
                edited_file = profile / rugosity / retired / 'RS.json'
                edited_file.parent.mkdir(parents=True)
                previous = json.loads((assets / rugosity / retired / 'RS.json').read_text())
                previous['rugosity']['clearanceCm'] = 2.3
                edited_file.write_text(json.dumps(previous, indent=4) + '\n')
                (profile / 'system_config.json').write_text('{"operatorSystem":true}\n')
                previous_sequence = assets / rugosity / f'sequence-{retired}.json'
                shutil.copyfile(previous_sequence, profile / 'sequenceConfig.json')
                remembered = profile / 'Desktop/workspace.json'
                remembered.parent.mkdir()
                remembered.write_text(json.dumps({'systemFile': str(profile / 'system_config.json'),
                                                  'sequenceFile': str(profile / 'sequenceConfig.json')}))
                preserved = {path: path.read_bytes() for path in profile.rglob('*.json')}
            subprocess.run([dotnet, str(dll), '--config-dir', str(profile), '--data-dir', str(temporary / (kind + '-recordings')), '--assets', str(assets), kind], env=env, check=True)
            if kind in ('forest-upgrade', 'fresh'):
                for slug in (active, retired):
                    sequence = profile / rugosity / f'sequence-{slug}.json'
                    assert sequence.read_bytes() == (assets / rugosity / sequence.name).read_bytes()
                    for row in json.loads(sequence.read_text())['sequences']:
                        rel = row['parameters']['configFile']
                        if kind == 'forest-upgrade' and profile / rel in preserved:
                            continue
                        assert (profile / rel).read_bytes() == (assets / rel).read_bytes()
            if kind == 'forest-upgrade':
                assert all(path.read_bytes() == previous for path, previous in preserved.items())
                print('Migrated forest profile preserved selected sequence, system, edited tilt-only row and remembered paths; new fourth sequence and all four rows seeded.')


if __name__ == '__main__':
    main()
