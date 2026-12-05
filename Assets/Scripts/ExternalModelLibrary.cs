using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityGLTF;

/// <summary>
/// Preloads self-contained GLB models before stimulus clocks begin, provides procedural
/// simple-stimulus fallbacks (VerticalBar, Dot, Cylinder, Sphere, Cube), and handles
/// physical size normalization, bottom-pivot terrain grounding, and optional MeshColliders.
/// </summary>
public static class ExternalModelLibrary
{
    private sealed class Entry { public string Hash; public GameObject Prefab; }
    private static readonly Dictionary<string, Entry> models = new Dictionary<string, Entry>(StringComparer.Ordinal);
    private static readonly Dictionary<string, int> generations = new Dictionary<string, int>(StringComparer.Ordinal);
    private static readonly Dictionary<string, GameObject> proceduralTemplates = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);
    private static Transform root;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        models.Clear();
        generations.Clear();
        proceduralTemplates.Clear();
        root = null;
    }

    public static IEnumerable<string> CollectReferences(JToken document)
    {
        if (document is JObject obj)
        {
            if ((bool?)obj["enabled"] == false) yield break;
            foreach (var property in obj.Properties())
            {
                if ((property.Name == "modelPath" || property.Name == "kannadiModelPath") && property.Value.Type == JTokenType.String)
                {
                    string path = (string)property.Value;
                    if (!string.IsNullOrWhiteSpace(path)) yield return path;
                }
                else foreach (string path in CollectReferences(property.Value)) yield return path;
            }
        }
        else if (document is JArray array)
            foreach (var child in array) foreach (string path in CollectReferences(child)) yield return path;
    }

    private static void EnsureTemplateRoot()
    {
        if (root != null) return;
        root = new GameObject("External model templates").transform;
        root.gameObject.SetActive(false);
        if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(root.gameObject);
    }

    public static async Task PreloadAsync(string reference, byte[] bytes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateEmbeddedGlb(reference, bytes);
        string hash = RunConfigArchive.Hash(bytes);
        generations.TryGetValue(reference, out int previousGeneration);
        int generation = previousGeneration + 1;
        generations[reference] = generation;
        if (models.TryGetValue(reference, out Entry old) && old.Hash == hash && old.Prefab != null) return;
        EnsureTemplateRoot();
        GameObject loaded = null;
        using (var stream = new MemoryStream(bytes, false))
        using (var importer = new GLTFSceneImporter(stream, new ImportOptions {
            AnimationMethod = AnimationMethod.Legacy, AnimationLoopTime = true, CameraImport = CameraImportOption.None
        }))
        {
            importer.SceneParent = root;
            try
            {
                await importer.LoadSceneAsync(showSceneObj: false, cancellationToken: cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();
                loaded = importer.CreatedObject;
                if (loaded == null) throw new InvalidDataException("The GLB contains no scene.");
                loaded.name = Path.GetFileNameWithoutExtension(reference);
                loaded.SetActive(false);
                foreach (var camera in loaded.GetComponentsInChildren<Camera>(true)) camera.enabled = false;
                foreach (var light in loaded.GetComponentsInChildren<Light>(true)) light.enabled = false;
                foreach (var animation in loaded.GetComponentsInChildren<Animation>(true)) animation.playAutomatically = true;
                if (!generations.TryGetValue(reference, out int latestGeneration) || latestGeneration != generation)
                {
                    Release(loaded); loaded = null; return;
                }
                models.TryGetValue(reference, out old);
                models[reference] = new Entry { Hash = hash, Prefab = loaded };
                if (old?.Prefab != null) Release(old.Prefab);
            }
            catch
            {
                loaded = loaded != null ? loaded : importer.CreatedObject;
                if (loaded != null) Release(loaded);
                throw;
            }
        }
    }

    private static void Release(GameObject target)
    {
        if (Application.isPlaying) UnityEngine.Object.Destroy(target);
        else UnityEngine.Object.DestroyImmediate(target);
    }

    public static GameObject GetPrefab(string reference)
    {
        reference = ReplayExecutionContext.ModelKey(reference);
        if (!models.TryGetValue(reference, out Entry entry) || entry.Prefab == null)
            throw new InvalidOperationException("External model was not preloaded before the experiment: " + reference);
        return entry.Prefab;
    }

    /// <summary>Resolve built-in simple geometric stimulus shapes (VerticalBar, Dot, Cylinder, Sphere, Cube) when absent from scene arrays.</summary>
    public static bool TryGetSimpleShapePrefab(string shapeName, out GameObject template)
    {
        template = null;
        if (string.IsNullOrWhiteSpace(shapeName)) return false;

        string key = shapeName.Trim();
        if (proceduralTemplates.TryGetValue(key, out template) && template != null)
            return true;

        EnsureTemplateRoot();
        GameObject created = null;

        if (string.Equals(key, "VerticalBar", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(key, "Bar", StringComparison.OrdinalIgnoreCase))
        {
            created = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            created.name = "VerticalBar";
            created.transform.localScale = new Vector3(1f, 5f, 1f);
            StripCollider(created);
        }
        else if (string.Equals(key, "Dot", StringComparison.OrdinalIgnoreCase))
        {
            created = GameObject.CreatePrimitive(PrimitiveType.Quad);
            created.name = "Dot";
            StripCollider(created);
            var bogong = created.AddComponent<Bogong>();
            bogong.Configure(new BogongVisualConfig { shape = "Dot", sizeMode = "World", size = 1f });
        }
        else if (string.Equals(key, "Sphere", StringComparison.OrdinalIgnoreCase))
        {
            created = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            created.name = "Sphere";
            StripCollider(created);
        }
        else if (string.Equals(key, "Cylinder", StringComparison.OrdinalIgnoreCase))
        {
            created = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            created.name = "Cylinder";
            StripCollider(created);
        }
        else if (string.Equals(key, "Cube", StringComparison.OrdinalIgnoreCase))
        {
            created = GameObject.CreatePrimitive(PrimitiveType.Cube);
            created.name = "Cube";
            StripCollider(created);
        }

        if (created == null) return false;

        created.transform.SetParent(root, false);
        created.SetActive(false);
        proceduralTemplates[key] = created;
        template = created;
        return true;
    }

    private static void StripCollider(GameObject obj)
    {
        Collider col = obj.GetComponent<Collider>();
        if (col == null) return;
        col.enabled = false;
        if (Application.isPlaying) UnityEngine.Object.Destroy(col);
        else UnityEngine.Object.DestroyImmediate(col);
    }

    public static GameObject InstantiatePrefab(GameObject prefab, Transform parent = null)
    {
        var gltf = prefab.GetComponent<InstantiatedGLTFObject>();
        GameObject instance = gltf != null ? gltf.Duplicate().gameObject : UnityEngine.Object.Instantiate(prefab);
        if (parent != null) instance.transform.SetParent(parent, false);
        instance.SetActive(true);
        return instance;
    }

    /// <summary>Compute aggregate world-space geometry bounds across all child Renderers and MeshFilters.</summary>
    public static bool TryComputeWorldBounds(GameObject instance, out Bounds bounds)
    {
        bounds = default;
        if (instance == null) return false;

        bool any = false;
        foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }

        if (any && bounds.size.sqrMagnitude > 1e-10f) return true;

        foreach (MeshFilter mf in instance.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds local = mf.sharedMesh.bounds;
            Matrix4x4 m = mf.transform.localToWorldMatrix;
            Vector3 c = local.center, e = local.extents;
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sy = -1; sy <= 1; sy += 2)
                    for (int sz = -1; sz <= 1; sz += 2)
                    {
                        Vector3 pt = m.MultiplyPoint3x4(c + new Vector3(e.x * sx, e.y * sy, e.z * sz));
                        if (!any) { bounds = new Bounds(pt, Vector3.zero); any = true; }
                        else bounds.Encapsulate(pt);
                    }
        }
        return any;
    }

    /// <summary>Normalize an instantiated model so its largest unscaled axis equals targetSizeMeters * sceneUnitsPerMetre, multiplied by user scale.</summary>
    public static void ApplyTargetSize(GameObject instance, float? targetSizeMeters, Vector3 scaleMultiplier, float sceneUnitsPerMetre)
    {
        if (instance == null || !targetSizeMeters.HasValue || targetSizeMeters.Value <= 0f)
            return;

        Quaternion savedRot = instance.transform.rotation;
        instance.transform.rotation = Quaternion.identity;
        instance.transform.localScale = Vector3.one;

        if (TryComputeWorldBounds(instance, out Bounds unitBounds))
        {
            float maxExtent = Mathf.Max(unitBounds.size.x, Mathf.Max(unitBounds.size.y, unitBounds.size.z));
            if (maxExtent > 1e-6f)
            {
                float desiredUnits = targetSizeMeters.Value * Mathf.Max(0.0001f, sceneUnitsPerMetre);
                float uniform = desiredUnits / maxExtent;
                Vector3 mult = (scaleMultiplier.sqrMagnitude < 1e-10f) ? Vector3.one : scaleMultiplier;
                instance.transform.localScale = mult * uniform;
            }
        }
        else
        {
            instance.transform.localScale = scaleMultiplier;
        }

        instance.transform.rotation = savedRot;
    }

    /// <summary>Place an object on active Terrain (or static mesh ground), lifting center-pivoted GLB models by their lower bounds.min.y.</summary>
    public static void GroundInstanceOnTerrain(GameObject instance, bool alignMeshBottom)
    {
        if (instance == null) return;
        Vector3 pos = instance.transform.position;
        Vector3 groundProbe = DesktopQuickStart.GroundPosition(new Vector3(pos.x, 0f, pos.z));
        float groundY = groundProbe.y;

        if (Terrain.activeTerrains.Length == 0)
        {
            if (Physics.Raycast(new Vector3(pos.x, pos.y + 500f, pos.z), Vector3.down, out RaycastHit hit, 2000f, 1, QueryTriggerInteraction.Ignore) &&
                !hit.transform.IsChildOf(instance.transform))
            {
                groundY = hit.point.y;
            }
        }

        float pivotAboveBottom = 0f;
        if (alignMeshBottom && TryComputeWorldBounds(instance, out Bounds worldBounds))
        {
            float delta = instance.transform.position.y - worldBounds.min.y;
            if (delta > 1e-4f) pivotAboveBottom = delta;
        }

        instance.transform.position = new Vector3(pos.x, groundY + pos.y + pivotAboveBottom, pos.z);
    }

    /// <summary>Attach MeshColliders to imported 3D-scanned GLB environment meshes when collision/AGL surface following is enabled.</summary>
    public static void EnsureMeshColliders(GameObject instance, bool enableColliders)
    {
        if (instance == null || !enableColliders) return;
        foreach (MeshFilter mf in instance.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf == null || mf.sharedMesh == null) continue;
            if (mf.GetComponent<Collider>() != null) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>();
            mc.sharedMesh = mf.sharedMesh;
        }
    }

    public static void ConfigureAnimation(GameObject instance, string clip = null, float speed = 1)
    {
        if (float.IsNaN(speed) || float.IsInfinity(speed) || speed < 0)
            throw new ArgumentException("animationSpeed must be finite and nonnegative.");
        foreach (var animation in instance.GetComponentsInChildren<Animation>(true))
        {
            string selected = string.IsNullOrWhiteSpace(clip) ? animation.clip?.name : clip;
            if (selected == null) continue;
            if (animation[selected] == null) throw new ArgumentException("Animation clip is not present in model: " + selected);
            animation[selected].speed = speed;
            animation[selected].time = 0;
            animation[selected].wrapMode = WrapMode.Loop;
            animation.Play(selected);
            animation.Sample();
        }
        foreach (var animator in instance.GetComponentsInChildren<Animator>(true)) animator.speed = speed;
    }

    public static void ValidateEmbeddedGlb(string reference, byte[] bytes)
    {
        if (!string.Equals(Path.GetExtension(reference), ".glb", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Custom models must be self-contained .glb files (export geometry, textures and animations together).");
        if (bytes == null || bytes.Length < 20 || BitConverter.ToUInt32(bytes, 0) != 0x46546c67 ||
            BitConverter.ToUInt32(bytes, 4) != 2 || BitConverter.ToUInt32(bytes, 8) != bytes.Length ||
            BitConverter.ToUInt32(bytes, 16) != 0x4e4f534a)
            throw new InvalidDataException("Invalid GLB 2.0 header: " + reference);
        uint jsonLength = BitConverter.ToUInt32(bytes, 12);
        if (jsonLength > bytes.Length - 20) throw new InvalidDataException("Truncated GLB JSON chunk: " + reference);
        JObject json = JObject.Parse(Encoding.UTF8.GetString(bytes, 20, (int)jsonLength).TrimEnd('\0', ' '));
        // These decoders are optional UnityGLTF packages and are not shipped in
        // this player. Reject required compression before a partial import can
        // be mistaken for the purchased/exported model's complete appearance.
        var unavailable = new[] { "KHR_draco_mesh_compression", "KHR_texture_basisu", "EXT_meshopt_compression" };
        foreach (string extension in (json["extensionsRequired"] as JArray ?? new JArray()).Values<string>())
            if (unavailable.Contains(extension, StringComparer.Ordinal))
                throw new InvalidDataException("This build cannot decode required " + extension + ". Export an uncompressed GLB with embedded PNG/JPEG textures, or build with its matching decoder package.");
        foreach (var uri in json.Descendants().OfType<JProperty>().Where(p => p.Name == "uri"))
            if (uri.Value.Type == JTokenType.String && !((string)uri.Value).StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Embed all model buffers and textures in the .glb; external references cannot be archived reliably: " + uri.Value);
    }
}
