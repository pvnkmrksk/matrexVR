using System;
using System.IO;
using ConfigurationUI;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>Ready-to-run desktop previews use their own files; apparatus and custom experiment files are never replaced.</summary>
public static class DesktopQuickStart
{
    private static JObject Marker(ConfigWorkspace workspace) => workspace?.System?.Root?["desktopQuickStart"] as JObject;
    public static bool IsQuickStart(ConfigWorkspace workspace)
    {
        if ((int?)Marker(workspace)?["version"] != 1) return false;
        string folder = Path.GetFullPath(Path.Combine(RuntimePaths.ConfigRoot, "QuickStart")) + Path.DirectorySeparatorChar;
        return workspace.System.Path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ||
            Path.GetFullPath(workspace.System.Path) == Path.GetFullPath(Path.Combine(RuntimePaths.ConfigRoot, "system_config.json"));
    }
    public static string Mode(ConfigWorkspace workspace) => (string)Marker(workspace)?["mode"] ?? "flying";
    public static string Scene(ConfigWorkspace workspace) => (string)Marker(workspace)?["scene"] ?? "night-sky";
    public static bool IsDemo(ConfigWorkspace workspace) => (bool?)Marker(workspace)?["demo"] ?? false;

    internal static void ValidateConfiguredBuild(string playerDirectory)
    {
        if (!File.Exists(Path.Combine(playerDirectory, ".matrex-configured-gui-build"))) return;
        string config = Path.Combine(playerDirectory, "Config");
        if (!File.Exists(Path.Combine(config, "system_config.json")) || !File.Exists(Path.Combine(config, "sequenceConfig.json")))
            throw new InvalidOperationException("The configured player requires Config/system_config.json and Config/sequenceConfig.json beside its executable.");
    }

