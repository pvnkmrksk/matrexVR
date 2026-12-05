#!/usr/bin/env python3
"""Offline .NET regression checks for optomotor psychophysics, 3D axes, sweeps, and night-sky/stimulus math.

Compiles production C# sources (`DrumRotator.cs`, `SinusoidalGrating.cs`, `OptomotorSweepBuilder.cs`,
`NightSkyConfig.cs`, and `OptomotorConfig`/`OptomotorStimulus` from `OptomotorSceneController.cs`)
against lightweight Unity math stubs and the pinned Newtonsoft.Json DLL.
No Unity player, GPU shader runtime, or physical apparatus is started.
"""
import argparse
import os
from pathlib import Path
import re
import subprocess
import tempfile
from xml.sax.saxutils import escape


STUBS = r'''
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class TooltipAttribute : Attribute
    {
        public TooltipAttribute(string text) {}
    }
    public class HeaderAttribute : Attribute
    {
        public HeaderAttribute(string text) {}
    }
    public class RangeAttribute : Attribute
    {
        public RangeAttribute(float min, float max) {}
    }
    public class SerializeField : Attribute {}

    public static class Mathf
    {
        public const float PI = (float)Math.PI;
        public const float Deg2Rad = (float)(Math.PI / 180.0);
        public const float Rad2Deg = (float)(180.0 / Math.PI);

        public static float Abs(float v) => Math.Abs(v);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Sin(float v) => (float)Math.Sin(v);
        public static float Cos(float v) => (float)Math.Cos(v);
        public static float Sqrt(float v) => (float)Math.Sqrt(v);
        public static float Floor(float v) => (float)Math.Floor(v);
        public static float Round(float v) => (float)Math.Round(v);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float Repeat(float t, float length) => Clamp(t - Floor(t / length) * length, 0f, length);
        public static bool Approximately(float a, float b) => Math.Abs(b - a) < Math.Max(1e-6f * Math.Max(Math.Abs(a), Math.Abs(b)), 1e-7f);
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static float Distance(Vector2 a, Vector2 b)
        {
            float dx = a.x - b.x, dy = a.y - b.y;
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 operator -(Vector3 v) => new Vector3(-v.x, -v.y, -v.z);
        public static Vector3 operator *(Vector3 v, float s) => new Vector3(v.x * s, v.y * s, v.z * s);
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(
            a.y * b.z - a.z * b.y,
            a.z * b.x - a.x * b.z,
            a.x * b.y - a.y * b.x);
    }

    public struct Quaternion
    {
        public float x, y, z, w;
        public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);

        public static Quaternion AngleAxis(float angleDeg, Vector3 axis)
        {
            float len = Mathf.Sqrt(axis.x * axis.x + axis.y * axis.y + axis.z * axis.z);
            if (len < 1e-8f) return identity;
            float half = angleDeg * Mathf.Deg2Rad * 0.5f;
            float s = Mathf.Sin(half) / len;
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(half));
        }

        // Matches Unity's Z -> X -> Y intrinsic / Y * X * Z extrinsic left-handed Euler convention.
        public static Quaternion Euler(float x, float y, float z)
        {
            Quaternion qx = AngleAxis(x, Vector3.right);
            Quaternion qy = AngleAxis(y, Vector3.up);
            Quaternion qz = AngleAxis(z, Vector3.forward);
            return qy * (qx * qz);
        }

        public static Quaternion operator *(Quaternion lhs, Quaternion rhs) => new Quaternion(
            lhs.w * rhs.x + lhs.x * rhs.w + lhs.y * rhs.z - lhs.z * rhs.y,
            lhs.w * rhs.y + lhs.y * rhs.w + lhs.z * rhs.x - lhs.x * rhs.z,
            lhs.w * rhs.z + lhs.z * rhs.w + lhs.x * rhs.y - lhs.y * rhs.x,
            lhs.w * rhs.w - lhs.x * rhs.x - lhs.y * rhs.y - lhs.z * rhs.z);

        public static Vector3 operator *(Quaternion rotation, Vector3 point)
        {
            float x2 = rotation.x * 2f, y2 = rotation.y * 2f, z2 = rotation.z * 2f;
            float xx = rotation.x * x2, yy = rotation.y * y2, zz = rotation.z * z2;
            float xy = rotation.x * y2, xz = rotation.x * z2, yz = rotation.y * z2;
            float wx = rotation.w * x2, wy = rotation.w * y2, wz = rotation.w * z2;
            return new Vector3(
                (1f - (yy + zz)) * point.x + (xy - wz) * point.y + (xz + wy) * point.z,
                (xy + wz) * point.x + (1f - (xx + zz)) * point.y + (yz - wx) * point.z,
                (xz - wy) * point.x + (yz + wx) * point.y + (1f - (xx + yy)) * point.z);
        }
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color black => new Color(0f, 0f, 0f, 1f);
        public static Color white => new Color(1f, 1f, 1f, 1f);
        public static Color Lerp(Color a, Color b, float t)
        {
            t = Mathf.Clamp01(t);
            return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t);
        }
    }

    public enum TextureFormat { RGBA32 }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum FilterMode { Bilinear }

    public class Object
    {
        public string name;
        public static void Destroy(Object obj) {}
    }

    public class Shader : Object
    {
        public bool isSupported => false;
        public static Shader Find(string name) => new Shader { name = name };
    }

    public static class Resources
    {
        public static T Load<T>(string path) where T : Object => null;
    }

    public class Texture2D : Object
    {
        public int width, height;
        public TextureWrapMode wrapModeU, wrapModeV;
        public FilterMode filterMode;
        public Texture2D(int w, int h, TextureFormat fmt, bool mipChain) { width = w; height = h; }
        public void SetPixels(Color[] pixels) {}
        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) {}
    }

    public class Material : Object
    {
        public Texture2D mainTexture;
        public Material(Shader s) {}
        public void SetColor(string name, Color c) {}
        public void SetFloat(string name, float v) {}
    }

    public class Mesh : Object
    {
        public Vector3[] vertices;
        public Vector3[] normals;
        public Vector2[] uv;
        public int[] triangles;
        public void RecalculateBounds() {}
    }

    namespace Rendering
    {
        public enum ShadowCastingMode { Off, On }
    }

    public class Component : Object
    {
        public GameObject gameObject;
        public Transform transform => gameObject.transform;
        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
    }

    public class Transform : Component
    {
        public Quaternion rotation = Quaternion.identity;
    }

    public class MonoBehaviour : Component {}
    public class MeshFilter : Component { public Mesh sharedMesh; }
    public class Renderer : Component
    {
        public Material sharedMaterial;
        public Rendering.ShadowCastingMode shadowCastingMode;
        public bool receiveShadows;
    }
    public class MeshRenderer : Renderer {}

    public class GameObject : Object
    {
        private readonly List<Component> components = new List<Component>();
        public Transform transform { get; }
        public GameObject(string name = "GO")
        {
            this.name = name;
            transform = new Transform { gameObject = this };
            components.Add(transform);
        }
        public T AddComponent<T>() where T : Component, new()
        {
            var c = new T { gameObject = this };
            components.Add(c);
            return c;
        }
        public T GetComponent<T>() where T : Component
        {
            foreach (var c in components)
                if (c is T match) return match;
            return null;
        }
    }

    public static class Time
    {
        public static float deltaTime = 0.01f;
    }

    public static class Debug
    {
        public static void Log(string msg) {}
        public static void LogWarning(string msg) {}
        public static void LogError(string msg) {}
    }
}

public static class ExperimentInput
{
    public static bool IsEditingText = false;
    public static bool Pressed(string name) => false;
}

public class MainController
{
    public static MainController Instance;
    public int SelectedVRIndex = 1;
    public bool ManualEnabled = true;
    public bool ManualControlsEnabledForRig(string vrId) => ManualEnabled;
}

public static class ReplayExecutionContext
{
    public static bool Active = false;
}

[Serializable]
public class Vector3Config
{
    public float x, y, z;
}

[Serializable]
public class SceneObject
{
    public string name;
}
'''


