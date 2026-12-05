using UnityEngine;

/// <summary>Applies per-rig closed-loop tracking kinematics across flight, walking, and force/torque backends.</summary>
public class ClosedLoop : MonoBehaviour
{
    [SerializeField][Tooltip("The diameter of the sphere in cm")] private float sphereDiameter = 1f;
    private float sphereRadius;
    private bool hasExplicitSphereDiameter;
    [SerializeField][Tooltip("The key to reset the position and rotation")] private KeyCode resetKey = KeyCode.R;
    [SerializeField][Tooltip("The delay in seconds before starting to use FicTrac data after reset.")] private float initializationDelay = 0.1f;

    private ZmqListener _zmqListener;
    private Vector3 _initialPosition;
    private Quaternion _initialRotation;
    private Vector3 _lastFicTracData;
    private bool _isInitialized = false;
    private bool initializeOnFreshSample;
    private Quaternion _ficTracRotationOffset;
    private float _initializationTimer;

    // Add these new variables
    [SerializeField][Tooltip("Whether to apply the FicTrac position in closed loop")] private bool closedLoopPosition = true;
    [SerializeField][Tooltip("Whether to apply the FicTrac rotation in closed loop")] private bool closedLoopOrientation = true;

    // Stores the initial world rotation, including any random rotation applied at start
    private Quaternion _initialWorldRotation;
    private bool reportedStalePose;
    private float locustPositionGain = 1f;
    private float locustOrientationGain = 1f;
    private bool useLocustGains;
    private ClosedLoopMode currentMode = ClosedLoopMode.Kinefly;
    [SerializeField] private bool useYawMode = true;
    [SerializeField] private float yawGain = 1f;
    [SerializeField] private float yawDCOffset;
    [SerializeField] private float gainStep = 1f;
    [SerializeField] private bool useForceMode;
    [SerializeField] private float forceGain = 1f;
    [SerializeField] private float torqueGain = 1f;
    [SerializeField] private float forceGainStep = .1f;
    [SerializeField] private float torqueGainStep = .1f;
    private float lastYawInput, lastYawOutput;
    private string registeredVrId;
    internal string RegisteredVrId => registeredVrId;
    private int manualRigIndex;
    private static long nextPoseContinuityId;
    public long PoseContinuityId { get; private set; }
    public KineflyAutoTrim AutoTrim { get; } = new KineflyAutoTrim();
    public bool SupportsAutoTrim => TrackerBackend.IsFlight(currentMode) && !useLocustGains && useYawMode && !useForceMode;
    private ZmqListener.RawSample currentFrameSample;
    private int currentSampleUnityFrame = -1;
    /// <summary>Snapshot of the ZMQ tracker sample observed during the current Unity frame's <c>Update</c>.</summary>
    public ZmqListener.RawSample CurrentFrameSample => currentSampleUnityFrame == Time.frameCount ? currentFrameSample : default;
    /// <summary>Snapshot of the ZMQ tracker sample most recently consumed by closed-loop integration.</summary>
    public ZmqListener.RawSample LastConsumedSample { get; private set; }
    public Vector3 LastAppliedPositionDelta { get; private set; }
    public float LastAppliedYawDeltaDegrees { get; private set; }
    public bool AppliedTrackingThisFrame { get; private set; }
    public bool PositionTrackingEnabled => closedLoopPosition;
    public bool OrientationTrackingEnabled => closedLoopOrientation;
    public float PositionGain => useLocustGains ? locustPositionGain : 1f;
    public float OrientationGain => useLocustGains ? locustOrientationGain : useForceMode ? torqueGain : useYawMode ? yawGain : 1f;
    public float ForceGain => forceGain;
    public float TorqueGain => torqueGain;
    public bool UsesBogongInput => !useLocustGains;
    public string MotionMode => useLocustGains ? "walking" : useForceMode ? "force/torque" : "flight";
    public string InputInterpretation => useLocustGains ? "walking-pose" : useForceMode ? "force-torque" : useYawMode ? "yaw-rate-radians" : "yaw-delta-radians";
    public float GetYawGain() => yawGain;
    public float GetYawDCOffset() => yawDCOffset;
    public float GetLastYawInput() => lastYawInput;
    public float GetLastYawOutput() => lastYawOutput;
    public bool GetUseYawMode() => useYawMode;
    public bool GetUseForceMode() => useForceMode;
    public ClosedLoopMode GetCurrentMode() => currentMode;
    public void SetYawGain(float value) => yawGain = value;
    public void SetYawDCOffset(float value)
    {
        yawDCOffset = value;
        if (registeredVrId != null && MainController.Instance != null)
            MainController.Instance.RememberDCOffset(registeredVrId, value);
    }
    public void ConfigureAutoTrim(bool enabled, AutoTrimConfig settings) => AutoTrim.Configure(enabled, settings);
    public void SetYawMode(bool value) => useYawMode = value;
    public void SetForceMode(bool value) => useForceMode = value;
    public void SetForceGain(float value) => forceGain = value;
    public void SetTorqueGain(float value) => torqueGain = value;

