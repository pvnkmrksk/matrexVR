using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using InSceneSequence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Primary world and multi-object Choice controller supporting 2-object (A/B) and N-object assays,
/// simple geometric shapes, self-contained .glb models with physical sizing and bottom grounding,
/// moving bands, embedded swarms, rugosity, unified NightSky/Photosphere skies, and heading references.
/// </summary>
public class ChoiceController : MonoBehaviour, IInSceneSequencer
{
    public GameObject[] prefabs;
    private readonly Dictionary<string, GameObject> prefabDict = new Dictionary<string, GameObject>(StringComparer.OrdinalIgnoreCase);

    public Material[] materials;
    private readonly Dictionary<string, Material> materialDict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

    private Transform spawnedObjectsRoot;
    private bool phased;
    private readonly List<StimulusHeadingReference> headingReferences = new List<StimulusHeadingReference>();
    private readonly Dictionary<Camera, Vector2> originalCameraClips = new Dictionary<Camera, Vector2>();
    internal object[] AuthoredTargets { get; private set; } = Array.Empty<object>();

    private void Awake()
    {
        if (prefabs != null)
        {
            foreach (var prefab in prefabs)
                if (prefab != null) prefabDict[prefab.name] = prefab;
        }

        if (materials != null)
        {
            foreach (var material in materials)
                if (material != null) materialDict[material.name] = material;
        }

        spawnedObjectsRoot = new GameObject("ChoiceSpawnedObjects").transform;
        SceneManager.MoveGameObjectToScene(spawnedObjectsRoot.gameObject, gameObject.scene);
        spawnedObjectsRoot.position = Vector3.zero;
        spawnedObjectsRoot.rotation = Quaternion.identity;
        spawnedObjectsRoot.localScale = Vector3.one;
        spawnedObjectsRoot.gameObject.AddComponent<RecordedWorldStateTarget>().Key = "choice";

        ConnectTerrainNeighbors(gameObject.scene);
    }

    /// <summary>Auto-connect multi-tile Unity Terrains in the scene to prevent LOD horizon seam cracks.</summary>
    public static void ConnectTerrainNeighbors(Scene scene)
    {
        Terrain[] tiles = Terrain.activeTerrains.Where(t => t != null && t.terrainData != null && t.gameObject.scene == scene).ToArray();
        if (tiles.Length < 2) return;

        foreach (Terrain tile in tiles)
        {
            tile.allowAutoConnect = true;
            Vector3 pos = tile.transform.position;
            Vector3 size = tile.terrainData.size;
            float tolX = Mathf.Max(1f, size.x * 0.01f);
            float tolZ = Mathf.Max(1f, size.z * 0.01f);

            Terrain left = tiles.FirstOrDefault(o => o != tile &&
                Mathf.Abs((o.transform.position.x + o.terrainData.size.x) - pos.x) <= tolX &&
                Mathf.Abs(o.transform.position.z - pos.z) <= tolZ);
            Terrain right = tiles.FirstOrDefault(o => o != tile &&
                Mathf.Abs(o.transform.position.x - (pos.x + size.x)) <= tolX &&
                Mathf.Abs(o.transform.position.z - pos.z) <= tolZ);
            Terrain bottom = tiles.FirstOrDefault(o => o != tile &&
                Mathf.Abs(o.transform.position.x - pos.x) <= tolX &&
                Mathf.Abs((o.transform.position.z + o.terrainData.size.z) - pos.z) <= tolZ);
            Terrain top = tiles.FirstOrDefault(o => o != tile &&
                Mathf.Abs(o.transform.position.x - pos.x) <= tolX &&
                Mathf.Abs(o.transform.position.z - (pos.z + size.z)) <= tolZ);

            tile.SetNeighbors(left, top, right, bottom);
        }
    }

    public void InitializeScene(Dictionary<string, object> parameters)
    {
        ApplySceneParameters(parameters);
    }

    public void AdvanceStep(Dictionary<string, object> parameters)
    {
        ApplySceneParameters(parameters);
    }

