using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

[Serializable]
public sealed class HeadingReferenceConfig
{
    public bool enabled = false;
    public double windowSeconds = 180;
    public double startOffsetSeconds = 0;
    public bool measureDuringPresentation = false; // Flat experiments: observation shares the sequence timer.
    public string saveAs = ""; // Optional per-rig reference, reusable only within the current sequence cycle.

    public void Validate()
    {
        if (enabled && (double.IsNaN(startOffsetSeconds) || double.IsInfinity(startOffsetSeconds) || startOffsetSeconds < 0))
            throw new ArgumentException("headingReference.startOffsetSeconds must be finite and nonnegative when enabled.");
        if (enabled && (double.IsNaN(windowSeconds) || double.IsInfinity(windowSeconds) || windowSeconds <= 0))
            throw new ArgumentException("headingReference.windowSeconds must be positive and finite when enabled.");
    }

    public HeadingReferenceConfig WithinDuration(double seconds, out string warning)
    {
        Validate(); warning = null;
        var bounded = new HeadingReferenceConfig { enabled = enabled, windowSeconds = windowSeconds,
            startOffsetSeconds = startOffsetSeconds, measureDuringPresentation = measureDuringPresentation, saveAs = saveAs };
        if (!enabled) return bounded;
        if (double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds <= 0)
            throw new ArgumentException("Scene duration must be positive and finite.");
        if (startOffsetSeconds >= seconds)
            throw new ArgumentException("Heading observation starts after the scene ends. Reduce startOffsetSeconds.");
        bounded.windowSeconds = Math.Min(windowSeconds, seconds - startOffsetSeconds);
        if (bounded.windowSeconds < windowSeconds)
            warning = $"Heading window shortened from {windowSeconds:G} s to {bounded.windowSeconds:G} s to fit the {seconds:G} s scene. The configured JSON value is retained.";
        return bounded;
    }
}

[Serializable]
public sealed class HeadingReferenceResult
{
    public double meanHeadingDegrees;
    public double meanSin, meanCos;
    public double resultantLength; // r = |mean unit vector|, in [0,1]. Not a significance test.
    public int sampleCount;
    public double windowSeconds, requestedWindowSeconds, observationStartedAt, presentedAt;
    public string presentedUtc;
    public float Resolve(float relativeDegrees) => Mathf.Repeat((float)meanHeadingDegrees + relativeDegrees, 360f);
}

/// <summary>Standard circular mean over timestamped heading samples in a trailing window.</summary>
public sealed class CircularHeadingWindow
{
    private struct Sample { public double time, sin, cos; }
    private readonly Queue<Sample> samples = new Queue<Sample>();
    private double sumSin, sumCos;

    /// <summary>Whether at least one finite heading sample is currently buffered.</summary>
    public bool HasSamples => samples.Count > 0;

    /// <summary>Adds a finite heading sample in degrees and prunes expired samples older than <paramref name="windowSeconds"/>.</summary>
    public void Add(double time, double degrees, double windowSeconds)
    {
        if (double.IsNaN(degrees) || double.IsInfinity(degrees)) return;
        double radians = degrees * Math.PI / 180;
        var sample = new Sample { time = time, sin = Math.Sin(radians), cos = Math.Cos(radians) };
        samples.Enqueue(sample); sumSin += sample.sin; sumCos += sample.cos;
        Prune(time, windowSeconds);
    }

    /// <summary>Removes samples older than <c>now - windowSeconds</c>.</summary>
    public void Prune(double now, double windowSeconds)
    {
        while (samples.Count > 0 && samples.Peek().time < now - windowSeconds)
        {
            Sample old = samples.Dequeue(); sumSin -= old.sin; sumCos -= old.cos;
        }
        if (samples.Count == 0) sumSin = sumCos = 0;
    }

