#!/usr/bin/env python3
"""Check ExperimentStarterCatalog (all 9 publication modalities + shipped starters) against packaged JSON and scenes."""
from pathlib import Path
from xml.sax.saxutils import escape
import json
import math
import os
import re
import subprocess
import tempfile

from _dotnet_test_env import find_dotnet

ROOT = Path(__file__).resolve().parents[1]
STREAMING = ROOT / "Assets/StreamingAssets"
EXPECTED_WORLDS = {
    "flat-base": "Choice",
    "forest-floor": "TerrainChoice_RoughLeft_SmoothRight",
    "dense-forest": "Choice_Selwyn",
    "real-world-terrain": "Choice_Selwyn",
    "optomotor": "Optomotor",
}

CATALOG_EXPORTER = r'''
using System;
using System.Linq;
using ConfigurationUI;

static class Program
{
    public static int Main()
    {
        var all = ExperimentStarterCatalog.All;
        var modalities = ExperimentStarterCatalog.ModalityPresets;
        if (modalities.Count != 9)
            throw new Exception("Expected 9 featured publication modalities, got " + modalities.Count);
        if (!modalities.Select(m => m.ModalityNumber).SequenceEqual(Enumerable.Range(1, 9)))
            throw new Exception("Featured modalities must cover ModalityNumber 1..9 in order.");
        if (all.Select(e => e.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() != all.Count)
            throw new Exception("Duplicate ExperimentStarterEntry Id.");
        if (all.Select(e => e.SequencePath).Distinct(StringComparer.OrdinalIgnoreCase).Count() != all.Count)
            throw new Exception("Duplicate ExperimentStarterEntry SequencePath.");
        if (ExperimentStarterCatalog.Filter("9 Modalities", "").Count != 9)
            throw new Exception("'9 Modalities' category filter must return all 9 modalities.");
        if (ExperimentStarterCatalog.Filter("All", "Kannadi").Count == 0)
            throw new Exception("Search filter for 'Kannadi' returned empty.");
        var byPath = ExperimentStarterCatalog.FindBySequencePath("/abs/Config/Examples/Sequences/kannadi-entrainment-social.sequence.json");
        if (byPath == null || byPath.ModalityNumber != 4)
            throw new Exception("FindBySequencePath failed to match suffix path.");

        foreach (var e in all)
            Console.WriteLine($"{e.Id}\t{e.Category}\t{e.ModalityNumber}\t{e.IsFeaturedModality}\t{e.Title}\t{e.SceneName}\t{e.SequencePath}");
        return 0;
    }
}
'''


