#!/usr/bin/env python3
"""Offline host verification for MATREX VR Universal Dark v2 UX:
- Zero-jargon & progressive schema gates (no 'Unset · null' / 'Set value' / 'Inherited / scene default' / duplicate sky dropdowns in v2 inspectors)
- Universal Refined Dark design tokens & 3-level hierarchy selectors in USS
- 9-Modality ExperimentStarterCatalog, ProtocolSelectionModel, WorkbenchPrimaryActionPolicy, and ExperimentBlocks.CleanTitle/HumanSceneName
- 100% schemas.json + field-help.json scientific tooltip coverage & echo suppression
- Optomotor psychophysics & Sweep Builder math + LosslessJson preservation
- 2D Choice Arena Polar <-> Cartesian geometry & canonical polar round-trips
"""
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

public sealed class HeadingReferenceConfig
{
    public bool enabled;
    public void WithinDuration(double seconds, out string warning) { warning = null; }
}

public static class RunConfigArchive
{
    public static string Decode(byte[] bytes) => System.Text.Encoding.UTF8.GetString(bytes);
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
        var parentSetting = new UnityEngine.UIElements.VisualElement { name = "row-gain", tooltip = "Outer setting tooltip\n\nJSON: gain\nOmitted default: 1" };
        var innerSpin = new UnityEngine.UIElements.VisualElement { name = "spin-up-gain", tooltip = "Increase Gain" };
        var iconLeaf = new UnityEngine.UIElements.VisualElement { name = "icon" };
        parentSetting.Add(innerSpin);
        innerSpin.Add(iconLeaf);
        Check(ReferenceEquals(ConfigurationUI.TooltipLogicUnderTest.ResolveTarget(iconLeaf), innerSpin),
            "Innermost tooltip target must win over outer form row container");
        Check(ReferenceEquals(ConfigurationUI.TooltipLogicUnderTest.ResolveTarget(parentSetting), parentSetting),
            "Direct hover on form row resolves row tooltip");

        Check(!ConfigurationUI.TooltipLogicUnderTest.ShouldShowTooltip("Save changes", "Save changes"),
            "Identical label and tooltip echo must be suppressed");
        Check(!ConfigurationUI.TooltipLogicUnderTest.ShouldShowTooltip("Motion", "  motion...  "),
            "Case/whitespace/punctuation-insensitive echo must be suppressed");
        Check(ConfigurationUI.TooltipLogicUnderTest.ShouldShowTooltip("Rig Setup", "Configure hardware, VR1–VR16 rigs, LED panels and tracking inputs."),
            "Distinct descriptive tooltip must be shown");

        var split = ConfigurationUI.TooltipLogicUnderTest.SplitBodyAndFacts(parentSetting.tooltip);
        Check(split.body == "Outer setting tooltip" && split.facts.StartsWith("JSON: gain", StringComparison.Ordinal),
            "SplitBodyAndFacts separates prose from JSON metadata");
        Check(ConfigurationUI.TooltipLogicUnderTest.NeedsHelpBadge("kappa") &&
              ConfigurationUI.TooltipLogicUnderTest.NeedsHelpBadge("dutyCycle") &&
              !ConfigurationUI.TooltipLogicUnderTest.NeedsHelpBadge("title"),
            "NeedsHelpBadge marks scientific parameters selectively");

        // 3. 9-Modality ExperimentStarterCatalog, ProtocolSelectionModel, WorkbenchPrimaryActionPolicy & CleanTitle
        var modalities = ConfigurationUI.ExperimentStarterCatalog.ModalityPresets;
        Check(modalities.Count == 9 && modalities.Select(m => m.ModalityNumber).SequenceEqual(Enumerable.Range(1, 9)),
            "ExperimentStarterCatalog must expose all 9 canonical publication modalities in 1..9 order");
        foreach (var entry in ConfigurationUI.ExperimentStarterCatalog.All)
        {
            string seqFile = Path.Combine(repoRoot, "Assets/StreamingAssets", entry.SequencePath);
            Check(File.Exists(seqFile), "Missing starter sequence file: " + entry.SequencePath);
            Check(!entry.Title.EndsWith(".json", StringComparison.OrdinalIgnoreCase) && !entry.Title.Contains("__"),
                "Starter title must be clean human text: " + entry.Title);
        }

