#if UNITY_EDITOR
using System;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Render the two archived moth stimuli in the same orthographic view.</summary>
public static class WingMotionCapture
{
    private sealed class Moth
    {
        private readonly Mesh mesh = WingMotionArchiveMesh.CreateBatch(1);
        private readonly WingMotionArchiveMesh.PoseVertex[] poses = new WingMotionArchiveMesh.PoseVertex[WingMotionArchiveMesh.VerticesPerAgent];
        private readonly Material material;
        private readonly float phase;

        public Moth(Shader shader, JObject visual, Color color, float phase, int width, int height)
        {
            this.phase = phase;
            var renderer = new GameObject("Wingbeat demonstration moth").AddComponent<MeshRenderer>();
            renderer.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            material = new Material(shader);
            renderer.sharedMaterial = material;
            material.SetColor("_Color", color);
            material.SetFloat("_BodyLength", visual.Value<float>("bodyLengthMetres"));
            material.SetFloat("_BodyDiameter", visual.Value<float>("bodyDiameterMetres"));
            material.SetFloat("_WingSpan", visual.Value<float>("wingSpanMetres"));
            material.SetFloat("_FlapFrequency", visual.Value<float>("flapFrequencyHz"));
            material.SetFloat("_WingOpacity", visual.Value<float>("wingOpacity"));
            material.SetFloat("_Subpixel", visual.Value<bool>("subpixelVisibility") ? 1 : 0);
            material.SetFloat("_Angular", 0);
            material.SetFloat("_FlickerFrequency", visual.Value<float>("flickerFrequencyHz"));
            material.SetFloat("_ManualAnimation", 1);
            material.SetVector("_PanelPixels", new Vector4(width, height, 0, 0));
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 2);
        }

        public void Update(Vector3 center, float sourceSeconds)
        {
            var pose = new WingMotionArchiveMesh.PoseVertex {
                center = center,
                rotation = new Vector4(0, 0, 0, 1),
                phase = new Vector2(phase, 1)
            };
            for (int i = 0; i < poses.Length; i++) poses[i] = pose;
            mesh.SetVertexBufferData(poses, 0, 0, poses.Length, 0, MeshUpdateFlags.DontRecalculateBounds);
            material.SetFloat("_AnimationTime", sourceSeconds);
        }
    }

    private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out Color color)
        ? color : throw new InvalidDataException($"Invalid demonstration color {hex}.");

    public static void Run()
    {
        try
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY")))
                throw new InvalidOperationException("Use a marked disposable capture project.");
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-wing-motion-job");
            if (index < 0 || index + 1 == args.Length) throw new ArgumentException("Supply -wing-motion-job.");
            Capture(JObject.Parse(File.ReadAllText(args[index + 1])));
            EditorApplication.Exit(0);
        }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            EditorApplication.Exit(1);
        }
    }

    private static void Capture(JObject job)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var shader = Resources.Load<Shader>("WingMotionAudit/BatchedMoth");
        if (shader == null || !shader.isSupported) throw new InvalidOperationException("Acquisition moth shader is unavailable.");
        int width = job.Value<int>("width"), height = job.Value<int>("height"), fps = job.Value<int>("fps");
        float seconds = job.Value<float>("seconds"), slowdown = job.Value<float>("wingSlowdown");
        float frequency = job["flapping"].Value<float>("flapFrequencyHz");
        float phase = job.Value<float>("initialPhaseCycles");
        float actualTranslation = job.Value<float>("meanSpeedMetresPerSecond");
        float displayTranslation = actualTranslation / job.Value<float>("translationSlowdown");
        string directory = job.Value<string>("renderDirectory");
        Directory.CreateDirectory(directory);

        var camera = new GameObject("Orthographic demonstration camera").AddComponent<Camera>();
        camera.enabled = false;
        camera.orthographic = true;
        camera.orthographicSize = .041f;
        camera.aspect = (float)width / height;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Hex(job.Value<string>("background"));
        var eye = new Vector3(.66f, .73f, .70f).normalized;
        camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(-eye, Vector3.up));
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        camera.targetTexture = target;
        var rgb = new Texture2D(width, height, TextureFormat.RGB24, false);

        var flapping = new Moth(shader, (JObject)job["flapping"], Hex(job.Value<string>("flappingColor")), phase, width, height);
        var still = new Moth(shader, (JObject)job["static"], Hex(job.Value<string>("staticColor")), phase, width, height);
        float halfDistance = 2 * camera.orthographicSize * camera.aspect * .239f;
        var center = camera.transform.up * .002f;
        Vector3 left = center - camera.transform.right * halfDistance;
        Vector3 right = center + camera.transform.right * halfDistance;

        void WriteFrame(string file, float clock, float travel)
        {
            flapping.Update(left + Vector3.forward * travel, clock);
            still.Update(right + Vector3.forward * travel, clock);
            camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            rgb.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(directory, file), rgb.EncodeToPNG());
        }

        int frames = Mathf.RoundToInt(seconds * fps);
        for (int i = 0; i < frames; i++)
        {
            float playbackTime = i / (float)fps;
            WriteFrame($"frame-{i:D05}.png", playbackTime / slowdown, (playbackTime - seconds / 2) * displayTranslation);
        }
        // Hold both bodies still for this diagnostic. Only the frequency-dependent shader deformation can change.
        float[] probePhases = { .25f, .50f, .75f };
        for (int i = 0; i < probePhases.Length; i++)
            WriteFrame($"phase-{i}.png", (probePhases[i] - phase) / frequency, 0);

        var receipt = JObject.FromObject(new {
            frames, fps, width, height, wingSlowdown = slowdown, initialPhaseCycles = phase, probePhases,
            projectedEyeDirection = new[] { eye.x, eye.y, eye.z }, bodyLengthMetres = job["flapping"].Value<float>("bodyLengthMetres"),
            displayTranslationMetresPerSecond = displayTranslation, colorSpace = QualitySettings.activeColorSpace.ToString(),
            shader = shader.name, unityVersion = Application.unityVersion
        });
        File.WriteAllText(Path.Combine(directory, "render-receipt.json"), receipt.ToString() + "\n");
        Debug.Log($"BOGONG_WING_MOTION completed {frames} frames and {probePhases.Length} fixed-center phase probes.");
    }
}
#endif
