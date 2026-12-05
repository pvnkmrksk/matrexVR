#!/usr/bin/env python3
"""Compile and verify DatasetReadmeGenerator + RecordingSessionFinalizer + package_recording offline."""
from pathlib import Path
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import zipfile
from xml.sax.saxutils import escape


HARNESS = r'''
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

static class DatasetReadmeRegression
{
    static int checks;
    static void Check(bool condition, string message, string detail = null)
    {
        checks++;
        if (!condition) throw new Exception("FAIL: " + message + (detail != null ? "\n" + detail : ""));
    }

    public static int Main(string[] args)
    {
        string run = Path.GetFullPath(args[0]);
        string configs = Path.GetFullPath(args[1]);
        Directory.CreateDirectory(run);
        Directory.CreateDirectory(configs);

        // Seed realistic multi-rig system config, sequence config, and stimulus JSONs.
        var systemConfig = new JObject
        {
            ["targetFrameRate"] = 120,
            ["vSyncCount"] = 0,
            ["configs"] = new JArray
            {
                new JObject
                {
                    ["vrId"] = "VR1",
                    ["speciesName"] = "Bogong moth",
                    ["closedLoopMode"] = "Rekkefly",
                    ["zmqAddress"] = "127.0.0.1",
                    ["zmqPort"] = 9872,
                    ["targetDisplay"] = 1,
                    ["manualControls"] = new JObject { ["enabled"] = true }
                },
                new JObject
                {
                    ["vrId"] = "VR2",
                    ["speciesName"] = "Desert locust",
                    ["closedLoopMode"] = "Hejjetrac",
                    ["zmqAddress"] = "127.0.0.1",
                    ["zmqPort"] = 9873,
                    ["sphereDiameter"] = 5.5,
                    ["targetDisplay"] = 2,
                    ["manualControls"] = new JObject { ["enabled"] = false }
                }
            }
        };
        var sequenceConfig = new JObject
        {
            ["title"] = "Multi-Rig Cue Integration Protocol",
            ["sequences"] = new JArray
            {
                new JObject
                {
                    ["title"] = "Planar Choice Block",
                    ["sceneName"] = "Choice",
                    ["duration"] = 30.0,
                    ["gain"] = 1.0,
                    ["parameters"] = new JObject { ["configFile"] = "choice_planar.json" }
                },
                new JObject
                {
                    ["title"] = "Starry Night Orientation",
                    ["sceneName"] = "NightSky",
                    ["duration"] = 60.0,
                    ["gain"] = 1.5,
                    ["parameters"] = new JObject { ["configFile"] = "night_sky.json" }
                }
            }
        };
        File.WriteAllText(Path.Combine(configs, "system_config.json"), systemConfig.ToString(Formatting.Indented));
        File.WriteAllText(Path.Combine(configs, "sequenceConfig.json"), sequenceConfig.ToString(Formatting.Indented));
        File.WriteAllText(Path.Combine(configs, "choice_planar.json"), "{\"worldUnitsPerMetre\":100,\"objects\":[{\"type\":\"Cylinder\"}]}");
        File.WriteAllText(Path.Combine(configs, "night_sky.json"), "{\"terrain\":{\"centimetersPerUnit\":100},\"nightSky\":{\"mode\":\"ephemeris\",\"rotationDegrees\":45}}");

        var archive = new RunConfigArchive(run, configs, "20261205_010000", "6000.3.16f1");
        archive.CaptureStartup("ControlScene");
        archive.ReadText("choice_planar.json", "experiment", "Choice");
        archive.ReadText("night_sky.json", "experiment", "NightSky");
        archive.CaptureCompanions(new[]
        {
            new JObject
            {
                ["vrId"] = "VR1",
                ["backend"] = "Rekkefly",
                ["configuredBackend"] = "Rekkefly",
                ["port"] = 9872,
                ["configuredPort"] = 9872,
                ["configuredAddress"] = "127.0.0.1",
                ["identityVerified"] = true,
                ["matchesConfiguredRig"] = true
            }
        }, "ControlScene");
        archive.RequireComplete();

        // Simulate generic placeholder README written at session start to verify atomic replacement.
        File.WriteAllText(Path.Combine(run, "README.md"), "# Generic RunData placeholder\n");

        File.WriteAllText(Path.Combine(run, "AnimalMetadata.json"), new JObject
        {
            ["ExperimentName"] = "Nocturnal & Walking Cue Conflict",
            ["ExperimenterName"] = "Dr. A. Researcher",
            ["Notes"] = "Dark-adapted 45 min prior to tethered transfer",
            ["Animals"] = new JArray
            {
                new JObject { ["VR"] = "VR1", ["AnimalID"] = "moth-A17", ["SpeciesName"] = "Agrotis infusa" },
                new JObject { ["VR"] = "VR2", ["AnimalID"] = "locust-B04", ["SpeciesName"] = "Schistocerca gregaria" }
            }
        }.ToString(Formatting.Indented));

        File.WriteAllText(Path.Combine(run, "reproducibility.json"), new JObject
        {
            ["schemaVersion"] = 1,
            ["mode"] = "Fixed",
            ["configuredSeed"] = 424242,
            ["resolvedSeed"] = 424242,
            ["algorithm"] = "fnv1a-keyed-v1"
        }.ToString(Formatting.Indented));

        File.WriteAllText(Path.Combine(run, "experiment_start.json"), new JObject
        {
            ["startedUtc"] = "2026-12-05T00:00:01.0000000Z",
            ["scene"] = "Choice",
            ["preparationSeconds"] = 0.412
        }.ToString(Formatting.Indented));

        var player = new JObject
        {
            ["applicationVersion"] = "0.5.0",
            ["unityVersion"] = "6000.3.16f1",
            ["buildGuid"] = "11223344556677889900aabbccddeeff",
            ["sourceRevision"] = "7219b16e339af7c4727808ae2208b6ee43262607",
            ["sourceTreeDirty"] = false
        };

        File.WriteAllText(Path.Combine(run, ReplayPresentationJournal.ContractName), new JObject
        {
            ["schemaVersion"] = ReplayPresentationJournal.SchemaVersion,
            ["contract"] = "same-build-controller-inputs-v1",
            ["player"] = player
        }.ToString(Formatting.Indented));

        string pres1Id = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        string pres2Id = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
        using (var presWriter = new StreamWriter(Path.Combine(run, ReplayPresentationJournal.FileName), false, new UTF8Encoding(false)))
        {
            var p1 = new JObject
            {
                ["id"] = pres1Id,
                ["scene"] = "Choice",
                ["authoredRow"] = 0,
                ["executionStep"] = 0,
                ["trial"] = 0,
                ["phase"] = "stimulus",
                ["firstUnityFrame"] = 10,
                ["parameters"] = new JObject { ["configFile"] = "choice_planar.json", ["gain"] = 1.0 },
                ["config"] = new JObject { ["worldUnitsPerMetre"] = 100, ["objects"] = new JArray { new JObject { ["type"] = "Cylinder" } } },
                ["populationVisuals"] = new JArray { new JObject { ["family"] = "Swarm", ["kind"] = "Swarm", ["worldUnitsPerMetre"] = 100 } }
            };
            p1["sha256"] = ReplayPresentationJournal.HashEntry(p1);
            presWriter.WriteLine(p1.ToString(Formatting.None));

            var p2 = new JObject
            {
                ["id"] = pres2Id,
                ["scene"] = "NightSky",
                ["authoredRow"] = 1,
                ["executionStep"] = 1,
                ["trial"] = 0,
                ["phase"] = "heading",
                ["firstUnityFrame"] = 20,
                ["parameters"] = new JObject { ["configFile"] = "night_sky.json", ["gain"] = 1.5 },
                ["config"] = new JObject
                {
                    ["terrain"] = new JObject { ["centimetersPerUnit"] = 100 },
                    ["nightSky"] = new JObject { ["mode"] = "ephemeris", ["rotationDegrees"] = 45 }
                },
                ["populationVisuals"] = new JArray()
            };
            p2["sha256"] = ReplayPresentationJournal.HashEntry(p2);
            presWriter.WriteLine(p2.ToString(Formatting.None));
        }

        File.WriteAllLines(Path.Combine(run, "experiment_phases.jsonl"), new[]
        {
            new JObject { ["event"] = "enter", ["phaseId"] = "heading", ["kind"] = "heading", ["scene"] = "NightSky", ["trial"] = 0, ["step"] = 1, ["unityFrame"] = 20, ["durationSeconds"] = 5.0 }.ToString(Formatting.None),
            new JObject { ["event"] = "enter", ["phaseId"] = "stimulus", ["kind"] = "stimulus", ["scene"] = "NightSky", ["trial"] = 0, ["step"] = 1, ["unityFrame"] = 320, ["durationSeconds"] = 55.0 }.ToString(Formatting.None)
        });
        File.WriteAllLines(Path.Combine(run, "heading_reference.jsonl"), new[]
        {
            new JObject { ["rig"] = "VR1", ["id"] = "baseline_north", ["meanDegrees"] = 12.5, ["resultantLength"] = 0.88 }.ToString(Formatting.None)
        });

        // Write two animal pose CSVs, one Optomotor stimulus CSV, and one binary .matpop file.
        string[] poseHeader = {
            "Current Time", "VR", "Scene", "CurrentSequenceScene", "ConfigFile", "CurrentTrial", "CurrentStep",
            "GameObjectPosX", "GameObjectPosY", "GameObjectPosZ", "GameObjectRotX", "GameObjectRotY", "GameObjectRotZ",
            "SensPosX", "SensPosY", "SensPosZ", "SensRotX", "SensRotY", "SensRotZ",
            "wireYaw", "yawGain", "yawDCOffsetRadians", "experimentPhase", "unityFrame", "monotonicTime", "presentationId", "poseWallTicks"
        };
        string vr1Csv = Path.Combine(run, "20261205_010000_Choice_VR1_.csv");
        File.WriteAllText(vr1Csv,
            RecordedCsv.Join(poseHeader) + "\n" +
            RecordedCsv.Join(new[] { "2026-12-05 01:00:01.0000000", "VR1", "Choice", "Choice", "choice_planar.json", "0", "0", "1.5", "0", "3.25", "0", "45", "0", "0", "0", "0", "0", "12", "0", "0.21", "1", "0.01", "stimulus", "10", "1.0", pres1Id, "639322308010000000" }) + "\n" +
            RecordedCsv.Join(new[] { "2026-12-05 01:00:02.0000000", "VR1", "NightSky", "NightSky", "night_sky.json", "0", "1", "0.2", "10", "1.1", "0", "90", "0", "0", "0", "0", "0", "15", "0", "0.26", "1.5", "0.01", "stimulus", "20", "2.0", pres2Id, "639322308020000000" }) + "\n");

        string vr2Csv = Path.Combine(run, "20261205_010000_Choice_VR2_.csv");
        File.WriteAllText(vr2Csv,
            RecordedCsv.Join(poseHeader) + "\n" +
            RecordedCsv.Join(new[] { "2026-12-05 01:00:01.0000000", "VR2", "Choice", "Choice", "choice_planar.json", "0", "0", "-2.0", "0", "4.0", "0", "180", "0", "0.5", "-0.25", "0", "0", "180", "0", "3.14159", "1", "0", "stimulus", "10", "1.0", pres1Id, "639322308010000000" }) + "\n");

        string optoCsv = Path.Combine(run, "20261205_010000_Optomotor_Drum_.csv");
        File.WriteAllText(optoCsv,
            "Timestamp,SpatialFrequency,TemporalFrequency,Contrast,Direction,CurrentRotationY\n" +
            "2026-12-05 01:00:01.0000000,0.05,2.0,1.0,1,32.5\n");

        string matpopPath = Path.Combine(run, "20261205_010000_Choice_Swarm_VR1.matpop");
        var swarmWriter = new AsyncSwarmWriter(matpopPath,
            "Timestamp,Name,Layer,X,Y,Z,skyboxId,skyboxSampleUtc,experimentPhase,RotationX,RotationY,RotationZ,AnimationState,UnityFrame,ScaleX,ScaleY,ScaleZ");
        var popFrame = swarmWriter.Rent(1);
        popFrame.timestamp = new DateTime(2026, 12, 5, 1, 0, 1);
        popFrame.unityFrame = 10;
        popFrame.count = 1;
        popFrame.agents[0] = new AsyncSwarmWriter.Agent { name = "locust_0", layer = "SimulatedLocustsVR1", x = 5f, z = 12f, animationState = "Walk", sx = 1f, sy = 1f, sz = 1f, visible = true };
        Check(swarmWriter.Submit(popFrame), "submitted population frame");
        swarmWriter.WaitForCompletion();
        var completion = AsyncSwarmWriter.CompletionsForDirectory(run, true).Single();
        var popReceipt = new JObject
        {
            ["relativePath"] = Path.GetFileName(matpopPath),
            ["sha256"] = completion.Sha256,
            ["bytes"] = completion.BytesWritten,
            ["lastWriteUtcTicks"] = completion.LastWriteUtcTicks,
            ["writtenFrames"] = completion.WrittenFrames,
            ["writtenRows"] = completion.WrittenRows,
            ["droppedFrames"] = completion.DroppedFrames
        };

        var finalizer = new RecordingSessionFinalizer(run, Path.Combine(Path.GetDirectoryName(run), "unused.zip"), player);
        var finalized = finalizer.FinalizeAsync(
            "completed",
            token => Task.CompletedTask,
            token => Task.FromResult(new JObject { ["complete"] = true, ["pending"] = false }),
            () => new JArray(popReceipt)).GetAwaiter().GetResult();

        Check((string)finalized["lifecycle"]["status"] == "finalized", "session finalized cleanly");
        Check(RecordingSummary.TryReadFinalized(run, out JObject verifiedManifest, out string freshnessReason),
            "TryReadFinalized passed after README generation: " + freshnessReason);

        string readmePath = Path.Combine(run, DatasetReadmeGenerator.FileName);
        Check(File.Exists(readmePath), "README.md exists");
        byte[] rawBytes = File.ReadAllBytes(readmePath);
        Check(!(rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF), "README.md is UTF-8 without BOM");
        string readme = Encoding.UTF8.GetString(rawBytes);
        Check(!readme.Contains("Generic RunData placeholder"), "placeholder README was atomically replaced");

        // Section 1 checks
        Check(readme.Contains("# MATREX VR Dataset — Nocturnal & Walking Cue Conflict"), "title uses ExperimentName");
        Check(readme.Contains("Dr. A. Researcher"), "experimenter documented");
        Check(readme.Contains("Multi-Rig Cue Integration Protocol"), "sequence title documented");
        Check(readme.Contains("`424242`"), "resolved RNG seed documented");
        Check(readme.Contains("`targetFrameRate=120`"), "frame pacing documented");

        // Section 2 checks
        Check(readme.Contains("| `VR1` | yes | moth-A17 | Agrotis infusa | Rekkefly / Kinefly (flight) | `tcp://127.0.0.1:9872` |"), "VR1 hardware/animal row");
        Check(readme.Contains("owned process verified"), "companion verification documented");
        Check(readme.Contains("| `VR2` | yes | locust-B04 | Schistocerca gregaria | HejjéTrac / FicTrac (walking) | `tcp://127.0.0.1:9873` | 5.5 | 2 | disabled |"), "VR2 hardware/animal row", readme);

        // Section 3 checks
        Check(readme.Contains("`Choice`: 1 world unit = 1 cm (`worldUnitsPerMetre = 100`)"), "Choice world-unit scale resolved");
        Check(readme.Contains("`NightSky`: 1 world unit = 1 m (`centimetersPerUnit = 100`)"), "NightSky world-unit scale resolved");
        Check(readme.Contains("sphere radians"), "walking sensor units documented");

        // Section 4 checks
        Check(readme.Contains("`" + pres1Id + "`") && readme.Contains("`" + pres2Id + "`"), "executed presentation IDs documented");
        Check(readme.Contains("### Recorded Phase Transitions (`experiment_phases.jsonl`)"), "phase transitions section present");
        Check(readme.Contains("heading_reference.jsonl"), "heading reference journal summarized");

        // Section 5 checks
        foreach (JObject fileItem in (JArray)verifiedManifest["files"])
        {
            string rel = (string)fileItem["relativePath"];
            string sha = (string)fileItem["sha256"];
            Check(readme.Contains("`" + rel + "`") && readme.Contains("`" + sha + "`"),
                "file inventory documents exact filename and SHA-256 for " + rel);
        }

        // Section 6 checks
        foreach (string col in new[] { "Current Time", "poseWallTicks", "monotonicTime", "GameObjectPosX", "wireYaw", "yawDCOffsetRadians", "presentationId", "SpatialFrequency", "TemporalFrequency", "AnimationState", "UnityFrame" })
            Check(readme.Contains("| `" + col + "` |"), "column dictionary documents " + col);

        // Section 7 checks
        Check(readme.Contains("20261205_010000_Choice_VR1_.csv") && readme.Contains("unpack_population.py"), "quick-start snippets reference actual run files");

        Console.WriteLine("PASS: " + checks + " dataset README & finalizer seal checks.");
        return 0;
    }
}
'''