        Check(ConfigurationUI.ExperimentBlocks.CleanTitle("Config/sequenceConfig.json",
            JObject.Parse("{\"sequences\":[{\"title\":\"Yaw Sweep\",\"sceneName\":\"Optomotor\"},{\"sceneName\":\"Choice\"}]}")) == "Yaw Sweep + 1 more",
            "CleanTitle must summarize untitled sequenceConfig.json using human step titles");
        Check(ConfigurationUI.ExperimentBlocks.CleanTitle("Config/__v2-optomotor.experiment.json") == "Optomotor",
            "CleanTitle must strip __v2- prefix and compound .experiment.json suffix");
        Check(ConfigurationUI.ExperimentBlocks.HumanSceneName("Choice_Hangar3d") == "3D-Scanned Hangar Mesh" &&
              ConfigurationUI.ExperimentBlocks.HumanSceneName("Choice_Selwyn") == "Selwyn Satellite Terrain",
            "HumanSceneName maps technical Unity scene IDs to clear human world names");

        Check(ConfigurationUI.ProtocolSelectionModel.SelectAfterRemove(2, 3) == 1 &&
              ConfigurationUI.ProtocolSelectionModel.SelectAfterDuplicate(1, 3) == 2 &&
              ConfigurationUI.ProtocolSelectionModel.SelectAfterReorder(0, 2, 0, 3) == 2,
            "ProtocolSelectionModel preserves step selection invariants across remove, duplicate, and reorder");

        var unlinkedCta = ConfigurationUI.WorkbenchPrimaryActionPolicy.Evaluate(new ConfigurationUI.WorkbenchActionContext
        {
            Area = ConfigurationUI.WorkbenchArea.Experiment,
            Stage = ConfigurationUI.ExperimentStage.StepDetails,
            IsApparatusConfigured = true,
            EditingUnlinkedDocument = true,
            EditingDocumentTitle = "Custom Grating",
            ActiveSequenceTitle = "Active Study",
            SequenceStepCount = 2
        });
        Check(unlinkedCta.Kind == ConfigurationUI.PrimaryActionKind.LinkUnlinkedStimulus && unlinkedCta.RunTargetBadge == "UNLINKED FILE",
            "WorkbenchPrimaryActionPolicy prevents silent unlinked-stimulus launch");

        // 4. Optomotor psychophysics & Sweep Builder math + lossless JSON preservation
        Check(Math.Abs(ConfigurationUI.OptomotorStudioMath.SpatialWavelengthDeg(8) - 45.0) < 1e-9, "360 / 8 cycles = 45 deg/cycle");
        Check(Math.Abs(ConfigurationUI.OptomotorStudioMath.SpatialFrequencyCpd(9) - 0.025) < 1e-9, "9 / 360 = 0.025 cpd");
        Check(Math.Abs(ConfigurationUI.OptomotorStudioMath.TemporalFrequencyHz(-30, 12) - 1.0) < 1e-9, "|30| * 12 / 360 = 1.0 Hz");

        double[] logSteps = ConfigurationUI.OptomotorStudioMath.SampleSweepValues(true, 2, 32, 5);
        Check(logSteps.Length == 5 && Math.Abs(logSteps[0] - 2) < 1e-6 && Math.Abs(logSteps[2] - 8) < 1e-6 && Math.Abs(logSteps[4] - 32) < 1e-6,
            "Logarithmic sweep samples geometric progression [2, 4, 8, 16, 32]");

        var classicSweep = ConfigurationUI.OptomotorStudioMath.GenerateSweepStimuli(
            "frequency", true, 2, 16, 4, 8, 30, 1.0, 6.0, true, 3.0, false, 42, "Auto (classic)", "Yaw", "#000000", "#FFFFFF", 0.5);
        Check(classicSweep.Count == 15, "4 log steps x CW/CCW + interleaved pauses = 15 items, got " + classicSweep.Count);
        Check(classicSweep.OfType<JObject>().All(s => s["waveform"] == null), "Auto (classic) omits waveform property for clean legacy compatibility");
        Check((double)classicSweep[1]["contrast"] == 0.0 && (double)classicSweep[1]["speed"] == 0.0 && (double)classicSweep[1]["duration"] == 3.0,
            "Interleaved baseline pause has 0 speed and 0 contrast");

