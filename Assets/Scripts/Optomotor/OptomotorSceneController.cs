using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using InSceneSequence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Controls full-field spherical optomotor experiments, quantifying spatial wavelength,
/// spatial frequency (cpd), temporal frequency (Hz), instantaneous drum angle/velocity,
/// and closed-loop retinal slip while supporting Same-Build Replay.
/// </summary>
public class OptomotorSceneController : MonoBehaviour, IInSceneSequencer
{
    [SerializeField] private GameObject drumPrefab = null;

    private GameObject drumObject;
    private DrumRotator drumRotator;
    private SinusoidalGrating sinusoidalGrating;
    private readonly List<ClosedLoop> closedLoopComponents = new List<ClosedLoop>();
    private OptomotorConfig optomotorConfig;
    private int currentStimulusIndex;
    private int appliedStimulusIndex = -1;
    private bool isRunning;
    private readonly Dictionary<string, object> loggingData = new Dictionary<string, object>();
    private Coroutine stimulusRoutine;
    private bool replayStimulusApplied;

    /// <summary>Active DrumRotator component.</summary>
    public DrumRotator Rotator => drumRotator;

    /// <summary>Active SinusoidalGrating component.</summary>
    public SinusoidalGrating Grating => sinusoidalGrating;

    /// <summary>Currently applied OptomotorStimulus entry, or null before initialization.</summary>
    public OptomotorStimulus CurrentStimulus =>
        optomotorConfig != null && appliedStimulusIndex >= 0 && appliedStimulusIndex < optomotorConfig.stimuli.Count
            ? optomotorConfig.stimuli[appliedStimulusIndex]
            : null;

    private void Awake()
    {
        DisableAutopilot();
        CreateDrumObject();
        FindClosedLoopComponents();
    }

    private void DisableAutopilot()
    {
        foreach (Keyboard keyboard in FindObjectsByType<Keyboard>(FindObjectsSortMode.None))
            keyboard.SetAutopilotMode(false);
    }

    private void CreateDrumObject()
    {
        if (drumPrefab != null)
        {
            drumObject = Instantiate(drumPrefab);
        }
        else
        {
            drumObject = new GameObject("OptomotorDrum");
            drumObject.AddComponent<DrumRotator>();
            drumObject.AddComponent<SinusoidalGrating>();
        }

        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(drumObject, gameObject.scene);
        drumRotator = drumObject.GetComponent<DrumRotator>();
        if (drumRotator == null) drumRotator = drumObject.AddComponent<DrumRotator>();
        sinusoidalGrating = drumObject.GetComponent<SinusoidalGrating>();
        if (sinusoidalGrating == null) sinusoidalGrating = drumObject.AddComponent<SinusoidalGrating>();
        drumObject.AddComponent<OptomotorDataLogger>();
        drumObject.AddComponent<RecordedWorldStateTarget>().Key = "optomotor-drum";
        drumObject.AddComponent<OptomotorRecordedState>().Controller = this;
    }

    private void FindClosedLoopComponents()
    {
        closedLoopComponents.Clear();
        ClosedLoop[] foundComponents = ReplayExecutionContext.Rigs(gameObject.scene);
        if (foundComponents != null && foundComponents.Length > 0)
            closedLoopComponents.AddRange(foundComponents);
    }

    /// <summary>Initialize the optomotor scene from sequence parameters or phased payload.</summary>
    public void InitializeScene(Dictionary<string, object> parameters)
    {
        ApplySceneParameters(parameters);
    }

    /// <summary>Advance to the next in-scene sequence block without reloading the scene.</summary>
    public void AdvanceStep(Dictionary<string, object> parameters)
    {
        ApplySceneParameters(parameters);
    }

    private void ApplySceneParameters(Dictionary<string, object> parameters)
    {
        FindClosedLoopComponents();
        if (parameters == null || !parameters.ContainsKey("configFile"))
        {
            Debug.LogError("OptomotorSceneController requires a configFile parameter.");
            return;
        }

        replayStimulusApplied = false;
        appliedStimulusIndex = -1;
        string configFileName = parameters["configFile"].ToString();
        StopStimulusSequence();

        if (ExperimentPhases.IsPhase(parameters))
        {
            optomotorConfig = ExperimentPhases.Read(parameters).ToObject<OptomotorConfig>();
            loggingData["OptomotorConfigFile"] = configFileName;
        }
        else
        {
            LoadOptomotorConfig(configFileName);
        }

        if (optomotorConfig == null) return;

        for (int i = 0; i < closedLoopComponents.Count; i++)
        {
            var rig = closedLoopComponents[i];
            int rigIndex = RuntimeRigRegistry.ParseIndex(rig.name);
            Vector3 rotation = optomotorConfig.initialRotation?.ToVector3() ?? rig.transform.eulerAngles;
            if (optomotorConfig.randomInitialRotation && optomotorConfig.resetRotationOnStart)
                rotation.y = ExperimentRandom.InitialHeadingSample(null, Mathf.Max(1, rigIndex)) * 360f;
            rig.ApplyStartPose(
                optomotorConfig.initialPosition?.ToVector3() ?? rig.transform.position,
                Quaternion.Euler(rotation),
                optomotorConfig.resetPositionOnStart && optomotorConfig.initialPosition != null,
                optomotorConfig.resetRotationOnStart && (optomotorConfig.initialRotation != null || optomotorConfig.randomInitialRotation));
        }

        if (ReplayExecutionContext.Active) ApplyReplayStimulus(0);
        else stimulusRoutine = StartCoroutine(RunStimulusSequence());
    }

