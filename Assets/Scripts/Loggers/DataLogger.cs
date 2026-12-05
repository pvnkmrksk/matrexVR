using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using System.IO.Compression;
using System.Text;

/// <summary>
/// Base class for all data loggers in the system.
/// 
/// This class provides functionality to log data to CSV files, including:
/// - Standard data columns like time, position, and rotation
/// - Optional ZMQ data columns for sensor information
/// - Support for additional custom columns defined by derived classes
/// 
/// To create a custom logger:
/// 1. Create a new class that inherits from DataLogger
/// 2. Call AddColumns() in Start() to define your custom columns
/// 3. Override CollectAdditionalData() to populate your custom data
/// </summary>
[DefaultExecutionOrder(1200)]
public class DataLogger : MonoBehaviour
{
    // Path to the directory where the log file will be saved
    protected string directoryPath;

    /// <summary>
    /// Path to the log file, accessible by derived classes
    /// </summary>
    protected string logPath { get; private set; }

    /// <summary>
    /// Current line of data being built before writing to log
    /// </summary>
    protected string line;

    /// <summary>
    /// StreamWriter used to write to the log file
    /// </summary>
    protected StreamWriter logFile;
    protected bool logInitialized;
    private bool closedForArchive;

    /// <summary>
    /// Buffer for lines to be written to the log file
    /// </summary>
    protected List<string> bufferedLines;

    /// <summary>
    /// Flags controlling the logging behavior
    /// </summary>
    protected bool isLogging;
    protected bool isBuffering;
    protected bool isFirstLine;
    protected ZmqListener zmq;

    /// <summary>
    /// Flag to include ZMQ sensor data in the log. Set to false to disable.
    /// </summary>
    public bool includeZmqData = true;

    /// <summary>
    /// Reference to the main controller for accessing scene information
    /// </summary>
    protected MainController mainController;

    /// <summary>
    /// Lists of headers and values for additional data columns
    /// </summary>
    protected List<string> additionalHeaders = new List<string>();
    protected Dictionary<string, object> additionalData = new Dictionary<string, object>();
    private readonly Dictionary<string, object> queuedOneShotData = new Dictionary<string, object>();
    private readonly StringBuilder rowBuilder = new StringBuilder(2048);
    private int    stepIndex = -1;
    private string stepName  = "";
    private int    loopIndex = 0;
    private int    cumulativeStep = 0;

    public void SetStep(int index, string name, int loop = 0, int cumulative = 0)
    {
        stepIndex = index;
        stepName  = name;
        loopIndex = loop;
        cumulativeStep = cumulative;

        // push into the per-frame dictionary so PrepareLogData() writes them
        SetData("stepIndex", index);
        SetData("stepName",  name);
        SetData("loopIndex", loop);
        SetData("cumulativeStep", cumulative);
    }

    /// <summary>
    /// Standard columns included in all log files
    /// </summary>
    private readonly string[] baseColumns = new string[] {
        "Current Time", "VR", "Scene", "CurrentSequenceScene",
        "ConfigFile", "CurrentTrial", "CurrentStep",
        "GameObjectPosX", "GameObjectPosY", "GameObjectPosZ",
        "GameObjectRotX", "GameObjectRotY", "GameObjectRotZ"
    };


    /// <summary>
    /// ZMQ sensor data columns (only included if includeZmqData is true)
    /// </summary>
    private readonly string[] zmqColumns = new string[] {
        "SensPosX", "SensPosY", "SensPosZ",
        "SensRotX", "SensRotY", "SensRotZ"
    };

    /// <summary>
    /// Adds one or more column headers to the log file.
    /// Call this method in Start() before base.Start() to ensure headers are included.
    /// </summary>
    /// <param name="headers">One or more header names to add</param>
    /// <example>
    /// AddColumns("Temperature", "Humidity", "Pressure");
    /// </example>

    public void AddColumns(params string[] headers)
    {
        foreach (string header in headers)
        {
            if (!additionalHeaders.Contains(header))
            {
                additionalHeaders.Add(header);
            }
        }
    }

    /// <summary>
    /// Sets a value for a column in the current log line.
    /// Only works for columns that were previously added with AddColumns().
    /// </summary>
    /// <param name="key">The column header name</param>
    /// <param name="value">The value to log in this column</param>
    /// <example>
    /// SetData("Temperature", 23.5f);
    /// </example>
    public void SetData(string key, object value)
    {
        additionalData[key] = value;
        queuedOneShotData[key] = value;
    }

