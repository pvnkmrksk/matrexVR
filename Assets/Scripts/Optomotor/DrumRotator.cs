using System;
using UnityEngine;

/// <summary>Supported 3D rotation axes for spherical optomotor stimuli.</summary>
public enum RotationAxis
{
    Yaw,
    Pitch,
    Roll
}

/// <summary>
/// Frame-locked 3-axis optomotor enclosure rotator.
/// Tilts the stimulus polar axis onto Yaw (+Y), Pitch (+X), or Roll (+Z) and spins
/// continuously around local +Y while preserving phase across static speed=0 pauses
/// unless an axis change or explicit <c>resetPhase</c> is requested.
/// </summary>
public class DrumRotator : MonoBehaviour
{
    private GameObject drum;
    private Quaternion initialRotation = Quaternion.identity;
    private Quaternion baseOrientation = Quaternion.identity;

    private float rotationSpeed;
    private bool rotateClockwise = true;
    private string currentAxis = "Yaw";
    private Vector3 rotationAxis = Vector3.up;
    private float spinAngle;
    private bool hasConfiguredAxis;

    private bool isRotating;
    private bool isPaused;
    private bool allowManualControl = true;
    private float totalRotation;
    private float lastRotationAmount;

    /// <summary>Current wrapped phase angle in [0, 360) degrees around the active rotation axis.</summary>
    public float CurrentAngleDegrees => Mathf.Repeat(spinAngle, 360f);

    /// <summary>Unwrapped cumulative signed spin angle in degrees since the last phase reset.</summary>
    public float SpinAngleDegrees => spinAngle;

    /// <summary>Instantaneous signed angular velocity in degrees/s (+CW, -CCW, 0 when paused or stopped).</summary>
    public float SignedAngularVelocityDegPerSec =>
        (!isRotating || isPaused || Mathf.Approximately(rotationSpeed, 0f))
            ? 0f
            : (rotateClockwise ? rotationSpeed : -rotationSpeed);

    /// <summary>Active rotation axis name ("Yaw", "Pitch", or "Roll").</summary>
    public string CurrentAxisName => currentAxis;

    /// <summary>Whether rotation is currently paused by manual operator input.</summary>
    public bool IsPaused => isPaused;

    private void Awake()
    {
        EnsureInitialized();
    }

    private void EnsureInitialized()
    {
        if (drum != null) return;
        drum = gameObject;
        initialRotation = transform.rotation;
        baseOrientation = initialRotation;
    }

    /// <summary>Configure rotation speed, direction, and 3D axis while optionally resetting phase.</summary>
    public void SetRotationParameters(float speed, bool clockwise, string axis, bool resetPhase = false)
    {
        EnsureInitialized();
        string normalizedAxis = NormalizeAxisName(axis);
        bool axisChanged = !hasConfiguredAxis || !string.Equals(currentAxis, normalizedAxis, StringComparison.OrdinalIgnoreCase);

        rotationSpeed = speed;
        rotateClockwise = clockwise;
        currentAxis = normalizedAxis;
        rotationAxis = StringToAxis(normalizedAxis);
        hasConfiguredAxis = true;

        if (axisChanged || resetPhase)
        {
            baseOrientation = initialRotation * TiltQuaternionFromAxis(normalizedAxis);
            spinAngle = 0f;
            drum.transform.rotation = baseOrientation;
        }
        else
        {
            baseOrientation = initialRotation * TiltQuaternionFromAxis(normalizedAxis);
            drum.transform.rotation = baseOrientation * Quaternion.AngleAxis(spinAngle, Vector3.up);
        }

        totalRotation = 0f;
        lastRotationAmount = 0f;
        isRotating = !Mathf.Approximately(rotationSpeed, 0f) && !ReplayExecutionContext.Active;
    }

    /// <summary>Restore a recorded phase angle and axis during deterministic Same-Build Replay.</summary>
    public void ApplyReplayAngle(string axis, float angleDegrees)
    {
        EnsureInitialized();
        currentAxis = NormalizeAxisName(axis);
        rotationAxis = StringToAxis(currentAxis);
        hasConfiguredAxis = true;
        baseOrientation = initialRotation * TiltQuaternionFromAxis(currentAxis);
        spinAngle = angleDegrees;
        isRotating = false;
        drum.transform.rotation = baseOrientation * Quaternion.AngleAxis(spinAngle, Vector3.up);
    }

