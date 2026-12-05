using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Persistent frame pacing and workload readout, refreshed at 2 Hz.</summary>
public class fps : MonoBehaviour
{
    // Immutable, so the telemetry worker only receives captured values, never Unity objects.
    public sealed class FrameStatistics
    {
        public double realtimeSeconds, windowSeconds, framesPerSecond, frameMeanMs, framePeakMs;
        public int targetFrameRate, vSyncCount, timingSamples;
        public double? budgetMs, cpuMainMs, cpuRenderMs, gpuMs, presentWaitMs;
        // OS process CPU excludes sleeping and includes all Unity threads. The
        // platform main-thread span is retained separately for raw diagnostics.
        public double? processCpuMsPerFrame, processCpuPercentOfOneCore;
        public string graphicsApi;
    }
    public static FrameStatistics Latest { get; private set; }
    public bool OverlayVisible => displayCanvas != null && displayCanvas.enabled;
    private static fps instance;
    private Text label;
    private Canvas displayCanvas;
    private RectTransform displayBox;
    private int layoutVersion=-1,lastWidth,lastHeight;
    private Vector2 lastSize;
    private readonly FrameTiming[] timings = new FrameTiming[1];
    private double previousTime, elapsed, peakInterval;
    private bool hasPreviousFrame;
    private double cpuMain, cpuRender, gpu, presentWait;
    private int timingSamples, gpuSamples;
    private ulong previousTimestamp;
    private bool timingsEnabled;
    private string graphicsApi, graphicsDevice;
    private int frames;
    private System.Diagnostics.Process measuredProcess;
    private TimeSpan previousProcessCpu;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureVisible()
    {
        if (instance == null) new GameObject("Frame Rate Display").AddComponent<fps>();
    }
    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
        Latest = null;
        try { measuredProcess=System.Diagnostics.Process.GetCurrentProcess();previousProcessCpu=measuredProcess.TotalProcessorTime; }
        catch { measuredProcess?.Dispose();measuredProcess=null; }
        timingsEnabled = FrameTimingManager.IsFeatureEnabled();
        graphicsApi = SystemInfo.graphicsDeviceType.ToString();
        graphicsDevice = SystemInfo.graphicsDeviceName;
        DontDestroyOnLoad(gameObject);
        GameObject canvasObject = new GameObject("FPS Canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        displayCanvas = canvasObject.GetComponent<Canvas>();
        displayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        displayCanvas.sortingOrder = 2000;
        RectTransform box = new GameObject("FPS", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
        displayBox=box;
        box.SetParent(canvasObject.transform, false);
        box.anchorMin = box.anchorMax = box.pivot = Vector2.zero;
        box.anchoredPosition = new Vector2(12, 12);
        box.sizeDelta = new Vector2(360, 116);
        box.GetComponent<Image>().color = new Color(0.059f, 0.086f, 0.118f, 0.88f);
        box.GetComponent<Image>().raycastTarget = true;
        var editCap=box.GetComponent<Button>();editCap.targetGraphic=box.GetComponent<Image>();editCap.onClick.AddListener(ConfigurationUI.ConfigWorkbench.RequestFrameRateSetting);
        label = new GameObject("FPS Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        label.transform.SetParent(box, false);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = label.rectTransform.pivot = new Vector2(0, 1);
        label.rectTransform.anchoredPosition = new Vector2(10, -8);
        label.rectTransform.sizeDelta = new Vector2(340, 100);
        label.font = Resources.Load<Font>("ConfigurationUI/Fonts/Inter-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 12;
        label.color = new Color(.84f,.90f,.95f);
        label.alignment = TextAnchor.UpperLeft;
        label.supportRichText = false;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.text = "— FPS";
        MainController.SystemConfigurationChanged += ApplyDisplay;
        ApplyDisplay();
    }
    private void ApplyDisplay()
    {
        if (displayCanvas == null) return;
        OperatorOverlayLayout.Invalidate();layoutVersion=-1;
        int display = MainController.Instance != null ? MainController.Instance.FrameOverlaySettings.targetDisplay : 0;
        if(display<0)display=MainController.Instance!=null?MainController.Instance.GetSystemConfig("VR1").targetDisplay:0;
        if(display<0||display>=Display.displays.Length)Debug.LogWarning("Frame-rate overlay display "+display+" is unavailable; using operator display 0.");
        displayCanvas.targetDisplay = display >= 0 && display < Display.displays.Length ? display : 0;
        if((MainController.Instance?.FrameOverlaySettings.visible??true)&&displayCanvas.targetDisplay>0&&!Display.displays[displayCanvas.targetDisplay].active)Display.displays[displayCanvas.targetDisplay].Activate();
    }
    private void OnEnable(){if(instance==this)layoutVersion=-1;}
    private void OnDisable()
    {
        if(instance!=this)return;
        if(displayCanvas!=null)displayCanvas.enabled=false;
        OperatorOverlayLayout.Release("fps");layoutVersion=-1;
    }
    private void LateUpdate()
    {
        if(displayCanvas==null||displayBox==null)return;
        if(ConfigurationUI.ConfigWorkbench.IsOpen||OperatorOverlayVisibility.Hidden||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="ReplayScene")
        {displayCanvas.enabled=false;OperatorOverlayLayout.Release("fps");return;}
        var placement=MainController.Instance!=null?MainController.Instance.FrameOverlaySettings:new OverlayPlacementConfig();
        if(!placement.visible){displayCanvas.enabled=false;OperatorOverlayLayout.Release("fps");return;}
        var screen=OperatorOverlayLayout.DisplaySize(displayCanvas.targetDisplay);float scale=DesktopDisplay.UiScale;
        var size=new Vector2(360,116)*scale;displayBox.sizeDelta=size;label.fontSize=Mathf.RoundToInt(12*scale);
        label.rectTransform.anchoredPosition=new Vector2(8,-8)*scale;
        label.rectTransform.sizeDelta=size-new Vector2(16,16)*scale;
        if(layoutVersion!=OperatorOverlayLayout.Revision||lastWidth!=(int)screen.x||lastHeight!=(int)screen.y||lastSize!=size)
        {
            displayCanvas.enabled=OperatorOverlayLayout.Reserve("fps",displayCanvas.targetDisplay,placement.Preferred(new Rect(screen.x-size.x-12,screen.y-size.y-12,size.x,size.y)),out var placed);
            if(displayCanvas.enabled){displayBox.anchorMin=displayBox.anchorMax=displayBox.pivot=Vector2.zero;displayBox.anchoredPosition=placed.position;}
            lastWidth=(int)screen.x;lastHeight=(int)screen.y;lastSize=size;layoutVersion=OperatorOverlayLayout.Revision;
        }
        if(displayCanvas.enabled&&UnityEngine.EventSystems.EventSystem.current==null)
            new GameObject("Frame rate controls EventSystem",typeof(UnityEngine.EventSystems.EventSystem),typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
    }
    private void Update()
    {
        if (instance != this) return;
        // Setup owns the frame readout. Keep the same timing collector for telemetry,
        // and restore the standalone readout when the workbench closes.
        if(ConfigurationUI.ConfigWorkbench.IsOpen||OperatorOverlayVisibility.Hidden||UnityEngine.SceneManagement.SceneManager.GetActiveScene().name=="ReplayScene")displayCanvas.enabled=false;
        // This clock is fixed at the start of the frame. Wall time read inside
        // Update also varies with work scheduled before this particular callback.
        double now = Time.unscaledTimeAsDouble;
        if (!hasPreviousFrame)
        {
            // Awake-to-first-Update is startup work, not a completed frame.
            previousTime = now;
            hasPreviousFrame = true;
            if (measuredProcess != null)
            {
                try { measuredProcess.Refresh(); previousProcessCpu = measuredProcess.TotalProcessorTime; }
                catch { measuredProcess.Dispose(); measuredProcess = null; }
            }
            return;
        }
        double interval = now - previousTime;
        previousTime = now;
        if (interval <= 0) return;
        elapsed += interval;
        peakInterval = System.Math.Max(peakInterval, interval);
        frames++;
        if (timingsEnabled)
        {
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timings) > 0)
            {
                var timing = timings[0];
                // Results arrive several frames later; do not count repeated results twice.
                if (timing.frameStartTimestamp != previousTimestamp && Valid(timing.cpuFrameTime) && timing.cpuFrameTime > 0)
                {
                    previousTimestamp = timing.frameStartTimestamp;
                    if (Valid(timing.cpuMainThreadFrameTime) && Valid(timing.cpuRenderThreadFrameTime) && Valid(timing.cpuMainThreadPresentWaitTime))
                    {
                        cpuMain += timing.cpuMainThreadFrameTime;
                        cpuRender += timing.cpuRenderThreadFrameTime;
                        presentWait += timing.cpuMainThreadPresentWaitTime;
                        timingSamples++;
                    }
                    if (Valid(timing.gpuFrameTime) && timing.gpuFrameTime > 0) { gpu += timing.gpuFrameTime; gpuSamples++; }
                }
            }
        }
        if (elapsed < 0.5) return;
        double? processCpuMsPerFrame=null,processCpuPercent=null;
        if(measuredProcess!=null)
        {
            try
            {
                measuredProcess.Refresh();var total=measuredProcess.TotalProcessorTime;double consumed=(total-previousProcessCpu).TotalMilliseconds;previousProcessCpu=total;
                if(consumed>=0){processCpuMsPerFrame=consumed/frames;processCpuPercent=consumed/(elapsed*10);}
            }
            catch { measuredProcess.Dispose();measuredProcess=null; }
        }
        Latest = new FrameStatistics {
            realtimeSeconds = Time.realtimeSinceStartupAsDouble, windowSeconds = elapsed, framesPerSecond = frames / elapsed,
            frameMeanMs = elapsed * 1000 / frames, framePeakMs = peakInterval * 1000,
            targetFrameRate = Application.targetFrameRate, vSyncCount = QualitySettings.vSyncCount,
            budgetMs = QualitySettings.vSyncCount == 0 && Application.targetFrameRate > 0 ? 1000.0 / Application.targetFrameRate : (double?)null,
            timingSamples = timingSamples,
            cpuMainMs = timingSamples > 0 ? cpuMain / timingSamples : (double?)null,
            cpuRenderMs = timingSamples > 0 && cpuRender > 0 ? cpuRender / timingSamples : (double?)null,
            presentWaitMs = timingSamples > 0 ? presentWait / timingSamples : (double?)null,
            gpuMs = gpuSamples > 0 ? gpu / gpuSamples : (double?)null, graphicsApi = graphicsApi,
            processCpuMsPerFrame=processCpuMsPerFrame,processCpuPercentOfOneCore=processCpuPercent
        };
        string target = QualitySettings.vSyncCount > 0 ? $"VSync /{QualitySettings.vSyncCount}"
            : Application.targetFrameRate > 0 ? $"target {Application.targetFrameRate} · VSync OFF" : "uncapped · VSync OFF";
        label.text = $"{Latest.framesPerSecond:0} FPS · {target}\n" +
            $"Frame {Latest.frameMeanMs:F1} / peak {Latest.framePeakMs:F1} ms" + (Latest.budgetMs.HasValue ? $" · budget {Latest.budgetMs:F1} ms\n" : "\n") +
            $"CPU main {Ms(Latest.cpuMainMs)} / render {Ms(Latest.cpuRenderMs)} ms\n" +
            $"CPU load {(Latest.processCpuPercentOfOneCore.HasValue ? (Latest.processCpuPercentOfOneCore.Value / Math.Max(1, SystemInfo.processorCount)).ToString("F1") + "% of PC" : "unavailable")} · wait {Ms(Latest.presentWaitMs)} ms\n" +
            $"GPU {(Latest.gpuMs.HasValue ? Ms(Latest.gpuMs) + " ms" : "timing unavailable")} · {graphicsApi}\n" + graphicsDevice;
        elapsed = peakInterval = cpuMain = cpuRender = gpu = presentWait = 0;
        frames = timingSamples = gpuSamples = 0;
    }
    private static bool Valid(double value) => value >= 0 && !double.IsNaN(value) && !double.IsInfinity(value);
    private static string Ms(double? value) => value.HasValue ? value.Value.ToString("F1", System.Globalization.CultureInfo.InvariantCulture) : "—";
    private void OnDestroy()
    {
        if(instance!=this)return;
        OperatorOverlayLayout.Release("fps");
        MainController.SystemConfigurationChanged -= ApplyDisplay;
        measuredProcess?.Dispose();measuredProcess=null;
        instance = null; Latest = null;
    }
}
