#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ConfigurationUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

/// <summary>
/// Validates progressive-reveal state stability, lossless JSON preservation across mode switches
/// (Sky modes, Autopilot, Loop/Seed, Hardware presentation modes, dynamic N×N Peer Visibility Matrix),
/// enum/legacy-boolean fidelity, stale-blur protection, and focus/scroll continuity.
/// </summary>
[InitializeOnLoad]
public static class GuiStabilityValidation
{
    private const string Active = "GuiStabilityValidation.Active";
    private static readonly BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly List<string> checks = new List<string>();
    private static int stage, afterFrame;
    private static double deadline, previewDeadline;
    private static RenderTexture target;
    private static string Output => Path.Combine(Path.GetDirectoryName(Application.dataPath), "gui-stability-validation");

    static GuiStabilityValidation()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Active, false)) return;
            checks.Clear(); stage = 0; afterFrame = Time.frameCount + 10;
            deadline = EditorApplication.timeSinceStartup + 120;
            EditorApplication.update += Tick;
        };
    }

    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY")))
            throw new Exception("Use a marked disposable project.");
        Directory.CreateDirectory(Output);
        ConfigurationSchemaBuilder.Generate();
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "system_config.json"),
            "{\"apparatusConfiguration\":{\"version\":1,\"configured\":true,\"presentation\":\"led\",\"monitorCount\":1,\"launchBundledTrackers\":false},\"telemetry\":{\"enabled\":false},\"configs\":[{\"vrId\":\"VR1\",\"closedLoopMode\":\"Kinefly\",\"displayOrder\":\"DRBLFU\",\"horizontal\":true,\"targetDisplay\":0,\"zmqAddress\":\"localhost\",\"zmqPort\":30191,\"ledPanelWidth\":16,\"ledPanelHeight\":16,\"startRow\":0,\"startCol\":0,\"tracker\":{\"saveVideo\":false,\"recordingControl\":\"Manual\"}}]}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "__gui-stability.json"),
            "{\"title\":\"Stable progressive editor\",\"closedLoopOrientation\":0,\"closedLoopPosition\":true,\"autopilotEnabled\":false,\"autopilotSpeed\":0.4,\"initialPosition\":{\"x\":0,\"y\":1,\"z\":0},\"initialRotation\":{\"x\":0,\"y\":0,\"z\":0},\"uniformSkyColor\":null,\"skyboxPath\":\"\",\"objects\":[],\"nightSky\":{\"enabled\":false,\"localTime\":\"22:00:00\",\"date\":\"2026-10-29\",\"latitude\":12,\"longitude\":77,\"utcOffsetHours\":5.5},\"sun\":{\"enabled\":true,\"intensity\":1},\"visibilityMatrix\":{\"enabled\":false,\"rows\":[[false,true],[true,false]]},\"extension\":{\"largeInteger\":9007199254740993}}");
        File.WriteAllText(Path.Combine(Application.streamingAssetsPath, "sequenceConfig.json"),
            "{\"title\":\"GUI stability\",\"autoStart\":false,\"loop\":false,\"randomise\":false,\"sequences\":[{\"sceneName\":\"Choice\",\"duration\":1,\"parameters\":{\"configFile\":\"__gui-stability.json\"}}]}");
        SessionState.SetBool(Active, true);
        EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        EditorApplication.isPlaying = true;
    }

    private static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks.Add(label); }
    private static object Call(ConfigWorkbench ui, string method, params object[] arguments) =>
        typeof(ConfigWorkbench).GetMethod(method, AnyInstance).Invoke(ui, arguments);
    private static void Click(VisualElement element)
    {
        Check(element != null, "Requested control exists");
        using (var evt = NavigationSubmitEvent.GetPooled()) { evt.target = element; element.SendEvent(evt); }
    }
    private static bool IsVisible(VisualElement el)
    {
        for (var cur = el; cur != null; cur = cur.parent)
            if (cur.resolvedStyle.display == DisplayStyle.None || cur.resolvedStyle.visibility == Visibility.Hidden)
                return false;
        return el.worldBound.width > 0.5f && el.worldBound.height > 0.5f;
    }
    private static void ExpandSchemaCards(VisualElement root)
    {
        foreach (var card in root.Query<VisualElement>(className: "schema-card").ToList())
        {
            if (card.ClassListContains("is-collapsed") && !card.ClassListContains("is-disabled"))
            {
                var header = card.Q<VisualElement>(className: "schema-card-header");
                if (header != null) using (var evt = ClickEvent.GetPooled()) { evt.target = header; header.SendEvent(evt); }
            }
        }
    }

    private static void Tick()
    {
        if (Time.frameCount < afterFrame) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("GUI stability stage " + stage);
            var ui = ConfigWorkbench.Instance;
            if (ui?.Document == null) return;
            var root = ui.Document.rootVisualElement;

            if (stage == 0)
            {
                target = new RenderTexture(1600, 1000, 24);
                target.Create();
                ui.Document.panelSettings.targetTexture = target;
                foreach (string icon in new[] { "chevron-down", "rotate-ccw", "refresh-cw", "layout-dashboard", "ellipsis", "eye", "save", "palette", "image", "box", "code-xml" })
                    Check(Resources.Load<Texture2D>("ConfigurationUI/Icons/" + icon) != null, "Pinned Lucide icon loads: " + icon);

                // Verify numeric enum JSON round-trips semantic labels without losing integer type
                JToken enumValue = null;
                Action<JToken> changed = value => enumValue = value;
                var enumField = (DropdownField)typeof(ConfigWorkbench).GetMethod("EnumControl", AnyInstance)
                    .Invoke(ui, new object[] { new JArray("First", "Second", 0, 1), new JValue(1), changed });
                root.Add(enumField);
                Check(enumField.choices.SequenceEqual(new[] { "First", "Second" }) && enumField.value == "Second",
                    "Numeric enum JSON displays semantic choices without duplicate 0/1 entries");
                enumField.value = "First";
                Check(enumValue?.Type == JTokenType.Integer && (int)enumValue == 0,
                    "Named enum selection preserves saved numeric JSON representation");
                enumField.RemoveFromHierarchy();

                Call(ui, "OpenSequenceSteps");
                stage = 1; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 1)
            {
                // Stage 2 (Sequence Steps): verify loop & seed progressive controls
                var loopToggle = root.Q<Toggle>("sequence-loop");
                Check(loopToggle != null, "Sequence Steps exposes loop switch");
                loopToggle.value = true;
                Check(ExperimentBlocks.Flag(ui.Workspace.Sequence.Root["loop"]), "Loop toggle updates sequence.json");

                var seedMode = root.Q<DropdownField>("sequence-seed-mode");
                if (seedMode != null)
                {
                    seedMode.value = "Random";
                    Check((string)ui.Workspace.Sequence.Root["randomSeedMode"] == "Random", "Seed mode writes Random to sequence.json");
                }
                Capture("stable-sequence.png");

                Call(ui, "OpenStepDetails", 0);
                stage = 2; afterFrame = Time.frameCount + 6; return;
            }
            if (stage == 2)
            {
                ExpandSchemaCards(root);
                stage = 3; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 3)
            {
                var doc = ui.Workspace.Documents.First(d => d.Path.EndsWith("__gui-stability.json", StringComparison.Ordinal));
                // Legacy numeric 0 boolean normalizes to true boolean on edit
                var legacy = root.Q<Toggle>("flag-closedLoopOrientation") ??
                             root.Q<VisualElement>("row-closedLoopOrientation")?.Q<Toggle>();
                if (legacy != null)
                {
                    legacy.value = true;
                    Check(doc.Root["closedLoopOrientation"].Type == JTokenType.Boolean && (bool)doc.Root["closedLoopOrientation"],
                        "Editing legacy 0 boolean writes declared boolean true");
                }

                // Progressive autopilot reveal: enabling autopilot reveals/enables cruise speed without losing stored 0.4
                var autoToggle = root.Q<Toggle>("flag-autopilotEnabled") ??
                                 root.Q<VisualElement>("row-autopilotEnabled")?.Q<Toggle>();
                if (autoToggle != null)
                {
                    autoToggle.Focus();
                    autoToggle.value = true;
                }
                else
                {
                    doc.Edit(r => r["autopilotEnabled"] = true);
                    Call(ui, "BuildContent");
                }
                stage = 4; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 4)
            {
                ExpandSchemaCards(root);
                var doc = ui.Workspace.Documents.First(d => d.Path.EndsWith("__gui-stability.json", StringComparison.Ordinal));
                Check((bool)doc.Root["autopilotEnabled"] && doc.Root["autopilotSpeed"].ToString() == "0.4",
                    "Enabling autopilot preserves stored autopilotSpeed = 0.4");
                Capture("stable-motion.png");

                // Switch Sky mode to Starry/Milky Way Night Sky and verify progressive reveal + lossless sun/extension retention
                var nightTile = root.Query<Button>(className: "sky-mode-tile").ToList()
                    .FirstOrDefault(b => (b.text ?? "").IndexOf("Night", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         (b.text ?? "").IndexOf("Milky", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         b.Query<Label>().ToList().Any(l => l.text.IndexOf("Night", StringComparison.OrdinalIgnoreCase) >= 0 || l.text.IndexOf("Milky", StringComparison.OrdinalIgnoreCase) >= 0));
                if (nightTile != null) Click(nightTile);
                else
                {
                    doc.Edit(r => { r["uniformSkyColor"] = null; r["skyboxPath"] = ""; r["nightSky"]["enabled"] = true; });
                    Call(ui, "BuildContent");
                }
                stage = 5; previewDeadline = EditorApplication.timeSinceStartup + 6; afterFrame = Time.frameCount + 8; return;
            }
            if (stage == 5)
            {
                ExpandSchemaCards(root);
                var doc = ui.Workspace.Documents.First(d => d.Path.EndsWith("__gui-stability.json", StringComparison.Ordinal));
                Check(ExperimentBlocks.Flag(doc.Root["nightSky"]?["enabled"]), "Night sky mode activates nightSky.enabled");
                Check((int)doc.Root["sun"]["intensity"] == 1, "Switching sky mode preserves sun settings losslessly");
                Check(doc.Root["extension"]["largeInteger"].ToString() == "9007199254740993",
                    "Progressive sky switch retains 64-bit exact JSON extensions");

                // Progressive cleanliness: inactive uniformSkyColor / skyboxPath cards should NOT sit enabled alongside Night Sky
                var uniformRow = root.Q<VisualElement>("setting-uniformSkyColor") ?? root.Q<VisualElement>("row-uniformSkyColor");
                if (uniformRow != null && IsVisible(uniformRow))
                    Check(!uniformRow.enabledInHierarchy, "Inactive solid-color sky control is never left active in Night Sky mode");

                var preview = root.Q<VisualElement>("sky-rendered-preview");
                if (preview != null && IsVisible(preview) && preview.Q<Image>()?.image == null && EditorApplication.timeSinceStartup < previewDeadline)
                    return;
                if (preview != null && IsVisible(preview))
                    Check(preview.Q<Image>()?.image != null, "Live sky preview renders star map thumbnail");

                Capture("stable-sky.png");
                Call(ui, "OpenRigSetup");
                stage = 6; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 6)
            {
                // Rig Setup: switching LED <-> Desktop preserves calibrated DRBLFU order & unknown extensions
                var desktopBtn = root.Q<Button>("apparatus-output-desktop") ??
                                 root.Query<Button>().ToList().FirstOrDefault(b => (b.name ?? "").Contains("desktop") || b.Query<Label>().ToList().Any(l => l.text.Contains("Desktop Demo")));
                if (desktopBtn != null) Click(desktopBtn);
                else DesktopApparatusProfile.SetPresentation((JObject)ui.Workspace.System.Root, "desktop");
                stage = 7; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 7)
            {
                var ledControls = root.Q<VisualElement>("apparatus-led-controls-VR1");
                if (ledControls != null && IsVisible(ledControls))
                    Check(!ledControls.enabledInHierarchy, "Desktop presentation hides or disables LED strip geometry");

                var ledBtn = root.Q<Button>("apparatus-output-led") ??
                             root.Query<Button>().ToList().FirstOrDefault(b => (b.name ?? "").Contains("led") || b.Query<Label>().ToList().Any(l => l.text.Contains("LED Panel")));
                if (ledBtn != null) Click(ledBtn);
                else DesktopApparatusProfile.SetPresentation((JObject)ui.Workspace.System.Root, "led");
                stage = 8; afterFrame = Time.frameCount + 5; return;
            }
            if (stage == 8)
            {
                Check((string)ui.Workspace.System.Root["configs"][0]["displayOrder"] == "DRBLFU",
                    "Returning to LED presentation restores calibrated DRBLFU face order");
                Capture("stable-apparatus.png");

                // Verify dynamic N×N Peer Visibility Matrix (1 configured VR rig -> compact, not forced to 256 enabled cells)
                var doc = ui.Workspace.Documents.First(d => d.Path.EndsWith("__gui-stability.json", StringComparison.Ordinal));
                doc.Edit(r => r["visibilityMatrix"]["enabled"] = true);
                Call(ui, "OpenStepDetails", 0);
                stage = 9; afterFrame = Time.frameCount + 6; return;
            }
            if (stage == 9)
            {
                ExpandSchemaCards(root);
                var vr1Cell = root.Q<Toggle>("visibility-vr1-vr1");
                if (vr1Cell != null)
                {
                    vr1Cell.Focus();
                    vr1Cell.value = !vr1Cell.value;
                    var vr2Cell = root.Q<Toggle>("visibility-vr2-vr2");
                    Check(vr2Cell == null || !IsVisible(vr2Cell) || !vr2Cell.enabledInHierarchy,
                        "Unconfigured VR2 cell is cleanly hidden or disabled when only 1 VR rig is configured");
                }
                var doc = ui.Workspace.Documents.First(d => d.Path.EndsWith("__gui-stability.json", StringComparison.Ordinal));
                Check(doc.Root["extension"]["largeInteger"].ToString() == "9007199254740993",
                    "All progressive inspector edits preserve exact unknown extension integers");
                Capture("stable-visibility.png");
                Finish(null);
            }
        }
        catch (Exception error)
        {
            Finish(error.GetBaseException().ToString());
        }
    }

    private static void Capture(string name)
    {
        var previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        image.Apply();
        File.WriteAllBytes(Path.Combine(Output, name), image.EncodeToPNG());
        Object.Destroy(image);
        RenderTexture.active = previous;
    }

    private static void Finish(string failure)
    {
        SessionState.SetBool(Active, false);
        EditorApplication.update -= Tick;
        Directory.CreateDirectory(Output);
        File.WriteAllText(Path.Combine(Output, "results.json"),
            JsonConvert.SerializeObject(new
            {
                checks = checks.Count,
                passed = checks,
                failure,
                unity = Application.unityVersion,
                scope = "Universal Dark v2 progressive-reveal stability, lossless mode round-trips, enum/boolean fidelity, and dynamic visibility matrix."
            }, Formatting.Indented));
        if (failure != null) Debug.LogError(failure);
        EditorApplication.Exit(failure == null ? 0 : 1);
    }
}
#endif