    private void ApplySceneParameters(Dictionary<string, object> parameters)
    {
        Debugger.Log("InitializeScene called.", 3);

        if (parameters == null || !parameters.ContainsKey("configFile"))
        {
            Debug.LogError("ChoiceController requires a configFile parameter.");
            return;
        }

        phased = ExperimentPhases.IsPhase(parameters);
        JObject document = phased ? ExperimentPhases.Read(parameters) : LoadSceneConfig(parameters["configFile"].ToString());
        SceneConfig config = document?.ToObject<SceneConfig>();
        if (config == null) return;

        config.headingReference?.Validate();
        if (!ReplayExecutionContext.Active)
            Keyboard.ApplyAutopilotConfig(config.autopilotEnabled, config.autopilotSpeed);

        CleanupSpawnedObjects();
        ConnectTerrainNeighbors(gameObject.scene);
        ApplyConfig(config);

        JObject rugosityOverride = null;
        if (parameters.TryGetValue("rugosity", out var patch) && patch != null)
            rugosityOverride = patch as JObject ?? JObject.FromObject(patch);
        RugosityWorld.Apply(gameObject.scene, config.rugosity, rugosityOverride);
        AuthoredTargets = CaptureAuthoredTargets(document);
    }

    private JObject LoadSceneConfig(string configFile)
    {
        string jsonPath = ExperimentConfigFiles.Resolve(configFile);
        string jsonString = ExperimentConfigFiles.ReadAllText(jsonPath);
        return JsonConvert.DeserializeObject<JObject>(jsonString);
    }

    /// <summary>Capture all enabled authored ground-plane targets without artificial object count limits.</summary>
    public static object[] CaptureAuthoredTargets(JObject document)
    {
        if (!(document?["objects"] is JArray objects)) return Array.Empty<object>();
        var targets = new List<object>();
        foreach (var item in objects.OfType<JObject>())
        {
            if ((bool?)item["enabled"] == false) continue;
            if (!(item["position"] is JObject position)) continue;
            double x, z, angle, radius;
            var polarRadius = AuthoredNumber(position, "radius");
            var polarAngle = AuthoredNumber(position, "angle");
            var authoredX = AuthoredNumber(position, "x");
            var authoredZ = AuthoredNumber(position, "z");

            if (authoredX.HasValue && authoredZ.HasValue)
            {
                x = authoredX.Value;
                z = authoredZ.Value;
                radius = Math.Sqrt(x * x + z * z);
                angle = Math.Atan2(x, z) * 180.0 / Math.PI;
            }
            else if (polarRadius.HasValue && polarAngle.HasValue)
            {
                radius = polarRadius.Value;
                if (radius < 0) continue;
                angle = polarAngle.Value;
                x = radius * Math.Sin(angle * Math.PI / 180.0);
                z = radius * Math.Cos(angle * Math.PI / 180.0);
            }
            else continue;

            double scale = AuthoredNumber(item["scale"] as JObject, "x") ?? 1.0;
            if (scale == 0) scale = 1.0;
            if (new[] { x, z, angle, radius, scale }.Any(value => double.IsNaN(value) || double.IsInfinity(value))) continue;
            string type = item.Value<string>("type");
            if (string.IsNullOrWhiteSpace(type))
            {
                string modelPath = item.Value<string>("modelPath");
                type = !string.IsNullOrWhiteSpace(modelPath) ? Path.GetFileNameWithoutExtension(modelPath) : "object";
            }
            if (string.IsNullOrWhiteSpace(type) || type.Length > 64 || type.Contains('/') || type.Contains('\\') || type.Contains(':') || type.Any(char.IsControl))
                type = "object";
            string side = x < -1e-6 ? "left" : x > 1e-6 ? "right" : "centre";
            targets.Add(new { x, z, angle, r = radius, scale = Math.Abs(scale), type, side });
        }
        return targets.ToArray();
    }

    private static double? AuthoredNumber(JObject value, string field)
    {
        if (!(value?[field] is JValue token) || token.Type == JTokenType.Null) return null;
        var culture = CultureInfo.InvariantCulture;
        return double.TryParse(token.ToString(culture), NumberStyles.Float, culture, out double number)
            ? number : (double?)null;
    }

