#!/usr/bin/env python3
"""Offline host verification for MATREX VR UI/UX redesign: tooltips, field-help coverage, Optomotor sweep math, 2D Arena geometry, Pretty() humanization, and USS stylesheet invariants."""
from pathlib import Path
from xml.sax.saxutils import escape
import json
import os
import re
import subprocess
import tempfile

from _dotnet_test_env import find_dotnet, find_newtonsoft

ROOT = Path(__file__).resolve().parents[1]


def extract_block(source: str, signature: str) -> str:
    start = source.index(signature)
    cursor = source.index("{", start)
    depth = 1
    end = cursor + 1
    while depth:
        depth += (source[end] == "{") - (source[end] == "}")
        end += 1
    return source[start:end]


CSHARP_HARNESS = r'''
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.UIElements;

namespace UnityEngine
{
    public sealed class TextAsset
    {
        public string text;
        public TextAsset(string t) { text = t; }
    }
    public static class Resources
    {
        public static string FieldHelpJson = "";
        public static T Load<T>(string path) where T : class
        {
            if (typeof(T) == typeof(TextAsset) && path == "ConfigurationUI/field-help")
                return new TextAsset(FieldHelpJson) as T;
            return null;
        }
    }
}

namespace UnityEngine.UIElements
{
    public class VisualElement
    {
        public string name;
        public string tooltip;
        public VisualElement parent;
        private readonly List<VisualElement> children = new List<VisualElement>();
        public void Add(VisualElement child) { child.parent = this; children.Add(child); }
    }
}

namespace ConfigurationUI
{
    OPTOMOTOR_MATH_SOURCE

    ARENA_MATH_SOURCE

    public static class TooltipLogicUnderTest
    {
        NEEDS_HELP_BADGE_SOURCE
        RESOLVE_TARGET_SOURCE
        SHOULD_SHOW_SOURCE
        SPLIT_FACTS_SOURCE
        NORMALIZE_TEXT_SOURCE
    }

    public static class PrettyUnderTest
    {
        private static string Human(string key) => Regex.Replace(key, @"([a-z0-9])([A-Z])", "$1 $2");
        PRETTY_SOURCE
    }
}

static class Program
{
    static int checks;
    static void Check(bool ok, string msg)
    {
        checks++;
        if (!ok) throw new Exception("FAIL: " + msg);
    }

    static void WalkSchemaHelp(JObject schema, string[] path)
    {
        var props = schema?["properties"] as JObject;
        if (props == null) return;
        foreach (var prop in props.Properties())
        {
            var parts = path.Concat(new[] { prop.Name }).ToArray();
            var child = (JObject)prop.Value;
            string desc = ConfigurationUI.ConfigParameterHelp.Description(prop.Name, parts, child);
            Check(!string.IsNullOrWhiteSpace(desc), "Empty tooltip for " + string.Join(".", parts));
            Check(desc.Contains("JSON: " + string.Join(".", parts)), "Missing JSON path footer for " + string.Join(".", parts));
            Check(desc.Contains("Omitted default:"), "Missing Omitted default footer for " + string.Join(".", parts));
            Check(!desc.StartsWith("Configuration parameter for this experiment", StringComparison.Ordinal),
                "Unhelpful generic fallback for " + string.Join(".", parts));
            WalkSchemaHelp(child, parts);
            if (child["items"] is JObject items)
                WalkSchemaHelp(items, parts);
        }
    }

    public static int Main(string[] args)
    {
        string repoRoot = args[0];
        UnityEngine.Resources.FieldHelpJson = File.ReadAllText(Path.Combine(repoRoot, "Assets/Resources/ConfigurationUI/field-help.json"));
        var schemas = JObject.Parse(File.ReadAllText(Path.Combine(repoRoot, "Assets/Resources/ConfigurationUI/schemas.json")));

        // 1. Complete schema + field-help coverage
        foreach (var prop in schemas.Properties())
            if (prop.Value is JObject schemaObj)
                WalkSchemaHelp(schemaObj, Array.Empty<string>());

        string posHelp = ConfigurationUI.ConfigParameterHelp.Description(
            "closedLoopPosition",
            new[] { "closedLoopPosition" },
            (JObject)schemas["choice"]["properties"]["closedLoopPosition"]);
        Check(posHelp.Contains("Orientation remains independent"), "closedLoopPosition tooltip preserves orientation independence note");

        // 2. Tooltip target resolution, echo suppression & metadata splitting
        var parentSetting = new UnityEngine.UIElements.VisualElement { name = "setting-gain", tooltip = "Outer setting tooltip\n\nJSON: gain\nOmitted default: 1" };
        var innerSpin = new UnityEngine.UIElements.VisualElement { name = "spin-up-gain", tooltip = "Increase Gain" };
        var iconLeaf = new UnityEngine.UIElements.VisualElement { name = "icon" };
        parentSetting.Add(innerSpin);
        innerSpin.Add(iconLeaf);
        Check(ReferenceEquals(ConfigurationUI.TooltipLogicUnderTest.ResolveTarget(iconLeaf), innerSpin),
            "Innermost tooltip target must win over outer .studio-setting container");
        Check(ReferenceEquals(ConfigurationUI.TooltipLogicUnderTest.ResolveTarget(parentSetting), parentSetting),
            "Direct hover on setting resolves setting tooltip");

        Check(!ConfigurationUI.TooltipLogicUnderTest.ShouldShowTooltip("Save changes", "Save changes"),
            "Identical label and tooltip echo must be suppressed");
        Check(!ConfigurationUI.TooltipLogicUnderTest.ShouldShowTooltip("Motion", "  motion  "),
            "Case/whitespace-insensitive echo must be suppressed");
        Check(ConfigurationUI.TooltipLogicUnderTest.ShouldShowTooltip("Hardware & Rigs", "Configure hardware, VR rigs, LED panels and trackers."),
            "Distinct descriptive tooltip must be shown");

        var split = ConfigurationUI.TooltipLogicUnderTest.SplitBodyAndFacts(parentSetting.tooltip);
        Check(split.body == "Outer setting tooltip" && split.facts.StartsWith("JSON: gain", StringComparison.Ordinal),
            "SplitBodyAndFacts separates prose from JSON metadata");
        Check(ConfigurationUI.TooltipLogicUnderTest.NeedsHelpBadge("kappa") &&
              ConfigurationUI.TooltipLogicUnderTest.NeedsHelpBadge("dutyCycle") &&
              !ConfigurationUI.TooltipLogicUnderTest.NeedsHelpBadge("title"),
            "NeedsHelpBadge marks scientific parameters selectively");

        // 3. Optomotor psychophysics & Sweep Builder math + lossless JSON preservation
        Check(Math.Abs(ConfigurationUI.OptomotorStudioMath.SpatialWavelengthDeg(8) - 45.0) < 1e-9, "360 / 8 cycles = 45 deg/cycle");
        Check(Math.Abs(ConfigurationUI.OptomotorStudioMath.SpatialFrequencyCpd(9) - 0.025) < 1e-9, "9 / 360 = 0.025 cpd");
        Check(Math.Abs(ConfigurationUI.OptomotorStudioMath.TemporalFrequencyHz(-30, 12) - 1.0) < 1e-9, "|30| * 12 / 360 = 1.0 Hz");

        double[] logSteps = ConfigurationUI.OptomotorStudioMath.SampleSweepValues(true, 2, 32, 5);
        Check(logSteps.Length == 5 && Math.Abs(logSteps[0] - 2) < 1e-6 && Math.Abs(logSteps[2] - 8) < 1e-6 && Math.Abs(logSteps[4] - 32) < 1e-6,
            "Logarithmic sweep samples geometric progression [2, 4, 8, 16, 32]");

        var classicSweep = ConfigurationUI.OptomotorStudioMath.GenerateSweepStimuli(
            "frequency", true, 2, 16, 4, 8, 30, 1.0, 6.0, true, 3.0, false, 42, "Auto (classic)", "Yaw", "#000000", "#FFFFFF", 0.5);
        // 4 values * 2 (CW/CCW) = 8 active trials + 7 interleaved baseline pauses = 15 items
        Check(classicSweep.Count == 15, "4 log steps x CW/CCW + interleaved pauses = 15 items, got " + classicSweep.Count);
        Check(classicSweep.OfType<JObject>().All(s => s["waveform"] == null), "Auto (classic) omits waveform property for clean legacy compatibility");
        Check((double)classicSweep[1]["contrast"] == 0.0 && (double)classicSweep[1]["speed"] == 0.0 && (double)classicSweep[1]["duration"] == 3.0,
            "Interleaved baseline pause has 0 speed and 0 contrast");

        var sawtoothSweep = ConfigurationUI.OptomotorStudioMath.GenerateSweepStimuli(
            "speed", false, 10, 50, 3, 12, 30, 0.8, 5.0, false, 0.0, false, 1, "Sawtooth", "Pitch", "#112233", "#DDEEFF", 0.4);
        Check(sawtoothSweep.Count == 3 && sawtoothSweep.OfType<JObject>().All(s => (string)s["waveform"] == "Sawtooth" && (string)s["rotationAxis"] == "Pitch"),
            "Explicit waveform and rotationAxis are written to sweep items");

        // Verify LosslessJson preservation when replacing stimuli in an Optomotor document
        string rawOpto = "{\"title\":\"Custom Optomotor\",\"customLabExtension\":9007199254740993,\"loop\":false,\"stimuli\":[]}";
        var parsedOpto = (JObject)ConfigurationUI.LosslessJson.Parse(rawOpto);
        parsedOpto["stimuli"] = sawtoothSweep;
        string serializedOpto = parsedOpto.ToString(Formatting.Indented);
        Check(serializedOpto.Contains("9007199254740993"), "Optomotor sweep edit preserves unknown exact integer extensions");

        // 4. 2D Choice Arena Polar <-> Cartesian geometry
        var north = ConfigurationUI.ArenaGeometryMath.PolarToCartesian(20, 0, 1.5);
        Check(Math.Abs(north.x) < 1e-6 && Math.Abs(north.z - 20) < 1e-6 && Math.Abs(north.y - 1.5) < 1e-6, "0 deg points along +Z North");
        var east = ConfigurationUI.ArenaGeometryMath.PolarToCartesian(20, 90, 0);
        Check(Math.Abs(east.x - 20) < 1e-6 && Math.Abs(east.z) < 1e-6, "+90 deg points along +X East");
        var west = ConfigurationUI.ArenaGeometryMath.PolarToCartesian(15, -60, 2);
        var roundTrip = ConfigurationUI.ArenaGeometryMath.CartesianToPolar(west.x, west.y, west.z);
        Check(Math.Abs(roundTrip.radius - 15) < 1e-4 && Math.Abs(roundTrip.angleDeg - (-60)) < 1e-3 && Math.Abs(roundTrip.height - 2) < 1e-4,
            "Polar <-> Cartesian round-trip preserves radius, signed azimuth, and height");

        var objToken = JObject.Parse("{\"type\":\"VerticalBar\",\"polar\":{\"radius\":25,\"angle\":-45,\"height\":0},\"targetSizeMeters\":2.5}");
        ConfigurationUI.ArenaGeometryMath.ResolveObjectPlanarPose(objToken, out double ox, out _, out double oz, out double orad, out double oang, out double ow, out bool oen);
        Check(oen && Math.Abs(orad - 25) < 1e-6 && Math.Abs(oang - (-45)) < 1e-6 && ox < 0 && oz > 0 && Math.Abs(ow - 2.5) < 1e-6,
            "ResolveObjectPlanarPose resolves NW quadrant polar coordinates and targetSizeMeters");

        // 5. Pretty() identifier humanization
        Check(ConfigurationUI.PrettyUnderTest.Pretty("2D") == "2D" && ConfigurationUI.PrettyUnderTest.Pretty("3D") == "3D",
            "Pretty() preserves 2D and 3D acronyms");
        Check(ConfigurationUI.PrettyUnderTest.Pretty("aglHeight") == "Height above ground (AGL)",
            "Pretty() humanizes aglHeight clearly");
        Check(ConfigurationUI.PrettyUnderTest.Pretty("kappa") == "Heading concentration (κ)",
            "Pretty() humanizes kappa with symbol");
        Check(ConfigurationUI.PrettyUnderTest.Pretty("vrConfigs") == "Per-rig overrides",
            "Pretty() humanizes vrConfigs clearly");

        Console.WriteLine($"PASS: {checks} C# UX, tooltip, schema-help, Optomotor sweep, and Arena geometry checks.");
        return 0;
    }
}
'''