        var sawtoothSweep = ConfigurationUI.OptomotorStudioMath.GenerateSweepStimuli(
            "speed", false, 10, 50, 3, 12, 30, 0.8, 5.0, false, 0.0, false, 1, "Sawtooth", "Pitch", "#112233", "#DDEEFF", 0.4);
        Check(sawtoothSweep.Count == 3 && sawtoothSweep.OfType<JObject>().All(s => (string)s["waveform"] == "Sawtooth" && (string)s["rotationAxis"] == "Pitch"),
            "Explicit waveform and rotationAxis are written to sweep items");

        string rawOpto = "{\"title\":\"Custom Optomotor\",\"customLabExtension\":9007199254740993,\"loop\":false,\"stimuli\":[]}";
        var parsedOpto = (JObject)ConfigurationUI.LosslessJson.Parse(rawOpto);
        parsedOpto["stimuli"] = sawtoothSweep;
        string serializedOpto = parsedOpto.ToString(Formatting.Indented);
        Check(serializedOpto.Contains("9007199254740993"), "Optomotor sweep edit preserves unknown exact integer extensions");

        // 5. 2D Choice Arena Polar <-> Cartesian geometry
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
            "ResolveObjectPlanarPose resolves NW quadrant Choice_desync polar coordinates and targetSizeMeters");

        var choiceTemplate = JObject.Parse(File.ReadAllText(Path.Combine(repoRoot, "Assets/StreamingAssets/Templates/choice.template.json")));
        ConfigurationUI.ArenaGeometryMath.ResolveObjectPlanarPose((JObject)choiceTemplate["objects"][0], out double tx, out double ty, out double tz, out double trad, out double tang, out _, out _);
        Check(Math.Abs(trad - 20.0) < 1e-6 && Math.Abs(tang - 15.0) < 1e-6 && Math.Abs(ty - (-1.0)) < 1e-6 && tx > 5.0 && tz > 19.0,
            "choice.template.json polar position.{radius,angle,height} resolves to exact non-zero NE coordinates");

        var binaryChoice = JObject.Parse(File.ReadAllText(Path.Combine(repoRoot, "Assets/StreamingAssets/Examples/Choice/binary-cylinders.example.json")));
        ConfigurationUI.ArenaGeometryMath.ResolveObjectPlanarPose((JObject)binaryChoice["objects"][0], out double bx0, out _, out double bz0, out double br0, out double ba0, out _, out _);
        ConfigurationUI.ArenaGeometryMath.ResolveObjectPlanarPose((JObject)binaryChoice["objects"][1], out double bx1, out _, out double bz1, out double br1, out double ba1, out _, out _);
        Check(Math.Abs(br0 - 20.0) < 1e-6 && Math.Abs(ba0 - (-45.0)) < 1e-6 && bx0 < -14.0 && bz0 > 14.0,
            "binary-cylinders object 0 resolves to r=20, angle=-45 deg");
        Check(Math.Abs(br1 - 20.0) < 1e-6 && Math.Abs(ba1 - 45.0) < 1e-6 && bx1 > 14.0 && bz1 > 14.0,
            "binary-cylinders object 1 resolves to r=20, angle=+45 deg");

        var movingBand = JObject.Parse(File.ReadAllText(Path.Combine(repoRoot, "Assets/StreamingAssets/Examples/Choice/moving-band.example.json")));
        ConfigurationUI.ArenaGeometryMath.ResolveObjectPlanarPose((JObject)movingBand["objects"][0], out _, out _, out double mbz, out double mbr, out _, out _, out _);
        Check(mbr > 0 && Math.Abs(mbz) > 0, "moving-band.example.json polar position resolves non-zero coordinates");

        var editableChoiceObj = (JObject)choiceTemplate["objects"][0].DeepClone();
        ConfigurationUI.ArenaGeometryMath.ApplyPolarPlacement(editableChoiceObj, 35.5, -60.0, 2.25);
        var editedPos = (JObject)editableChoiceObj["position"];
        Check(editedPos["x"].Type == JTokenType.Null && editedPos["y"].Type == JTokenType.Null && editedPos["z"].Type == JTokenType.Null,
            "ApplyPolarPlacement keeps x/y/z null on Choice objects so ChoiceController uses polar coordinates");
        ConfigurationUI.ArenaGeometryMath.ResolveObjectPlanarPose(editableChoiceObj, out double ex, out double ey, out double ez, out double er, out double ea, out _, out _);
        Check(Math.Abs(er - 35.5) < 1e-6 && Math.Abs(ea - (-60.0)) < 1e-6 && Math.Abs(ey - 2.25) < 1e-6 && ex < -30.0 && ez > 17.0,
            "ApplyPolarPlacement round-trips exact Choice polar placement");

        var cartChoiceObj = JObject.Parse("{\"type\":\"Cube\",\"position\":{\"x\":3,\"y\":0,\"z\":4}}");
        ConfigurationUI.ArenaGeometryMath.ApplyPolarPlacement(cartChoiceObj, 18.0, 90.0, 0.5);
        Check(cartChoiceObj["position"]["x"].Type == JTokenType.Null && (double)cartChoiceObj["position"]["radius"] == 18.0 && (double)cartChoiceObj["position"]["angle"] == 90.0,
            "ApplyPolarPlacement converts Cartesian Choice object to canonical polar position");

        var desyncObj = JObject.Parse("{\"type\":\"Cylinder\",\"polar\":{\"radius\":10,\"angle\":0,\"height\":0}}");
        ConfigurationUI.ArenaGeometryMath.ApplyPolarPlacement(desyncObj, 22.0, -30.0, 1.0);
        Check(desyncObj["position"] == null && (double)desyncObj["polar"]["radius"] == 22.0 && (double)desyncObj["polar"]["angle"] == -30.0,
            "ApplyPolarPlacement preserves Choice_desync polar container without adding position");

        // 6. Pretty() identifier humanization & European comma-decimal locale safety
        Check(ConfigurationUI.PrettyUnderTest.Pretty("2D") == "2D" && ConfigurationUI.PrettyUnderTest.Pretty("3D") == "3D",
            "Pretty() preserves 2D and 3D acronyms");
        Check(ConfigurationUI.PrettyUnderTest.Pretty("aglHeight") == "Height above ground (AGL)",
            "Pretty() humanizes aglHeight clearly");
        Check(ConfigurationUI.PrettyUnderTest.Pretty("kappa") == "Heading concentration (κ)",
            "Pretty() humanizes kappa with symbol");
        Check(ConfigurationUI.PrettyUnderTest.Pretty("vrConfigs") == "Per-rig overrides",
            "Pretty() humanizes vrConfigs clearly");

        var savedCulture = System.Globalization.CultureInfo.CurrentCulture;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            var stepTok = new JValue(0.1);
            string invariantStep = stepTok.ToString(Formatting.None);
            var spun = ConfigurationUI.JsonNumberStepper.Step(
                ConfigurationUI.LosslessJson.Parse("7.1234567890123456789012345678"),
                invariantStep,
                1,
                0);
            Check(spun.ToString() == "7.2234567890123456789012345678",
                "JsonNumberStepper preserves exact decimal digits under de-DE comma locale");
            var floatVal = ConfigurationUI.JsonNumberStepper.Step(new JValue(1.5), invariantStep, 1, 0);
            Check(floatVal.ToString() == "1.6" && Math.Abs(ConfigurationUI.LosslessJson.Numeric(new JValue(1.5)) - 1.5) < 1e-9,
                "JsonNumberStepper and LosslessJson.Numeric handle JValue floats under de-DE comma locale");
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = savedCulture;
        }

        Console.WriteLine($"PASS: {checks} C# UX, 9-modality catalog, selection/CTA policy, tooltip, Optomotor sweep, and Arena geometry checks.");
        return 0;
    }
}
'''


def strip_cs_comments(text: str) -> str:
    no_block = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return re.sub(r"//[^\n]*", "", no_block)


def verify_static_assets() -> int:
    count = 0
    # 1. Verify field-help.json has all required scientific & schema keys with meaningful prose
    field_help = json.loads((ROOT / "Assets/Resources/ConfigurationUI/field-help.json").read_text(encoding="utf-8"))
    required_keys = [
        "waveform", "contrastCurve", "resetPhase", "targetSizeMeters", "enableCollider",
        "nearClipPlane", "farClipPlane", "horizonMaskDegrees", "skyEulerOffset",
        "panoramaRotationDegrees", "sessionSeconds", "pathGround", "pathWidthCm",
        "monitorLayout", "monitorLayout.shape", "monitorLayout.faces",
        "gridType", "polar", "position", "kappa", "mu", "aglHeight", "rugosity",
    ]
    for key in required_keys:
        assert key in field_help and len(field_help[key].strip()) >= 25, f"Missing or too-short help for {key}"
        count += 1

    # 2. Verify USS files have balanced braces and Universal Refined Dark v2 design-system selectors
    for uss_rel in [
        "Assets/Resources/ConfigurationUI/workbench.uss",
        "Assets/Resources/ConfigurationUI/apparatus.uss",
        "Assets/Resources/ConfigurationUI/recording-library.uss",
    ]:
        text = (ROOT / uss_rel).read_text(encoding="utf-8")
        stripped = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
        assert stripped.count("{") == stripped.count("}"), f"Unbalanced braces in {uss_rel}"
        count += 1

    workbench_uss = (ROOT / "Assets/Resources/ConfigurationUI/workbench.uss").read_text(encoding="utf-8")
    for token_group in [
        ("--bg-canvas", "#0B0F14", "rgb(11, 15, 20)"),
        ("--bg-shell", "#10161E", "rgb(16, 22, 30)"),
        ("--bg-card", "#151D27", "rgb(21, 29, 39)"),
        ("--accent-solid", "#0F766E", "rgb(15, 118, 110)", "#0D7A70"),
        ("--accent-bright", "#2DD4BF", "rgb(45, 212, 191)"),
    ]:
        assert any(tok.lower() in workbench_uss.lower() for tok in token_group), (
            f"Missing Universal Dark v2 palette token {token_group[0]} in workbench.uss"
        )
        count += 1

    # Verify WCAG 2.1 AA contrast (>= 4.5:1) of --accent-solid against #FFFFFF
    accent_match = re.search(r"--accent-solid\s*:\s*([^;]+);", workbench_uss)
    assert accent_match, "Missing --accent-solid declaration in workbench.uss"
    accent_raw = accent_match.group(1).strip()
    rgb_match = re.match(r"rgba?\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)", accent_raw, re.I)
    hex_match = re.match(r"#([0-9a-f]{6})\b", accent_raw, re.I)
    if rgb_match:
        ar, ag, ab = (int(rgb_match.group(1)), int(rgb_match.group(2)), int(rgb_match.group(3)))
    elif hex_match:
        hx = hex_match.group(1)
        ar, ag, ab = int(hx[0:2], 16), int(hx[2:4], 16), int(hx[4:6], 16)
    else:
        raise AssertionError(f"Unrecognized --accent-solid color syntax in workbench.uss: {accent_raw}")

    def _srgb_linear(channel_255: int) -> float:
        c = channel_255 / 255.0
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

    accent_lum = 0.2126 * _srgb_linear(ar) + 0.7152 * _srgb_linear(ag) + 0.0722 * _srgb_linear(ab)
    white_contrast = (1.0 + 0.05) / (accent_lum + 0.05)
    assert white_contrast >= 4.5, (
        f"--accent-solid ({accent_raw}) vs #FFFFFF contrast is {white_contrast:.2f}:1 (< 4.5:1 WCAG AA)"
    )
    count += 1

    for selector in [
        ".hierarchy-stepper", ".hierarchy-step",
        ".workspace-split", ".workspace-main", ".workspace-visual-stage",
        ".visual-stage-card", ".visual-stage-canvas", ".preset-card-visual",
        ".schema-card", ".schema-card-header", ".schema-card-body", ".schema-item-card",
        ".ui-card", ".ui-form-row", ".ui-numeric", ".ui-segmented", ".ui-optional-field",
        ".preset-gallery-grid", ".preset-gallery-card",
        ".footer-run-target", ".switch-track", ".switch-knob",
        ".hover-help-title", ".hover-help-facts",
        ".badge-warn", ".badge-error", ".is-selected",
    ]:
        assert selector in workbench_uss, f"Missing Universal Dark v2 selector {selector} in workbench.uss"
        count += 1

    rec_uss = (ROOT / "Assets/Resources/ConfigurationUI/recording-library.uss").read_text(encoding="utf-8")
    assert ".dataset-readme-viewer" in rec_uss, "Missing .dataset-readme-viewer in recording-library.uss"
    count += 1

    # 3. Verify zero unstyled .is-active class toggles in ConfigurationUI C# files
    for cs_path in sorted((ROOT / "Assets/Scripts/ConfigurationUI").glob("*.cs")):
        cs_text = strip_cs_comments(cs_path.read_text(encoding="utf-8"))
        assert '"is-active"' not in cs_text, f"{cs_path.name} uses 'is-active' instead of 'is-selected'"
        count += 1

    # 4. Zero-Jargon & Progressive-Reveal Gates across ALL ConfigurationUI C# files
    settings_code = strip_cs_comments((ROOT / "Assets/Scripts/ConfigurationUI/ConfigWorkbench.Settings.cs").read_text(encoding="utf-8"))
    assert "PreventDefault()" not in settings_code, "Settings.cs must not call obsolete EventBase.PreventDefault()"

    forbidden_substrings = [
        "Unset · null",
        "Set value",
        "Inherited / scene default",
        "sky-background-mode",
        "(①)",
        "(②)",
        "(③)",
        "+ +",
    ]
    for cs_path in sorted((ROOT / "Assets/Scripts/ConfigurationUI").glob("*.cs")):
        code = strip_cs_comments(cs_path.read_text(encoding="utf-8"))
        for bad in forbidden_substrings:
            assert bad not in code, f"Legacy schema-plumbing UI artifact '{bad}' found in {cs_path.name}"
        count += 1

    preview_cs = (ROOT / "Assets/Scripts/ConfigurationUI/ConfigurationPreviewRenderer.cs").read_text(encoding="utf-8")
    assert "panorama.width!=panorama.height*2" not in preview_cs, "ConfigurationPreviewRenderer must accept non-2:1 horizon strips"
    count += 1

    workbench_cs = (ROOT / "Assets/Scripts/ConfigurationUI/ConfigWorkbench.cs").read_text(encoding="utf-8")
    assert "ConnectedOutputErrors()" in workbench_cs, "ConfigWorkbench must expose 0-arg ConnectedOutputErrors() for validation"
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

    compile_extras = [
        "Assets/Scripts/ConfigurationUI/LosslessJson.cs",
        "Assets/Scripts/ConfigurationUI/JsonNumberStepper.cs",
        "Assets/Scripts/ConfigurationUI/ConfigSchema.cs",
        "Assets/Scripts/ConfigurationUI/ConfigParameterHelp.cs",
        "Assets/Scripts/ConfigurationUI/ExperimentStarterCatalog.cs",
        "Assets/Scripts/ConfigurationUI/ProtocolSelectionModel.cs",
        "Assets/Scripts/ConfigurationUI/WorkbenchPrimaryActionPolicy.cs",
        "Assets/Scripts/ConfigurationUI/ExperimentBlocks.cs",
        "Assets/Scripts/ConfigurationUI/ForestFloorTreatment.cs",
    ]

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
        includes = "".join(f'<Compile Include="{escape(str(ROOT / rel))}" />' for rel in compile_extras)

        csproj = tmp / "UxRegression.csproj"
        csproj.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f'<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>'
            f'<ItemGroup><Reference Include="Newtonsoft.Json"><HintPath>{escape(str(newtonsoft))}</HintPath></Reference>{includes}</ItemGroup>'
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
        print(f"PASS: {py_checks} static Universal Dark v2 USS, zero-jargon, and schema-help checks.")


if __name__ == "__main__":
    main()