    private void Start()
    {
        MainController main = MainController.Instance != null ? MainController.Instance : FindFirstObjectByType<MainController>();
        currentMode = main != null ? main.GetSystemConfigForGameObject(gameObject).closedLoopMode : ClosedLoopMode.Kinefly;
        if (!System.Enum.IsDefined(typeof(ClosedLoopMode), currentMode)) currentMode = ClosedLoopMode.FicTrac;
        if (TrackerBackend.IsFlight(currentMode) || currentMode == ClosedLoopMode.Tirbala) useLocustGains = false;
        else if (currentMode == ClosedLoopMode.Hejjetrac) useLocustGains = true;
        // BogongAustralia sets yaw mode true even for its FicTrac enum value.
        // Preserve that historical behavior; SetLocustGains is the separate walking path.
        useYawMode = true;
        useForceMode = currentMode == ClosedLoopMode.Tirbala;
        Debug.Log($"[ClosedLoop] {gameObject.name}: {currentMode} / {MotionMode} ({InputInterpretation})");
        if (useLocustGains) ApplySphereDiameterFromSystemConfig();
        sphereRadius = sphereDiameter / 2f;
        _zmqListener = GetComponent<ZmqListener>();
        if (_zmqListener == null)
            Debug.LogError("ZmqListener component not found!");
        _initialPosition = transform.position;
        _initialRotation = transform.rotation;
        if (useLocustGains) _initialWorldRotation = _initialRotation;
        if (main != null)
        {
            initializeOnFreshSample = main.PrimeTrackingWithFirstFreshSample(gameObject.scene);
            registeredVrId = main.GetSystemConfigForGameObject(gameObject).vrId;
            manualRigIndex = RuntimeRigRegistry.ParseIndex(registeredVrId);
            main.RegisterVRClosedLoop(registeredVrId, this);
        }
        ResetPositionAndRotation();
    }

    private void Update()
    {
        AppliedTrackingThisFrame = false;
        LastAppliedPositionDelta = Vector3.zero;
        LastAppliedYawDeltaDegrees = 0;
        currentFrameSample = default;
        currentSampleUnityFrame = -1;
        if (HandleInput()) return;

        if (_zmqListener == null) return;

        var sample = _zmqListener.ReadRawSample();
        currentFrameSample = sample;
        currentSampleUnityFrame = Time.frameCount;
        double sampleAgeSeconds = sample.hasPose && sample.receivedUtcTicks > 0
            ? System.TimeSpan.FromTicks(System.DateTime.UtcNow.Ticks - sample.receivedUtcTicks).TotalSeconds
            : double.PositiveInfinity;
        bool fresh = sampleAgeSeconds <= 1.0;
        bool sessionActive = MainController.Instance == null ||
            (MainController.Instance.SequenceRunning && MainController.Instance.SequenceError == null && !MainController.Instance.AssessmentFailed);
        if (AutoTrim.Tick(Time.realtimeSinceStartupAsDouble, sample.sequence, sample.rotation.y, fresh,
            SupportsAutoTrim, closedLoopOrientation && sessionActive && _isInitialized, yawGain, yawDCOffset, out float offset))
            SetYawDCOffset(offset);

        if (useLocustGains && !sample.hasPose)
            return;

        if (!useLocustGains && TrackerBackend.IsWalking(currentMode) && sample.ficTracRow)
        {
            // Native FT rows identify walking unambiguously; legacy FicTrac-named
            // Bogong JSON keeps its previous flight behavior.
            useLocustGains = true;
            ApplySphereDiameterFromSystemConfig();
            _initialWorldRotation = _initialRotation;
            _isInitialized = false;
            _initializationTimer = 0;
        }

        if (useLocustGains && !fresh)
        {
            if (!reportedStalePose)
            {
                reportedStalePose = true;
                Debug.LogWarning(
                    $"[{gameObject.name}] FicTrac/ZMQ pose is stale ({sampleAgeSeconds:F2}s since last update)."
                );
            }
            return;
        }
        reportedStalePose = false;

        if (!_isInitialized)
        {
            _initializationTimer += Time.deltaTime;
            if (initializeOnFreshSample)
            {
                if (!fresh) return;
                InitializeFicTracData();
            }
            else if (_initializationTimer >= initializationDelay)
            {
                InitializeFicTracData();
            }
        }
        else
        {
            UpdateTransform();
        }
    }