def verify_static_assets() -> int:
    count = 0
    # 1. Verify field-help.json has all new Stage 2B keys and non-empty descriptions
    field_help = json.loads((ROOT / "Assets/Resources/ConfigurationUI/field-help.json").read_text(encoding="utf-8"))
    required_keys = [
        "waveform", "contrastCurve", "resetPhase", "targetSizeMeters", "enableCollider",
        "nearClipPlane", "farClipPlane", "horizonMaskDegrees", "skyEulerOffset",
        "panoramaRotationDegrees", "sessionSeconds", "pathGround", "pathWidthCm",
        "monitorLayout", "monitorLayout.shape", "monitorLayout.faces",
        "gridType", "polar", "position", "kappa", "mu", "aglHeight", "rugosity"
    ]
    for key in required_keys:
        assert key in field_help and len(field_help[key].strip()) >= 25, f"Missing or too-short help for {key}"
        count += 1

    # 2. Verify USS files have balanced braces and key design-system selectors
    for uss_rel in [
        "Assets/Resources/ConfigurationUI/workbench.uss",
        "Assets/Resources/ConfigurationUI/apparatus.uss",
        "Assets/Resources/ConfigurationUI/recording-library.uss",
    ]:
        text = (ROOT / uss_rel).read_text(encoding="utf-8")
        # Strip CSS comments before counting braces
        stripped = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
        assert stripped.count("{") == stripped.count("}"), f"Unbalanced braces in {uss_rel}"
        count += 1

    workbench_uss = (ROOT / "Assets/Resources/ConfigurationUI/workbench.uss").read_text(encoding="utf-8")
    for selector in [
        ".switch-track", ".switch-knob", ".arena-map-card", ".grating-card",
        ".sky-mode-tile", ".dynamic-step-card", ".sequence-compact-inspector",
        ".hover-help-title", ".hover-help-facts", ".clutter-summary-card"
    ]:
        assert selector in workbench_uss, f"Missing selector {selector} in workbench.uss"
        count += 1

    rec_uss = (ROOT / "Assets/Resources/ConfigurationUI/recording-library.uss").read_text(encoding="utf-8")
    assert ".dataset-readme-viewer" in rec_uss, "Missing .dataset-readme-viewer in recording-library.uss"
    count += 1
    return count