    private static string PortableReference(string root, string path)
    {
        string relative = Path.GetRelativePath(root, path);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative))
            return Path.GetFullPath(path);
        return relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    internal static void RelocateWorkspace(string root, string previousRoot)
    {
        string file = Path.Combine(root, "Desktop", "workspace.json");
        if (!File.Exists(file)) return;
        JObject state;
        try { state = JObject.Parse(File.ReadAllText(file)); }
        catch (Newtonsoft.Json.JsonException) { return; } // InitialSelection handles an unreadable saved choice.
        bool changed = false;
        foreach (string key in new[] { "systemFile", "sequenceFile" })
        {
            string saved = (string)state[key];
            if (string.IsNullOrEmpty(saved) || !Path.IsPathRooted(saved)) continue;
            string reference = PortableReference(previousRoot, saved);
            if (reference == saved || Path.IsPathRooted(reference)) continue;
            state[key] = reference;
            changed = true;
        }
        if (changed) SaveWorkspace(file, state);
    }

    private static void SaveWorkspace(string path, JObject state)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, state.ToString() + "\n");
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    public static bool InitialSelection(out string system, out string sequence)
    {
        system = sequence = null;
        if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "--config-dir") >= 0) return false;
        string root = RuntimePaths.ConfigRoot;
        string state = Path.Combine(root, "Desktop", "workspace.json");
        if (File.Exists(state))
        {
            try
            {
                var saved = JObject.Parse(File.ReadAllText(state));
                string a = (string)saved["systemFile"], b = (string)saved["sequenceFile"];
                if (!string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b))
                {
                    string systemPath = Path.GetFullPath(Path.Combine(root, a));
                    string sequencePath = Path.GetFullPath(Path.Combine(root, b));
                    if (File.Exists(systemPath) && File.Exists(sequencePath))
                    { system = systemPath; sequence = sequencePath; return true; }
                }
            }
            catch (Exception error) { Debug.LogWarning("The saved workspace could not be opened: " + error.Message); }
        }
        system = Path.Combine(root, "system_config.json");
        sequence = Path.Combine(root, "sequenceConfig.json");
        return true;
    }
    public static void RememberWorkspace(string system, string sequence)
    {
        if (Application.isEditor || Array.IndexOf(Environment.GetCommandLineArgs(), "--config-dir") >= 0) return;
        try
        {
            string root = RuntimePaths.ConfigRoot;
            string folder = Path.Combine(root, "Desktop"); Directory.CreateDirectory(folder);
            var state = new JObject { ["schemaVersion"] = 1, ["systemFile"] = PortableReference(root, system), ["sequenceFile"] = PortableReference(root, sequence) };
            SaveWorkspace(Path.Combine(folder, "workspace.json"), state);
        }
        catch (Exception error) { Debug.LogWarning("The experiment is ready, but the last-workspace preference could not be saved: " + error.Message); }
    }

    public static void ApplyToWorkspace(ConfigWorkspace workspace, string mode, string scene, bool demo)
    {
        if (workspace == null) throw new ArgumentNullException(nameof(workspace));
        string folder = EnsureProfile(RuntimePaths.ConfigRoot, mode, scene, demo);
        workspace.SelectPrimary("system", Path.Combine(folder, "system.json"));
        workspace.SelectPrimary("sequence", Path.Combine(folder, "sequence.json"));
        workspace.RefreshReferences();
    }
    public static void SeedFreshProfile(string root)
    {
        string folder = EnsureProfile(root, "flying", "night-sky", true);
        File.Copy(Path.Combine(folder, "system.json"), Path.Combine(root, "system_config.json"), true);
        File.Copy(Path.Combine(folder, "sequence.json"), Path.Combine(root, "sequenceConfig.json"), true);
    }
    public static string EnsureProfile(string root, string mode, string scene, bool demo)
    {
        if (mode != "flying" && mode != "walking") throw new ArgumentException("Choose flying or walking.");
        if (scene != "night-sky" && scene != "forest") throw new ArgumentException("Choose night-sky or forest.");
        string relative = "QuickStart/" + mode + "-" + scene + "-" + (demo ? "demo" : "live");
        string folder = Path.Combine(root, relative); Directory.CreateDirectory(folder);
        var native = Screen.currentResolution;
        var system = new JObject {
            ["desktopQuickStart"] = new JObject { ["version"] = 1, ["mode"] = mode, ["scene"] = scene, ["demo"] = demo },
            ["targetDisplay"] = 0, ["targetFrameRate"] = 60,
            ["telemetry"] = new JObject { ["enabled"] = true, ["bindAddress"] = "127.0.0.1", ["port"] = 9880, ["rateHz"] = 20, ["contextIntervalSeconds"] = 2, ["topic"] = "matrex.telemetry.v2" },
            ["statusOverlay"] = new JObject { ["visible"] = false, ["targetDisplay"] = 0 },
            ["overheadCamera"] = new JObject { ["enabled"] = false },
            ["configs"] = new JArray(new JObject {
                ["vrId"] = "VR1", ["speciesName"] = "", ["closedLoopMode"] = mode == "flying" ? "Rekkefly" : "Hejjetrac",
                ["desktopPreview"] = true, ["displayOrder"] = "F", ["targetDisplay"] = 0,
                ["ledPanelWidth"] = Math.Max(1, native.width), ["ledPanelHeight"] = Math.Max(1, native.height),
                ["startRow"] = 0, ["startCol"] = 0, ["horizontal"] = true,
                ["zmqAddress"] = "127.0.0.1", ["zmqPort"] = 9871, ["sphereDiameter"] = 2.6,
                ["manualControls"] = new JObject { ["enabled"] = true, ["translateSpeed"] = mode == "flying" ? 7 : 1.5, ["rotateSpeed"] = 50, ["maxTranslateSpeed"] = 30, ["maxRotateSpeed"] = 180, ["allowVerticalTranslation"] = mode == "flying" }
            })
        };
        var environment = EnvironmentDefaults(mode, scene);
        var sequence = SequenceDefaults(mode, scene, demo);
        WriteMissing(Path.Combine(folder, "system.json"), system);
        WriteMissing(Path.Combine(folder, scene + ".json"), environment);
        WriteMissing(Path.Combine(folder, "sequence.json"), sequence);
        return folder;
    }
    /// <summary>Factory values for a new starter. Existing edited files are never loaded or normalized here.</summary>
    public static JObject EnvironmentDefaults(string mode, string scene)
    {
        if (mode != "flying" && mode != "walking") throw new ArgumentException("Choose flying or walking.");
        if (scene != "night-sky" && scene != "forest") throw new ArgumentException("Choose night-sky or forest.");
        var environment = new JObject {
            ["objects"] = new JArray(), ["initialPosition"] = new JObject { ["x"] = 0, ["y"] = 100, ["z"] = 0 },
            ["initialRotation"] = new JObject { ["x"] = 0, ["y"] = 0, ["z"] = 0 },
            ["closedLoopOrientation"] = true, ["closedLoopPosition"] = mode == "walking",
            ["walkingPositionGain"] = .01, ["walkingOrientationGain"] = 1,
            ["autopilotEnabled"] = mode == "flying", ["autopilotSpeed"] = 7,
            ["aglHeight"] = mode == "flying" && scene == "night-sky" ? 100 : 1.6,
            ["groundLayerMask"] = 1, ["randomInitialRotation"] = false,
            ["resetPositionOnStart"] = true, ["resetRotationOnStart"] = true,
            ["nightSky"] = new JObject { ["enabled"] = scene == "night-sky", ["latitude"] = -35.894409, ["longitude"] = 148.453948, ["date"] = "2026-10-07", ["localTime"] = "22:00:00", ["utcOffsetHours"] = 11, ["advanceWithRealTime"] = false, ["imageWidth"] = 4096, ["exposure"] = .9, ["faintDetailCutoff"] = .03 }
        };
        if (scene == "forest")
        {
            environment["uniformSkyColor"] = new JObject { ["r"] = .57, ["g"] = .72, ["b"] = .86, ["a"] = 1 };
            var trees = (JArray)environment["objects"];
            for (int row = 0; row < 7; row++)
                for (int column = -3; column <= 3; column++)
                {
                    if (column == 0) continue; // An open walking/flying corridor.
                    trees.Add(new JObject { ["type"] = "tree01", ["groundOnTerrain"] = true,
                        ["position"] = new JObject { ["x"] = column * 12 + (row % 2) * 3, ["y"] = 0, ["z"] = row * 24 + 8 },
                        ["scale"] = new JObject { ["x"] = 1, ["y"] = 1, ["z"] = 1 } });
                }
        }
        return environment;
    }
    public static JObject SequenceDefaults(string mode, string scene, bool demo)
    {
        string relative = "QuickStart/" + mode + "-" + scene + "-" + (demo ? "demo" : "live");
        var sequence = new JObject { ["autoStart"] = false, ["loop"] = true, ["loopStartIndex"] = 0, ["randomise"] = false,
            ["sequences"] = new JArray(new JObject { ["sceneName"] = "Choice_Selwyn", ["duration"] = 600, ["gain"] = 35, ["autoTrim"] = false, ["reloadScene"] = false,
                ["parameters"] = new JObject { ["configFile"] = relative + "/" + scene + ".json" } }) };
        return sequence;
    }
    private static void WriteMissing(string path, JObject value) { if (!File.Exists(path)) File.WriteAllText(path, value.ToString() + "\n"); }
    public static Vector3 GroundPosition(Vector3 position)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            Vector3 local = position - terrain.transform.position, size = terrain.terrainData.size;
            if (local.x >= 0 && local.z >= 0 && local.x <= size.x && local.z <= size.z)
            { position.y += terrain.SampleHeight(position) + terrain.transform.position.y; break; }
        }
        return position;
    }
}