    private void ApplyConfig(SceneConfig config)
    {
        if (config == null)
        {
            Debug.LogWarning("Choice scene config is empty.");
            return;
        }

        ClosedLoop[] closedLoopComponents = ReplayExecutionContext.Rigs(gameObject.scene);
        ApplyCameraClipPlanes(closedLoopComponents, config.nearClipPlane, config.farClipPlane);

        foreach (ClosedLoop cl in closedLoopComponents)
        {
            cl.SetClosedLoopOrientation(config.closedLoopOrientation);
            cl.SetClosedLoopPosition(config.closedLoopPosition);
            var system = MainController.Instance?.GetSystemConfigForGameObject(cl.gameObject);
            if (system != null && TrackerBackend.IsWalking(system.closedLoopMode) &&
                (config.walkingPositionGain.HasValue || config.walkingOrientationGain.HasValue))
            {
                cl.SetLocustGains(config.walkingPositionGain ?? cl.PositionGain, config.walkingOrientationGain ?? cl.OrientationGain);
                cl.SetClosedLoopPosition(config.closedLoopPosition);
                cl.SetClosedLoopOrientation(config.closedLoopOrientation);
            }

            var migration = cl.GetComponent<MigrationMotion>();
            if (migration == null && (config.windSpeed > 0 || config.aglHeight > 0))
                migration = cl.gameObject.AddComponent<MigrationMotion>();
            if (migration != null)
                migration.Configure(config.windSpeed, config.windDirection, config.aglHeight, config.groundLayerMask);

            int rigIndex = Mathf.Max(1, RuntimeRigRegistry.ParseIndex(cl.name));
            Quaternion initialRotation = config.randomInitialRotation
                ? Quaternion.Euler(
                    config.initialRotation.x,
                    ExperimentRandom.InitialHeadingSample(null, rigIndex) * 360f,
                    config.initialRotation.z)
                : Quaternion.Euler(config.initialRotation);

            cl.ApplyStartPose(config.initialPosition, initialRotation, config.resetPositionOnStart, config.resetRotationOnStart);
        }

        if (config.backgroundColor != null)
        {
            Color bgColor = new Color(
                config.backgroundColor.r,
                config.backgroundColor.g,
                config.backgroundColor.b,
                config.backgroundColor.a);
            foreach (Camera cam in GameObject.FindGameObjectsWithTag("MainCamera")
                         .Where(obj => obj.scene == gameObject.scene)
                         .Select(obj => obj.GetComponent<Camera>()))
            {
                if (cam != null) cam.backgroundColor = bgColor;
            }
        }

        bool holdObjectsForBaseline = !phased && config.headingReference?.enabled == true && !config.headingReference.measureDuringPresentation;

        if (!phased && config.headingReference?.enabled == true)
        {
            foreach (ClosedLoop rig in closedLoopComponents)
            {
                var heading = StimulusHeadingReference.For(rig);
                headingReferences.Add(heading);
                heading.Begin(config.headingReference, _ =>
                {
                    if (config.headingReference.measureDuringPresentation) return;
                    if (headingReferences.Any(h => h != null && h.IsObserving)) return;
                    ClearObjects();
                    SpawnConfiguredObjects(config, closedLoopComponents);
                });
            }
        }

        if (!holdObjectsForBaseline)
            SpawnConfiguredObjects(config, closedLoopComponents);

        if (!phased && config.rugosity?.enabled != true && config.headingReference?.enabled != true &&
            config.resetPositionOnStart && config.resetRotationOnStart)
            StartCoroutine(DelayedOnLoaded(0.05f));

        if (ReplayExecutionContext.Active) return;

        NightSkyController.Apply(gameObject, config.nightSky, config.skyboxPath, config.uniformSkyColor);
    }

    private void ApplyCameraClipPlanes(ClosedLoop[] rigs, float? nearClip, float? farClip)
    {
        if (!nearClip.HasValue && !farClip.HasValue) return;
        foreach (ClosedLoop rig in rigs ?? Array.Empty<ClosedLoop>())
        {
            if (rig == null) continue;
            foreach (Camera cam in rig.GetComponentsInChildren<Camera>(true))
            {
                if (!originalCameraClips.ContainsKey(cam))
                    originalCameraClips[cam] = new Vector2(cam.nearClipPlane, cam.farClipPlane);
                float nextNear = nearClip ?? cam.nearClipPlane;
                float nextFar = farClip ?? cam.farClipPlane;
                if (nextNear > 0f && nextFar > nextNear)
                {
                    if (nextNear >= cam.farClipPlane) cam.farClipPlane = nextFar;
                    cam.nearClipPlane = nextNear;
                    cam.farClipPlane = nextFar;
                }
            }
        }
    }

    private void RestoreCameraClipPlanes()
    {
        foreach (var kv in originalCameraClips)
        {
            if (kv.Key == null) continue;
            if (kv.Value.x >= kv.Key.farClipPlane) kv.Key.farClipPlane = kv.Value.y;
            kv.Key.nearClipPlane = kv.Value.x;
            kv.Key.farClipPlane = kv.Value.y;
        }
        originalCameraClips.Clear();
    }

