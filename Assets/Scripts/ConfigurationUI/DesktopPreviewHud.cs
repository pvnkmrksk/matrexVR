using System;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace ConfigurationUI
{
    /// <summary>Lightweight desktop-only run controls; apparatus/LED experiments keep their own HUD.</summary>
    public sealed class DesktopPreviewHud : MonoBehaviour
    {
        internal const string WalkingDemoHelp = "Walk through the demo with the keyboard. The demo runs independently of camera tracking.";
        internal const string WalkingDemoTooltip = "Show the keyboard controls for the walking demo.";
        private PanelSettings panel;
        private Label input, stepProgress;
        private VisualElement help, hudRoot, bar;
        private OverlayPlacementConfig placement;
        private string BarReservation => "desktop-controls-" + GetInstanceID();
        private string HelpReservation => BarReservation + "-help";
        private Button forward;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset() { SceneManager.sceneLoaded -= Loaded; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install() { SceneManager.sceneLoaded -= Loaded; SceneManager.sceneLoaded += Loaded; }

        private static void Loaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive && FindFirstObjectByType<ReplayController>() != null) return;
            if (scene.name == "ControlScene" || scene.name == "ReplayScene" || ConfigWorkbench.IsOpen || MainController.Instance == null || !MainController.Instance.SequenceRunning ||
                !MainController.Instance.SystemConfigs.Values.Any(r => r.desktopPreview)) return;
            new GameObject("Desktop preview controls").AddComponent<DesktopPreviewHud>();
        }

        private void Start()
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.name = "Desktop preview controls";
            placement = MainController.Instance.DesktopControlsSettings;
            int selectedDisplay = placement.targetDisplay >= 0
                ? placement.targetDisplay
                : MainController.Instance.SystemConfigs.Values.First(r => r.desktopPreview).targetDisplay;
            if (selectedDisplay < 0 || selectedDisplay >= Display.displays.Length)
                Debug.LogWarning("Desktop controls display " + selectedDisplay + " is unavailable; using operator display 0.");
            panel.scaleMode = PanelScaleMode.ConstantPixelSize;
            panel.scale = DesktopDisplay.UiScale;
            panel.sortingOrder = 700;
            panel.targetDisplay = selectedDisplay >= 0 && selectedDisplay < Display.displays.Length ? selectedDisplay : 0;
            if (placement.visible && panel.targetDisplay > 0 && !Display.displays[panel.targetDisplay].active)
                Display.displays[panel.targetDisplay].Activate();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("ConfigurationUI/runtime");
            var document = gameObject.AddComponent<UIDocument>();
            document.panelSettings = panel;
            var root = document.rootVisualElement;
            hudRoot = root;
            root.AddToClassList("desktop-preview-hud");
            root.pickingMode = PickingMode.Ignore;
            root.styleSheets.Add(Resources.Load<StyleSheet>("ConfigurationUI/workbench"));
            WorkbenchTypography.Apply(root);

            JObject marker = null;
            try
            {
                marker = JObject.Parse(ExperimentConfigFiles.ReadAllText(ExperimentConfigFiles.Resolve(MainController.Instance.SystemConfigurationFileName), "system"))["desktopQuickStart"] as JObject;
            }
            catch (Exception) { }
            bool demo = (bool?)marker?["demo"] ?? false;
            bool walkingDemo = demo && (string)marker?["mode"] == "walking";

            bar = new VisualElement();
            bar.AddToClassList("desktop-run-bar");
            bar.style.flexWrap = Wrap.Wrap;
            root.Add(bar);

            var badge = new Label(demo ? "DEMO" : "TRACKER INPUT");
            badge.AddToClassList("desktop-input-badge");
            badge.tooltip = demo
                ? "Demonstration movement comes from keyboard and simulation."
                : "Verify physical camera calibration and tracking quality in the native tracker window.";
            bar.Add(badge);

            stepProgress = new Label("Step 1/1 · 00:00") { name = "desktop-step-progress" };
            stepProgress.AddToClassList("pill");
            stepProgress.AddToClassList("accent");
            stepProgress.style.marginRight = 8;
            stepProgress.tooltip = "Active sequence step and elapsed / planned step duration.";
            bar.Add(stepProgress);

            input = new Label("Waiting for tracker");
            input.AddToClassList("desktop-input-status");
            bar.Add(input);

            forward = ActionButton("Auto forward", () =>
            {
                var keyboards = FindObjectsByType<Keyboard>(FindObjectsSortMode.None);
                bool on = keyboards.Any(k => k.AutopilotEnabled);
                foreach (var keyboard in keyboards) keyboard.SetAutopilotMode(!on);
                Refresh();
            });
            forward.tooltip = "Keep moving forward while you steer. Shortcut: Ctrl+Space.";
            bar.Add(forward);

            var plots = ActionButton("Live plots", DesktopDashboard.Open);
            plots.name = "desktop-live-plots";
            plots.tooltip = "Open optional external trajectory plots.";
            bar.Add(plots);

            var keys = ActionButton("Controls", () => help.style.display = help.style.display == DisplayStyle.None ? DisplayStyle.Flex : DisplayStyle.None);
            keys.tooltip = walkingDemo ? WalkingDemoTooltip : "Show movement keys and recording notes.";
            bar.Add(keys);

            var back = ActionButton("Finish & save · Esc", () => MainController.Instance.HandleEscape());
            back.name = "desktop-back-to-setup";
            back.tooltip = "Stop the current run, finalize recorded data + README.md, and return to Setup. Shortcut: Esc.";
            back.AddToClassList("desktop-back-button");
            bar.Add(back);

            help = new VisualElement();
            help.AddToClassList("desktop-control-help");
            help.style.display = DisplayStyle.None;
            root.Add(help);
            help.Add(new Label("Arrow keys  Move    ·    A / D  Turn    ·    Z / C  Down / up (flight)"));
            help.Add(new Label("Ctrl+Space  Auto forward    ·    R  Reset pose    ·    Esc  Stop and save"));
            help.Add(new Label("1–9  Select VR    ·    Shift+1–7  Select VR10–16    ·    0  Control all    ·    Tab  Toggle overlays"));
            help.Add(new Label(walkingDemo ? WalkingDemoHelp : demo ? "Demo movement comes from keyboard and simulation and is labeled in the recording." : "Tracker input is connected over the configured transport. Verify camera source, calibration and tracking quality in its window."));

            WorkbenchTooltips.Attach(root);
            OperatorOverlayVisibility.Changed += Refresh;
            DesktopDisplay.PresentationChanged += ResetWindowInput;
            root.schedule.Execute(Refresh).Every(250);
            Refresh();
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) ResetWindowInput();
        }

        private void ResetWindowInput()
        {
            int pointerId = PointerId.mousePointerId;
            if (hudRoot?.panel?.GetCapturingElement(pointerId) is VisualElement capture) capture.ReleasePointer(pointerId);
            if (panel != null) panel.scale = DesktopDisplay.UiScale;
        }

        private Button ActionButton(string title, Action action)
        {
            var button = new Button(action) { text = title, focusable = false };
            button.AddToClassList("desktop-run-button");
            return button;
        }

        private static string FormatClock(double seconds)
        {
            var span = TimeSpan.FromSeconds(Math.Max(0, seconds));
            return span.TotalHours >= 1
                ? ((int)span.TotalHours).ToString("00", CultureInfo.InvariantCulture) + span.ToString(@"\:mm\:ss", CultureInfo.InvariantCulture)
                : span.ToString(@"mm\:ss", CultureInfo.InvariantCulture);
        }

        private void Refresh()
        {
            var size = OperatorOverlayLayout.DisplaySize(panel.targetDisplay);
            var main = MainController.Instance;
            bool hidden = !placement.visible || ConfigWorkbench.IsOpen || main == null || !main.SequenceRunning || OperatorOverlayVisibility.Hidden ||
                SceneManager.GetActiveScene().name == "ReplayScene";
            hudRoot.style.display = hidden ? DisplayStyle.None : DisplayStyle.Flex;
            if (hidden)
            {
                OperatorOverlayLayout.Release(BarReservation);
                OperatorOverlayLayout.Release(HelpReservation);
                return;
            }

            int totalSteps = Math.Max(1, main.executionOrder.Count > 0 ? main.executionOrder.Count : main.sequenceSteps.Count);
            int stepNumber = Math.Min(main.currentStep + 1, totalSteps);
            string phaseTag = !string.IsNullOrWhiteSpace(main.ExperimentPhase) &&
                !string.Equals(main.ExperimentPhase, "stimulus", StringComparison.OrdinalIgnoreCase)
                ? " · " + main.ExperimentPhase
                : "";
            stepProgress.text = $"Step {stepNumber}/{totalSteps} · {FormatClock(main.CurrentStepElapsedSeconds)} / {FormatClock(main.CurrentStepDurationSeconds)}{phaseTag}";

            int expected = 0, fresh = 0;
            foreach (var rig in main.SystemConfigs.Values.Where(r => r.desktopPreview))
            {
                expected++;
                var animal = RuntimeRigRegistry.Rigs(SceneManager.GetActiveScene())
                    .FirstOrDefault(r => RuntimeRigRegistry.ParseIndex(r.name) == RuntimeRigRegistry.ParseIndex(rig.vrId));
                var listener = animal != null ? animal.GetComponent<ZmqListener>() : null;
                var sample = listener != null ? listener.ReadRawSample() : default;
                if (sample.hasPose && DateTime.UtcNow.Ticks - sample.receivedUtcTicks < TimeSpan.TicksPerSecond) fresh++;
            }
            bool demo = main.InputKind == "demonstration";
            input.text = demo
                ? "Keyboard & simulated input"
                : fresh == expected && fresh > 0 ? "Tracking connected" : "Waiting for tracker";
            input.EnableInClassList("input-stale", !demo && fresh < expected);

            bool on = FindObjectsByType<Keyboard>(FindObjectsSortMode.None).Any(k => k.AutopilotEnabled);
            forward.text = "Auto forward " + (on ? "on" : "off");
            if (Mathf.Abs(panel.scale - DesktopDisplay.UiScale) > .01f) panel.scale = DesktopDisplay.UiScale;
            PlaceControls(size);
        }

        private void PlaceControls(Vector2 screen)
        {
            float scale = Mathf.Max(.01f, panel.scale);
            bar.style.maxWidth = Mathf.Max(1, screen.x / scale - 40);
            float width = bar.resolvedStyle.width * scale, height = bar.resolvedStyle.height * scale;
            if (float.IsNaN(width) || float.IsNaN(height) || width <= 0 || height <= 0) return;
            var desired = placement.Preferred(new Rect(20 * scale, screen.y - 18 * scale - height, width, height));
            bool fits = OperatorOverlayLayout.Reserve(BarReservation, panel.targetDisplay, desired, out var placed);
            bar.style.visibility = fits ? Visibility.Visible : Visibility.Hidden;
            if (fits) { bar.style.left = placed.x / scale; bar.style.top = (screen.y - placed.yMax) / scale; }
            if (!fits || help.style.display == DisplayStyle.None)
            {
                OperatorOverlayLayout.Release(HelpReservation);
                help.style.visibility = Visibility.Hidden;
                return;
            }
            help.style.maxWidth = Mathf.Max(1, screen.x / scale - 40);
            width = help.resolvedStyle.width * scale;
            height = help.resolvedStyle.height * scale;
            if (float.IsNaN(width) || float.IsNaN(height) || width <= 0 || height <= 0) return;
            bool helpFits = OperatorOverlayLayout.Reserve(HelpReservation, panel.targetDisplay, new Rect(placed.x, placed.y - height - 8 * scale, width, height), out var helpPlaced);
            help.style.visibility = helpFits ? Visibility.Visible : Visibility.Hidden;
            if (helpFits) { help.style.left = helpPlaced.x / scale; help.style.top = (screen.y - helpPlaced.yMax) / scale; }
        }

        private void OnDestroy()
        {
            OperatorOverlayVisibility.Changed -= Refresh;
            DesktopDisplay.PresentationChanged -= ResetWindowInput;
            OperatorOverlayLayout.Release(BarReservation);
            OperatorOverlayLayout.Release(HelpReservation);
            if (panel != null) Destroy(panel);
        }
    }
}