def main():
    repo = Path(__file__).resolve().parents[1]
    sys.path.insert(0, str(repo / "tools"))
    from _dotnet_test_env import find_dotnet, find_newtonsoft

    dotnet = find_dotnet() or shutil.which("dotnet") or "/usr/local/share/dotnet/dotnet"
    versions = [int(v) for v in re.findall(r"^(\d+)\.", subprocess.check_output([dotnet, "--list-sdks"], text=True), re.M) if int(v) >= 6]
    dll = find_newtonsoft(repo)
    paths = [
        "Assets/Scripts/Replay/ReplayPresentationJournal.cs",
        "Assets/Scripts/Replay/ReplaySessionArchive.cs",
        "Assets/Scripts/Replay/ReplayPoseCache.cs",
        "Assets/Scripts/Replay/ReplayPoseCacheCodec.cs",
        "Assets/Scripts/Replay/RecordingLibrary.cs",
        "Assets/Scripts/Replay/RecordedPosePolicy.cs",
        "Assets/Scripts/Loggers/RunConfigArchive.cs",
        "Assets/Scripts/Loggers/RecordedCsv.cs",
        "Assets/Scripts/Loggers/RecordingSummary.cs",
        "Assets/Scripts/Loggers/DatasetReadmeGenerator.cs",
        "tools/replay_compatibility/Stubs.cs",
        "Assets/Scripts/Loggers/PlayerBuildIdentity.cs",
        "Assets/Scripts/Swarm/AsyncSwarmWriter.cs",
        "Assets/Scripts/Swarm/PopulationRecording.cs",
        "Assets/Scripts/Loggers/RecordingSessionFinalizer.cs",
    ]
    with tempfile.TemporaryDirectory(prefix="matrex-dataset-readme-") as tmp:
        root = Path(tmp)
        harness_cs = root / "Program.cs"
        harness_cs.write_text(HARNESS, encoding="utf-8")
        includes = "".join(f'<Compile Include="{escape(str(repo / p))}"/>' for p in paths)
        includes += f'<Compile Include="{escape(str(harness_cs))}"/>'
        project = root / "DatasetReadmeTest.csproj"
        project.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f'<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{max(versions)}.0</TargetFramework>'
            f'<EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>'
            f'<ItemGroup><Reference Include="Newtonsoft.Json"><HintPath>{escape(str(dll.resolve()))}</HintPath></Reference>'
            f'{includes}</ItemGroup></Project>',
            encoding="utf-8",
        )
        config = root / "NuGet.Config"
        config.write_text("<configuration><packageSources><clear /></packageSources></configuration>", encoding="utf-8")
        env = dict(
            os.environ,
            DOTNET_CLI_HOME=tmp,
            DOTNET_CLI_TELEMETRY_OPTOUT="1",
            DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",
            DOTNET_GENERATE_ASPNET_CERTIFICATE="false",
        )
        run_dir = root / "20261205_010000"
        cfg_dir = root / "ConfigSource"
        subprocess.run([dotnet, "restore", str(project), "--configfile", str(config)], env=env, check=True, stdout=subprocess.DEVNULL)
        subprocess.run([dotnet, "run", "--no-restore", "--project", str(project), "-p:UseSharedCompilation=false", "--", str(run_dir), str(cfg_dir)], env=env, check=True)

        # Verify tools/package_recording.py packages the sealed run cleanly with README.md inside.
        out_zip = root / "20261205_010000_export.zip"
        subprocess.run([sys.executable, str(repo / "tools" / "package_recording.py"), str(run_dir), str(out_zip)], check=True)
        with zipfile.ZipFile(out_zip, "r") as zf:
            names = set(zf.namelist())
            assert "README.md" in names, "Exported ZIP must contain generated README.md"
            assert "recording_manifest.json" in names, "Exported ZIP must contain recording_manifest.json"
        print("PASS: package_recording.py verified sealed run and archived README.md into portable ZIP.")


if __name__ == "__main__":
    main()