    /// <summary>
    /// Sets multiple column values at once from a dictionary.
    /// Only values for columns previously added with AddColumns() will be used.
    /// </summary>
    /// <param name="data">Dictionary mapping column names to values</param>
    /// <example>
    /// var data = new Dictionary<string, object> {
    ///     { "Temperature", 23.5f },
    ///     { "Humidity", 60 }
    /// };
    /// SetData(data);
    /// </example>
    public void SetData(Dictionary<string, object> data)
    {
        foreach (var kvp in data)
        {
            additionalData[kvp.Key] = kvp.Value;
            queuedOneShotData[kvp.Key] = kvp.Value;
        }
    }

    /// <summary>
    /// Initializes the logger, finds dependencies, and sets up the log file.
    /// When overriding in derived classes, call base.Start() after adding your columns.
    /// </summary>
    protected virtual void Start()
    {
        if (closedForArchive) return;
        // Find dependencies
        mainController = FindObjectOfType<MainController>();
        zmq = GetComponent<ZmqListener>();

        // Find master logger to get directory path
        MasterDataLogger masterDataLogger = FindObjectOfType<MasterDataLogger>();
        if (masterDataLogger != null)
        {
            if (!masterDataLogger.AcceptingWrites) { closedForArchive = true; return; }
            directoryPath = masterDataLogger.directoryPath;
            bufferedLines = new List<string>();
            AddColumns("stepIndex", "stepName", "loopIndex", "cumulativeStep"); 
            AddColumns("swapElapsedSec", "swapWallClock");
            AddColumns("grayAtTrialStart", "blackSideAtTrialStart");
            AddColumns("skyboxId", "skyboxSampleUtc");
            AddColumns("SensRotXRad", "SensRotYRad", "SensRotZRad");
            AddColumns("trackingImplementation", "trackingMode", "trackingInputUnits", "wireYaw", "yawGain", "yawDCOffsetRadians", "yawOutputDegPerSecond");
            AddColumns("autoTrimEnabled", "autoTrimState", "flightDetected", "flightVarianceRadiansSquared", "autoTrimMedianDegPerSecond", "autoTrimPasses");
            AddColumns("flightCheckEnabled", "flightThresholdRadiansSquared", "flightSamples");
            AddColumns("yawDCOffsetDegrees", "yawDCCompensationDegPerSecond", "autoTrimMeanDegPerSecond", "autoTrimUncertaintyDegPerSecond", "autoTrimMeasurementSeconds");
            AddColumns("experimentPhase", "unityFrame", "monotonicTime");
            AddColumns("sequenceConfigTitle", "sequenceTitle", "experimentTitle", "resolvedRandomSeed", "sourceSequenceScene", "presentationId");
            AddColumns("poseWallTicks", "trackerAppliedThisFrame", "trackerInputSessionId", "trackerReceiverSessionId", "trackerInputEpoch", "trackerInputFrame", "trackerInputSequence", "trackerInputTimestamp", "trackerInputClock", "trackerReceiveSequence", "trackerReceivedUtcTicks");

            // Enable logging
            isLogging = true;
            isBuffering = true;
            isFirstLine = true;

            // Initialize log file
            InitLog();
            StartCoroutine(FlushBufferedLinesRoutine());
        }
        else
        {
            Debug.LogError("MasterDataLogger not found, logging disabled");
        }
    }

    /// <summary>
    /// Initializes the log file, creates the CSV file and writes the header row.
    /// This is called automatically by Start(), but can be called manually to reset the log.
    /// </summary>
    public virtual void InitLog()
    {
        if (closedForArchive) return;
        if (logInitialized && logFile != null)
        {
            return;
        }

        // Get the timestamp from the MasterDataLogger
        MasterDataLogger masterDataLogger = FindObjectOfType<MasterDataLogger>();
        if (masterDataLogger == null)
        {
            Debug.LogError("MasterDataLogger not found during InitLog.");
            return;
        }

        if (!masterDataLogger.AcceptingWrites) { closedForArchive = true; return; }
        directoryPath = masterDataLogger.directoryPath;
        string timestamp = masterDataLogger.timestamp;
        string gameObjectName = this.gameObject.name;
        string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        // Set log path
        logPath = Path.Combine(directoryPath, $"{timestamp}_{sceneName}_{gameObjectName}_.csv");

        // Open/create log file
        FileStream fileStream = new FileStream(logPath, FileMode.Append, FileAccess.Write, FileShare.Read);
        logFile = new StreamWriter(fileStream);

        // Write headers if new file
        if (fileStream.Length == 0)
        {
            logFile.Write(BuildHeader());
            logFile.Flush();
        }

        logInitialized = true;

        Debug.Log($"Logging to: {logPath}");
    }