    private void InitializeFicTracData()
    {
        initializeOnFreshSample = false;
        _lastFicTracData = GetCurrentFicTracData();
        float initialYaw = _lastFicTracData.z;

        // Combine the initial world rotation with the FicTrac offset
        // This ensures that any random initial rotation is accounted for
        // when calculating position changes in UpdateTransform
        _ficTracRotationOffset = _initialWorldRotation * Quaternion.Euler(0, -initialYaw * Mathf.Rad2Deg, 0);
        _isInitialized = true;
        Debug.Log($"Initialized with FicTrac data: ({_lastFicTracData.x}, {_lastFicTracData.y}, {_lastFicTracData.z})");
    }

    private void UpdateTransform()
    {
        AdvanceTracking(Time.deltaTime);
    }

    private Space HeadingSpace => (GetComponent<RugosityRig>()?.ControlsPose ?? false) ? Space.World : Space.Self;

    private void AdvanceTracking(float seconds)
    {
        Vector3 beforePosition = transform.position;
        float beforeYaw = transform.eulerAngles.y;
        Vector3 currentFicTracData = GetCurrentFicTracData();
        Vector3 ficTracDelta = currentFicTracData - _lastFicTracData;

        // Apply position change only if closedLoopPosition is true
        if (closedLoopPosition)
        {
            // Use _ficTracRotationOffset to correctly transform the position delta
            // This accounts for both the initial FicTrac orientation and any random initial rotation
            var movementFrame = (GetComponent<RugosityRig>()?.ControlsPose ?? false)
                ? Quaternion.Euler(0, _ficTracRotationOffset.eulerAngles.y, 0) : _ficTracRotationOffset;
            Vector3 positionDelta = movementFrame * new Vector3(ficTracDelta.x, 0, ficTracDelta.y) * sphereRadius;
            if (useLocustGains) positionDelta *= locustPositionGain;
            transform.Translate(positionDelta, Space.World);
        }

        // Apply rotation change only if closedLoopOrientation is true
        if (!useLocustGains)
        {
            ApplyBogongOrientation(currentFicTracData, ficTracDelta, seconds);
        }
        else if (closedLoopOrientation)
        {
            // True angular gain: one sensor degree produces one world degree at gain 1.
            // No dt-based convergence, smoothing, or turn-speed clamp in walking mode.
            float rotationDelta = Mathf.DeltaAngle(_lastFicTracData.z * Mathf.Rad2Deg, currentFicTracData.z * Mathf.Rad2Deg);
            transform.Rotate(0, rotationDelta * locustOrientationGain, 0, HeadingSpace);
        }

        _lastFicTracData = currentFicTracData;
        LastAppliedPositionDelta = transform.position - beforePosition;
        LastAppliedYawDeltaDegrees = Mathf.DeltaAngle(beforeYaw, transform.eulerAngles.y);
        AppliedTrackingThisFrame = true;
    }

    private void ApplyBogongOrientation(Vector3 current, Vector3 delta, float seconds)
    {
        if (useForceMode)
        {
            if (closedLoopOrientation)
            {
                transform.Translate(new Vector3(current.x * forceGain, 0, 0) * (sphereRadius * seconds), Space.World);
                transform.Rotate(0, current.z * torqueGain * seconds, 0, HeadingSpace);
            }
        }
        else if (useYawMode)
        {
            lastYawInput = current.z * Mathf.Rad2Deg;
            if (closedLoopOrientation)
            {
                float rotationDeltaRadians = yawGain * (current.z - yawDCOffset);
                float rotationDeltaDegrees = rotationDeltaRadians * Mathf.Rad2Deg;
                lastYawOutput = rotationDeltaDegrees;
                transform.Rotate(0, rotationDeltaDegrees * seconds, 0, HeadingSpace);
            }
            else lastYawOutput = 0;
        }
        else
        {
            float rawDeg = delta.z * Mathf.Rad2Deg;
            float deltaDegrees = Mathf.Abs(rawDeg) > 180f ? Mathf.DeltaAngle(0f, rawDeg) : rawDeg;
            lastYawInput = lastYawOutput = closedLoopOrientation ? deltaDegrees : 0;
            if (closedLoopOrientation) transform.Rotate(0, lastYawOutput, 0, HeadingSpace);
        }
    }