    private void SpawnConfiguredObjects(SceneConfig config, ClosedLoop[] rigs)
    {
        bool multiRig = rigs != null && rigs.Length > 1;
        SpawnAbsoluteObjects(config, rigs, multiRig);

        bool privateObjects = config.objects?.Any(o => NeedsRigInstance(o, multiRig)) == true;
        if (privateObjects && ReplayExecutionContext.Active)
            rigs = rigs.OrderBy(rig => RuntimeRigRegistry.ParseIndex(rig.name)).ToArray();

        foreach (ClosedLoop rig in rigs ?? Array.Empty<ClosedLoop>())
        {
            if (privateObjects)
                SpawnRelativeObjects(config, rig, multiRig);

            if (config.swarm == null || ReplayExecutionContext.Active) continue;
            int vrIndex = Kannadi.ParseVRIndex(rig.name);
            var host = new GameObject("VR" + vrIndex + "_EmbeddedSwarm");
            host.transform.SetParent(spawnedObjectsRoot, false);
            host.transform.position = rig.transform.position;
            var spawner = host.AddComponent<LocustSpawner>();
            spawner.boundaryManager = host.AddComponent<BoundaryManager>();
            spawner.layerName = "SimulatedLocustsVR" + vrIndex;
            spawner.RuntimeLayer = RuntimeRigRegistry.StimulusLayer(vrIndex);
            var catalog = Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog");
            spawner.locustPrefab = catalog != null ? catalog.Find("SimulatedLocust") : null;
            int layers = RuntimeRigRegistry.StimulusMask;
            foreach (Camera camera in rig.GetComponentsInChildren<Camera>(true))
                camera.cullingMask = (camera.cullingMask & ~layers) | (1 << spawner.ResolvedLayer);
            SwarmConfiguration.Apply(spawner, config.swarm, rig);
            host.AddComponent<SwarmLogger>().locustLayerMask = 1 << spawner.ResolvedLayer;
        }
    }

    private static bool FollowsRigPosition(SceneObject obj) =>
        obj != null && obj.lockAgentWithAnimalPosition && !string.IsNullOrWhiteSpace(obj.modelPath);

    private static bool UsesHeadingReference(SceneObject obj) =>
        obj != null && (obj.useHeadingReference || !string.IsNullOrWhiteSpace(obj.headingReferenceId));

    private static bool NeedsRigInstance(SceneObject obj, bool multiRig) =>
        obj != null && obj.enabled &&
        (UsesHeadingReference(obj) || FollowsRigPosition(obj) || (multiRig && obj.visualAngleDegrees > 0f));

    private static HeadingReferenceResult ResolveObjectHeadingReference(SceneObject obj, ClosedLoop rig)
    {
        if (obj == null || rig == null) return null;
        if (ReplayExecutionContext.Active) return ReplayExecutionContext.Heading(rig);
        if (!string.IsNullOrWhiteSpace(obj.headingReferenceId) && MainController.Instance != null)
            return MainController.Instance.ResolveHeadingReference(rig.gameObject, obj.headingReferenceId);
        return obj.useHeadingReference ? rig.GetComponent<StimulusHeadingReference>()?.Result : null;
    }

    private void SpawnAbsoluteObjects(SceneConfig config, ClosedLoop[] rigs, bool multiRig)
    {
        ClosedLoop singleRig = rigs != null && rigs.Length == 1 ? rigs[0] : null;
        foreach (var obj in config.objects ?? Array.Empty<SceneObject>())
        {
            if (obj == null || !obj.enabled || NeedsRigInstance(obj, multiRig) ||
                (string.IsNullOrEmpty(obj.type) && string.IsNullOrEmpty(obj.modelPath)))
                continue;

            bool isBandObject = string.IsNullOrEmpty(obj.modelPath) &&
                                !string.IsNullOrEmpty(obj.type) &&
                                obj.type.ToLowerInvariant().Contains("band");

            if (isBandObject)
            {
                if (ReplayExecutionContext.Active) continue;
                foreach (ClosedLoop rig in RuntimeRigRegistry.Rigs(gameObject.scene))
                    InstantiateBand(obj, Kannadi.ParseVRIndex(rig.name));
            }
            else if (ResolveObjectPrefab(obj, out GameObject prefab))
            {
                GameObject instance = ExternalModelLibrary.InstantiatePrefab(prefab, spawnedObjectsRoot);
                ApplyResolvedTransform(instance.transform, obj);
                ConfigureRegularObjectInstance(instance, obj, singleRig);
            }
        }
    }

