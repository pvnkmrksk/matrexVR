#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Render the recorded rig and archived sky using the Bogong shader and Selwyn terrain.</summary>
public static class BogongArchiveCapture
{
    private static readonly IReadOnlyDictionary<char, Quaternion> Faces = new Dictionary<char, Quaternion>
    {
        ['F'] = Quaternion.identity, ['R'] = Quaternion.Euler(0, 90, 0), ['B'] = Quaternion.Euler(0, 180, 0),
        ['L'] = Quaternion.Euler(0, 270, 0), ['U'] = Quaternion.Euler(-90, 0, 0), ['D'] = Quaternion.Euler(90, 0, 0)
    };

    private static string Arg(string key, string fallback = null)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, key);
        return i >= 0 && i < args.Length - 1 ? args[i + 1] : fallback;
    }

    private static Vector3 ReadVector(BinaryReader source) =>
        new Vector3(source.ReadSingle(), source.ReadSingle(), source.ReadSingle());

    private static ViewportSetter FindRig(UnityEngine.SceneManagement.Scene scene, string name)
    {
        return scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<ViewportSetter>(true))
            .SingleOrDefault(rig => rig.name == name || rig.name.StartsWith(name + " ", StringComparison.Ordinal))
            ?? throw new InvalidDataException($"No authored camera rig matches {name} in {scene.name}.");
    }

    private static float VerticalFov(float horizontalFov, float aspect) =>
        2 * Mathf.Atan(Mathf.Tan(horizontalFov * Mathf.Deg2Rad / 2) / aspect) * Mathf.Rad2Deg;

    private static Color ReadColor(JToken values)
    {
        var channels = values.ToObject<float[]>();
        return new Color(channels[0], channels[1], channels[2], channels[3]);
    }

    private static void ApplySceneLighting(Light[] lights, JObject lighting)
    {
        if (lighting == null) return;
        foreach (JObject state in (JArray)lighting["lights"])
        {
            var light = lights.Single(item => item.name == state.Value<string>("name"));
            var rotation = state["rotation"].ToObject<float[]>();
            var localRotation = new Quaternion(rotation[0], rotation[1], rotation[2], rotation[3]);
            if (Quaternion.Angle(light.transform.localRotation, localRotation) > .01f)
                light.transform.localRotation = localRotation;
            light.type = (LightType)state.Value<int>("typeId");
            light.color = ReadColor(state["color"]);
            light.intensity = state.Value<float>("intensity");
            light.enabled = state.Value<bool>("enabled");
            light.gameObject.SetActive(state.Value<bool>("objectActive"));
        }
        var ambient = (JObject)lighting["ambient"];
        RenderSettings.ambientSkyColor = ReadColor(ambient["sky"]);
        RenderSettings.ambientEquatorColor = ReadColor(ambient["equator"]);
        RenderSettings.ambientGroundColor = ReadColor(ambient["ground"]);
        RenderSettings.ambientIntensity = ambient.Value<float>("intensity");
        RenderSettings.ambientMode = (AmbientMode)ambient.Value<int>("mode");
        RenderSettings.fog = ambient.Value<bool>("fog");
    }

    private static Texture2D LoadSky(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        var image = new Texture2D(2, 1, TextureFormat.RGBA32, false, false);
        if (!image.LoadImage(File.ReadAllBytes(path))) throw new IOException("Unable to load archived sky.");
        image.wrapModeU = TextureWrapMode.Repeat;
        image.wrapModeV = TextureWrapMode.Clamp;
        image.filterMode = FilterMode.Bilinear;
        return image;
    }

    public static void Run()
    {
        if (!File.Exists(Path.Combine(Application.dataPath, "../KANNADI_VALIDATION_COPY")))
            throw new InvalidOperationException("Run the archive capture in a marked disposable Unity project.");
        try
        {
            string batch = Arg("-bogong-jobs");
            if (batch != null)
            {
                foreach (JObject job in JArray.Parse(File.ReadAllText(batch)))
                {
                    int panelSize = job.Value<int?>("panelSize") ?? 64;
                    Capture(job.Value<string>("packet"),job.Value<string>("output"),
                        job.Value<int?>("width") ?? panelSize, job.Value<int?>("height") ?? panelSize,
                        job.Value<string>("faces"), job.Value<bool?>("legacyCamera") ?? false,
                        job.Value<int?>("frameLimit"), job["sceneLighting"] as JObject,
                        job.Value<bool?>("legacyLighting") ?? false);
                }
            }
            else
            {
                var data = Arg("-bogong-packet") ?? throw new ArgumentException("Supply -bogong-packet");
                var outDir = Arg("-bogong-output") ?? throw new ArgumentException("Supply -bogong-output");
                int panelSize = int.Parse(Arg("-bogong-panel-size", "64"));
                Capture(data, outDir, int.Parse(Arg("-bogong-width", panelSize.ToString())),
                    int.Parse(Arg("-bogong-height", panelSize.ToString())), Arg("-bogong-faces", "DFRBLU"));
            }
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    private static void Capture(string data, string outDir, int width, int height, string faceOrder,
        bool legacyCamera = false, int? frameLimit = null, JObject sceneLighting = null, bool legacyLighting = false)
    {
        if (width <= 0 || height <= 0 || string.IsNullOrEmpty(faceOrder) || faceOrder.Any(face => !Faces.ContainsKey(face)))
            throw new ArgumentException("Supply a positive resolution and valid rig camera faces.");
        Directory.CreateDirectory(outDir);
        var meta = JObject.Parse(File.ReadAllText(Path.Combine(data, "capture.json")));
        var settings = meta["effective_settings"] as JObject;
        var swarm = settings?["swarm"] as JObject ?? settings;
        var visual = (swarm?["bogongVisual"] as JObject)?.ToObject<BogongVisualConfig>() ?? new BogongVisualConfig();
        float worldUnits = swarm?["worldUnitsPerMetre"]?.Value<float>() ?? 1;
        float? nearMetres = swarm?.Value<float?>("nearClipMetres");
        if (!nearMetres.HasValue && string.Equals(swarm?["bogongVisual"]?.Value<string>("shape"), "Moth", StringComparison.OrdinalIgnoreCase))
            nearMetres = .001f;
        var sceneAsset = $"Assets/Scenes/{meta.Value<string>("scene") ?? "Choice_Selwyn"}.unity";
        var scene = EditorSceneManager.OpenScene(sceneAsset);
        var rig = FindRig(scene, meta.Value<string>("rig"));
        var front = rig.GetComponentsInChildren<Camera>(true).Single(cam => cam.name == "Main Camera F");
        var sceneLights = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Light>(true)).ToArray();
        sceneLighting = legacyLighting ? null : sceneLighting ?? meta["sceneLighting"] as JObject;
        ApplySceneLighting(sceneLights, sceneLighting);
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var current in root.GetComponentsInChildren<Camera>(true))
                current.enabled = false;
        }

        // All observations and assets are imported read-only. Scene overrides stay in memory.
        var skyMat = new Material(Resources.Load<Shader>("NightSky/Panorama"));
        var configs = settings?["nightSky"] as JObject;
        foreach (var item in meta["sky_files"] as JArray)
            if (item.Type != JTokenType.String) throw new InvalidDataException("Malformed archived sky list.");
        var skies = ((JArray)meta["sky_files"]).ToObject<string[]>();
        var renderSky = settings?["uniformSkyColor"] is JObject || (configs?["enabled"]?.Value<bool>() ?? false) ||
                        !string.IsNullOrWhiteSpace(settings?["skyboxPath"]?.Value<string>());
        var background = (settings?["backgroundColor"] as JObject)?.ToObject<ColorConfig>();
        var defaultSky = RenderSettings.skybox;
        var camera = new GameObject("Archived rig camera").AddComponent<Camera>();
        camera.CopyFrom(front);
        camera.ResetProjectionMatrix();
        camera.ResetCullingMatrix();
        camera.rect = new Rect(0, 0, 1, 1);
        camera.nearClipPlane = legacyCamera ? (nearMetres ?? .001f) * worldUnits : nearMetres * worldUnits ?? front.nearClipPlane;
        camera.farClipPlane = legacyCamera ? 30000 : front.farClipPlane;
        camera.aspect = (float)width / height;
        camera.fieldOfView = VerticalFov(90, camera.aspect);
        camera.cullingMask = legacyCamera ? ~0 : front.cullingMask;
        if (background != null) camera.backgroundColor = new Color(background.r, background.g, background.b, background.a);
        camera.enabled = false;
        var population = new GameObject("Archived swarm reconstruction").AddComponent<BogongSwarmRenderer>();
        population.ConfigureRecorded(visual, worldUnits);
        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        var tile = new Texture2D(width, height, TextureFormat.RGB24, false);
        var strip = faceOrder.Length == 1 ? null : new Texture2D(width * faceOrder.Length, height, TextureFormat.RGB24, false);
        camera.targetTexture = target;

        using var source = new BinaryReader(File.OpenRead(Path.Combine(data, "frames.bin")));
        if (Encoding.ASCII.GetString(source.ReadBytes(8)) != "BOGONG01") throw new InvalidDataException("Unknown frame packet.");
        var frames = source.ReadInt32();
        int framesToRender = frameLimit.HasValue ? Math.Clamp(frameLimit.Value, 1, frames) : frames;
        var rows = new List<BogongSwarmRenderer.RecordedPose>();
        int cachedSky = -1;
        Texture2D currentSky = null;
        for (int i = 0; i < framesToRender; i++)
        {
            double t = source.ReadDouble();
            Vector3 position = ReadVector(source);
            Quaternion orientation = Quaternion.Euler(ReadVector(source));
            int skyIndex = source.ReadInt32();
            int agentCount = source.ReadInt32();
            rows.Clear();
            for (int agent = 0; agent < agentCount; agent++)
            {
                Vector3 p = ReadVector(source);
                Vector3 d = ReadVector(source);
                float phase = source.ReadSingle();
                rows.Add(new BogongSwarmRenderer.RecordedPose(p, Quaternion.LookRotation(d, Vector3.up), phase, true));
            }
            if (skyIndex != cachedSky)
            {
                if (currentSky != null) Object.DestroyImmediate(currentSky);
                currentSky = LoadSky(skies[skyIndex]);
                if (renderSky && currentSky == null)
                    throw new InvalidDataException("The configured sky has no image keyed by the archived rig pose.");
                skyMat.mainTexture = currentSky;
                RenderSettings.skybox = currentSky != null ? skyMat : defaultSky;
                cachedSky = skyIndex;
            }
            camera.clearFlags = currentSky != null ? CameraClearFlags.Skybox : front.clearFlags;
            population.SetRecordedFrame((float)t, rows);
            for (int face = 0; face < faceOrder.Length; face++)
            {
                camera.transform.SetPositionAndRotation(position, orientation * Faces[faceOrder[face]]);
                camera.Render();
                var previous = RenderTexture.active;
                RenderTexture.active = target;
                tile.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                RenderTexture.active = previous;
                if (strip != null) strip.SetPixels32(width * face, 0, width, height, tile.GetPixels32());
            }
            File.WriteAllBytes(Path.Combine(outDir, $"frame-{i:D05}.png"), (strip ?? tile).EncodeToPNG());
        }
        if (framesToRender == frames && source.BaseStream.Position != source.BaseStream.Length)
            throw new InvalidDataException("Frame packet has trailing bytes.");
        var lights = sceneLights
            .Select(light => new { light.name, type = light.type.ToString(), active = light.isActiveAndEnabled,
                light.intensity, color = new[] { light.color.r, light.color.g, light.color.b } });
        File.WriteAllText(Path.Combine(outDir, "render-receipt.json"), JObject.FromObject(new {
            frames = framesToRender, faceOrder, width, height, nearClip = camera.nearClipPlane,
            farClip = camera.farClipPlane, cullingMask = camera.cullingMask, horizontalFov = 90,
            verticalFov = camera.fieldOfView, rig = rig.name, scene = scene.name,
            unityVersion = Application.unityVersion, colorSpace = QualitySettings.activeColorSpace.ToString(),
            ambientMode = RenderSettings.ambientMode.ToString(), ambientIntensity = RenderSettings.ambientIntensity,
            lights, legacyCamera, lightingSource = sceneLighting?.Value<string>("file"),
            lightingSha256 = sceneLighting?.Value<string>("sha256")
        }).ToString() + "\n");
        RenderSettings.skybox = defaultSky;
        Object.DestroyImmediate(currentSky);
        Object.DestroyImmediate(skyMat);
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(tile);
        Object.DestroyImmediate(strip);
        Debug.Log($"BOGONG_ARCHIVE_CAPTURE completed {framesToRender} frames · {faceOrder} · {width}×{height} per face · Unity {Application.unityVersion}");
    }
}
#endif
