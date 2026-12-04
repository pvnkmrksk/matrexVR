using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ConfigurationUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Real MainController runs with configured LED/desktop rigs, all sixteen roles and saved pose evidence.</summary>
[InitializeOnLoad]
public static class TerrainChoiceRuntimeValidation
{
    private const string Key = "TerrainChoiceRuntimeValidation.Active";
    private static readonly string[] Experiments = { "terrain-following-walk", "flat-level-walk", "level-gaze-over-terrain", ForestFloorCondition.HiddenTerrain };
    private static readonly string[] Layouts = { "RR", "RS", "SR", "SS" };
    private static readonly Vector2[] ProbePositions = { Vector2.zero, new Vector2(-100, 85), new Vector2(100, 135), new Vector2(-100, 280) };
    private static readonly List<string> checks = new List<string>(), errors = new List<string>();
    private static readonly List<object> cases = new List<object>();
    private static readonly List<object> observations = new List<object>();
    private static readonly HashSet<int> seen = new HashSet<int>();
    private static string output, directory;
    private static int stage, caseIndex, nextFrame, physicalPixelChecks, skippedPixelChecks;
    private static double deadline;
    static TerrainChoiceRuntimeValidation()
    {
        EditorApplication.playModeStateChanged += state => {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key, false)) return;
            output = SessionState.GetString(Key + ".Output", "");
            deadline = EditorApplication.timeSinceStartup + 900;
            nextFrame = Time.frameCount + 10;
            SceneManager.sceneLoaded += Loaded;
            Application.logMessageReceived += Log;
            EditorApplication.update += Tick;
        };
    }
    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY"))) throw new InvalidOperationException("Disposable project only.");
        output = Path.GetFullPath(Path.Combine(Application.dataPath, "../terrain-choice-runtime-validation"));
        Directory.CreateDirectory(output);
        File.Delete(Path.Combine(output, "results.json"));
        SessionState.SetString(Key + ".Output", output);
        SessionState.SetBool(Key, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        EditorApplication.isPlaying = true;
    }
    private static void Loaded(Scene scene, LoadSceneMode mode)
    { foreach (var listener in Object.FindObjectsByType<ZmqListener>(FindObjectsSortMode.None)) listener.enabled = false; }
    private static void Log(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (message.StartsWith("ArgumentOutOfRangeException: Index was out of range.") && stack.Contains("UnityEditor.Search.SearchDatabase")) return;
        errors.Add(message);
    }
    private static void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks.Add(message); }
    private static void Next(int value, int frames = 3) { stage = value; nextFrame = Time.frameCount + frames; }
    private static int RigCount => caseIndex == 1 || caseIndex == 2 ? 4 : 1;
    private static bool Preview => caseIndex == 3;
    private static float ExplicitAgl => Preview ? 3.5f : caseIndex == 1 ? 2.25f : 0;
    private static float EyeClearance => ExplicitAgl > 0 ? ExplicitAgl : 1.7f;
    private static string CaseName => caseIndex == 0 ? "one-rig-led" : caseIndex == 1 ? "four-rig-led-horizontal" : caseIndex == 2 ? "four-rig-led-vertical" : "one-rig-desktop";

    private static void BeginCase(MainController main)
    {
        var system = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Templates/system_config.template.json")));
        var configs = new JArray();
        for (int i = 0; i < RigCount; i++)
            configs.Add(new JObject {
                ["vrId"] = "VR" + (i + 1), ["closedLoopMode"] = Preview ? "Rekkefly" : "Hejjetrac", ["sphereDiameter"] = 2.6,
                ["displayOrder"] = Preview ? "F" : i % 2 == 0 ? "RBLF" : "DRBLFU", ["desktopPreview"] = Preview,
                ["ledPanelWidth"] = 128, ["ledPanelHeight"] = 128,
                ["startRow"] = caseIndex == 2 ? 0 : i + 1, ["startCol"] = caseIndex == 2 ? i + 1 : 1,
                ["horizontal"] = caseIndex != 2, ["targetDisplay"] = 0,
                ["zmqAddress"] = "127.0.0.1", ["zmqPort"] = 29700 + i,
                ["manualControls"] = new JObject { ["enabled"] = false }
            });
        system["configs"] = configs;
        system["targetDisplay"] = 0;
        system["telemetry"] = new JObject { ["enabled"] = false };
        system["statusOverlay"] = new JObject { ["visible"] = false };
        system["overheadCamera"] = new JObject { ["enabled"] = false };
        system["desktopQuickStart"] = new JObject { ["demo"] = true };
        string systemFile = "Validation/terrain-" + CaseName + ".system.json", sequenceFile = "Validation/terrain-" + CaseName + ".sequence.json";
        var probe = ProbePositions[caseIndex];
        Directory.CreateDirectory(Path.Combine(Application.streamingAssetsPath, "Validation"));
        var rows = new JArray();
        foreach (var experiment in Experiments)
        {
            var treatment = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "Examples/Rugosity/sequence-" + experiment + ".json")));
            var sequence = (JArray)treatment["sequences"];
            Check(sequence.Count == Layouts.Length, "Named experiment has four layouts: " + experiment);
            for (int i = 0; i < sequence.Count; ++i)
            {
                string reference = "Examples/Rugosity/" + experiment + "/" + Layouts[i] + ".json";
                var copy = (JObject)sequence[i].DeepClone();
                Check((string)copy["parameters"]["configFile"] == reference, "Dedicated experiment/layout file: " + reference);
                var config = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, reference)));
                var start = config["initialPosition"].ToObject<Vector3>();
                Check(start == Vector3.up * 1.7f && config["initialRotation"].ToObject<Vector3>() == Vector3.zero &&
                    (bool)config["resetPositionOnStart"] && (bool)config["resetRotationOnStart"] && !(bool)config["randomInitialRotation"], "Authored start is centered at ant height, facing forward: " + reference);
                config["closedLoopPosition"] = false; config["closedLoopOrientation"] = false;
                config["autopilotEnabled"] = caseIndex == 2;
                if (caseIndex == 2) config["autopilotSpeed"] = 3;
                if (ExplicitAgl > 0) config["aglHeight"] = ExplicitAgl;
                if (caseIndex > 0) config["initialPosition"] = new JObject { ["x"] = probe.x, ["y"] = 0, ["z"] = probe.y };
                string testConfig = "Validation/" + experiment + "-" + Layouts[i] + ".json";
                File.WriteAllText(Path.Combine(Application.streamingAssetsPath, testConfig), config.ToString());
                copy["duration"] = 1.2f;
                copy["parameters"]["configFile"] = testConfig;
                rows.Add(copy);
            }
        }
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, systemFile), system.ToString());
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, sequenceFile), new JObject { ["autoStart"] = false, ["loop"] = false, ["randomise"] = false, ["sequences"] = rows }.ToString());
        main.PrepareConfiguredRun(systemFile, sequenceFile);
        directory = MasterDataLogger.Instance.directoryPath;
        seen.Clear();
        main.StartSequence();
    }

    private static string HeightReference(RugositySettings settings) => string.IsNullOrEmpty(settings.heightSurface) ? settings.collisionSurface : settings.heightSurface;
    private static string NormalReference(RugositySettings settings) => string.IsNullOrEmpty(settings.normalSurface) ? settings.collisionSurface : settings.normalSurface;

    private static void CheckProtocol(RugositySettings settings, int condition, string layout)
    {
        Check(settings.conditionPrefab == Experiments[condition - 1], "Selected the named condition prefab");
        string visual = condition == 4 ? ForestFloorCondition.LowPlane : condition == 2 ? "Flat" : layout;
        string collision = condition == 1 || condition == 4 ? layout : "Flat";
        string height = condition == 2 ? "Flat" : layout;
        var orientation = condition == 2 || condition == 3 ? RugosityOrientationMode.WorldUp : RugosityOrientationMode.SurfaceNormal;
        Check(settings.visualSurface == visual && settings.collisionSurface == collision, "Numbered condition selects visible and collision surfaces: " + condition + "/" + layout);
        Check(settings.heightMode == RugosityHeightMode.AboveGround && HeightReference(settings) == height, "Numbered condition selects ground for eye height: " + condition + "/" + layout);
        Check(settings.orientationMode == orientation && (orientation == RugosityOrientationMode.WorldUp || NormalReference(settings) == layout), "Numbered condition selects horizon and tilt: " + condition + "/" + layout);
    }

    private static void InspectTrial(MainController main)
    {
        var step = main.GetCurrentSequenceStep();
        if (step == null || SceneManager.GetActiveScene().name != step.sceneName || main.SceneTransitionPending || main.RemainingStepSeconds > .7f) return;
        int layoutIndex = Array.IndexOf(TerrainChoiceBuilder.Scenes, step.sceneName);
        if (layoutIndex < 0) throw new InvalidDataException("Unexpected forest-floor scene: " + step.sceneName);
        int condition = main.currentStep / 4 + 1;
        int identity = main.currentStep;
        if (seen.Contains(identity)) return;
        var world = Object.FindFirstObjectByType<RugosityWorld>();
        Check(world != null && world.IsReady, CaseName + ": world ready for " + identity);
        CheckProtocol(world.settings, condition, TerrainChoiceBuilder.Patterns[layoutIndex]);
        Check(world.HeightSurface.surfaceId == HeightReference(world.settings), "Resolved eye-height surface " + identity);
        if (world.settings.orientationMode == RugosityOrientationMode.SurfaceNormal)
            Check(world.NormalSurface.surfaceId == NormalReference(world.settings), "Resolved independent tilt surface " + identity);
        Check(world.surfaces.All(s => s.renderers.All(r => r.enabled == (s.surfaceId == world.settings.visualSurface)) && s.colliders.All(c => c.enabled == (s.surfaceId == world.settings.collisionSurface))), "Real renderer/collider selection " + identity);
        var floor = world.HeightSurface.meshes.Single().sharedMesh;
        Check(AssetDatabase.GetAssetPath(floor) == ForestFloorBuilder.Folder + "/" + world.HeightSurface.surfaceId + ".asset", "Live height probe uses the Blender-derived surface " + identity);
        var visible = world.surfaces.Single(s => s.surfaceId == world.settings.visualSurface);
        var prefab = world.ActiveForestCondition;
        Check(prefab != null && prefab.presetId == Experiments[condition - 1] &&
            world.forestConditions.Count(c => c.gameObject.activeInHierarchy) == 1, "Exactly one named experiment prefab is active");
        foreach (var tree in new[] { prefab.leftTree, prefab.rightTree })
        {
            Check(tree != null && tree.gameObject.activeInHierarchy && tree.GetComponentsInChildren<Renderer>().Length > 0, "Active choice tree has renderers");
            Check(visible.Sample(tree.position, out float baseY, out _) && Mathf.Abs(tree.position.y - baseY) < .001f, "Choice tree grounded on visible forest floor");
        }
        Vector3 left = prefab.leftTree.position, right = prefab.rightTree.position;
        Check(left.x < 0 && Mathf.Abs(left.x + right.x) < .001f && left.z > 0 && Mathf.Abs(left.z - right.z) < .001f, "Choice trees lie symmetrically ahead of the centered runway start");
        if (condition == 2 || condition == 4)
        {
            var plane = visible.renderers.Single().bounds;
            Check(plane.size.y < .001f && visible.meshes.Single().sharedMesh.name == "Flat", "Level visual surface uses the planar forest-floor mesh");
            Check(condition == 4 ? plane.center.y < -1f : Mathf.Abs(plane.center.y) < .001f,
                "Visible plane is at the authored elevation for " + Experiments[condition - 1]);
        }
        var rigs = RuntimeRigRegistry.Rigs(world.gameObject.scene);
        Check(rigs.Length == RigCount, "Actual configured rig count " + identity);
        foreach (var rig in rigs)
        {
            var config = main.GetSystemConfigForGameObject(rig.gameObject);
            Check(rig.GetComponent<DataLogger>() != null, "Standard pose logger exists: " + rig.name);
            var follower = rig.GetComponent<RugosityRig>();
            Check(follower != null && follower.ControlsPose && follower.world == world, "Every cloned rig follows selected world: " + rig.name);
            Check(Preview ? TrackerBackend.IsFlight(rig.GetCurrentMode()) : TrackerBackend.IsWalking(rig.GetCurrentMode()), "Configured locomotion backend active: " + rig.name);
            var pos = rig.transform.position;
            var start = ProbePositions[caseIndex];
            Check(Mathf.Abs(pos.x - start.x) < .001f && (caseIndex == 2 ? pos.z > start.y + .1f : Mathf.Abs(pos.z - start.y) < .001f), "Rig reached its configured stationary or moving probe: " + rig.name);
            Check(world.HeightSurface.Sample(pos, out float ground, out _), "Configured start lies over the selected height surface: " + rig.name);
            if (world.settings.heightSmoothingCm > 0)
                ground = world.HeightSurface.SmoothedHeight(pos, ground, world.settings.heightSmoothingCm / world.settings.centimetersPerUnit);
            Check(visible.Sample(pos, out float visibleY, out _), "Visible ground covers the rig: " + rig.name);
            if (condition != 4) Check(pos.y > visibleY, "Camera remains above visible ground: " + rig.name);
            if (world.settings.orientationMode == RugosityOrientationMode.WorldUp)
                Check(Vector3.Angle(rig.transform.up, Vector3.up) < .05f, "Level gaze keeps the horizon fixed: " + rig.name);
            else
                Check(Vector3.Dot(rig.transform.up, Vector3.up) > 0, "Surface-following gaze stays upright: " + rig.name);
            Check(Mathf.Abs(rig.transform.position.y - ground - EyeClearance) < .001f, "Runtime rig has configured terrain clearance: " + rig.name);
            if (rig == rigs[0])
                observations.Add(new { condition, layout = TerrainChoiceBuilder.Patterns[layoutIndex], fixture = CaseName,
                    x = pos.x, z = pos.z, referenceGround = ground, visibleGround = visibleY, eyeY = pos.y, clearanceCm = pos.y - ground,
                    upDegreesFromVertical = Vector3.Angle(rig.transform.up, Vector3.up) });
            var setter = rig.GetComponent<ViewportSetter>();
            Check(setter != null, "Standard viewport routing exists: " + rig.name);
            var cameras = rig.GetComponentsInChildren<Camera>(true);
            string order = ViewportSetter.NormalizeDisplayOrder(config.displayOrder);
            Check(cameras.Count(c => c.enabled && c.gameObject.activeInHierarchy) == order.Length, "Only configured faces enabled: " + rig.name);
            for (int slot = 0; slot < order.Length; slot++)
            {
                var camera = cameras.Single(c => c.name == "Main Camera " + order[slot]);
                Check(Mathf.Abs(camera.transform.position.y - ground - EyeClearance) < .001f, "Camera eye has configured terrain clearance: " + camera.name);
                var expected = ViewportSetter.PanelRect(slot, config, Screen.width, Screen.height);
                Check(camera.targetDisplay == config.targetDisplay && Vector4.Distance(new Vector4(camera.rect.x, camera.rect.y, camera.rect.width, camera.rect.height), new Vector4(expected.x, expected.y, expected.width, expected.height)) < .00001f, "Runtime face order/pixels/offset/display correct: " + rig.name + "/" + order[slot]);
                if (!Preview && expected.xMin >= 0 && expected.yMin >= 0 && expected.xMax <= 1 && expected.yMax <= 1)
                {
                    Check(Mathf.Abs(camera.pixelRect.width - 128) < .01f && Mathf.Abs(camera.pixelRect.height - 128) < .01f, "Contained LED output remains exactly 128px square: " + rig.name + "/" + order[slot] + " actual=" + camera.pixelRect);
                    physicalPixelChecks++;
                }
                else if (!Preview) skippedPixelChecks++; // Batch editor may inherit a short Game view; standalone test owns full-panel coverage.
            }
            // Unavailable outputs must disable rendering, never silently fall back fullscreen.
            int display = config.targetDisplay; config.targetDisplay = Display.displays.Length;
            setter.ApplyConfiguration(config);
            Check(cameras.All(c => !c.enabled), "Unavailable display disables this rig safely: " + rig.name);
            config.targetDisplay = display; setter.ApplyConfiguration(config);
        }
        if (caseIndex == 0 || caseIndex == 2)
        {
            var camera = rigs[0].GetComponentsInChildren<Camera>(true).Single(c => c.name == "Main Camera F");
            var previousTarget = camera.targetTexture; var previousRect = camera.rect; var previousActive = RenderTexture.active;
            var target = new RenderTexture(640, 640, 24); target.Create();
            var image = new Texture2D(640, 640, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.rect = new Rect(0, 0, 1, 1); camera.Render();
                RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, 640, 640), 0, 0); image.Apply();
                string prefix = caseIndex == 0 ? "runway-" : "terrain-";
                File.WriteAllBytes(Path.Combine(output, prefix + identity.ToString("D2") + ".png"), image.EncodeToPNG());
            }
            finally { camera.targetTexture = previousTarget; camera.rect = previousRect; RenderTexture.active = previousActive; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image); }
        }
        seen.Add(identity);
    }

    private static void CheckRecording()
    {
        var archive = new ReplaySessionArchive(directory); archive.LoadRigSamples();
        Check(archive.Rigs.Count == RigCount, CaseName + ": recorded playable CSV exists for every configured animal");
        var probes = new Dictionary<string, RugositySurface>();
        RugositySurface Probe(string id)
        {
            if (probes.TryGetValue(id, out var found)) return found;
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(ForestFloorBuilder.Folder + "/" + id + ".asset");
            Check(mesh != null, "Archived surface role maps to its imported mesh: " + id);
            var go = new GameObject("Saved pose probe " + id);
            var filter = go.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var probe = go.AddComponent<RugositySurface>();
            probe.meshes = new[] { filter };
            probes.Add(id, probe);
            return probe;
        }
        try
        {
            foreach (var pair in archive.Rigs)
            {
                Check(pair.Value.Count > 16 && pair.Value.Select(s => s.scene).Distinct().Count() == 4, "All four actual scene contexts recorded: " + pair.Key);
                Check(pair.Value.Select(s => s.sequenceStep).Distinct().Count() == 16, "Every treatment/pattern has playable pose rows: " + pair.Key);
                foreach (var sample in pair.Value.Where(s => s.unityFrame >= 0).GroupBy(s => s.sequenceStep).Select(g => g.Last()))
                {
                    var row = archive.Sequence["sequences"][sample.sequenceStep];
                    string layout = TerrainChoiceBuilder.Patterns[Array.IndexOf(TerrainChoiceBuilder.Scenes, sample.scene)];
                    int condition = sample.sequenceStep / 4 + 1;
                    var config = archive.ExperimentFor(sample);
                    var settings = config["rugosity"].ToObject<RugositySettings>();
                    CheckProtocol(settings, condition, layout);
                    Check((string)archive.Presentations.For(sample.presentationId)["parameters"]["configFile"] == (string)row["parameters"]["configFile"], "Recorded presentation resolves its dedicated experiment/layout configuration");
                    var heightProbe = Probe(HeightReference(settings));
                    Check(heightProbe.Sample(sample.position, out float y, out _), "Saved position lies over the selected eye-height surface");
                    if (settings.heightSmoothingCm > 0)
                        y = heightProbe.SmoothedHeight(sample.position, y, settings.heightSmoothingCm / settings.centimetersPerUnit);
                    Check(Mathf.Abs(sample.position.y - y - EyeClearance) < .002f, "Saved CSV pose includes configured terrain clearance");
                    Vector3 up = Quaternion.Euler(sample.rotation) * Vector3.up;
                    if (settings.orientationMode == RugosityOrientationMode.WorldUp)
                        Check(Vector3.Angle(up, Vector3.up) < .1f, "Saved CSV preserves level gaze");
                    else
                        Check(Vector3.Dot(up, Vector3.up) > 0, "Saved surface-following gaze stays upright");
                    Check(((float?)config["aglHeight"] ?? 0) == ExplicitAgl, "Saved replay reconstructs configured AGL");
                }
            }
        }
        finally { foreach (var probe in probes.Values) Object.DestroyImmediate(probe.gameObject); }
        Check(File.Exists(Path.Combine(directory, "rugosity_states.jsonl")), "Effective surface states archived with run");
        Check(JObject.Parse(File.ReadAllText(Path.Combine(directory, "config_manifest.json"))).Value<bool>("complete"), "Saved configuration archive is complete");
        cases.Add(new { name = CaseName, rigCount = RigCount, locomotion = Preview ? "flying" : "walking", explicitAgl = ExplicitAgl, clearanceCm = EyeClearance, treatments = seen.Count, directory, playableRows = archive.Rigs.ToDictionary(p => p.Key, p => p.Value.Count), warnings = archive.Warnings });
    }

    private static void Tick()
    {
        if (Time.frameCount < nextFrame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new Exception("Terrain runtime timeout at stage " + stage + " case " + caseIndex);
            var main = MainController.Instance; var logger = MasterDataLogger.Instance;
            if (main == null || logger == null) return;
            if (main.SequenceError != null) throw new Exception(main.SequenceError);
            if (stage == 0) { _ = logger.FinalizeSessionAsync("terrain-validation-setup"); Next(1); return; }
            if (stage == 1)
            {
                if (logger.FinalizationTask == null || !logger.FinalizationTask.IsCompleted) return;
                BeginCase(main); Next(2); return;
            }
            if (stage == 2)
            {
                if (main.SequencePreparing || main.SequenceStopping) return;
                if (main.SequenceRunning) { InspectTrial(main); return; }
                Check(seen.Count == 16, "All sixteen runtime treatments inspected: " + CaseName);
                Next(3); return;
            }
            if (stage == 3)
            {
                if (logger.FinalizationTask == null || !logger.FinalizationTask.IsCompleted) return;
                Check(logger.FinalizationError == null, "Recording finalized without error: " + CaseName);
                CheckRecording(); caseIndex++;
                if (caseIndex < 4) { Next(1); return; }
                Check(errors.Count == 0, "No runtime errors: " + string.Join("; ", errors)); Finish(null);
            }
        }
        catch (Exception error) { Finish(error.ToString()); }
    }
    private static void Finish(string failure)
    {
        SessionState.SetBool(Key, false); EditorApplication.update -= Tick; SceneManager.sceneLoaded -= Loaded; Application.logMessageReceived -= Log;
        File.WriteAllText(Path.Combine(output, "results.json"), JsonConvert.SerializeObject(new { passed = failure == null, failure, checks = checks.Count, unity = Application.unityVersion,
            scope = "Unity Play Mode, MainController, walking and flying inputs with synthetic stationary probes and a walking autopilot traversal. Four named conditions on all four layouts, camera routing, eye height, tilt, finalized per-rig CSV poses and effective archived scene configuration.", actualGameView = new { width = Screen.width, height = Screen.height }, physicalPixelChecks, skippedPixelChecks, fullHdPhysicalCoverage = "separate standalone test required", cases, observations, results = checks, errors }, Formatting.Indented));
        if (failure != null) Debug.LogError(failure); else Debug.Log("TERRAIN RUNTIME PASSED: " + checks.Count);
        EditorApplication.Exit(failure == null ? 0 : 1);
    }
}