    protected virtual string BuildHeader()
    {
        string header = RecordedCsv.Join(baseColumns);
        if (includeZmqData) header += "," + RecordedCsv.Join(zmqColumns);
        if (additionalHeaders.Count > 0) header += "," + RecordedCsv.Join(additionalHeaders);
        return header;
    }

    /// <summary>
    /// Queue metadata for the next rendered-frame snapshot. New-contract acquisition
    /// has exactly one pose row per frame; an onset/swap callback must not create
    /// an earlier competing pose snapshot before LateUpdate.
    /// </summary>
    public void UpdateLogger()
    {
        // SetData already queues the event fields. The final LateUpdate consumes
        // them after all phase/movement changes. Preserve legacy standalone probes.
        if(string.IsNullOrEmpty(ReplayPresentationRecorder.CurrentPresentationId))LateUpdate();
    }

    /// <summary>
    /// Capture after movement Update callbacks so recorded poses describe the rendered frame.
    /// </summary>
    protected virtual void LateUpdate()
    {
        if (!isLogging || logFile == null)
        {
            return;
        }

        if (mainController != null && !CanCaptureContext(mainController.SequenceRunning,
            mainController.SceneTransitionPending,gameObject.scene.name,mainController.GetCurrentSequenceStep()?.sceneName)) return;

        PrepareLogData();
        LogData(line);
    }