    /// <summary>Computes the circular mean heading and resultant vector length over the buffered window.</summary>
    public HeadingReferenceResult Read()
    {
        if (samples.Count == 0) throw new InvalidOperationException("No finite heading samples were observed.");
        double sin = sumSin / samples.Count, cos = sumCos / samples.Count;
        // atan2 is deliberately retained even for a near-zero vector. Low r is
        // reported, never used to reject or extend an animal's observation.
        double degrees = (Math.Atan2(sin, cos) * 180 / Math.PI + 360) % 360;
        return new HeadingReferenceResult { meanHeadingDegrees = degrees, meanSin = sin, meanCos = cos,
            resultantLength = Math.Min(1, Math.Sqrt(sin * sin + cos * cos)), sampleCount = samples.Count };
    }
}

/// <summary>
/// Reusable per-rig stimulus reference. Any controller can defer presentation with Begin,
/// then use result.Resolve(angle) or RotateStimulus. Never rotates or resets the animal.
/// </summary>
[DefaultExecutionOrder(1000)]
public sealed class StimulusHeadingReference : MonoBehaviour
{
    private static readonly Dictionary<string, HeadingReferenceResult> savedResults =
        new Dictionary<string, HeadingReferenceResult>(StringComparer.Ordinal);
    private CircularHeadingWindow history = new CircularHeadingWindow();
    private HeadingReferenceConfig config = new HeadingReferenceConfig();
    private Action<HeadingReferenceResult> present;
    private double beginTime, startedAt, deadline;
    private double requestedWindowSeconds;
    private int beginFrame = -1;
    public string Phase { get; private set; } = "disabled";
    public HeadingReferenceResult Result { get; private set; }
    public bool IsObserving => Phase == "observing";
    public bool BlocksPresentationTimer => false; // Scene/phase duration owns the clock, including observation.
    public double RemainingSeconds => IsObserving ? Math.Max(0, deadline - Time.timeAsDouble) : 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSavedResults() => savedResults.Clear();

    /// <summary>Clears all saved cross-block heading references for the active sequence cycle.</summary>
    public static void ClearSavedResults() => savedResults.Clear();

    internal static void RecordSavedResult(int rigIndex, string id, HeadingReferenceResult result)
    {
        if (rigIndex < 1 || string.IsNullOrWhiteSpace(id) || result == null) return;
        savedResults["VR" + rigIndex + ":" + id] = result;
    }

    /// <summary>Looks up a named heading reference measured earlier in the active sequence cycle for <paramref name="rigIndex"/>.</summary>
    public static bool TryGetSavedResult(int rigIndex, string id, out HeadingReferenceResult result)
    {
        result = null;
        if (rigIndex < 1 || string.IsNullOrWhiteSpace(id)) return false;
        if (MainController.Instance != null && MainController.Instance.TryResolveHeadingReference(rigIndex, id, out result))
            return true;
        return savedResults.TryGetValue("VR" + rigIndex + ":" + id, out result) && result != null;
    }

    /// <summary>Looks up a named heading reference measured earlier in the active sequence cycle for <paramref name="rig"/>.</summary>
    public static bool TryGetSavedResult(GameObject rig, string id, out HeadingReferenceResult result)
    {
        result = null;
        if (rig == null || string.IsNullOrWhiteSpace(id)) return false;
        if (MainController.Instance != null && MainController.Instance.TryResolveHeadingReference(rig, id, out result))
            return true;
        int index = RuntimeRigRegistry.ParseIndex(rig.name);
        return index > 0 && TryGetSavedResult(index, id, out result);
    }

    /// <summary>Returns the existing or newly attached <see cref="StimulusHeadingReference"/> for <paramref name="rig"/>.</summary>
    public static StimulusHeadingReference For(ClosedLoop rig)
    {
        var reference = rig.GetComponent<StimulusHeadingReference>();
        return reference != null ? reference : rig.gameObject.AddComponent<StimulusHeadingReference>();
    }