PROGRAM = r'''
using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

static class OptomotorSweepRegression
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition)
            throw new InvalidOperationException("FAIL: " + message);
    }

    private static bool Near(float a, float b, float tol = 1e-4f) => Math.Abs(a - b) <= tol;

    public static void Main(string[] args)
    {
        string repo = args[0];

        // 1. Psychophysical quantification formulas on OptomotorStimulus.
        var stim = new OptomotorStimulus
        {
            frequency = 18f,
            speed = 90f,
            clockwise = false,
            contrast = 0.5f,
            waveform = "Sine",
            rotationAxis = "Yaw"
        };
        Check(Near(stim.SpatialWavelengthDeg, 20f), "360 / 18 cpr = 20 deg wavelength");
        Check(Near(stim.SpatialFrequencyCpd, 0.05f), "18 / 360 = 0.05 cpd");
        Check(Near(stim.TemporalFrequencyHz, 4.5f), "90 deg/s * 18 cpr / 360 = 4.5 Hz");
        Check(Near(stim.SignedVelocityDegPerSec, -90f), "CCW signed velocity is -90 deg/s");

        // 2. Linear Michelson contrast vs legacy curve + all 5 waveforms.
        float maxLin = -1f, minLin = 2f;
        for (int i = 0; i < 1000; i++)
        {
            float v = SinusoidalGrating.EvaluateGratingSample(i / 1000f, 0.5f, 4f, 0.5f, 0.5f, "Sine", "linear");
            if (v > maxLin) maxLin = v;
            if (v < minLin) minLin = v;
        }
        float michelsonHalf = (maxLin - minLin) / (maxLin + minLin);
        Check(Near(michelsonHalf, 0.5f, 1e-3f), $"Linear Sine at contrast=0.5 achieves exact Michelson contrast 0.5 (got {michelsonHalf})");
        Check(Near(SinusoidalGrating.EvaluateGratingSample(0.13f, 0.5f, 8f, 0f, 0.5f, "Sine", "linear"), 0.5f),
            "Zero contrast produces uniform 0.5 mean luminance");

        // Legacy contrast=1.0 clips to hard binary 0/1 square wave, whereas linear Sine at u=1/32 is smooth.
        float uSample = 1f / 32f; // sin(2*pi * 4 * 1/32) = sin(pi/4) = 0.7071068 -> 0.5 + 0.35355 = 0.85355
        float linFull = SinusoidalGrating.EvaluateGratingSample(uSample, 0.5f, 4f, 1f, 0.5f, "Sine", "linear");
        float legFull = SinusoidalGrating.EvaluateGratingSample(uSample, 0.5f, 4f, 1f, 0.5f, "Sine", "legacy");
        Check(Near(linFull, 0.5f + 0.5f * Mathf.Sin(Mathf.PI * 0.25f), 1e-4f), "Linear Sine at contrast=1 stays genuinely sinusoidal");
        Check(Near(legFull, 1f, 1e-4f), "Legacy curve at contrast=1 preserves historical binary clipping");

        // Duty cycle on Square waveform: duty=0.25 -> 25% high (1.0), 75% low (0.0) at contrast=1.
        int highCount = 0;
        for (int i = 0; i < 1000; i++)
            if (SinusoidalGrating.EvaluateGratingSample((i + 0.5f) / 1000f, 0.5f, 5f, 1f, 0.25f, "Square", "linear") > 0.5f)
                highCount++;
        Check(Math.Abs(highCount - 250) <= 2, $"Square waveform honours dutyCycle=0.25 ({highCount}/1000)");

        // Sawtooth, Checkerboard, and RandomDots produce bounded [0, 1] non-degenerate patterns.
        foreach (string wf in new[] { "Sawtooth", "Checkerboard", "RandomDots" })
        {
            float lo = 2f, hi = -1f;
            for (int y = 0; y < 16; y++)
                for (int x = 0; x < 64; x++)
                {
                    float s = SinusoidalGrating.EvaluateGratingSample((x + 0.5f) / 64f, (y + 0.5f) / 16f, 8f, 1f, 0.5f, wf, "linear");
                    Check(s >= -1e-5f && s <= 1f + 1e-5f, $"{wf} sample in [0, 1]");
                    if (s < lo) lo = s;
                    if (s > hi) hi = s;
                }
            Check(hi - lo > 0.8f, $"{wf} spans full contrast range (range={hi - lo})");
        }

        // 3. Closed inward-facing 360x180 sphere mesh geometry.
        Mesh sphere = SinusoidalGrating.CreateInwardSphereMesh(5f, 32, 16);
        Check(sphere.vertices.Length == 33 * 17, "Closed sphere vertex count");
        float minY = sphere.vertices.Min(v => v.y), maxY = sphere.vertices.Max(v => v.y);
        Check(Near(minY, -5f, 1e-4f) && Near(maxY, 5f, 1e-4f), "Closed sphere covers both -90 deg south and +90 deg north poles");
        // Verify inward winding: for a mid-band triangle (a, b, c), Cross(b - a, c - a) in Unity's left-handed frame
        // points inward (negative dot with outward vertex position) so interior cameras see front faces!
        for (int t = 0; t < sphere.triangles.Length; t += 3)
        {
            Vector3 a = sphere.vertices[sphere.triangles[t]];
            Vector3 b = sphere.vertices[sphere.triangles[t + 1]];
            Vector3 c = sphere.vertices[sphere.triangles[t + 2]];
            Vector3 cross = Vector3.Cross(b - a, c - a);
            Vector3 centroid = (a + b + c) * (1f / 3f);
            float crossMag = Mathf.Sqrt(Vector3.Dot(cross, cross));
            if (crossMag > 1e-4f)
                Check(Vector3.Dot(cross, centroid) < 0f, "Sphere triangles wind clockwise when viewed from origin (inward-facing)");
        }

        // 4. DrumRotator 3D axis algebra & phase continuity across speed=0 pauses.
        Vector3 yawPole = DrumRotator.TiltQuaternionFromAxis("Yaw") * Vector3.up;
        Vector3 pitchPole = DrumRotator.TiltQuaternionFromAxis("Pitch") * Vector3.up;
        Vector3 rollPole = DrumRotator.TiltQuaternionFromAxis("Roll") * Vector3.up;
        Check(Near(yawPole.x, 0f) && Near(yawPole.y, 1f) && Near(yawPole.z, 0f), "Yaw maps polar +Y -> world +Y");
        Check(Near(pitchPole.x, 1f) && Near(pitchPole.y, 0f) && Near(pitchPole.z, 0f), "Pitch maps polar +Y -> world +X");
        Check(Near(rollPole.x, 0f) && Near(rollPole.y, 0f) && Near(rollPole.z, 1f), "Roll maps polar +Y -> world +Z");

        var go = new GameObject("Drum");
        var rotator = go.AddComponent<DrumRotator>();
        rotator.ApplyReplayAngle("Yaw", 137.5f);
        Check(Near(rotator.CurrentAngleDegrees, 137.5f), "Replay angle restored");
        rotator.SetRotationParameters(0f, true, "Yaw", resetPhase: false);
        Check(Near(rotator.CurrentAngleDegrees, 137.5f) && Near(rotator.SignedAngularVelocityDegPerSec, 0f),
            "Static speed=0 pause on same axis preserves accumulated grating phase");
        rotator.SetRotationParameters(60f, false, "Yaw", resetPhase: false);
        Check(Near(rotator.CurrentAngleDegrees, 137.5f) && Near(rotator.SignedAngularVelocityDegPerSec, -60f),
            "Next moving trial on same axis resumes without phase jump when resetPhase=false");
        rotator.SetRotationParameters(60f, true, "Yaw", resetPhase: true);
        Check(Near(rotator.CurrentAngleDegrees, 0f), "Explicit resetPhase=true resets grating phase to 0 deg");
        rotator.ApplyReplayAngle("Yaw", 85f);
        rotator.SetRotationParameters(60f, true, "Pitch", resetPhase: false);
        Check(Near(rotator.CurrentAngleDegrees, 0f) && rotator.CurrentAxisName == "Pitch",
            "Changing 3D rotation axis cleanly resets orientation onto the new axis");

        // Manual control interlocks on DrumRotator (IsEditingText, ReplayExecutionContext, manualControls.enabled).
        Check(rotator.CanAcceptManualControl(), "Manual control enabled by default in standalone scene");
        ExperimentInput.IsEditingText = true;
        Check(!rotator.CanAcceptManualControl(), "Manual control suppressed while editing UI text");
        ExperimentInput.IsEditingText = false;
        MainController.Instance = new MainController { SelectedVRIndex = 1, ManualEnabled = false };
        Check(!rotator.CanAcceptManualControl(), "Manual control suppressed when system_config manualControls.enabled is false");
        MainController.Instance.ManualEnabled = true;
        Check(rotator.CanAcceptManualControl(), "Manual control permitted when manualControls.enabled is true");
        MainController.Instance = null;

        // Realized grating state signature for Same-Build Replay.
        var grating = go.AddComponent<SinusoidalGrating>();
        grating.SetGratingParameters(3f, 0.9f, 0.3f, new Color(1f, 0f, 0f, 1f), Color.white, "Square", "linear");
        string sigA = grating.CaptureRealizedSignature();
        grating.SetGratingParameters(11f, 0.6f, 0.7f, new Color(0f, 0f, 1f, 1f), Color.white, "Sine", "linear");
        string sigB = grating.CaptureRealizedSignature();
        Check(sigA != sigB, "CaptureRealizedSignature distinguishes distinct optomotor stimuli");
        grating.SetGratingParameters(3f, 0.9f, 0.3f, new Color(1f, 0f, 0f, 1f), Color.white, "Square", "linear");
        Check(sigA == grating.CaptureRealizedSignature(), "CaptureRealizedSignature restores identically on backward seek");

        // 5. OptomotorSweepBuilder parametric sweeps and shipped JSON sweep files.
        float[] logFreqs = OptomotorSweepBuilder.LogSweep(1f, 64f, 7);
        Check(logFreqs.Length == 7 && Near(logFreqs[0], 1f) && Near(logFreqs[3], 8f) && Near(logFreqs[6], 64f),
            "LogSweep generates exact geometric octaves [1, 2, 4, 8, 16, 32, 64]");
        var tfSweep = OptomotorSweepBuilder.BuildTemporalFrequencySweep(new[] { 0.5f, 2f, 8f }, spatialFrequencyCpr: 18f, pauseDuration: 2f);
        Check(tfSweep.stimuli.Count == 12, "3 temporal frequencies * 2 directions * (move + pause) = 12 steps");
        Check(Near(tfSweep.stimuli[0].TemporalFrequencyHz, 0.5f) && Near(tfSweep.stimuli[4].TemporalFrequencyHz, 2f) && Near(tfSweep.stimuli[8].TemporalFrequencyHz, 8f),
            "Temporal frequency sweep computes exact speeds for target Hz");
        var csSweep = OptomotorSweepBuilder.BuildContrastSensitivitySweep(new[] { 0.05f, 0.2f, 1.0f }, pauseDuration: 0f);
        Check(csSweep.stimuli.Count == 6 && csSweep.stimuli.All(s => s.contrastCurve == "linear"),
            "Contrast sensitivity sweep defaults to true linear Michelson contrast");

        string optoDir = Path.Combine(repo, "Assets/StreamingAssets/Examples/Optomotor");
        string[] requiredExamples =
        {
            "spatial-frequency-sweep.example.json",
            "temporal-frequency-sweep.example.json",
            "contrast-sensitivity-sweep.example.json",
            "waveforms-and-3d-axes.example.json"
        };
        foreach (string file in requiredExamples)
        {
            string fullPath = Path.Combine(optoDir, file);
            Check(File.Exists(fullPath), "Missing canonical optomotor example: " + file);
            var parsed = JsonConvert.DeserializeObject<OptomotorConfig>(File.ReadAllText(fullPath));
            Check(parsed != null && parsed.stimuli != null && parsed.stimuli.Count >= 8,
                "Canonical sweep deserializes cleanly into OptomotorConfig: " + file);
            Check(parsed.stimuli.All(s => s.duration > 0f && s.frequency > 0f && s.SpatialWavelengthDeg > 0f),
                "All stimuli in canonical sweep have positive duration and spatial wavelength: " + file);
        }

        // 6. NightSkyConfig global offline timezone table & horizonMaskDegrees / skyEulerOffset validation.
        string[] globalZones =
        {
            "UTC", "GMT", "Europe/London", "Europe/Berlin", "Europe/Zurich", "Europe/Paris",
            "Africa/Johannesburg", "Africa/Windhoek", "Africa/Nairobi",
            "America/New_York", "America/Chicago", "America/Denver", "America/Los_Angeles",
            "America/Sao_Paulo", "America/Santiago", "Asia/Jerusalem", "Asia/Dubai",
            "Asia/Kolkata", "Asia/Singapore", "Asia/Shanghai", "Asia/Tokyo",
            "Australia/Sydney", "Australia/Adelaide", "Australia/Perth", "Pacific/Auckland",
            "W. Europe Standard Time", "AUS Eastern Standard Time", "India Standard Time", "UTC"
        };
        foreach (string tz in globalZones)
        {
            TimeZoneInfo resolved = NightSkyConfig.FindTimeZone(tz);
            Check(resolved != null, "Resolved timezone offline: " + tz);
        }
        var sky = new NightSkyConfig
        {
            latitude = -36.45,
            longitude = 148.26,
            timeZoneId = "Australia/Sydney",
            date = "2026-10-15",
            localTime = "22:30:00",
            horizonMaskDegrees = 5f,
            skyEulerOffset = new Vector3Config { x = 180f, y = 0f, z = 0f }
        };
        DateTimeOffset startUtc = sky.ResolveStartUtc(DateTimeOffset.UtcNow);
        Check(startUtc.Year == 2026 && startUtc.Month == 10, "NightSkyConfig resolves southern-hemisphere spring date/time");

        // 7. ChoiceController.CaptureAuthoredTargets: >32 N-object targets retained & enabled:false excluded.
        var manyObjects = new JArray();
        for (int i = 0; i < 45; i++)
        {
            manyObjects.Add(new JObject
            {
                ["type"] = i % 2 == 0 ? "VerticalBar" : "Dot",
                ["enabled"] = i != 10, // index 10 explicitly disabled
                ["position"] = new JObject { ["radius"] = 5.0, ["angle"] = i * 8.0 }
            });
        }
        object[] captured = ChoiceTargetHarness.CaptureAuthoredTargets(new JObject { ["objects"] = manyObjects });
        Check(captured.Length == 44, $"CaptureAuthoredTargets retains all 44 enabled targets (>32) and skips enabled:false (got {captured.Length})");

        Console.WriteLine($"PASS: {checks} optomotor psychophysics, 5-waveform, 3D-axis, closed-sphere, sweep, N-choice, and global night-sky checks.");
    }
}
'''


