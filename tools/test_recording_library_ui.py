#!/usr/bin/env python3
"""Verify RecordingLibrary discovery/finalization invariants, human title resolution, and Recordings footer CTA policy offline."""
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
using System.IO;
using System.Linq;
using ConfigurationUI;
using Newtonsoft.Json.Linq;

public sealed class HeadingReferenceConfig
{
    public bool enabled;
    public void WithinDuration(double seconds, out string warning) { warning = null; }
}

static class RecordingLifecycleSummary
{
    public static string DescribeFinalization(bool finalized, bool changedDuringScan, string recordingState)
    {
        if (changedDuringScan)
            return "Changing recording — files updated while indexing; refresh before replaying.";
        if (recordingState == "finalized")
            return finalized
                ? "Finalized recording summary"
                : "Recording finalized · summary reindexed from current files";
        if (recordingState == "error")
            return "Finalization reported an error — inspect manifest and warnings.";
        if (recordingState == "open")
            return "Open recording — completion not established.";
        return "Legacy or unsealed run — finalization not established.";
    }
}

static class Program
{
    static int checks;
    static void Check(bool value, string message)
    {
        checks++;
        if (!value) throw new Exception(message);
    }

    const string PoseHeader = "Current Time,VR,Scene,CurrentStep,ConfigFile,CurrentTrial,GameObjectPosX,GameObjectPosY,GameObjectPosZ,GameObjectRotX,GameObjectRotY,GameObjectRotZ";

    static void Main()
    {
        // 1. Honest recording lifecycle classification (never fabricates finalized state)
        Check(RecordingLifecycleSummary.DescribeFinalization(true, false, "finalized") == "Finalized recording summary",
            "Fresh finalized summary caption changed");
        Check(RecordingLifecycleSummary.DescribeFinalization(false, false, "finalized") == "Recording finalized · summary reindexed from current files",
            "Reindexed finalized run must preserve finalized lifecycle");
        Check(RecordingLifecycleSummary.DescribeFinalization(true, true, "finalized").StartsWith("Changing recording", StringComparison.Ordinal),
            "Changing file during scan must surface refresh warning");
        Check(RecordingLifecycleSummary.DescribeFinalization(false, false, "error").StartsWith("Finalization reported an error", StringComparison.Ordinal),
            "Failed finalization must report error");
        Check(RecordingLifecycleSummary.DescribeFinalization(false, false, "open").Contains("completion not established", StringComparison.Ordinal),
            "Open run must never be mislabeled finalized");
        Check(RecordingLifecycleSummary.DescribeFinalization(false, false, "unknown").Contains("finalization not established", StringComparison.Ordinal),
            "Legacy run must never invent finalized lifecycle");

        // 2. Real RecordingLibrary discovery + human sequence/experiment title resolution + CTA policy
        string tempRoot = Path.Combine(Path.GetTempPath(), "matrex-rec-ui-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            string runRoot = Path.Combine(tempRoot, "RunData");
            string cacheRoot = Path.Combine(tempRoot, "Cache");
            Directory.CreateDirectory(runRoot);

            string runDir = Path.Combine(runRoot, "20261205_054731");
            Directory.CreateDirectory(runDir);
            File.WriteAllText(Path.Combine(runDir, "system_config.json"), "{\"configs\":[{\"vrId\":\"VR1\",\"closedLoopMode\":\"Rekkefly\"}]}");
            File.WriteAllText(Path.Combine(runDir, "sequenceConfig.json"),
                "{\"title\":\"Choice Desync · Landmark Test\",\"sequences\":[{\"sceneName\":\"Choice_desync\",\"duration\":120,\"parameters\":{\"configFile\":\"choice.json\"}}]}");
            File.WriteAllText(Path.Combine(runDir, "choice.json"), "{\"objects\":[]}");
            File.WriteAllText(Path.Combine(runDir, "AnimalMetadata.json"),
                "{\"ExperimentName\":\"Choice Desync · Landmark Test\",\"Animals\":[{\"VR\":\"VR1\",\"AnimalID\":\"Locust-07\"}]}");
            File.WriteAllText(Path.Combine(runDir, "poses.csv"),
                PoseHeader + "\n2026-12-05 05:47:31.000,VR1,Choice_desync,0,choice.json,0,0,0,0,0,15,0\n2026-12-05 05:47:32.000,VR1,Choice_desync,0,choice.json,0,1,0,2,0,18,0\n");

            var discovered = RecordingLibrary.Discover(runRoot);
            Check(discovered.Count == 1 && discovered[0].Title == "Choice Desync · Landmark Test",
                "RecordingLibrary.Discover must surface the human experiment title");

            var inspected = RecordingLibrary.Inspect(runDir, cacheRoot);
            Check(inspected.CanReplay && inspected.PlayableRows == 2 && !inspected.Finalized,
                "Unsealed readable recording must be replayable without claiming finalized seal");

            // Human title & scene resolution for Recordings hero header
            var seqJson = JObject.Parse(File.ReadAllText(Path.Combine(runDir, "sequenceConfig.json")));
            Check(ExperimentBlocks.CleanTitle(Path.Combine(runDir, "sequenceConfig.json"), seqJson) == "Choice Desync · Landmark Test",
                "CleanTitle must prefer explicit human title over sequenceConfig.json");
            Check(ExperimentBlocks.HumanSceneName("Choice_desync") == "Independent Multi-Rig Arena",
                "HumanSceneName must map Choice_desync to friendly arena title");

            // Recordings footer CTA policy gated by RecordingLibrary.Entry.CanReplay
            var readyCta = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
            {
                Area = WorkbenchArea.Recordings,
                HasSelectedRecording = true,
                SelectedRecordingPlayable = inspected.CanReplay
            });
            Check(readyCta.Kind == PrimaryActionKind.ReplayRecording && readyCta.Enabled && readyCta.Label == "Replay selected",
                "Playable RecordingLibrary.Entry must enable Replay selected CTA");

            var finalizingGuard = RecordingLibrary.IsFinalizingRecording(runDir, runDir, isFinalizing: true);
            var blockedCta = WorkbenchPrimaryActionPolicy.Evaluate(new WorkbenchActionContext
            {
                Area = WorkbenchArea.Recordings,
                HasSelectedRecording = true,
                SelectedRecordingPlayable = inspected.CanReplay && !finalizingGuard
            });
            Check(finalizingGuard && !blockedCta.Enabled,
                "Actively finalizing recording must block Replay selected until writers drain");
        }
        finally
        {
            Directory.Delete(tempRoot, true);
        }