    private void OnDestroy()
    {
        if (MainController.Instance != null && registeredVrId != null)
            MainController.Instance.UnregisterVRClosedLoop(registeredVrId, this);
    }
    public void ResetPositionAndRotation()
    {
        transform.SetPositionAndRotation(_initialPosition, _initialRotation);
        MarkPositionDiscontinuity();
        if (useLocustGains) _initialWorldRotation = _initialRotation;
        _isInitialized = false;
        _ficTracRotationOffset = Quaternion.identity;
        _initializationTimer = 0f;
        _lastFicTracData = Vector3.zero;
        LastConsumedSample = default;
        currentFrameSample = default;
        currentSampleUnityFrame = -1;
        reportedStalePose = false;
        lastYawInput = lastYawOutput = 0;
        Debug.Log("Reset to initial position and rotation. Waiting for re-initialization...");
    }

    // A new ID persists across telemetry snapshots, including when a subscriber misses the reset frame.
    internal void MarkPositionDiscontinuity() => PoseContinuityId = ++nextPoseContinuityId;

    // Manual yaw rotates the displacement reference; measured yaw deltas remain additive.
    public void ApplyManualRotation(Quaternion worldDelta)
    {
        _ficTracRotationOffset = worldDelta * _ficTracRotationOffset;
        _initialWorldRotation = worldDelta * _initialWorldRotation;
    }

    public void SetLocustGains(float positionGain, float orientationGain)
    {
        if (float.IsNaN(positionGain) || float.IsInfinity(positionGain) || positionGain < 0 ||
            float.IsNaN(orientationGain) || float.IsInfinity(orientationGain) || orientationGain < 0)
            throw new System.ArgumentOutOfRangeException("Walking gains must be finite and nonnegative.");
        locustPositionGain = positionGain;
        locustOrientationGain = orientationGain;
        MainController main = MainController.Instance != null ? MainController.Instance : FindFirstObjectByType<MainController>();
        currentMode = main != null ? main.GetSystemConfigForGameObject(gameObject).closedLoopMode : ClosedLoopMode.FicTrac;
        useLocustGains = !TrackerBackend.IsFlight(currentMode) && currentMode != ClosedLoopMode.Tirbala;
        if (useLocustGains) ApplySphereDiameterFromSystemConfig();
        closedLoopPosition = positionGain != 0;
        closedLoopOrientation = orientationGain > 0;
    }

    public void SetSphereDiameter(float diameterCm)
    {
        hasExplicitSphereDiameter = true;
        sphereDiameter = diameterCm;
        sphereRadius = sphereDiameter / 2f;
    }

    private void ApplySphereDiameterFromSystemConfig()
    {
        if (hasExplicitSphereDiameter) return;
        MainController main = MainController.Instance != null ? MainController.Instance : FindFirstObjectByType<MainController>();
        if (main == null || !main.TryGetSystemConfigForGameObject(gameObject, out SystemConfig config) || config == null)
            return;

        sphereDiameter = config.sphereDiameter;
        sphereRadius = sphereDiameter / 2f;
        Debug.Log($"[ClosedLoop] {gameObject.name} sphere diameter set to {config.sphereDiameter} cm from system_config");
    }

    private Vector3 GetCurrentFicTracData()
    {
        var sample = currentSampleUnityFrame == Time.frameCount && currentFrameSample.hasPose
            ? currentFrameSample
            : (_zmqListener != null ? _zmqListener.ReadRawSample() : default);
        LastConsumedSample = sample;
        // Read wire yaw directly instead of decomposing Quaternion.Euler.eulerAngles.y,
        // which flips yaw by 180 degrees whenever |pitch| exceeds 90 degrees.
        float yawRadians = !useLocustGains || sample.ficTracRow
            ? sample.rotation.y
            : sample.rotation.y * Mathf.Deg2Rad;
        return new Vector3(sample.position.y, sample.position.x, yawRadians);
    }