    private static bool CanCaptureContext(bool running,bool transitionPending,string actualScene,string sequenceScene)
    {
        return running && !transitionPending && !string.IsNullOrEmpty(actualScene) &&
            string.Equals(actualScene,SceneCompatibility.Resolve(sequenceScene),StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Prepares a line of data to be logged by gathering all information.
    /// The standard flow is:
    /// 1. Clear any previous additional data
    /// 2. Build the base data (time, position, etc.)
    /// 3. Call CollectAdditionalData() to let derived classes add their data
    /// 4. Format everything into the line variable
    /// </summary>
    protected virtual void PrepareLogData()
    {
        // Clear previous data
        additionalData.Clear();
        SetData("stepIndex", stepIndex);
        SetData("stepName",  stepName);
        SetData("loopIndex", loopIndex);
        SetData("cumulativeStep", cumulativeStep);
        // Build base data
        SetData("unityFrame", Time.frameCount);
        SetData("monotonicTime",RecordedFrameClock.MonotonicSeconds.ToString("R",CultureInfo.InvariantCulture));
        SetData("sequenceConfigTitle", mainController?.SequenceTitle);
        SetData("sequenceTitle", mainController?.GetCurrentSequenceStep()?.title);
        SetData("sourceSequenceScene", mainController?.GetCurrentSequenceStep()?.sceneName);
        SetData("presentationId", ReplayPresentationRecorder.CurrentPresentationId);
        SetData("experimentTitle", mainController?.CurrentExperimentTitle);
        SetData("resolvedRandomSeed", ExperimentRandom.Active ? (object)ExperimentRandom.ResolvedSeed : null);
        SetData("skyboxId", NightSkyController.CurrentId);
        ClosedLoop tracking = GetComponent<ClosedLoop>();
        ZmqListener.RawSample frameSample = tracking != null && tracking.CurrentFrameSample.hasPose
            ? tracking.CurrentFrameSample
            : (zmq != null ? zmq.ReadRawSample() : default);
        if (tracking != null)
        {
            bool bogong = tracking.UsesBogongInput;
            SetData("trackingImplementation", bogong ? "BogongAustralia/ef8a68b" : "walking-delta/11cba7d");
            SetData("trackingMode", !bogong ? "WalkingDelta" : tracking.GetUseForceMode() ? "ForceTorque" : tracking.GetUseYawMode() ? "YawRate" : "RawYawDelta");
            SetData("trackingInputUnits", bogong ? "radians" : "degrees");
            if (zmq != null) SetData("wireYaw", frameSample.rotation.y);
            if (bogong)
            {
                SetData("yawGain", tracking.GetYawGain());
                SetData("yawDCOffsetRadians", tracking.GetYawDCOffset());
                SetData("yawDCOffsetDegrees", tracking.GetYawDCOffset() * KineflyAutoTrim.RadToDeg);
                SetData("yawDCCompensationDegPerSecond", tracking.GetYawGain() * tracking.GetYawDCOffset() * KineflyAutoTrim.RadToDeg);
                if (tracking.GetUseYawMode() && !tracking.GetUseForceMode())
                    SetData("yawOutputDegPerSecond", tracking.GetLastYawOutput());
            }
            if (tracking.SupportsAutoTrim)
            {
                var trim = tracking.AutoTrim;
                SetData("autoTrimEnabled", trim.Enabled);
                SetData("autoTrimState", trim.State);
                SetData("flightDetected", trim.FlightReady ? (object)trim.Flying : null);
                SetData("flightVarianceRadiansSquared", trim.FlightReady ? (object)trim.FlightVariance : null);
                SetData("autoTrimMedianDegPerSecond", trim.EffectiveMedianDegPerSecond);
                SetData("autoTrimMeanDegPerSecond", trim.EffectiveMeanDegPerSecond);
                SetData("autoTrimUncertaintyDegPerSecond", trim.UncertaintyDegPerSecond);
                SetData("autoTrimMeasurementSeconds", trim.MeasurementSeconds);
                SetData("autoTrimPasses", trim.Passes);
                SetData("flightCheckEnabled", trim.FlightCheckEnabled);
                SetData("flightThresholdRadiansSquared", trim.FlightThreshold);
                SetData("flightSamples", trim.FlightSampleCount);
            }
        }
        SetData("skyboxSampleUtc", NightSkyController.CurrentSampleUtc);
        DateTime poseWallTime=RecordedFrameClock.Now;
        string currentTime = poseWallTime.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
        SetData("poseWallTicks",poseWallTime.Ticks.ToString(CultureInfo.InvariantCulture));
        if(tracking!=null)
        {
            var consumed=tracking.LastConsumedSample;
            SetData("trackerAppliedThisFrame",tracking.AppliedTrackingThisFrame);
            if(consumed.hasPose)
            {
                SetData("trackerInputSessionId",consumed.sourceSessionId);SetData("trackerReceiverSessionId",consumed.receiverSessionId);
                SetData("trackerInputEpoch",consumed.sourceEpoch);SetData("trackerInputFrame",consumed.sourceFrame);SetData("trackerInputSequence",consumed.sourceSequence);
                SetData("trackerInputTimestamp",consumed.sourceTimestamp);SetData("trackerInputClock",consumed.sourceClock);
                SetData("trackerReceiveSequence",consumed.sequence.ToString(CultureInfo.InvariantCulture));SetData("trackerReceivedUtcTicks",consumed.receivedUtcTicks.ToString(CultureInfo.InvariantCulture));
            }
        }
        string vr = this.gameObject.name;
        string scene = gameObject.scene.name;
        Vector3 position = this.transform.position;
        Vector3 rotation = this.transform.rotation.eulerAngles;

        // Get sequence data
        string currentSequenceScene = "Unknown";
        string configFileName = "";
        int currentTrial = 0;
        int currentStep = 0;

        if (mainController != null)
        {
            SequenceStep step = mainController.GetCurrentSequenceStep();
            if (step != null)
            {
                currentSequenceScene = SceneCompatibility.Resolve(step.sceneName);
                if (step.parameters != null)
                {
                    if (step.parameters.TryGetValue("configFile", out object cfgValue) && cfgValue != null && !string.IsNullOrEmpty(cfgValue.ToString()))
                    {
                        configFileName = cfgValue.ToString();
                    }
                    else if (step.parameters.TryGetValue("design", out object designValue) && designValue != null)
                    {
                        configFileName = designValue.ToString();
                    }
                }
            }
            currentTrial = mainController.currentTrial;
            currentStep = mainController.currentStep;
        }

        // Create base line
        rowBuilder.Clear(); rowBuilder.Append('\n');
        RecordedCsv.Append(rowBuilder, currentTime);
        AppendCsv(vr); AppendCsv(scene); AppendCsv(currentSequenceScene); AppendCsv(configFileName);
        AppendCsv(currentTrial); AppendCsv(currentStep);
        AppendCsv(position.x); AppendCsv(position.y); AppendCsv(position.z);
        AppendCsv(rotation.x); AppendCsv(rotation.y); AppendCsv(rotation.z);

        // Add ZMQ data
        if (includeZmqData && zmq != null)
        {
            Vector3 sensPos = frameSample.position;
            Vector3 sensRot;
            if (tracking != null && tracking.UsesBogongInput)
            {
                // Same display-angle and raw-radian columns as BogongAustralia's DataLogger.
                sensRot = Quaternion.Euler(frameSample.rotation.x * Mathf.Rad2Deg, frameSample.rotation.y * Mathf.Rad2Deg,
                    frameSample.rotation.z * Mathf.Rad2Deg).eulerAngles;
                SetData("SensRotXRad", frameSample.rotation.x);
                SetData("SensRotYRad", frameSample.rotation.y);
                SetData("SensRotZRad", frameSample.rotation.z);
                SetData("wireYaw", frameSample.rotation.y);
            }
            else
            {
                sensRot = frameSample.hasPose ? frameSample.convertedRotation.eulerAngles : Vector3.zero;
            }
            AppendCsv(sensPos.x); AppendCsv(sensPos.y); AppendCsv(sensPos.z);
            AppendCsv(sensRot.x); AppendCsv(sensRot.y); AppendCsv(sensRot.z);
        }
        else if (includeZmqData)
        {
            // Keep the declared sensor columns aligned even on a logger without a receiver.
            rowBuilder.Append(",,,,,,");
        }

        // Allow subclasses to add additional data
        CollectAdditionalData();

        // Merge one-shot values queued before Update()/UpdateLogger() so they are not lost
        // when additionalData was cleared at the beginning of PrepareLogData().
        if (queuedOneShotData.Count > 0)
        {
            foreach (var kvp in queuedOneShotData)
            {
                additionalData[kvp.Key] = kvp.Value;
            }
            queuedOneShotData.Clear();
        }

        // Capture at sampling time, before buffering; never derive phase during disk flush.
        additionalData["experimentPhase"] = MainController.RecordedExperimentPhase;

        // Add additional column data
        foreach (var header in additionalHeaders)
        {
            rowBuilder.Append(',');
            if (additionalData.TryGetValue(header, out object value))
            {
                RecordedCsv.Append(rowBuilder, value);
            }
        }
        line = rowBuilder.ToString();
    }

    private void AppendCsv(object value)
    {
        rowBuilder.Append(',');
        RecordedCsv.Append(rowBuilder, value);
    }

    /// <summary>
    /// Override this method in derived classes to add custom data to the log.
    /// Use SetData() to add values for columns that were added with AddColumns().
    /// This method is called automatically by PrepareLogData().
    /// </summary>
    /// <example>
    /// protected override void CollectAdditionalData()
    /// {
    ///     // Add custom data
    ///     SetData("Temperature", GetComponent<TemperatureSensor>().temperature);
    ///     SetData("Humidity", GetComponent<HumiditySensor>().humidity);
    /// }
    /// </example>
    protected virtual void CollectAdditionalData()
    {
        // Base implementation does nothing
    }

    /// <summary>
    /// Logs a line of data to the file or buffer.
    /// </summary>
    /// <param name="line">The line to log</param>
    protected virtual void LogData(string line)
    {
        if (closedForArchive || !isLogging || logFile == null) return;
        if (isBuffering)
        {
            isFirstLine = false;
            bufferedLines.Add(line);
        }
        else
        {
            WriteLogLine(line);
        }
    }

    /// <summary>
    /// Called when the GameObject is destroyed.
    /// Cleans up resources and flushes remaining data.
    /// </summary>
    protected virtual void OnDestroy() => CloseForArchive();

    public void CloseForArchive()
    {
        closedForArchive = true;
        isLogging = false;
        isBuffering = false;
        FlushBufferedLinesImmediate();
        logFile?.Flush();
        logFile?.Dispose();
        logFile = null;
        logInitialized = false;
    }

    /// <summary>
    /// Coroutine that periodically flushes buffered lines to the log file.
    /// </summary>
    IEnumerator FlushBufferedLinesRoutine()
    {
        while (isLogging)
        {
            if (bufferedLines != null && bufferedLines.Count > 0)
            {
                FlushBufferedLinesImmediate();
            }

            yield return new WaitForSecondsRealtime(0.5f);
        }
    }

    /// <summary>
    /// Writes a line to the log file.
    /// </summary>
    /// <param name="line">The line to write</param>
    void WriteLogLine(string line)
    {
        byte[] lineBytes = Encoding.UTF8.GetBytes(line);
        logFile.BaseStream.Write(lineBytes, 0, lineBytes.Length);
    }

    void FlushBufferedLinesImmediate()
    {
        if (bufferedLines == null || bufferedLines.Count == 0 || logFile == null)
        {
            return;
        }

        foreach (var bufferedLine in bufferedLines)
        {
            logFile.Write(bufferedLine);
        }

        bufferedLines.Clear();
    }
}