def extract_tail_from(text: str, marker: str) -> str:
    idx = text.find(marker)
    if idx < 0:
        raise RuntimeError(f"Marker not found: {marker}")
    return text[idx:]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--newtonsoft", type=Path)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[1]
    from _dotnet_test_env import find_dotnet, find_newtonsoft

    dotnet = find_dotnet()
    if not dotnet:
        parser.error("Install a .NET SDK (6 or newer) to run this regression check.")
    dll = args.newtonsoft or find_newtonsoft(repo)
    if dll is None or not dll.is_file():
        parser.error("Open the project in Unity once, or supply --newtonsoft PATH.")

    sdks = subprocess.check_output([dotnet, "--list-sdks"], text=True)
    versions = [int(n) for n in re.findall(r"^(\d+)\.", sdks, re.MULTILINE) if int(n) >= 6]
    if not versions:
        parser.error("A .NET SDK 6 or newer is required.")

    scene_ctrl = (repo / "Assets/Scripts/Optomotor/OptomotorSceneController.cs").read_text(encoding="utf-8")
    opto_models = "using System;\nusing System.Collections.Generic;\nusing Newtonsoft.Json;\nusing UnityEngine;\n" + extract_tail_from(
        scene_ctrl, "/// <summary>Top-level JSON configuration for the Optomotor scene.</summary>"
    )

    choice_ctrl = (repo / "Assets/Scripts/ChoiceController.cs").read_text(encoding="utf-8")
    choice_start = choice_ctrl.index("public static object[] CaptureAuthoredTargets(JObject document)")
    choice_end = choice_ctrl.index("private void ApplyConfig(SceneConfig config)")
    choice_slice = (
        "using System;\nusing System.Collections.Generic;\nusing System.Globalization;\nusing System.IO;\nusing System.Linq;\nusing Newtonsoft.Json.Linq;\n"
        "static class ChoiceTargetHarness {\n    "
        + choice_ctrl[choice_start:choice_end].strip()
        + "\n}\n"
    )

    direct_sources = [
        "Assets/Scripts/Optomotor/DrumRotator.cs",
        "Assets/Scripts/Optomotor/SinusoidalGrating.cs",
        "Assets/Scripts/Optomotor/OptomotorSweepBuilder.cs",
        "Assets/Scripts/NightSky/NightSkyConfig.cs",
    ]

    with tempfile.TemporaryDirectory(prefix="matrex-optomotor-sweeps-") as tmp:
        root = Path(tmp)
        (root / "Stubs.cs").write_text(STUBS, encoding="utf-8")
        (root / "OptomotorModels.cs").write_text(opto_models, encoding="utf-8")
        (root / "ChoiceTargetHarness.cs").write_text(choice_slice, encoding="utf-8")
        (root / "Program.cs").write_text(PROGRAM, encoding="utf-8")
        (root / "NuGet.Config").write_text(
            "<configuration><packageSources><clear /></packageSources></configuration>",
            encoding="utf-8",
        )
        compile_items = [
            f'<Compile Include="{escape(str(root / "Stubs.cs"))}"/>',
            f'<Compile Include="{escape(str(root / "OptomotorModels.cs"))}"/>',
            f'<Compile Include="{escape(str(root / "ChoiceTargetHarness.cs"))}"/>',
            f'<Compile Include="{escape(str(root / "Program.cs"))}"/>',
        ] + [f'<Compile Include="{escape(str(repo / rel))}"/>' for rel in direct_sources]

        project = root / "OptomotorSweepRegression.csproj"
        project.write_text(
            f'<Project Sdk="Microsoft.NET.Sdk">'
            f"<PropertyGroup><OutputType>Exe</OutputType>"
            f"<TargetFramework>net{max(versions)}.0</TargetFramework>"
            f"<EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup>"
            f'<ItemGroup><Reference Include="Newtonsoft.Json"><HintPath>{escape(str(dll.resolve()))}</HintPath></Reference>'
            f'{"".join(compile_items)}</ItemGroup></Project>',
            encoding="utf-8",
        )
        env = dict(
            os.environ,
            DOTNET_CLI_HOME=tmp,
            DOTNET_CLI_TELEMETRY_OPTOUT="1",
            DOTNET_SKIP_FIRST_TIME_EXPERIENCE="1",
            DOTNET_GENERATE_ASPNET_CERTIFICATE="false",
        )
        subprocess.run(
            [dotnet, "restore", str(project), "--configfile", str(root / "NuGet.Config")],
            env=env,
            check=True,
            stdout=subprocess.DEVNULL,
        )
        subprocess.run(
            [dotnet, "run", "--no-restore", "--project", str(project), "-p:UseSharedCompilation=false", "--", str(repo)],
            env=env,
            check=True,
        )


if __name__ == "__main__":
    main()