    // New methods
    public void ToggleClosedLoopPosition()
    {
        closedLoopPosition = !closedLoopPosition;
        if (closedLoopPosition && locustPositionGain == 0) locustPositionGain = 1f;
        Debug.Log($"Closed Loop Position: {(closedLoopPosition ? "ON" : "OFF")}");
    }

    public void ToggleClosedLoopOrientation()
    {
        SetClosedLoopOrientation(!closedLoopOrientation);
        if (closedLoopOrientation && locustOrientationGain == 0) locustOrientationGain = 1f;
        Debug.Log($"Closed Loop Orientation: {(closedLoopOrientation ? "ON" : "OFF")}");
    }

    // Public methods for external scripts to control the behaviors
    public void SetClosedLoopOrientation(bool value)
    {
        if (useLocustGains && value && !closedLoopOrientation)
        {
            // Resume from the visible heading, without catching up on yaw while disabled.
            _initialWorldRotation = transform.rotation;
            if (_zmqListener != null && _zmqListener.HasFreshPose()) InitializeFicTracData();
            else { _isInitialized = false; _initializationTimer = 0f; }
        }
        closedLoopOrientation = value;
    }

    public void SetClosedLoopPosition(bool value)
    {
        closedLoopPosition = value;
    }

    // Leaving both switches off preserves tracking integration as well as the transform.
    public void ApplyStartPose(Vector3 position, Quaternion rotation, bool resetPosition, bool resetRotation)
    {
        if (!resetPosition && !resetRotation) return;
        if (resetPosition && resetRotation) { SetPositionAndRotation(position, rotation); return; }
        if (resetPosition)
        {
            _initialPosition = position;
            transform.position = position;
            MarkPositionDiscontinuity();
        }
        if (resetRotation)
        {
            Quaternion delta = rotation * Quaternion.Inverse(transform.rotation);
            ApplyManualRotation(delta);
            _initialRotation = rotation;
            transform.rotation = rotation;
        }
    }

    public void SetPositionAndRotation(Vector3 initialPosition, Quaternion initialRotation)
    {
        _initialPosition = initialPosition;
        _initialRotation = initialRotation;
        // Store the initial world rotation to account for random rotations
        _initialWorldRotation = initialRotation;

        transform.SetPositionAndRotation(_initialPosition, _initialRotation);
        ResetPositionAndRotation();
    }

    private bool HandleInput()
    {
        if (MainController.Instance?.AcceptsManualInput(manualRigIndex) == false) return false;
        if (MainController.Instance?.ManualControlsEnabledForRig(registeredVrId) == false) return false;
        if (ExperimentInput.Pressed(resetKey, KeyCode.R, "Reset"))
        {
            ResetPositionAndRotation();
            return true;
        }
        if (ExperimentInput.Pressed("ToggleOrientation"))
            ToggleClosedLoopOrientation();
        if (ExperimentInput.Pressed("TogglePosition"))
            ToggleClosedLoopPosition();

        if (!useLocustGains && !ExperimentInput.IsEditingText)
        {
            var keys = UnityEngine.InputSystem.Keyboard.current;
            if (keys != null)
            {
                if (keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame) yawGain += gainStep;
                if (keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame) yawGain -= gainStep;
                if (ExperimentInput.ControlHeld && keys.yKey.wasPressedThisFrame) useYawMode = !useYawMode;
                if (ExperimentInput.ControlHeld && keys.fKey.wasPressedThisFrame) useForceMode = !useForceMode;
                if (ExperimentInput.ControlHeld && (keys.equalsKey.wasPressedThisFrame || keys.numpadPlusKey.wasPressedThisFrame)) forceGain += forceGainStep;
                if (ExperimentInput.ControlHeld && (keys.minusKey.wasPressedThisFrame || keys.numpadMinusKey.wasPressedThisFrame)) forceGain -= forceGainStep;
                if (ExperimentInput.ControlHeld && keys.rightBracketKey.wasPressedThisFrame) torqueGain += torqueGainStep;
                if (ExperimentInput.ControlHeld && keys.leftBracketKey.wasPressedThisFrame) torqueGain -= torqueGainStep;
            }
        }

        return false;
    }
}