    /// <summary>Begins a heading observation window on this rig.</summary>
    public void Begin(HeadingReferenceConfig settings, Action<HeadingReferenceResult> onPresent, double? durationSeconds = null)
    {
        Cancel();
        config = settings ?? new HeadingReferenceConfig();
        config.Validate();
        requestedWindowSeconds = config.windowSeconds;
        var main = MainController.Instance;
        if (!durationSeconds.HasValue && main != null && main.SequenceRunning && main.GetComponent<ExperimentPhases>()?.Active != true)
            durationSeconds = main.GetCurrentSequenceStep()?.duration;
        if (durationSeconds.HasValue)
        {
            config = config.WithinDuration(durationSeconds.Value, out string warning);
            if (warning != null) Debug.LogWarning(warning);
        }
        if (!config.enabled) { onPresent?.Invoke(null); return; }
        present = onPresent;
        beginTime = Time.timeAsDouble;
        beginFrame = Time.frameCount;
        startedAt = beginTime + config.startOffsetSeconds;
        deadline = startedAt + config.windowSeconds;
        Phase = "observing";
    }

    /// <summary>Cancels any active heading observation and clears buffered samples.</summary>
    public void Cancel()
    {
        present = null; Result = null; Phase = "disabled"; beginFrame = -1;
        history = new CircularHeadingWindow();
    }

    private void LateUpdate()
    {
        if (IsObserving && beginFrame >= 0 && Time.frameCount > beginFrame)
        {
            if (Time.frameCount == beginFrame + 1)
            {
                double stall = Math.Max(0, Time.timeAsDouble - beginTime);
                startedAt += stall;
                deadline += stall;
            }
            beginFrame = -1;
        }
        Tick(Time.timeAsDouble);
    }

    // One real sample per rendered frame, after tracking and manual movement.
    // If a single frame stall spans the entire window without prior samples, capture one sample at deadline so observation remains defined.
    /// <summary>Advances the heading observation window to <paramref name="now"/> in monotonic Unity seconds.</summary>
    public void Tick(double now)
    {
        if (!IsObserving || now < startedAt) return;
        if (now <= deadline) history.Add(now, transform.eulerAngles.y, config.windowSeconds);
        else if (!history.HasSamples) history.Add(deadline, transform.eulerAngles.y, config.windowSeconds);
        if (now < deadline) return;
        history.Prune(deadline, config.windowSeconds);
        try
        {
            Result = history.Read();
            Result.windowSeconds = config.windowSeconds;
            Result.requestedWindowSeconds = requestedWindowSeconds;
            Result.observationStartedAt = startedAt;
            Result.presentedAt = now;
            Result.presentedUtc = RecordedFrameClock.Now.ToUniversalTime().ToString("O");
            if (!string.IsNullOrWhiteSpace(config.saveAs))
            {
                int rigIndex = RuntimeRigRegistry.ParseIndex(MainController.Instance != null &&
                    MainController.Instance.TryGetSystemConfigForGameObject(gameObject, out var cfg) ? cfg.vrId : name);
                RecordSavedResult(rigIndex, config.saveAs, Result);
                if (MainController.Instance == null) throw new InvalidOperationException("Saving a heading reference requires a running sequence.");
                MainController.Instance.SaveHeadingReference(gameObject, config.saveAs, Result);
            }
            Phase = "presented";
            Action<HeadingReferenceResult> callback = present;
            present = null; // Invoke exactly once, including after a failed presentation.
            callback?.Invoke(Result);
            var main = MainController.Instance;
            string vrId = main != null && main.TryGetSystemConfigForGameObject(gameObject, out var system) ? system.vrId : name;
            string record = JsonConvert.SerializeObject(new {
                vrId, scene = gameObject.scene.name, trial = main != null ? main.currentTrial : 0,
                step = main != null ? main.currentStep : 0, savedAs = config.saveAs,
                measureDuringPresentation = config.measureDuringPresentation, reference = Result });
            Debug.Log("Heading reference presented: " + record);
            if (MasterDataLogger.Instance != null && MasterDataLogger.Instance.AcceptingWrites)
                File.AppendAllText(Path.Combine(MasterDataLogger.Instance.directoryPath, "heading_reference.jsonl"), record + "\n");
        }
        catch (Exception error)
        {
            Phase = "error";
            Debug.LogException(error);
        }
    }

    public static void RotateStimulus(Transform stimulus, Vector3 pivot, HeadingReferenceResult reference)
    {
        if (reference == null) return;
        stimulus.RotateAround(pivot, Vector3.up, (float)reference.meanHeadingDegrees);
    }
}