    /// <summary>Map local +Y polar axis onto world +Y (Yaw), +X (Pitch), or +Z (Roll).</summary>
    public static Quaternion TiltQuaternionFromAxis(string axisName)
    {
        switch (NormalizeAxisName(axisName))
        {
            case "Pitch":
                // -90 deg around Z maps local +Y (0,1,0) onto world +X (1,0,0) in Unity's left-handed frame.
                return Quaternion.Euler(0f, 0f, -90f);
            case "Roll":
                // +90 deg around X maps local +Y (0,1,0) onto world +Z (0,0,1) in Unity's left-handed frame.
                return Quaternion.Euler(90f, 0f, 0f);
            case "Yaw":
            default:
                return Quaternion.identity;
        }
    }

    /// <summary>Normalize axis names case-insensitively with a safe fallback to Yaw.</summary>
    public static string NormalizeAxisName(string axisName)
    {
        if (string.Equals(axisName, "Pitch", StringComparison.OrdinalIgnoreCase)) return "Pitch";
        if (string.Equals(axisName, "Roll", StringComparison.OrdinalIgnoreCase)) return "Roll";
        if (!string.IsNullOrWhiteSpace(axisName) && !string.Equals(axisName, "Yaw", StringComparison.OrdinalIgnoreCase))
            Debug.LogWarning($"Unknown rotation axis '{axisName}', defaulting to Yaw.");
        return "Yaw";
    }

    /// <summary>Convert axis name to its unit world vector.</summary>
    public static Vector3 StringToAxis(string axisName)
    {
        switch (NormalizeAxisName(axisName))
        {
            case "Pitch": return Vector3.right;
            case "Roll": return Vector3.forward;
            default: return Vector3.up;
        }
    }

    /// <summary>Reset spin phase to zero on the currently configured axis.</summary>
    public void ResetRotation()
    {
        EnsureInitialized();
        spinAngle = 0f;
        baseOrientation = initialRotation * TiltQuaternionFromAxis(currentAxis);
        drum.transform.rotation = baseOrientation;
    }

    /// <summary>Returns whether operator keyboard hotkeys are permitted in the current frame.</summary>
    public bool CanAcceptManualControl()
    {
        if (!allowManualControl || ReplayExecutionContext.Active || ExperimentInput.IsEditingText)
            return false;
        var controller = MainController.Instance;
        if (controller == null)
            return true;
        string vrId = controller.SelectedVRIndex > 0 ? "VR" + controller.SelectedVRIndex : null;
        return controller.ManualControlsEnabledForRig(vrId);
    }

    private void Update()
    {
        if (isRotating && !isPaused && !ReplayExecutionContext.Active)
        {
            float signedSpeed = rotateClockwise ? rotationSpeed : -rotationSpeed;
            float delta = signedSpeed * Time.deltaTime;
            spinAngle += delta;
            drum.transform.rotation = baseOrientation * Quaternion.AngleAxis(spinAngle, Vector3.up);
            totalRotation += Mathf.Abs(delta);
            lastRotationAmount = delta;
        }

        if (!CanAcceptManualControl()) return;

        if (ExperimentInput.Pressed("Reset"))
            ResetRotation();

        if (ExperimentInput.Pressed("Pause") || ExperimentInput.Pressed("DrumPause"))
            isPaused = !isPaused;

        if (ExperimentInput.Pressed("Debug"))
            Debug.Log($"Optomotor drum: axis={currentAxis}, vel={SignedAngularVelocityDegPerSec:F2} deg/s, angle={CurrentAngleDegrees:F2} deg, total={totalRotation:F1} deg");
    }

    /// <summary>Convenience helper for manual yaw rotation testing.</summary>
    public void TestRotation(float testSpeed)
    {
        SetRotationParameters(testSpeed, true, "Yaw", resetPhase: true);
    }
}