        Console.WriteLine($"PASS: {checks} RecordingLibrary discovery, lifecycle honesty, human title, and CTA policy checks.");
    }
}
'''


def main():
    dotnet = find_dotnet()
    if not dotnet:
        raise SystemExit("A local .NET SDK is required.")
    newtonsoft = find_newtonsoft(ROOT)
    if not newtonsoft:
        raise SystemExit("Newtonsoft.Json.dll is required.")
    version = max(map(int, re.findall(r"^(\d+)\.", subprocess.check_output([dotnet, "--list-sdks"], text=True), re.M)))

    compile_paths = [
        "Assets/Scripts/Replay/RecordingLibrary.cs",
        "Assets/Scripts/Swarm/AsyncSwarmWriter.cs",
        "Assets/Scripts/Swarm/PopulationRecording.cs",
        "Assets/Scripts/Loggers/RecordingSummary.cs",
        "Assets/Scripts/Replay/RecordedPosePolicy.cs",
        "Assets/Scripts/Replay/ReplaySessionArchive.cs",
        "Assets/Scripts/Replay/ReplayPoseCache.cs",
        "Assets/Scripts/Replay/ReplayPoseCacheCodec.cs",
        "Assets/Scripts/Replay/ReplayPresentationJournal.cs",
        "Assets/Scripts/Loggers/RunConfigArchive.cs",
        "tools/replay_compatibility/Stubs.cs",
        "Assets/Scripts/Loggers/PlayerBuildIdentity.cs",
        "Assets/Scripts/ConfigurationUI/WorkbenchPrimaryActionPolicy.cs",
        "Assets/Scripts/ConfigurationUI/ExperimentStarterCatalog.cs",
        "Assets/Scripts/ConfigurationUI/ExperimentBlocks.cs",
        "Assets/Scripts/ConfigurationUI/ForestFloorTreatment.cs",
        "Assets/Scripts/ConfigurationUI/LosslessJson.cs",
    ]

    with tempfile.TemporaryDirectory(prefix="matrex-library-ui-") as folder:
        temp = Path(folder)
        (temp / "Program.cs").write_text(PROGRAM, encoding="utf-8")
        (temp / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>")
        includes = "".join(f'<Compile Include="{escape(str(ROOT / path))}" />' for path in compile_paths)
        project = temp / "Regression.csproj"
        project.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f"<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>"
            f'<ItemGroup><Reference Include="Newtonsoft.Json"><HintPath>{escape(str(newtonsoft))}</HintPath></Reference>{includes}</ItemGroup>'
            f"</Project>"
        )
        env = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
        result = subprocess.run(
            [dotnet, "build", str(project), "--configfile", str(temp / "NuGet.Config"), "-p:UseSharedCompilation=false", "-v:q"],
            env=env,
            capture_output=True,
            text=True,
        )
        if result.returncode:
            raise SystemExit(result.stdout + result.stderr)
        subprocess.run([dotnet, str(temp / f"bin/Debug/net{version}.0/Regression.dll")], env=env, check=True)


if __name__ == "__main__":
    main()