    private void LoadOptomotorConfig(string configFileName)
    {
        optomotorConfig = null;
        try
        {
            string jsonText = ExperimentConfigFiles.ReadAllText(configFileName);
            optomotorConfig = JsonConvert.DeserializeObject<OptomotorConfig>(jsonText);
            loggingData["OptomotorConfigFile"] = configFileName;
        }
        catch (Exception e)
        {
            Debug.LogError($"Error loading optomotor config '{configFileName}': {e.Message}");
        }
    }

    private IEnumerator RunStimulusSequence()
    {
        if (optomotorConfig == null || optomotorConfig.stimuli == null || optomotorConfig.stimuli.Count == 0)
        {
            Debug.LogError("No optomotor stimuli configured.");
            yield break;
        }

        isRunning = true;
        currentStimulusIndex = 0;
        double nextSwitchTime = Time.timeAsDouble;

        while (isRunning)
        {
            ApplyStimulusConfig(currentStimulusIndex);
            OptomotorStimulus currentStimulus = optomotorConfig.stimuli[currentStimulusIndex];
            double duration = Math.Max(0.0, currentStimulus.duration);
            if (Application.isPlaying)
            {
                nextSwitchTime += duration;
                while (isRunning && Time.timeAsDouble < nextSwitchTime)
                    yield return null;
            }
            else
            {
                yield return new WaitForSeconds((float)duration);
            }

            currentStimulusIndex = (currentStimulusIndex + 1) % optomotorConfig.stimuli.Count;
            if (currentStimulusIndex == 0 && !optomotorConfig.loop)
                isRunning = false;
        }

        stimulusRoutine = null;
    }

    private void ApplyStimulusConfig(int stimulusIndex)
    {
        if (optomotorConfig == null || stimulusIndex < 0 || stimulusIndex >= optomotorConfig.stimuli.Count)
            return;

        OptomotorStimulus stimulus = optomotorConfig.stimuli[stimulusIndex];
        appliedStimulusIndex = stimulusIndex;

        string normalizedAxis = DrumRotator.NormalizeAxisName(stimulus.rotationAxis);
        string normalizedWaveform = SinusoidalGrating.NormalizeWaveform(stimulus.waveform);
        string normalizedCurve = SinusoidalGrating.NormalizeContrastCurve(stimulus.contrastCurve);

        if (drumRotator != null)
        {
            drumRotator.SetRotationParameters(
                stimulus.speed,
                stimulus.clockwise,
                normalizedAxis,
                stimulus.resetPhase);
        }

        if (sinusoidalGrating != null)
        {
            Color color1 = HexToColor(stimulus.color1, Color.black);
            Color color2 = HexToColor(stimulus.color2, Color.white);
            sinusoidalGrating.SetGratingParameters(
                stimulus.frequency,
                stimulus.contrast,
                stimulus.dutyCycle,
                color1,
                color2,
                normalizedWaveform,
                normalizedCurve);
        }

        foreach (ClosedLoop cl in closedLoopComponents)
        {
            cl.SetClosedLoopOrientation(stimulus.closedLoopOrientation);
            cl.SetClosedLoopPosition(stimulus.closedLoopPosition);
        }

        loggingData.Clear();
        loggingData["StimulusIndex"] = stimulusIndex;
        loggingData["Waveform"] = normalizedWaveform;
        loggingData["Frequency"] = stimulus.frequency;
        loggingData["SpatialWavelengthDeg"] = stimulus.SpatialWavelengthDeg;
        loggingData["SpatialFrequencyCpd"] = stimulus.SpatialFrequencyCpd;
        loggingData["TemporalFrequencyHz"] = stimulus.TemporalFrequencyHz;
        loggingData["Contrast"] = stimulus.contrast;
        loggingData["ContrastCurve"] = normalizedCurve;
        loggingData["DutyCycle"] = stimulus.dutyCycle;
        loggingData["Speed"] = stimulus.speed;
        loggingData["RotationAxis"] = normalizedAxis;
        loggingData["ClockwiseRotation"] = stimulus.clockwise;
        loggingData["ClosedLoopOrientation"] = stimulus.closedLoopOrientation;
        loggingData["ClosedLoopPosition"] = stimulus.closedLoopPosition;
    }