    private void SpawnRelativeObjects(SceneConfig config, ClosedLoop rig, bool multiRig)
    {
        int vrIndex = Kannadi.ParseVRIndex(rig.name);
        if (vrIndex < 1) throw new InvalidOperationException("Cannot identify Choice rig: " + rig.name);
        int layer = RuntimeRigRegistry.StimulusLayer(vrIndex);
        if (layer < 0) throw new InvalidOperationException("Missing per-rig Choice stimulus layer for VR" + vrIndex);
        int layers = RuntimeRigRegistry.StimulusMask;
        foreach (Camera camera in rig.GetComponentsInChildren<Camera>(true))
            camera.cullingMask = (camera.cullingMask & ~layers) | (1 << layer);

        foreach (SceneObject obj in config.objects ?? Array.Empty<SceneObject>())
        {
            if (!NeedsRigInstance(obj, multiRig) ||
                (string.IsNullOrEmpty(obj.type) && string.IsNullOrEmpty(obj.modelPath)))
                continue;

            HeadingReferenceResult reference = ResolveObjectHeadingReference(obj, rig);

            if (string.IsNullOrEmpty(obj.modelPath) && !string.IsNullOrEmpty(obj.type) && obj.type.ToLowerInvariant().Contains("band"))
            {
                InstantiateBand(obj, vrIndex, reference, rig.transform.position);
            }
            else if (ResolveObjectPrefab(obj, out GameObject prefab))
            {
                GameObject instance = ExternalModelLibrary.InstantiatePrefab(prefab, spawnedObjectsRoot);
                ApplyResolvedTransform(instance.transform, obj);
                if (FollowsRigPosition(obj))
                {
                    if (UsesHeadingReference(obj) && reference != null)
                        StimulusHeadingReference.RotateStimulus(instance.transform, Vector3.zero, reference);
                    ChoicePlanarAnchor.Place(instance.transform, rig.transform);
                }
                else if (reference != null)
                {
                    instance.transform.position += rig.transform.position;
                    StimulusHeadingReference.RotateStimulus(instance.transform, rig.transform.position, reference);
                }
                SetLayerRecursively(instance, layer);
                ConfigureRegularObjectInstance(instance, obj, rig);
            }
        }
    }

    /// <summary>Resolve custom .glb models, scene-assigned prefabs, KannadiPrefabCatalog entries, or simple geometric shapes.</summary>
    public bool ResolveObjectPrefab(SceneObject obj, out GameObject prefab)
    {
        prefab = null;
        if (obj == null) return false;
        if (!string.IsNullOrWhiteSpace(obj.modelPath))
        {
            prefab = ExternalModelLibrary.GetPrefab(obj.modelPath);
            return prefab != null;
        }
        if (!string.IsNullOrWhiteSpace(obj.type))
        {
            if (prefabDict.TryGetValue(obj.type, out prefab) && prefab != null)
                return true;

            var catalog = Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog");
            prefab = catalog != null ? catalog.Find(obj.type) : null;
            if (prefab != null) return true;

            if (ExternalModelLibrary.TryGetSimpleShapePrefab(obj.type, out prefab))
                return true;

            Debug.LogWarning($"ChoiceController: Unknown object type '{obj.type}'.");
        }
        return false;
    }

    private void CleanupSpawnedObjects()
    {
        StopAllCoroutines();
        foreach (StimulusHeadingReference heading in headingReferences)
            if (heading != null) heading.Cancel();
        headingReferences.Clear();
        RestoreCameraClipPlanes();
        NightSkyController.Apply(gameObject, null, null);
        ClearObjects();
    }

    private void ClearObjects()
    {
        if (spawnedObjectsRoot == null) return;

        for (int i = spawnedObjectsRoot.childCount - 1; i >= 0; i--)
        {
            GameObject old = spawnedObjectsRoot.GetChild(i).gameObject;
            old.GetComponent<BandSpawner>()?.ClearInstances();
            old.GetComponent<LocustSpawner>()?.PrepareObservation();
            old.SetActive(false);
            old.AddComponent<RecordedPendingDestroy>();
            old.transform.SetParent(null, false);
            Destroy(old);
        }
    }