def load_catalog_entries() -> list[dict]:
    dotnet = find_dotnet()
    if not dotnet:
        raise SystemExit("A local .NET SDK is required.")
    version = max(map(int, re.findall(r"^(\d+)\.", subprocess.check_output([dotnet, "--list-sdks"], text=True), re.M)))
    catalog_cs = ROOT / "Assets/Scripts/ConfigurationUI/ExperimentStarterCatalog.cs"

    with tempfile.TemporaryDirectory(prefix="matrex-starter-catalog-") as folder:
        tmp = Path(folder)
        env = dict(os.environ, DOTNET_CLI_HOME=folder, DOTNET_CLI_TELEMETRY_OPTOUT="1", DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1")
        (tmp / "NuGet.Config").write_text("<configuration><packageSources><clear /></packageSources></configuration>")
        (tmp / "Program.cs").write_text(CATALOG_EXPORTER, encoding="utf-8")
        csproj = tmp / "CatalogCheck.csproj"
        csproj.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f"<PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net{version}.0</TargetFramework></PropertyGroup>"
            f'<ItemGroup><Compile Include="{escape(str(catalog_cs))}" /></ItemGroup>'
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
        out = subprocess.check_output([dotnet, str(tmp / f"bin/Debug/net{version}.0/CatalogCheck.dll")], env=env, text=True)

    entries = []
    for line in out.strip().splitlines():
        entry_id, category, mod_num, featured, title, scene_name, seq_path = line.split("\t")
        entries.append({
            "id": entry_id,
            "category": category,
            "modality": int(mod_num),
            "featured": featured == "True",
            "title": title,
            "scene": scene_name,
            "path": seq_path,
        })
    return entries


def main():
    checks = 0

    def check(condition, message):
        nonlocal checks
        checks += 1
        if not condition:
            raise AssertionError(message)

    build = (ROOT / "ProjectSettings/EditorBuildSettings.asset").read_text(encoding="utf-8")
    enabled = {
        name
        for flag, name in re.findall(r"- enabled:\s*(\d+)\s+path:\s*Assets/Scenes/(.+?)\.unity", build)
        if flag == "1"
    }

    entries = load_catalog_entries()
    check(len(entries) >= 25, "ExperimentStarterCatalog lost its shipped presets")
    featured = [e for e in entries if e["featured"]]
    check(len(featured) == 9, "Expose all 9 featured publication modality presets")

    world_entries = [e for e in entries if e["path"].startswith("Examples/Worlds/") and e["path"].endswith(".sequence.json")]
    check(
        {Path(e["path"]).name.removesuffix(".sequence.json") for e in world_entries} == set(EXPECTED_WORLDS),
        "ExperimentStarterCatalog and required five-world starter set disagree",
    )

    catalog = json.loads((ROOT / "Assets/Resources/ConfigurationUI/choice-assets.json").read_text(encoding="utf-8"))["scenes"]
    worlds = {}

    for item in entries:
        title = item["title"]
        reference = item["path"]
        sequence_path = STREAMING / reference
        check(sequence_path.is_file(), f"Missing sequence starter: {title}: {reference}")
        sequence = json.loads(sequence_path.read_text(encoding="utf-8"))
        rows = sequence.get("sequences", [])
        check(bool(rows), f"Starter is empty: {reference}")
        for row in rows:
            scene = row.get("sceneName")
            resolved_scene = "Kannadi" if scene == "Swarm" else scene
            check(resolved_scene in enabled, f"Starter uses scene excluded from desktop build: {scene}")
            file = row.get("parameters", {}).get("configFile") or row.get("parameters", {}).get("design")
            check(bool(file) and (STREAMING / file).is_file(), f"Missing experiment for {reference}: {file}")
            experiment = json.loads((STREAMING / file).read_text(encoding="utf-8"))
            check(not experiment.get("sourceBuildOnly", False), f"Starter requires a source-only build: {file}")

        if not (reference.startswith("Examples/Worlds/") and reference.endswith(".sequence.json")):
            continue

        key = sequence_path.name.removesuffix(".sequence.json")
        check(len(rows) == 1, f"World example should be a simple single block: {key}")
        row = rows[0]
        check(row["sceneName"] == EXPECTED_WORLDS[key], f"Unexpected world mapping: {key}")
        check(sequence.get("autoStart") is False and sequence.get("loop") is False,
              f"Starter must require explicit start and stop after one pass: {key}")
        check(sequence.get("randomSeedMode") == "Fixed" and sequence.get("randomSeed") == 1,
              f"Starter reproducibility defaults missing: {key}")
        check(all(isinstance(document.get("title"), str) and document["title"].strip()
                  for document in (sequence, row, experiment)), f"Human titles missing: {key}")
        check(bool(sequence.get("comments")) and bool(experiment.get("comments")), f"Context/units missing: {key}")
        check(isinstance(row["duration"], (float, int)) and 0 < row["duration"] <= 120,
              f"Use a bounded inspection duration: {key}")
        sun = experiment.get("sun", {})
        check(sun.get("enabled") is True and sun.get("intensity", -1) >= 0, f"Sun controls missing: {key}")
        check(set(sun.get("rotation", {})) == {"x", "y", "z"}
              and all(0 <= value <= 360 for value in sun["rotation"].values()), f"Sun angles invalid: {key}")
        check(all(0 <= sun["color"][axis] <= 1 for axis in ("r", "g", "b")), f"Sun color invalid: {key}")
        if key != "optomotor":
            check(experiment.get("autopilotEnabled") is False, f"World must not start scripted movement: {key}")
            check(experiment.get("resetPositionOnStart") is True
                  and experiment.get("resetRotationOnStart") is True, f"Initial pose ownership missing: {key}")
        object_names = {entry["name"] for entry in catalog.get(row["sceneName"], {}).get("objects", [])}
        for obj in experiment.get("objects", []):
            check(obj["type"] in object_names, f"Object not registered in packaged scene: {obj['type']}")
            check(all(math.isfinite(obj["scale"][axis]) and 0 < obj["scale"][axis] <= 2 for axis in ("x", "y", "z")),
                  f"Unsafe starter object scale: {key}")
            check(all(math.isfinite(obj["position"][axis]) for axis in ("x", "y", "z")), f"Object position invalid: {key}")
        worlds[key] = experiment

    check(worlds["flat-base"]["objects"] == [], "Flat base must be ready for experimenter-added objects")
    check("m_Name: Plane" in (ROOT / "Assets/Scenes/Choice.unity").read_text(encoding="utf-8"),
          "Flat example lost its authored ground plane")
    floor = worlds["forest-floor"]["rugosity"]
    check(floor["enabled"] and floor["visualSurface"] == floor["collisionSurface"] == "RoughSmooth",
          "Forest floor starts with both cues on the authored rough-left/smooth-right layout")
    check(floor["conditionPrefab"] == "terrain-following-walk", "Forest-floor starter activates its experiment prefab")
    check(floor["centimetersPerUnit"] == 1 and floor["clearanceCm"] == 1.7 and floor["textureScale"] == 1,
          "Forest-floor units/clearance changed")
    trees = worlds["dense-forest"]["objects"]
    check(len(trees) == 90 and all(tree.get("groundOnTerrain") for tree in trees), "Dense forest requires 90 grounded trees")
    check(all(abs(tree["position"]["x"]) >= 8 for tree in trees), "Keep the central forest corridor open")
    for name in ("dense-forest", "real-world-terrain"):
        check(worlds[name]["walkingPositionGain"] == 0.01 and worlds[name]["aglHeight"] == 1.6,
              f"Metre-scale walking conversion or ground-following height changed: {name}")
    check(worlds["real-world-terrain"]["objects"] == [], "Real terrain example should not add stimuli")
    drum = worlds["optomotor"]
    check(sum(stimulus["duration"] for stimulus in drum["stimuli"]) == 30, "Drum must match its 30-second inspection block")
    check(all(stimulus["frequency"] > 0 and stimulus["speed"] >= 0 and 0 <= stimulus["contrast"] <= 1
              and stimulus["closedLoopPosition"] is False and stimulus["closedLoopOrientation"] is False
              for stimulus in drum["stimuli"]), "Optomotor example must remain centered and open-loop")

    canonical = "Examples/Sequences/kannadi-entrainment-social.sequence.json"
    check(any(e["path"] == canonical and e["featured"] and e["modality"] == 4 for e in entries),
          "Modality 4 must feature the canonical continuous Kannadi phase starter")
    sequence = json.loads((STREAMING / canonical).read_text(encoding="utf-8"))
    check(len(sequence["sequences"]) == 1, "Entrainment/social phases must be one atomic outer block")
    row = sequence["sequences"][0]
    check(row["sceneName"] == "Kannadi" and row["reloadScene"] is False and row["duration"] == 420,
          "Canonical population example must retain one Kannadi scene for 120+300 seconds")
    experiment = json.loads((STREAMING / row["parameters"]["configFile"]).read_text(encoding="utf-8"))
    pre, stimulus, post = (experiment[key] for key in ("preStimulus", "stimulus", "postStimulus"))
    check(pre["enabled"] and pre["durationSeconds"] == 120 and pre["populationMode"] == "Swarm",
          "Pre-stimulus must provide 120 seconds of ordered swarm entrainment")
    check(stimulus["enabled"] and stimulus["durationSeconds"] == 300 and stimulus["populationMode"] == "Mirror",
          "Stimulus must provide 300 seconds of mirror/social coupling")
    check(not stimulus["resetPositionOnStart"] and not stimulus["resetRotationOnStart"],
          "Social stimulus must preserve the tracked pose from entrainment")
    check(post["enabled"] is False and not post["resetPositionOnStart"] and not post["resetRotationOnStart"],
          "Optional post-stimulus must start disabled with pose continuity")
    ordered = json.loads((STREAMING / "Examples/Swarm/ordered-entrainment.example.json").read_text(encoding="utf-8"))
    social = json.loads((STREAMING / "Examples/Kannadi/social-coupling.example.json").read_text(encoding="utf-8"))
    check(all(pre[key] == value for key, value in ordered.items()), "Canonical pre-phase must preserve ordered stimulus payload")
    check(all(stimulus[key] == value for key, value in social.items()
              if key not in ("resetPositionOnStart", "resetRotationOnStart")),
          "Canonical social phase must preserve stimulus settings apart from pose resets")

    print(f"PASS: {checks} ExperimentStarterCatalog, 9-modality, and world-starter checks.")


if __name__ == "__main__":
    main()