    /// <summary>Parse #RRGGBB / RRGGBB HTML color string with explicit fallback.</summary>
    public static Color HexToColor(string hex, Color fallback)
    {
        if (string.IsNullOrWhiteSpace(hex)) return fallback;
        string clean = hex.Trim();
        if (!clean.StartsWith("#", StringComparison.Ordinal)) clean = "#" + clean;
        if (ColorUtility.TryParseHtmlString(clean, out Color color))
            return color;
        Debug.LogWarning($"Failed to parse optomotor hex color '{hex}'; using fallback.");
        return fallback;
    }

    /// <summary>Snapshot static + instantaneous psychophysical optomotor telemetry for CSV logging.</summary>
    public Dictionary<string, object> GetLoggingData()
    {
        float drumVel = drumRotator != null ? drumRotator.SignedAngularVelocityDegPerSec : 0f;
        float drumAngle = drumRotator != null ? drumRotator.CurrentAngleDegrees : 0f;
        loggingData["DrumVelocityDegPerSec"] = drumVel;
        loggingData["DrumAngleDeg"] = drumAngle;

        float animalYawRate = 0f;
        if (closedLoopComponents.Count > 0 && closedLoopComponents[0] != null && Time.deltaTime > 1e-6f)
        {
            ClosedLoop primary = closedLoopComponents[0];
            if (primary.OrientationTrackingEnabled)
                animalYawRate = primary.UsesBogongInput
                    ? primary.GetLastYawOutput()
                    : primary.LastAppliedYawDeltaDegrees / Time.deltaTime;
        }

        string axis = drumRotator != null ? drumRotator.CurrentAxisName : "Yaw";
        float retinalSlip = string.Equals(axis, "Yaw", StringComparison.OrdinalIgnoreCase)
            ? drumVel - animalYawRate
            : drumVel;
        loggingData["RetinalSlipDegPerSec"] = retinalSlip;
        return loggingData;
    }

    /// <summary>Return the instantiated drum transform.</summary>
    public Transform GetDrumTransform() => drumObject != null ? drumObject.transform : null;

    /// <summary>Index of the currently applied stimulus for replay state capture.</summary>
    public int ReplayStimulusIndex => appliedStimulusIndex;

    /// <summary>Restore a recorded stimulus index and optional spin angle during replay.</summary>
    public void ApplyReplayStimulus(int index, float? spinAngleDegrees = null)
    {
        if (optomotorConfig == null || index < 0 || index >= optomotorConfig.stimuli.Count)
            throw new InvalidDataException("Recorded Optomotor stimulus does not exist in the archived controller configuration.");
        if (appliedStimulusIndex != index || !replayStimulusApplied)
        {
            currentStimulusIndex = index;
            ApplyStimulusConfig(index);
            replayStimulusApplied = true;
        }
        if (spinAngleDegrees.HasValue && drumRotator != null)
            drumRotator.ApplyReplayAngle(optomotorConfig.stimuli[index].rotationAxis, spinAngleDegrees.Value);
    }

    private void OnDestroy()
    {
        StopStimulusSequence();
        if (drumObject != null) Destroy(drumObject);
    }

    private void StopStimulusSequence()
    {
        isRunning = false;
        if (stimulusRoutine != null)
        {
            StopCoroutine(stimulusRoutine);
            stimulusRoutine = null;
        }
    }
}

/// <summary>Captures and restores the exact optomotor stimulus index and phase angle in Same-Build Replay.</summary>
public sealed class OptomotorRecordedState : MonoBehaviour, IReplayStateParticipant
{
    public OptomotorSceneController Controller;

    public JToken CaptureReplayState()
    {
        var state = new JObject { ["stimulusIndex"] = Controller.ReplayStimulusIndex };
        if (Controller.Rotator != null)
            state["spinAngleDegrees"] = Controller.Rotator.SpinAngleDegrees;
        if (Controller.Grating != null)
        {
            SinusoidalGrating g = Controller.Grating;
            state["frequency"] = g.Frequency;
            state["contrast"] = g.Contrast;
            state["dutyCycle"] = g.DutyCycle;
            state["waveform"] = g.Waveform;
            state["contrastCurve"] = g.ContrastCurve;
            state["color1"] = new JArray(g.Color1.r, g.Color1.g, g.Color1.b, g.Color1.a);
            state["color2"] = new JArray(g.Color2.r, g.Color2.g, g.Color2.b, g.Color2.a);
        }
        return state;
    }