    private void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    private void ConfigureRegularObjectInstance(GameObject instance, SceneObject obj, ClosedLoop owningRig)
    {
        bool isCustomGlb = !string.IsNullOrWhiteSpace(obj.modelPath);
        if (isCustomGlb || !string.IsNullOrWhiteSpace(obj.animationClip) || obj.animationSpeed != 1f)
            ExternalModelLibrary.ConfigureAnimation(instance, obj.animationClip, obj.animationSpeed);

        if (obj.targetSizeMeters.HasValue && obj.targetSizeMeters.Value > 0f)
        {
            float unitsPerMetre = SwarmConfiguration.SceneUnitsPerMetre(gameObject);
            ExternalModelLibrary.ApplyTargetSize(instance, obj.targetSizeMeters, ResolveScale(obj), unitsPerMetre);
        }

        if (isCustomGlb && obj.enableCollider)
            ExternalModelLibrary.EnsureMeshColliders(instance, true);

        if (obj.groundOnTerrain)
            ExternalModelLibrary.GroundInstanceOnTerrain(instance, alignMeshBottom: isCustomGlb);

        if (obj.speed != 0f)
        {
            var mover = instance.GetComponent<LocustMover>();
            if (mover != null) mover.speed = obj.speed;
        }

        if (!isCustomGlb && !string.IsNullOrEmpty(obj.material) && materialDict.TryGetValue(obj.material, out Material material))
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                RuntimeMaterialOwner.Assign(renderer, material);
        }

        ScaleWithDistance scaleScript = instance.GetComponent<ScaleWithDistance>();
        if (obj.visualAngleDegrees > 0f && scaleScript == null)
            scaleScript = instance.AddComponent<ScaleWithDistance>();

        if (scaleScript != null)
        {
            if (obj.visualAngleDegrees <= 0f)
            {
                scaleScript.enabled = false;
            }
            else
            {
                scaleScript.visualAngleDegrees = obj.visualAngleDegrees;
                if (owningRig != null) scaleScript.playerCamera = owningRig.transform;
                scaleScript.CaptureBaseline();
                scaleScript.enabled = true;
            }
        }

        ColorDrift colorDrift = instance.GetComponent<ColorDrift>();
        if (colorDrift != null)
        {
            colorDrift.meanBlueA = obj.meanBlueA;
            colorDrift.meanBlueB = obj.meanBlueB;
            colorDrift.switchInterval = obj.switchInterval;
        }

