#!/usr/bin/env python3
"""Check ProtocolSelectionModel and lossless JArray sequence mutations across immediate/deferred UI boundaries."""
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
using ConfigurationUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

sealed class SequenceSelectionHarness
{
    public JObject Root;
    public int ActiveIndex;
    public int ObservedIndex = -1;
    public string ObservedLabel;
    public bool Immediate = true;
    public Action PendingRebuild;

    public JArray Steps => (JArray)Root["sequences"];

    private void Observe()
    {
        if (ProtocolSelectionModel.TryResolveActiveStep(ActiveIndex, Steps.Count, out int resolved))
        {
            ActiveIndex = resolved;
            ObservedIndex = resolved;
            ObservedLabel = (string)Steps[resolved]["label"];
        }
        else
        {
            ActiveIndex = 0;
            ObservedIndex = -1;
            ObservedLabel = null;
        }
    }

    private void Mutate(Action<JObject> edit, Func<int> nextSelection)
    {
        edit(Root);
        ActiveIndex = nextSelection();
        if (Immediate) Observe();
        else PendingRebuild = Observe;
    }

    public void RemoveStep(int index)
    {
        int countBefore = Steps.Count;
        if (index < 0 || index >= countBefore) return;
        Mutate(
            r => ((JArray)r["sequences"]).RemoveAt(index),
            () => ProtocolSelectionModel.SelectAfterRemove(index, countBefore));
    }

    public void DuplicateStep(int index)
    {
        int countBefore = Steps.Count;
        if (index < 0 || index >= countBefore) return;
        Mutate(
            r => ((JArray)r["sequences"]).Insert(index + 1, Steps[index].DeepClone()),
            () => ProtocolSelectionModel.SelectAfterDuplicate(index, countBefore));
    }

    public void AppendStep(JObject step)
    {
        Mutate(
            r => ((JArray)r["sequences"]).Add(step),
            () => ProtocolSelectionModel.SelectAfterAppend(Steps.Count));
    }