    public void RestoreReplayState(JToken state)
    {
        if (Controller == null) throw new InvalidDataException("Original Optomotor controller is unavailable.");
        float? spinAngle = state?["spinAngleDegrees"] != null ? (float?)state["spinAngleDegrees"] : null;
        Controller.ApplyReplayStimulus((int)state["stimulusIndex"], spinAngle);
        if (Controller.Grating != null && state?["frequency"] != null)
        {
            Color c1 = ReadColor(state["color1"] as JArray, Controller.Grating.Color1);
            Color c2 = ReadColor(state["color2"] as JArray, Controller.Grating.Color2);
            Controller.Grating.SetGratingParameters(
                (float)state["frequency"],
                (float?)state["contrast"] ?? Controller.Grating.Contrast,
                (float?)state["dutyCycle"] ?? Controller.Grating.DutyCycle,
                c1,
                c2,
                (string)state["waveform"] ?? Controller.Grating.Waveform,
                (string)state["contrastCurve"] ?? Controller.Grating.ContrastCurve);
        }
    }

    private static Color ReadColor(JArray arr, Color fallback)
    {
        if (arr == null || arr.Count < 3) return fallback;
        return new Color((float)arr[0], (float)arr[1], (float)arr[2], arr.Count > 3 ? (float)arr[3] : 1f);
    }
}

/// <summary>Top-level JSON configuration for the Optomotor scene.</summary>
[Serializable]
public class OptomotorConfig
{
    public string title;
    public string comments;
    public SceneObject[] objects;
    public bool resetPositionOnStart = true;
    public bool resetRotationOnStart = true;
    public Vector3Config initialPosition;
    public Vector3Config initialRotation;
    public bool randomInitialRotation;
    public bool loop;
    public List<OptomotorStimulus> stimuli = new List<OptomotorStimulus>();
}

/// <summary>Single optomotor stimulus step with quantified spatial and temporal psychophysical metrics.</summary>
[Serializable]
public class OptomotorStimulus
{
    [Tooltip("Duration of the stimulus step in seconds")]
    public float duration = 10.0f;

    [Tooltip("Angular rotation speed in degrees per second")]
    public float speed = 20.0f;

    [Tooltip("True for clockwise (+axis) rotation; false for counter-clockwise (-axis)")]
    public bool clockwise = true;

    [Tooltip("3D axis of rotation: Yaw (+Y), Pitch (+X), or Roll (+Z)")]
    public string rotationAxis = "Yaw";

    [Tooltip("Waveform pattern: Sine, Square, Sawtooth, Checkerboard, or RandomDots")]
    public string waveform = "Sine";

    [Tooltip("Spatial frequency in cycles per 360-degree revolution")]
    public float frequency = 4.0f;

    [Tooltip("Michelson contrast in [0, 1] (0 = uniform mean luminance, 1 = full contrast)")]
    public float contrast = 0.5f;

    [Tooltip("Contrast transfer curve: linear (true Michelson) or legacy (historical sigmoid)")]
    public string contrastCurve = "linear";

    [Tooltip("Light-bar / dot fill fraction in [0, 1] for Square, Checkerboard, and RandomDots waveforms")]
    public float dutyCycle = 0.5f;

    [Tooltip("Reset grating phase to 0 deg at the start of this step (default false keeps phase continuous across pauses)")]
    public bool resetPhase;

    [Tooltip("First (dark) grating color in #RRGGBB hex format")]
    public string color1 = "#000000";

    [Tooltip("Second (light) grating color in #RRGGBB hex format")]
    public string color2 = "#FFFFFF";

    [Tooltip("Enable closed-loop animal orientation feedback during this step")]
    public bool closedLoopOrientation;

    [Tooltip("Enable closed-loop animal translation feedback during this step")]
    public bool closedLoopPosition;

    /// <summary>Angular spatial period (wavelength) in degrees per cycle: 360 / frequency.</summary>
    [JsonIgnore]
    public float SpatialWavelengthDeg => frequency > 0f ? 360f / frequency : 0f;

    /// <summary>Angular spatial frequency in cycles per degree (cpd): frequency / 360.</summary>
    [JsonIgnore]
    public float SpatialFrequencyCpd => frequency > 0f ? frequency / 360f : 0f;

    /// <summary>Temporal Drift Frequency in Hz at a stationary observer: |speed| * frequency / 360.</summary>
    [JsonIgnore]
    public float TemporalFrequencyHz => frequency > 0f ? Mathf.Abs(speed) * frequency / 360f : 0f;

    /// <summary>Signed angular drum velocity in degrees per second (+CW, -CCW).</summary>
    [JsonIgnore]
    public float SignedVelocityDegPerSec => clockwise ? speed : -speed;
}