        ModelAppearance.Apply(instance, obj.appearance);
    }

    public GameObject CreateRecordedBandVisual(string recordedName, Transform parent)
    {
        foreach (var candidate in prefabs ?? Array.Empty<GameObject>())
        {
            var spawner = candidate != null ? candidate.GetComponent<BandSpawner>() : null;
            if (spawner?.instancePrefab == null) continue;
            if (recordedName.StartsWith(spawner.instancePrefab.name + "_" + candidate.name + "_", StringComparison.Ordinal))
                return Instantiate(spawner.instancePrefab, parent);
        }
        var catalog = Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog");
        if (catalog != null)
        {
            foreach (string bandName in new[] { "LocustBand_black", "LocustBand", "Band", "CylinderBand_3D_black" })
            {
                GameObject candidate = catalog.Find(bandName);
                var spawner = candidate != null ? candidate.GetComponent<BandSpawner>() : null;
                if (spawner?.instancePrefab != null &&
                    recordedName.StartsWith(spawner.instancePrefab.name + "_" + candidate.name + "_", StringComparison.Ordinal))
                    return Instantiate(spawner.instancePrefab, parent);
            }
        }
        throw new InvalidDataException("Recorded band visual is absent from its acquisition scene: " + recordedName);
    }

    private void InstantiateBand(SceneObject obj, int vrIndex, HeadingReferenceResult reference = null, Vector3 pivot = default)
    {
        if (!ResolveObjectPrefab(obj, out GameObject bandPrefab))
        {
            Debug.LogError($"Band prefab '{obj.type}' is not assigned in ChoiceController or KannadiPrefabCatalog.");
            return;
        }

        GameObject bandInstance = Instantiate(bandPrefab, spawnedObjectsRoot);
        ApplyResolvedTransform(bandInstance.transform, obj);
        if (reference != null)
        {
            bandInstance.transform.position += pivot;
            StimulusHeadingReference.RotateStimulus(bandInstance.transform, pivot, reference);
        }

        bandInstance.name = $"{bandPrefab.name}_{vrIndex}";

        string layerName = $"SimulatedLocustsVR{vrIndex}";
        int layerIndex = RuntimeRigRegistry.StimulusLayer(vrIndex);
        if (layerIndex == -1)
        {
            Debug.LogError($"Layer {layerName} does not exist.");
            return;
        }
        bandInstance.layer = layerIndex;

        GameObject rig = RuntimeRigRegistry.Rigs(gameObject.scene).FirstOrDefault(r => Kannadi.ParseVRIndex(r.name) == vrIndex)?.gameObject;
        int bandLayers = RuntimeRigRegistry.StimulusMask;
        if (rig != null)
        {
            foreach (Camera camera in rig.GetComponentsInChildren<Camera>(true))
                camera.cullingMask = (camera.cullingMask & ~bandLayers) | (1 << layerIndex);
        }

        BandSpawner spawner = bandInstance.GetComponent<BandSpawner>();
        if (spawner != null)
        {
            spawner.vrIndex = vrIndex;
            spawner.numberOfInstances = obj.numberOfInstances;
            spawner.spawnLengthX = obj.spawnLengthX;
            spawner.spawnLengthZ = obj.spawnLengthZ;
            spawner.gridType = obj.gridType;
            // BandSpawner maps mu -> Euler(0, 90 - mu, 0). Subtracting meanHeadingDegrees adds +meanHeadingDegrees to world yaw with zero 90-deg jump.
            spawner.mu = reference == null ? obj.mu : obj.mu - (float)reference.meanHeadingDegrees;
            spawner.kappa = obj.kappa;
            spawner.speed = obj.speed;
            spawner.visibleOffDuration = obj.visibleOffDuration;
            spawner.visibleOnDuration = obj.visibleOnDuration;
            spawner.boundaryLengthX = obj.boundaryLengthX;
            spawner.boundaryLengthZ = obj.boundaryLengthZ;
            spawner.rotationAngle = reference == null ? obj.rotationAngle : reference.Resolve(obj.rotationAngle);

            spawner.lockBoundaryWithAnimalPosition = obj.lockBoundaryWithAnimalPosition;
            spawner.lockAgentWithAnimalPosition = obj.lockAgentWithAnimalPosition;
            spawner.prioritizeNumbers = obj.prioritizeNumbers;

            if (obj.lockBoundaryWithAnimalPosition || obj.lockAgentWithAnimalPosition)
            {
                if (rig != null) spawner.customParentTransform = rig.transform;
                else Debug.LogWarning($"VR{vrIndex} object not found in the scene.");
            }

            if (obj.gridType == SpawnGridType.Hexagonal)
                spawner.hexRadius = obj.hexRadius;
            else if (obj.gridType == SpawnGridType.Manhattan)
            {
                spawner.sectionLengthZ = obj.sectionLengthZ;
                spawner.sectionLengthX = obj.sectionLengthX;
            }
        }

        BandLogger logger = bandInstance.GetComponent<BandLogger>();
        if (logger != null)
        {
            logger.targetLayerMask = 1 << layerIndex;
            logger.enabled = true;
        }
    }

    private IEnumerator DelayedOnLoaded(float delay)
    {
        yield return new WaitForSeconds(delay);
        OnLoaded();
    }

    private void OnLoaded()
    {
        ClosedLoop[] closedLoopComponents = RuntimeRigRegistry.Rigs(gameObject.scene);
        foreach (ClosedLoop cl in closedLoopComponents)
            cl.ResetPositionAndRotation();
    }

    private static Vector3 CalculatePosition(float radius, float angle, float height = 0)
    {
        double angleRadians = angle * Mathf.Deg2Rad;
        float x = (float)(radius * Math.Sin(angleRadians));
        float z = (float)(radius * Math.Cos(angleRadians));
        return new Vector3(x, height, z);
    }

    public static Vector3 ResolvePosition(Position position)
    {
        if (position == null) return Vector3.zero;
        if (position.HasExplicitCoordinates())
            return new Vector3(position.x.Value, position.y.Value, position.z.Value);
        return CalculatePosition(position.radius, position.angle, position.height);
    }

    public static Vector3 ResolveScale(SceneObject obj)
    {
        if (obj?.scale == null) return Vector3.one;
        float sx = obj.scale.x == 0f && obj.scale.y == 0f && obj.scale.z == 0f ? 1f : obj.scale.x;
        float sy = obj.scale.x == 0f && obj.scale.y == 0f && obj.scale.z == 0f ? 1f : obj.scale.y;
        float sz = obj.scale.x == 0f && obj.scale.y == 0f && obj.scale.z == 0f ? 1f : obj.scale.z;
        float x = obj.flip ? -sx : sx;
        return new Vector3(x, sy, sz);
    }

    public static Quaternion ResolveRotation(SceneObject obj)
    {
        if (obj?.rotation != null && obj.rotation.HasExplicitRotation())
            return Quaternion.Euler(obj.rotation.x.Value, obj.rotation.y.Value, obj.rotation.z.Value);
        if (obj != null && obj.mu != 0)
            return Quaternion.Euler(0, obj.mu, 0);
        return Quaternion.identity;
    }

    public static void ApplyResolvedTransform(Transform target, SceneObject obj)
    {
        if (target == null || obj == null) return;
        target.position = ResolvePosition(obj.position);
        target.rotation = ResolveRotation(obj);
        target.localScale = ResolveScale(obj);
    }

    private void OnDestroy()
    {
        StopAllCoroutines();
        foreach (StimulusHeadingReference heading in headingReferences)
            if (heading != null) heading.Cancel();
        headingReferences.Clear();
        RestoreCameraClipPlanes();
        NightSkyController.Apply(gameObject, null, null);
    }
}

