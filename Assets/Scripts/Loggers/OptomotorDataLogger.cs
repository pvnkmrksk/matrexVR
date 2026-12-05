using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-frame CSV logger for Optomotor experiments.
/// Records stimulus index, waveform, spatial frequency (cpr &amp; cpd), spatial wavelength (deg),
/// temporal frequency (Hz), Michelson contrast, duty cycle, instantaneous drum velocity and phase angle,
/// rotation axis/direction, closed-loop flags, and closed-loop retinal slip velocity.
/// </summary>
public class OptomotorDataLogger : DataLogger
{
    private OptomotorSceneController controller;

    protected override void Start()
    {
        includeZmqData = false;

        AddColumns(
            "StimulusIndex",
            "Waveform",
            "Frequency",
            "SpatialWavelengthDeg",
            "SpatialFrequencyCpd",
            "TemporalFrequencyHz",
            "Contrast",
            "ContrastCurve",
            "DutyCycle",
            "Speed",
            "DrumVelocityDegPerSec",
            "DrumAngleDeg",
            "RotationAxis",
            "ClockwiseRotation",
            "ClosedLoopOrientation",
            "ClosedLoopPosition",
            "RetinalSlipDegPerSec"
        );

        base.Start();

        controller = FindObjectOfType<OptomotorSceneController>();
        if (controller == null)
            Debug.LogError("OptomotorSceneController not found in scene");
    }

    protected override void CollectAdditionalData()
    {
        if (controller == null) return;
        Dictionary<string, object> stimulusData = controller.GetLoggingData();
        if (stimulusData != null && stimulusData.Count > 0)
            SetData(stimulusData);
    }
}
