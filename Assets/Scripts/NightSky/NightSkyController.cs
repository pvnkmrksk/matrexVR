using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

/// <summary>
/// Owns a scene's sky stimulus (uniform sky color, 360-degree equirectangular/horizon photospheres,
/// or astronomical Milky Way night skies), archiving each displayed sky image for Same-Build Replay
/// while offloading live real-time sky PNG encoding to a background worker thread.
/// </summary>
[DefaultExecutionOrder(-200)]
public sealed class NightSkyController : MonoBehaviour
{
    public const string RendererVersion = "nasa-j2000-panorama-v2";
    private static NightSkyController owner;
    private static readonly object ArchiveIoLock = new object();
    private static readonly object PendingTasksLock = new object();
    private static readonly List<Task> PendingArchiveTasks = new List<Task>();

    public static string CurrentId => IsCurrent ? owner.currentId : "";
    public static string CurrentSampleUtc => IsCurrent ? owner.sampleUtc : "";
    private static bool IsCurrent => owner != null && owner.isActiveAndEnabled &&
        owner.material != null && RenderSettings.skybox == owner.material;

    private NightSkyConfig config;
    private Material material, previousMaterial;
    private NightSkyImageRenderer imageRenderer;
    private Texture2D texture;
    private DateTimeOffset startUtc, lastSample;
    private double startRealtime;
    private string currentId = "", sampleUtc = "", archiveDirectory, archiveSessionDirectory;
    private bool advancing;
    private readonly Dictionary<Camera, CameraClearFlags> cameraFlags = new Dictionary<Camera, CameraClearFlags>();
    private readonly Dictionary<Skybox, bool> cameraSkyboxes = new Dictionary<Skybox, bool>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        DrainPendingArchives();
        owner = null;
    }

    /// <summary>Await completion of all in-flight background night-sky PNG archive writes.</summary>
    public static Task DrainPendingArchivesAsync()
    {
        Task[] snapshot;
        lock (PendingTasksLock)
        {
            PendingArchiveTasks.RemoveAll(t => t == null || t.IsCompleted);
            snapshot = PendingArchiveTasks.ToArray();
        }
        return snapshot.Length == 0 ? Task.CompletedTask : Task.WhenAll(snapshot);
    }

    /// <summary>Synchronously wait for any in-flight background night-sky PNG archive writes to complete.</summary>
    public static void DrainPendingArchives()
    {
        DrainPendingArchivesAsync().GetAwaiter().GetResult();
    }

    /// <summary>Deterministic skybox identifier shared identically across synchronous and asynchronous archive paths.</summary>
    public static string ComputeDeterministicSkyboxId(object description, int width, int height, string formatName, string rawPixelSha256)
    {
        string payload = JsonConvert.SerializeObject(description) + "\n" + width + "x" + height + ":" + formatName + "\n" + rawPixelSha256;
        return Hash(Encoding.UTF8.GetBytes(payload));
    }

    /// <summary>Configure vertical elevation mapping on NightSky/Panorama for both 2:1 equirectangular and cropped horizon panoramas.</summary>
    public static void ConfigurePanoramaAspect(Material panoramaMaterial, int width, int height)
    {
        if (panoramaMaterial == null || !panoramaMaterial.HasProperty("_VerticalFovRadians"))
            return;
        if (width <= 0 || height <= 0)
        {
            panoramaMaterial.SetFloat("_VerticalFovRadians", Mathf.PI);
            return;
        }
        // Standard 2:1 equirectangular and taller images span [-90, +90] deg (PI radians).
        // Wider cylindrical/horizon strips (width > 2 * height) subtend proportional vertical elevation 2*PI*H/W.
        float aspect = width / (float)height;
        float verticalSpan = aspect > 2.02f ? (2f * Mathf.PI * height / width) : Mathf.PI;
        panoramaMaterial.SetFloat("_VerticalFovRadians", Mathf.Clamp(verticalSpan, 0.1f, Mathf.PI));
    }

    public static void Apply(GameObject host, NightSkyConfig settings, string skyboxPath, ColorConfig uniformSkyColor = null)
    {
        NightSkyController controller = host.GetComponent<NightSkyController>();
        bool requested = uniformSkyColor != null || !string.IsNullOrWhiteSpace(skyboxPath) || (settings != null && settings.enabled);
        if (!requested && owner != null && owner.gameObject.scene == host.scene) owner.Release();
        if (controller == null && !requested) return;
        if (controller == null) controller = host.AddComponent<NightSkyController>();
        if (requested) controller.enabled = true;
        controller.Configure(settings, skyboxPath, uniformSkyColor);
    }

    public void Configure(NightSkyConfig settings, string skyboxPath, ColorConfig uniformSkyColor = null)
    {
        Release();
        bool fromFile = !string.IsNullOrWhiteSpace(skyboxPath);
        if (uniformSkyColor == null && !fromFile && (settings == null || !settings.enabled)) return;
        if (owner != null && owner != this) owner.Release();
        owner = this;
        previousMaterial = RenderSettings.skybox;
        try
        {
            Shader shader = Resources.Load<Shader>("NightSky/Panorama");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("NightSky/Panorama shader is unavailable on this device.");
            material = new Material(shader) { name = "Recorded night sky" };
            config = settings == null ? new NightSkyConfig() : JsonConvert.DeserializeObject<NightSkyConfig>(JsonConvert.SerializeObject(settings));
            DateTimeOffset now = DateTimeOffset.UtcNow;
            startRealtime = Time.realtimeSinceStartupAsDouble;
            archiveDirectory = ResolveArchiveDirectory();
            if (uniformSkyColor != null)
            {
                Color color = new Color(uniformSkyColor.r, uniformSkyColor.g, uniformSkyColor.b, 1);
                foreach (float channel in new[] { color.r, color.g, color.b })
                    if (float.IsNaN(channel) || float.IsInfinity(channel) || channel < 0 || channel > 1)
                        throw new ArgumentException("uniformSkyColor RGB channels must be finite and in [0,1].");
                var solid = new Texture2D(2, 1, TextureFormat.RGBA32, false, false);
                solid.SetPixels(new[] { color, color }); solid.Apply();
                ConfigurePanoramaAspect(material, 2, 1);
                try { Commit(solid, null, new { mode = "uniform", color = uniformSkyColor, renderer = RendererVersion }); }
                catch { Destroy(solid); throw; }
            }
            else if (fromFile)
            {
                byte[] bytes = ExperimentConfigFiles.ReadAllBytes(skyboxPath, "skybox");
                Texture2D loaded = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                try
                {
                    if (!loaded.LoadImage(bytes) || loaded.width < 2 || loaded.height < 1)
                        throw new ArgumentException("skyboxPath must be a valid PNG or JPEG panorama image.");
                    ConfigurePanoramaAspect(material, loaded.width, loaded.height);
                    Commit(loaded, null, new {
                        mode = "file", sourcePath = skyboxPath, sourceSha256 = Hash(bytes),
                        width = loaded.width, height = loaded.height, renderer = RendererVersion
                    });
                }
                catch { Destroy(loaded); throw; }
            }
            else
            {
                ConfigurePanoramaAspect(material, 2, 1);
                startUtc = config.ResolveStartUtc(now);
                Bake(SampleAtElapsed(0), asyncDiskWrite: false);
                advancing = config.advanceWithRealTime;
            }
            EnableRigSkyboxes();
        }
        catch
        {
            Release();
            throw;
        }
    }

    private void Update()
    {
        if (!advancing || owner != this) return;
        DateTimeOffset sample = SampleAtElapsed(Time.realtimeSinceStartupAsDouble - startRealtime);
        if (sample == lastSample) return;
        try { Bake(sample, asyncDiskWrite: true); }
        catch (Exception error)
        {
            Release();
            Debug.LogError("Night sky update failed; sky and ID cleared: " + error);
        }
    }

    private DateTimeOffset SampleAtElapsed(double elapsed)
    {
        if (config.roundToInterval) return config.SampleUtc(startUtc.AddSeconds(elapsed));
        double intervalSeconds = config.updateIntervalMinutes * 60.0;
        return startUtc.AddSeconds(Math.Floor(Math.Max(0, elapsed) / intervalSeconds) * intervalSeconds);
    }

    private void Bake(DateTimeOffset sample, bool asyncDiskWrite = false)
    {
        TextAsset provenance = Resources.Load<TextAsset>("NightSky/source");
        if (provenance == null) throw new FileNotFoundException("Bundled NASA night-sky provenance is missing.");
        if (imageRenderer == null) imageRenderer = new NightSkyImageRenderer();
        Texture2D baked = imageRenderer.Render(config, sample);
        Matrix4x4 matrix = imageRenderer.WorldToEquatorial;
        try
        {
            float[] transform = new float[9];
            for (int row = 0; row < 3; row++)
                for (int col = 0; col < 3; col++) transform[row * 3 + col] = matrix[row, col];
            Commit(baked, sample, new {
                mode = "astronomical", renderer = RendererVersion,
                source = JsonConvert.DeserializeObject(provenance.text),
                sampleUtc = Iso(sample), settings = config, worldToJ2000RowMajor = transform,
                axes = "+X east, +Y zenith, +Z north before northYawDegrees and skyEulerOffset",
                projection = "Unity Skybox/Panoramic 360 equirectangular; north at u=0.25; zenith at v=1",
                colour = "sRGB 8-bit, bilinear, no mipmaps; faint-detail smoothstep on max linear source channel, then exposure and clipping to [0,1]"
            }, asyncDiskWrite);
            baked = null;
        }
        finally
        {
            if (baked != null) Destroy(baked);
        }
    }

    private void Commit(Texture2D next, DateTimeOffset? sample, object description, bool asyncDiskWrite = false)
    {
        next.wrapModeU = TextureWrapMode.Repeat;
        next.wrapModeV = TextureWrapMode.Clamp;
        next.filterMode = FilterMode.Bilinear;
        // A sky can outlive Stop for a frame or be displayed in a setup preview.
        // Never let a cached archive path reopen the completed experiment.
        var recorder = MasterDataLogger.Instance;
        if (archiveSessionDirectory != null && (recorder == null || !recorder.AcceptingWrites || recorder.directoryPath != archiveSessionDirectory))
            archiveDirectory = ResolveArchiveDirectory(false);
        Directory.CreateDirectory(archiveDirectory);

        string targetArchiveDir = archiveDirectory;
        int texWidth = next.width;
        int texHeight = next.height;
        GraphicsFormat gfxFormat = next.graphicsFormat;
        byte[] rawPixels = next.GetRawTextureData();
        string rawHash = Hash(rawPixels);
        string id = ComputeDeterministicSkyboxId(description, texWidth, texHeight, gfxFormat.ToString(), rawHash);
        string unityVer = Application.unityVersion;
        string activeColourSpace = QualitySettings.activeColorSpace.ToString();
        string sceneName = gameObject.scene.name;
        int frame = Time.frameCount;
        DateTimeOffset applied = DateTimeOffset.UtcNow;
        string appliedLocal = (sample.HasValue ? config.ObserverLocalTime(applied) : applied.ToLocalTime()).ToString("o", CultureInfo.InvariantCulture);
        string sampledLocal = sample.HasValue ? config.ObserverLocalTime(sample.Value).ToString("o", CultureInfo.InvariantCulture) : "";
        string resolvedStartIso = sample.HasValue ? Iso(startUtc) : null;
        string sampleIso = sample.HasValue ? Iso(sample.Value) : null;
        string previousId = currentId;

        if (asyncDiskWrite)
        {
            byte[] rawCopy = (byte[])rawPixels.Clone();

            Texture2D old = texture;
            texture = next;
            material.mainTexture = next;
            RenderSettings.skybox = material;
            currentId = id;
            sampleUtc = sampleIso ?? "";
            if (sample.HasValue) lastSample = sample.Value;
            if (old != null) Destroy(old);

            TrackArchiveTask(Task.Run(() =>
            {
                try
                {
                    byte[] png = ImageConversion.EncodeArrayToPNG(rawCopy, gfxFormat, (uint)texWidth, (uint)texHeight);
                    string imageHash = Hash(png);
                    WriteArchiveRecord(targetArchiveDir, id, png, imageHash, texWidth, texHeight, description,
                        unityVer, activeColourSpace, applied, appliedLocal, sampleIso, sampledLocal, resolvedStartIso,
                        previousId, sceneName, frame);
                }
                catch (Exception ex)
                {
                    Debug.LogError("Background night-sky archive write failed: " + ex);
                }
            }));
            return;
        }

        byte[] syncPng = ImageConversion.EncodeArrayToPNG(rawPixels, gfxFormat, (uint)texWidth, (uint)texHeight);
        if (syncPng == null || syncPng.Length == 0) syncPng = next.EncodeToPNG();
        string syncImageHash = Hash(syncPng);
        WriteArchiveRecord(targetArchiveDir, id, syncPng, syncImageHash, texWidth, texHeight, description,
            unityVer, activeColourSpace, applied, appliedLocal, sampleIso, sampledLocal, resolvedStartIso,
            previousId, sceneName, frame);

        Texture2D previousTex = texture;
        texture = next;
        material.mainTexture = next;
        RenderSettings.skybox = material;
        currentId = id;
        sampleUtc = sampleIso ?? "";
        if (sample.HasValue) lastSample = sample.Value;
        if (previousTex != null) Destroy(previousTex);
        Debug.Log("Night sky loaded " + appliedLocal + ": " + id + ".png in " + targetArchiveDir +
            (sample.HasValue ? "; sky time " + sampledLocal + " (" + sampleUtc + ")" : " (explicit image)"));
    }

    private static void TrackArchiveTask(Task task)
    {
        if (task == null) return;
        lock (PendingTasksLock)
        {
            PendingArchiveTasks.RemoveAll(t => t == null || t.IsCompleted);
            PendingArchiveTasks.Add(task);
        }
    }

    /// <summary>Write bytes atomically via a sibling temporary file and atomic rename/replace.</summary>
    public static void WriteFileAtomic(string destinationPath, byte[] content)
    {
        string folder = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        string tempPath = Path.Combine(
            string.IsNullOrEmpty(folder) ? "." : folder,
            "." + Path.GetFileName(destinationPath) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(tempPath, content);
            if (File.Exists(destinationPath))
                File.Replace(tempPath, destinationPath, null);
            else
                File.Move(tempPath, destinationPath);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try { File.Delete(tempPath); } catch { }
            }
        }
    }

    private static void AppendUtf8Shared(string path, string content)
    {
        byte[] data = Encoding.UTF8.GetBytes(content);
        using (var stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
        {
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }
    }

    private static void WriteArchiveRecord(
        string dir, string id, byte[] png, string imageHash, int width, int height, object description,
        string unityVer, string colourSpace, DateTimeOffset applied, string appliedLocal,
        string sampleIso, string sampledLocal, string resolvedStartIso, string previousId, string sceneName, int frame)
    {
        lock (ArchiveIoLock)
        {
            Directory.CreateDirectory(dir);
            WriteFileAtomic(Path.Combine(dir, id + ".png"), png);
            byte[] metadataBytes = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(new {
                skyboxId = id, imageFile = id + ".png", imageSha256 = imageHash,
                width, height, description,
                unityVersion = unityVer, colourSpace
            }, Formatting.Indented));
            WriteFileAtomic(Path.Combine(dir, id + ".json"), metadataBytes);
            AppendUtf8Shared(Path.Combine(dir, "usage.jsonl"), JsonConvert.SerializeObject(new {
                appliedUtc = Iso(applied), appliedLocal, previousSkyboxId = previousId, skyboxId = id, imageFile = id + ".png",
                sampleUtc = sampleIso, sampleLocal = sampledLocal,
                resolvedStartUtc = resolvedStartIso,
                scene = sceneName, frame
            }) + "\n");
            string csvPath = Path.Combine(dir, "loads.csv");
            string csv = File.Exists(csvPath) ? "" : "appliedUtc,appliedLocal,sampleUtc,sampleLocal,previousSkyboxId,skyboxId,imageFile,frame\n";
            csv += string.Join(",", Iso(applied), appliedLocal, sampleIso ?? "", sampledLocal,
                previousId, id, id + ".png", frame.ToString(CultureInfo.InvariantCulture)) + "\n";
            AppendUtf8Shared(csvPath, csv);
        }
    }

    private string ResolveArchiveDirectory(bool useCurrentRun = true)
    {
        MasterDataLogger logger = MasterDataLogger.Instance;
        if (useCurrentRun && logger != null && logger.AcceptingWrites && !string.IsNullOrEmpty(logger.directoryPath))
        {
            archiveSessionDirectory = logger.directoryPath;
            return Path.Combine(logger.directoryPath, "Skyboxes");
        }
        archiveSessionDirectory = null;
        // Direct scene play without the experiment runner still leaves an audit trail.
        string root = logger == null ? Application.persistentDataPath : Application.temporaryCachePath;
        string path = Path.Combine(root, "NightSkyRuns", Guid.NewGuid().ToString("N"), "Skyboxes");
        Debug.LogWarning("Outside an open recording: night-sky audit saved to " + path);
        return path;
    }

    private void EnableRigSkyboxes()
    {
        foreach (ViewportSetter rig in FindObjectsByType<ViewportSetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rig.gameObject.scene != gameObject.scene) continue;
            foreach (Camera camera in rig.GetComponentsInChildren<Camera>(true))
            {
                cameraFlags[camera] = camera.clearFlags;
                camera.clearFlags = CameraClearFlags.Skybox;
                Skybox local = camera.GetComponent<Skybox>();
                if (local != null) { cameraSkyboxes[local] = local.enabled; local.enabled = false; }
            }
        }
    }

    private void OnDisable() { Release(); }
    private void OnDestroy() { Release(); }
    private void OnApplicationQuit() { Release(); }

    private void Release()
    {
        advancing = false;
        DrainPendingArchives();
        if (material != null && RenderSettings.skybox == material) RenderSettings.skybox = previousMaterial;
        foreach (var entry in cameraFlags) if (entry.Key != null) entry.Key.clearFlags = entry.Value;
        foreach (var entry in cameraSkyboxes) if (entry.Key != null) entry.Key.enabled = entry.Value;
        cameraFlags.Clear(); cameraSkyboxes.Clear();
        if (material != null) Destroy(material);
        imageRenderer?.Dispose(); imageRenderer = null;
        if (texture != null) Destroy(texture);
        material = null; texture = null;
        currentId = ""; sampleUtc = "";
        if (owner == this) owner = null;
    }

    public static string Hash(byte[] bytes)
    {
        using (SHA256 sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    private static string Iso(DateTimeOffset time) => time.UtcDateTime.ToString("o", CultureInfo.InvariantCulture);
}