def main():
    py_checks = verify_static_assets()
    dotnet = find_dotnet()
    if not dotnet:
        raise SystemExit("A local .NET SDK is required.")
    newtonsoft = find_newtonsoft(ROOT)
    if not newtonsoft:
        raise SystemExit("Newtonsoft.Json.dll is required.")

    sdk_out = subprocess.check_output([dotnet, "--list-sdks"], text=True)
    version = max(map(int, re.findall(r"^(\d+)\.", sdk_out, re.M)))

    opto_src = (ROOT / "Assets/Scripts/ConfigurationUI/ConfigWorkbench.Optomotor.cs").read_text(encoding="utf-8")
    arena_src = (ROOT / "Assets/Scripts/ConfigurationUI/ConfigWorkbench.ArenaMap.cs").read_text(encoding="utf-8")
    tips_src = (ROOT / "Assets/Scripts/ConfigurationUI/WorkbenchTooltips.cs").read_text(encoding="utf-8")
    builder_src = (ROOT / "Assets/Scripts/ConfigurationUI/ConfigWorkbench.Builder.cs").read_text(encoding="utf-8")

    program_cs = (
        CSHARP_HARNESS
        .replace("OPTOMOTOR_MATH_SOURCE", extract_block(opto_src, "public static class OptomotorStudioMath"))
        .replace("ARENA_MATH_SOURCE", extract_block(arena_src, "public static class ArenaGeometryMath"))
        .replace("NEEDS_HELP_BADGE_SOURCE", extract_block(tips_src, "public static bool NeedsHelpBadge"))
        .replace("RESOLVE_TARGET_SOURCE", extract_block(tips_src, "public static VisualElement ResolveTarget"))
        .replace("SHOULD_SHOW_SOURCE", extract_block(tips_src, "public static bool ShouldShowTooltip"))
        .replace("SPLIT_FACTS_SOURCE", extract_block(tips_src, "public static (string body, string facts) SplitBodyAndFacts"))
        .replace("NORMALIZE_TEXT_SOURCE", extract_block(tips_src, "private static string NormalizeText"))
        .replace("PRETTY_SOURCE", extract_block(builder_src, "public static string Pretty(string key)"))
    )

    with tempfile.TemporaryDirectory(prefix="matrex-ux-tooltips-") as folder:
        tmp = Path(folder)
        env = dict(
            os.environ,
            DOTNET_CLI_HOME=folder,
            DOTNET_CLI_TELEMETRY_OPTOUT="1",
            DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",
        )
        (tmp / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>")
        (tmp / "Program.cs").write_text(program_cs, encoding="utf-8")
        for extra in [
            "Assets/Scripts/ConfigurationUI/LosslessJson.cs",
            "Assets/Scripts/ConfigurationUI/ConfigSchema.cs",
            "Assets/Scripts/ConfigurationUI/ConfigParameterHelp.cs",
        ]:
            src_path = ROOT / extra
            (tmp / src_path.name).write_text(src_path.read_text(encoding="utf-8"), encoding="utf-8")

        csproj = tmp / "UxRegression.csproj"
        csproj.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f'<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>'
            f'<ItemGroup><Reference Include="Newtonsoft.Json"><HintPath>{escape(str(newtonsoft))}</HintPath></Reference></ItemGroup>'
            f"</Project>"
        )
        build = subprocess.run(
            [dotnet, "build", str(csproj), "--configfile", str(tmp / "NuGet.Config"), "-p:UseSharedCompilation=false", "-v:q"],
            env=env,
            capture_output=True,
            text=True,
        )
        if build.returncode != 0:
            raise SystemExit(build.stdout + build.stderr)
        subprocess.run([dotnet, str(tmp / f"bin/Debug/net{version}.0/UxRegression.dll"), str(ROOT)], env=env, check=True)
        print(f"PASS: {py_checks} static USS/JSON design-system checks.")


if __name__ == "__main__":
    main()
