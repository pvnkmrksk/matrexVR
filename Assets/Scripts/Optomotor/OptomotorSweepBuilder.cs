using System;
using System.Collections.Generic;
using Newtonsoft.Json;

/// <summary>
/// Deterministic parametric sweep generator for optomotor psychophysics.
/// Produces counterbalanced CW/CCW stimulus schedules with optional static inter-trial baselines
/// across spatial frequency, temporal frequency, angular speed, Michelson contrast, waveforms, and 3D axes.
/// </summary>
public static class OptomotorSweepBuilder
{
    /// <summary>Compute geometric (logarithmic) sweep values between min and max inclusive.</summary>
    public static float[] LogSweep(float minValue, float maxValue, int count)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "Sweep count must be at least 1.");
        if (minValue <= 0f || maxValue <= 0f || float.IsNaN(minValue) || float.IsNaN(maxValue))
            throw new ArgumentOutOfRangeException(nameof(minValue), "Logarithmic sweeps require positive finite bounds.");
        if (count == 1) return new[] { minValue };
        var values = new float[count];
        double ratio = maxValue / (double)minValue;
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)(count - 1);
            values[i] = (float)Math.Round(minValue * Math.Pow(ratio, t), 6);
        }
        return values;
    }

    /// <summary>Compute linearly spaced sweep values between min and max inclusive.</summary>
    public static float[] LinearSweep(float minValue, float maxValue, int count)
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), "Sweep count must be at least 1.");
        if (float.IsNaN(minValue) || float.IsNaN(maxValue) || float.IsInfinity(minValue) || float.IsInfinity(maxValue))
            throw new ArgumentOutOfRangeException(nameof(minValue), "Linear sweeps require finite bounds.");
        if (count == 1) return new[] { minValue };
        var values = new float[count];
        for (int i = 0; i < count; i++)
        {
            double t = i / (double)(count - 1);
            values[i] = (float)Math.Round(minValue + (maxValue - minValue) * t, 6);
        }
        return values;
    }

    /// <summary>Compute angular speed (deg/s) required to achieve a target temporal frequency (Hz) at a given spatial frequency (cpr).</summary>
    public static float SpeedForTemporalFrequency(float temporalFrequencyHz, float spatialFrequencyCpr)
    {
        if (spatialFrequencyCpr <= 0f)
            throw new ArgumentOutOfRangeException(nameof(spatialFrequencyCpr), "Spatial frequency must be positive.");
        return (float)Math.Round(temporalFrequencyHz * 360.0 / spatialFrequencyCpr, 6);
    }

    /// <summary>Build a spatial-frequency tuning sweep (varying cycles/rev at fixed speed or fixed temporal frequency).</summary>
    public static OptomotorConfig BuildSpatialFrequencySweep(
        IReadOnlyList<float> frequenciesCpr,
        float speedDegPerSec = 60f,
        float? constantTemporalFrequencyHz = null,
        float stimulusDuration = 6f,
        float pauseDuration = 4f,
        float contrast = 1f,
        string waveform = "Sine",
        string axis = "Yaw",
        bool counterbalanceDirections = true,
        bool closedLoopOrientation = false,
        string color1 = "#000000",
        string color2 = "#FFFFFF",
        string title = "Optomotor · spatial frequency sweep",
        string comments = null)
    {
        if (frequenciesCpr == null || frequenciesCpr.Count == 0)
            throw new ArgumentException("At least one spatial frequency is required.", nameof(frequenciesCpr));

        var stimuli = new List<OptomotorStimulus>();
        bool[] directions = counterbalanceDirections ? new[] { true, false } : new[] { true };

        foreach (float freq in frequenciesCpr)
        {
            if (freq <= 0f) throw new ArgumentOutOfRangeException(nameof(frequenciesCpr), "Spatial frequency must be positive.");
            float speed = constantTemporalFrequencyHz.HasValue
                ? SpeedForTemporalFrequency(constantTemporalFrequencyHz.Value, freq)
                : speedDegPerSec;

            foreach (bool cw in directions)
            {
                stimuli.Add(CreateStep(stimulusDuration, speed, cw, axis, waveform, freq, contrast, 0.5f, color1, color2, closedLoopOrientation));
                if (pauseDuration > 0f)
                    stimuli.Add(CreateStep(pauseDuration, 0f, cw, axis, waveform, freq, contrast, 0.5f, color1, color2, closedLoopOrientation));
            }
        }

        return WrapConfig(title, comments, stimuli);
    }

    /// <summary>Build a temporal-frequency tuning sweep at fixed spatial frequency (varying angular speed = f_t * 360 / f_cpr).</summary>
    public static OptomotorConfig BuildTemporalFrequencySweep(
        IReadOnlyList<float> temporalFrequenciesHz,
        float spatialFrequencyCpr = 16f,
        float stimulusDuration = 6f,
        float pauseDuration = 4f,
        float contrast = 1f,
        string waveform = "Sine",
        string axis = "Yaw",
        bool counterbalanceDirections = true,
        bool closedLoopOrientation = false,
        string color1 = "#000000",
        string color2 = "#FFFFFF",
        string title = "Optomotor · temporal frequency sweep",
        string comments = null)
    {
        if (temporalFrequenciesHz == null || temporalFrequenciesHz.Count == 0)
            throw new ArgumentException("At least one temporal frequency is required.", nameof(temporalFrequenciesHz));
        if (spatialFrequencyCpr <= 0f)
            throw new ArgumentOutOfRangeException(nameof(spatialFrequencyCpr), "Spatial frequency must be positive.");

        var stimuli = new List<OptomotorStimulus>();
        bool[] directions = counterbalanceDirections ? new[] { true, false } : new[] { true };

        foreach (float tf in temporalFrequenciesHz)
        {
            if (tf < 0f) throw new ArgumentOutOfRangeException(nameof(temporalFrequenciesHz), "Temporal frequency must be nonnegative.");
            float speed = SpeedForTemporalFrequency(tf, spatialFrequencyCpr);
            foreach (bool cw in directions)
            {
                stimuli.Add(CreateStep(stimulusDuration, speed, cw, axis, waveform, spatialFrequencyCpr, contrast, 0.5f, color1, color2, closedLoopOrientation));
                if (pauseDuration > 0f)
                    stimuli.Add(CreateStep(pauseDuration, 0f, cw, axis, waveform, spatialFrequencyCpr, contrast, 0.5f, color1, color2, closedLoopOrientation));
            }
        }

        return WrapConfig(title, comments, stimuli);
    }

    /// <summary>Build a Michelson contrast-sensitivity sweep across linear contrast levels in [0, 1].</summary>
    public static OptomotorConfig BuildContrastSensitivitySweep(
        IReadOnlyList<float> contrasts,
        float spatialFrequencyCpr = 12f,
        float speedDegPerSec = 120f,
        float stimulusDuration = 6f,
        float pauseDuration = 4f,
        string waveform = "Sine",
        string axis = "Yaw",
        bool counterbalanceDirections = true,
        bool closedLoopOrientation = false,
        string color1 = "#000000",
        string color2 = "#FFFFFF",
        string title = "Optomotor · contrast sensitivity sweep",
        string comments = null)
    {
        if (contrasts == null || contrasts.Count == 0)
            throw new ArgumentException("At least one contrast value is required.", nameof(contrasts));

        var stimuli = new List<OptomotorStimulus>();
        bool[] directions = counterbalanceDirections ? new[] { true, false } : new[] { true };

        foreach (float c in contrasts)
        {
            if (c < 0f || c > 1f) throw new ArgumentOutOfRangeException(nameof(contrasts), "Contrast must be in [0, 1].");
            foreach (bool cw in directions)
            {
                stimuli.Add(CreateStep(stimulusDuration, speedDegPerSec, cw, axis, waveform, spatialFrequencyCpr, c, 0.5f, color1, color2, closedLoopOrientation));
                if (pauseDuration > 0f)
                    stimuli.Add(CreateStep(pauseDuration, 0f, cw, axis, waveform, spatialFrequencyCpr, c, 0.5f, color1, color2, closedLoopOrientation));
            }
        }

        return WrapConfig(title, comments, stimuli);
    }

    /// <summary>Serialize a generated OptomotorConfig to formatted JSON.</summary>
    public static string ToJson(OptomotorConfig config) =>
        JsonConvert.SerializeObject(config, Formatting.Indented) + "\n";

    private static OptomotorStimulus CreateStep(
        float duration,
        float speed,
        bool clockwise,
        string axis,
        string waveform,
        float frequency,
        float contrast,
        float dutyCycle,
        string color1,
        string color2,
        bool closedLoopOrientation)
    {
        return new OptomotorStimulus
        {
            duration = duration,
            speed = speed,
            clockwise = clockwise,
            rotationAxis = DrumRotator.NormalizeAxisName(axis),
            waveform = SinusoidalGrating.NormalizeWaveform(waveform),
            frequency = frequency,
            contrast = contrast,
            contrastCurve = "linear",
            dutyCycle = dutyCycle,
            resetPhase = false,
            color1 = color1,
            color2 = color2,
            closedLoopOrientation = closedLoopOrientation,
            closedLoopPosition = false
        };
    }

    private static OptomotorConfig WrapConfig(string title, string comments, List<OptomotorStimulus> stimuli)
    {
        return new OptomotorConfig
        {
            title = title,
            comments = comments,
            loop = false,
            resetPositionOnStart = true,
            resetRotationOnStart = true,
            randomInitialRotation = false,
            stimuli = stimuli
        };
    }
}