[Serializable]
public class SceneConfig
{
    public string title;
    public string comments;
    public SunConfig sun;
    public RugosityConfig rugosity;
    public bool resetPositionOnStart = true;
    public bool resetRotationOnStart = true;
    public ColorConfig uniformSkyColor;
    public SwarmConfig swarm;
    public HeadingReferenceConfig headingReference;
    public SceneObject[] objects = Array.Empty<SceneObject>();
    public bool closedLoopOrientation;
    public bool closedLoopPosition;

    public Vector3 initialPosition;
    public Vector3 initialRotation;

    public bool randomInitialRotation;
    public float? walkingPositionGain;
    public float? walkingOrientationGain;
    public float? nearClipPlane;
    public float? farClipPlane;
    public ColorConfig backgroundColor;

    public string skyboxPath;
    public float? panoramaRotationDegrees;
    public NightSkyConfig nightSky;
    public float windSpeed = 0f;
    public float windDirection = 0f;
    public float aglHeight = 0f;
    public int groundLayerMask = 1;
    public bool autopilotEnabled = false;
    public float autopilotSpeed = 10f;
}

[Serializable]
public class SceneObject
{
    public bool enabled = true;
    public string modelPath;
    public string animationClip;
    public float animationSpeed = 1f;
    public float? targetSizeMeters;
    public bool enableCollider = false;
    public bool groundOnTerrain = false;
    public bool useHeadingReference = false;
    public string headingReferenceId = "";
    public string type;
    public Position position;
    public string material;
    public ModelAppearanceConfig appearance;
    public ScaleConfig scale;
    public RotationConfig rotation;
    public bool flip;

    public float speed;
    public float mu;
    public float visualAngleDegrees;

    public float meanBlueA;
    public float meanBlueB;
    public float switchInterval;

    public int numberOfInstances;
    public float spawnLengthX;
    public float spawnLengthZ;
    public SpawnGridType gridType;
    public float kappa;
    public float visibleOffDuration;
    public float visibleOnDuration;
    public float boundaryLengthZ;
    public float boundaryLengthX;
    public bool lockBoundaryWithAnimalPosition;
    public bool lockAgentWithAnimalPosition;
    public bool prioritizeNumbers;
    public float hexRadius;
    public float sectionLengthZ;
    public float sectionLengthX;
    public float rotationAngle;
}

[Serializable]
public class Position
{
    public float radius;
    public float angle;
    public float height;
    public float? x;
    public float? y;
    public float? z;

    public bool HasExplicitCoordinates() => x.HasValue && y.HasValue && z.HasValue;
}

[Serializable]
public class ScaleConfig
{
    public float x;
    public float y;
    public float z;
}

[Serializable]
public class RotationConfig
{
    public float? x;
    public float? y;
    public float? z;

    public bool HasExplicitRotation() => x.HasValue && y.HasValue && z.HasValue;
}

[Serializable]
public class ColorConfig
{
    public float r;
    public float g;
    public float b;
    public float a;
}