    public void ReorderStep(int fromIndex, int toIndex)
    {
        int previousActive = ActiveIndex;
        Mutate(
            r =>
            {
                var arr = (JArray)r["sequences"];
                var item = arr[fromIndex];
                arr.RemoveAt(fromIndex);
                arr.Insert(toIndex, item);
            },
            () => ProtocolSelectionModel.SelectAfterReorder(fromIndex, toIndex, previousActive, Steps.Count));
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

    static SequenceSelectionHarness MakeRows(int active, bool immediate = true) => new SequenceSelectionHarness
    {
        ActiveIndex = active,
        Immediate = immediate,
        Root = (JObject)LosslessJson.Parse("{\"sequences\":[{\"label\":\"A\",\"exact\":1.2345678901234567890123456789},{\"label\":\"B\"},{\"label\":\"C\"},{\"label\":\"D\"}]}")
    };

    public static void Main()
    {
        // Immediate removals
        var r = MakeRows(3);
        r.RemoveStep(3);
        Check(r.Steps.Count == 3 && r.ObservedIndex == 2 && r.ObservedLabel == "C",
            "Immediate removal of last step must select its surviving neighbor");
        r.RemoveStep(2);
        Check(r.Steps.Count == 2 && r.ObservedIndex == 1 && r.ObservedLabel == "B",
            "Second last-step removal must keep valid neighbor selection");

        r = MakeRows(3);
        r.RemoveStep(0);
        Check(r.ObservedIndex == 0 && r.ObservedLabel == "B",
            "Removing an earlier step selects the surviving step at that slot");

        // Immediate duplication + lossless precision preservation
        r = MakeRows(0);
        r.DuplicateStep(0);
        Check(r.Steps.Count == 5 && r.ObservedIndex == 1 && r.ObservedLabel == "A" &&
              r.Steps[1]["exact"].ToString() == "1.2345678901234567890123456789",
            "Duplicating a step selects the duplicate and retains exact LosslessJson numbers");

        r = MakeRows(0);
        r.DuplicateStep(1);
        Check(r.Steps.Count == 5 && r.ObservedIndex == 2 && r.ObservedLabel == "B",
            "Immediate duplication must focus the newly inserted duplicate");

        // Deferred UI callback boundaries
        r = MakeRows(3, immediate: false);
        r.RemoveStep(3);
        r.PendingRebuild();
        Check(r.ObservedIndex == 2 && r.ObservedLabel == "C",
            "Deferred removal selection must resolve to surviving neighbor");

        r = MakeRows(0, immediate: false);
        r.DuplicateStep(2);
        r.PendingRebuild();
        Check(r.ObservedIndex == 3 && r.ObservedLabel == "C",
            "Deferred duplication selection must resolve to duplicate");

        // Empty sequence safety
        r = MakeRows(0);
        r.Steps.Clear();
        r.Steps.Add(new JObject { ["label"] = "only" });
        r.RemoveStep(0);
        Check(r.Steps.Count == 0 && r.ActiveIndex == 0 && r.ObservedIndex == -1 && r.ObservedLabel == null,
            "Removing final step must leave selection safely bounded at 0 with null active step");

        // Append, Replace & Reorder tracking
        r.AppendStep(new JObject { ["label"] = "first" });
        r.AppendStep(new JObject { ["label"] = "second" });
        r.AppendStep(new JObject { ["label"] = "third" });
        Check(r.ObservedIndex == 2 && r.ObservedLabel == "third", "Append selects newly added tail step");
        Check(ProtocolSelectionModel.SelectAfterReplace(1, 3) == 1 && ProtocolSelectionModel.SelectAfterReplace(9, 3) == 2,
            "Replace clamps target index within bounds");

        r = MakeRows(0); // Active = "A" at 0
        r.ReorderStep(0, 2);
        Check(r.ObservedIndex == 2 && r.ObservedLabel == "A" &&
              r.Steps[2]["exact"].ToString() == "1.2345678901234567890123456789",
            "Dragging active step tracks it to its destination and preserves JRaw precision");

        r = MakeRows(2); // Active = "C" at 2
        r.ReorderStep(0, 3); // Move "A" past "C" -> ["B","C","D","A"]
        Check(r.ObservedIndex == 1 && r.ObservedLabel == "C",
            "Moving an earlier step past the active step shifts active index left by 1");

        r = MakeRows(1); // Active = "B" at 1
        r.ReorderStep(3, 0); // Move "D" before "B" -> ["D","A","B","C"]
        Check(r.ObservedIndex == 2 && r.ObservedLabel == "B",
            "Moving a later step before the active step shifts active index right by 1");

        Console.WriteLine($"PASS: {checks} ProtocolSelectionModel and lossless JArray sequence-selection checks.");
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

    model_path = ROOT / "Assets/Scripts/ConfigurationUI/ProtocolSelectionModel.cs"
    lossless_path = ROOT / "Assets/Scripts/ConfigurationUI/LosslessJson.cs"

    with tempfile.TemporaryDirectory(prefix="matrex-sequence-selection-") as folder:
        temporary = Path(folder)
        env = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
        (temporary / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>")
        (temporary / "Program.cs").write_text(PROGRAM, encoding="utf-8")
        project = temporary / "Regression.csproj"
        project.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f"<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>"
            f"<ItemGroup>"
            f'<Reference Include="Newtonsoft.Json"><HintPath>{escape(str(newtonsoft))}</HintPath></Reference>'
            f'<Compile Include="{escape(str(model_path))}" />'
            f'<Compile Include="{escape(str(lossless_path))}" />'
            f"</ItemGroup>"
            f"</Project>"
        )
        result = subprocess.run(
            [dotnet, "build", str(project), "--configfile", str(temporary / "NuGet.Config"), "-p:UseSharedCompilation=false", "-v:q"],
            env=env,
            capture_output=True,
            text=True,
        )
        if result.returncode:
            raise SystemExit(result.stdout + result.stderr)
        subprocess.run([dotnet, str(temporary / f"bin/Debug/net{version}.0/Regression.dll")], env=env, check=True)


if __name__ == "__main__":
    main()
