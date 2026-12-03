using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Globalization;
using System.IO;
using System.Linq;
using InSceneSequence;

public class ChoiceController : MonoBehaviour, IInSceneSequencer
{
    public GameObject[] prefabs;
    private Dictionary<string, GameObject> prefabDict = new Dictionary<string, GameObject>();

    public Material[] materials;
    private Dictionary<string, Material> materialDict = new Dictionary<string, Material>();
    private Transform spawnedObjectsRoot;
    private bool phased;
    private readonly List<StimulusHeadingReference> headingReferences = new List<StimulusHeadingReference>();
    private Material defaultSkyboxMaterial;
    private Material runtimeSkyboxMaterial;
    private Texture2D runtimeSkyboxTexture;
    private readonly Dictionary<Camera, CameraClearFlags> skyboxCameraFlags = new Dictionary<Camera, CameraClearFlags>();
    private readonly Dictionary<Skybox, bool> cameraSkyboxOverrides = new Dictionary<Skybox, bool>();
    internal object[] AuthoredTargets { get; private set; } = System.Array.Empty<object>();

    private void Awake()
    {
        // Initialize prefab dictionary
        foreach (var prefab in prefabs)
        {
            prefabDict[prefab.name] = prefab;
        }

        // Initialize material dictionary
        foreach (var material in materials)
        {
            materialDict[material.name] = material;
        }

        defaultSkyboxMaterial = RenderSettings.skybox;
        spawnedObjectsRoot = new GameObject("ChoiceSpawnedObjects").transform;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(spawnedObjectsRoot.gameObject, gameObject.scene);
        spawnedObjectsRoot.position = Vector3.zero;
        spawnedObjectsRoot.rotation = Quaternion.identity;
        spawnedObjectsRoot.localScale = Vector3.one;
        spawnedObjectsRoot.gameObject.AddComponent<RecordedWorldStateTarget>().Key = "choice";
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
        if (config == null)
        {
            return;
        }

        config.headingReference?.Validate();
        if (!ReplayExecutionContext.Active) Keyboard.ApplyAutopilotConfig(config.autopilotEnabled, config.autopilotSpeed);

        CleanupSpawnedObjects();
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

    // Project the same authored ground-plane geometry used by the saved dashboard.
    // Capture only display labels and numeric geometry, independent of model files.
    private static object[] CaptureAuthoredTargets(JObject document)
    {
        if (!(document?["objects"] is JArray objects)) return System.Array.Empty<object>();
        var targets = new List<object>();
        foreach (var item in objects.OfType<JObject>())
        {
            if (!(item["position"] is JObject position)) continue;
            double x, z, angle, radius;
            var polarRadius = AuthoredNumber(position, "radius");
            var polarAngle = AuthoredNumber(position, "angle");
            if (polarRadius.HasValue && polarAngle.HasValue)
            {
                radius = polarRadius.Value;
                if (radius <= 0) continue;
                angle = polarAngle.Value;
                x = radius * System.Math.Sin(angle * System.Math.PI / 180);
                z = radius * System.Math.Cos(angle * System.Math.PI / 180);
            }
            else
            {
                var authoredX = AuthoredNumber(position, "x");
                var authoredZ = AuthoredNumber(position, "z");
                if (!authoredX.HasValue || !authoredZ.HasValue) continue;
                x = authoredX.Value;
                z = authoredZ.Value;
                radius = System.Math.Sqrt(x * x + z * z);
                angle = System.Math.Atan2(x, z) * 180 / System.Math.PI;
            }
            double scale = AuthoredNumber(item["scale"] as JObject, "x") ?? 1;
            if (scale == 0) scale = 1;
            if (new[] { x, z, angle, radius, scale }.Any(value => double.IsNaN(value) || double.IsInfinity(value))) continue;
            string type = item.Value<string>("type");
            if (string.IsNullOrWhiteSpace(type) || type.Length > 64 || type.Contains('/') || type.Contains('\\') || type.Contains(':') || type.Any(char.IsControl))
                type = "object";
            string side = x < -1e-6 ? "left" : x > 1e-6 ? "right" : "centre";
            targets.Add(new { x, z, angle, r = radius, scale = System.Math.Abs(scale), type, side });
            if (targets.Count == 32) break;
        }
        return targets.ToArray();
    }

    private static double? AuthoredNumber(JObject value, string field)
    {
        if (!(value?[field] is JValue token)) return null;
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
        Debugger.Log("Number of ClosedLoop scripts found: " + closedLoopComponents.Length, 4);

        // if randomInitialRotation is true, then set the rotation to a random value for y axis and the rest to initialRotation value
        Quaternion initialRandRotation = Quaternion.Euler(config.initialRotation.x, Random.Range(0, 360), config.initialRotation.z);
        // Quaternion initialRandRotation = Quaternion.Euler(0, Random.Range(0, 360), 0);
        foreach (ClosedLoop cl in closedLoopComponents)
        {
            Debugger.Log(
                "Setting values for ClosedLoop script..." + config.closedLoopOrientation,
                4
            );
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
            if (migration != null) migration.Configure(config.windSpeed, config.windDirection, config.aglHeight, config.groundLayerMask);

            // Set the initial position and rotation in one go, convert the rotation to a quaternion
            //if randomInitialRotation is true, then set the rotation to a random value
            Quaternion initialRotation;
            if (config.randomInitialRotation)
            {
                //random angle
                initialRotation = initialRandRotation;
                Debug.Log("Initial rotation: " + initialRotation.eulerAngles);
            }
            else
            {
                initialRotation = Quaternion.Euler(config.initialRotation);
            }
            cl.ApplyStartPose(config.initialPosition, initialRotation, config.resetPositionOnStart, config.resetRotationOnStart);
        }
        // Read and set the background color of cameras
        if (config.backgroundColor != null)
        {
            Color bgColor = new Color(
                config.backgroundColor.r,
                config.backgroundColor.g,
                config.backgroundColor.b,
                config.backgroundColor.a
            );
            Camera[] cameras = GameObject
                .FindGameObjectsWithTag("MainCamera")
                .Select(obj => obj.GetComponent<Camera>())
                .ToArray();

            foreach (Camera cam in cameras)
            {
                if (cam != null)
                {
                    cam.backgroundColor = bgColor;
                }
            }
        }
        if (!phased && config.headingReference?.enabled == true)
        {
            foreach (ClosedLoop rig in closedLoopComponents)
            {
                var heading = StimulusHeadingReference.For(rig);
                headingReferences.Add(heading);
                heading.Begin(config.headingReference, reference => {
                    if (config.headingReference.measureDuringPresentation) return;
                    if (headingReferences.Any(h => h != null && h.IsObserving)) return;
                    ClearObjects(); SpawnConfiguredObjects(config, closedLoopComponents);
                });
            }
        }
        SpawnConfiguredObjects(config, closedLoopComponents);
        // Retain the legacy delayed initialization only for old full-reset configs.
        if (!phased && config.rugosity?.enabled != true && config.headingReference?.enabled != true && config.resetPositionOnStart && config.resetRotationOnStart)
            StartCoroutine(DelayedOnLoaded(0.05f));
        if (ReplayExecutionContext.Active) return; // Recorded sky image is restored after canonical configuration.
        if (config.uniformSkyColor != null)
            NightSkyController.Apply(gameObject, null, null, config.uniformSkyColor);
        else if (!string.IsNullOrEmpty(config.skyboxPath)) SetSkybox(config.skyboxPath);
        else NightSkyController.Apply(gameObject, config.nightSky, null);
    }

    private void SpawnConfiguredObjects(SceneConfig config, ClosedLoop[] rigs)
    {
        SpawnAbsoluteObjects(config);
        bool privateObjects = config.objects?.Any(NeedsRigInstance) == true;
        // Configured world replay addresses children by sibling index. The
        // disabled replay rigs can be discovered in a different engine order.
        if (privateObjects && ReplayExecutionContext.Active)
            rigs = rigs.OrderBy(rig => RuntimeRigRegistry.ParseIndex(rig.name)).ToArray();
        foreach (ClosedLoop rig in rigs)
        {
            var reference = ReplayExecutionContext.Active ? ReplayExecutionContext.Heading(rig) : rig.GetComponent<StimulusHeadingReference>()?.Result;
            if (privateObjects)
                SpawnRelativeObjects(config, rig, reference);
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
            host.AddComponent<SwarmLogger>().locustLayerMask = (1 << spawner.ResolvedLayer);
        }
    }

    private static bool FollowsRigPosition(SceneObject obj) =>
        obj.lockAgentWithAnimalPosition && !string.IsNullOrWhiteSpace(obj.modelPath);

    private static bool NeedsRigInstance(SceneObject obj) =>
        obj != null && obj.enabled && (obj.useHeadingReference || FollowsRigPosition(obj));

    private void SpawnAbsoluteObjects(SceneConfig config)
    {
        foreach (var obj in config.objects ?? System.Array.Empty<SceneObject>())
        {
            if (obj == null || !obj.enabled || NeedsRigInstance(obj) || (string.IsNullOrEmpty(obj.type) && string.IsNullOrEmpty(obj.modelPath)))
            {
                continue; // Skip objects with no type specified
            }

            bool isBandObject = string.IsNullOrEmpty(obj.modelPath) && obj.type.ToLowerInvariant().Contains("band");

            if (isBandObject)
            {
                if (ReplayExecutionContext.Active) continue; // Population tracks restore realized individuals.
                foreach (ClosedLoop rig in RuntimeRigRegistry.Rigs(gameObject.scene))
                    InstantiateBand(obj, Kannadi.ParseVRIndex(rig.name));
            }
            else if (ResolveObjectPrefab(obj, out GameObject prefab))
            {
                GameObject instance = ExternalModelLibrary.InstantiatePrefab(prefab, spawnedObjectsRoot);
                ApplyResolvedTransform(instance.transform, obj);
                ConfigureRegularObjectInstance(instance, obj);
            }
        }

    }

    private void SpawnRelativeObjects(SceneConfig config, ClosedLoop rig, HeadingReferenceResult reference)
    {
        int vrIndex = Kannadi.ParseVRIndex(rig.name);
        if (vrIndex < 1) throw new System.InvalidOperationException("Cannot identify Choice rig: " + rig.name);
        int layer = RuntimeRigRegistry.StimulusLayer(vrIndex);
        if (layer < 0) throw new System.InvalidOperationException("Missing per-rig Choice stimulus layer for VR" + vrIndex);
        int layers = RuntimeRigRegistry.StimulusMask;
        foreach (Camera camera in rig.GetComponentsInChildren<Camera>(true))
            camera.cullingMask = (camera.cullingMask & ~layers) | (1 << layer);
        foreach (SceneObject obj in config.objects ?? System.Array.Empty<SceneObject>())
        {
            if (!NeedsRigInstance(obj) || (string.IsNullOrEmpty(obj.type) && string.IsNullOrEmpty(obj.modelPath))) continue;
            if (string.IsNullOrEmpty(obj.modelPath) && obj.type.ToLowerInvariant().Contains("band"))
                InstantiateBand(obj, vrIndex, reference, rig.transform.position);
            else if (ResolveObjectPrefab(obj, out GameObject prefab))
            {
                GameObject instance = ExternalModelLibrary.InstantiatePrefab(prefab, spawnedObjectsRoot);
                ApplyResolvedTransform(instance.transform, obj);
                if (FollowsRigPosition(obj))
                {
                    if (obj.useHeadingReference)
                        StimulusHeadingReference.RotateStimulus(instance.transform, Vector3.zero, reference);
                    ChoicePlanarAnchor.Place(instance.transform, rig.transform);
                }
                else if (reference != null)
                {
                    instance.transform.position += rig.transform.position;
                    StimulusHeadingReference.RotateStimulus(instance.transform, rig.transform.position, reference);
                }
                SetLayerRecursively(instance, layer);
                ConfigureRegularObjectInstance(instance, obj);
            }
        }
    }

    private bool ResolveObjectPrefab(SceneObject obj, out GameObject prefab)
    {
        if (!string.IsNullOrWhiteSpace(obj.modelPath)) { prefab = ExternalModelLibrary.GetPrefab(obj.modelPath); return true; }
        return prefabDict.TryGetValue(obj.type, out prefab);
    }

    private void CleanupSpawnedObjects()
    {
        StopAllCoroutines();
        foreach (StimulusHeadingReference heading in headingReferences)
            if (heading != null) heading.Cancel();
        headingReferences.Clear();
        NightSkyController.Apply(gameObject, null, null);
        ClearRuntimeSkybox();
        ClearObjects();
    }

    private void ClearObjects()
    {
        if (spawnedObjectsRoot == null)
        {
            return;
        }

        for (int i = spawnedObjectsRoot.childCount - 1; i >= 0; i--)
        {
            GameObject old = spawnedObjectsRoot.GetChild(i).gameObject;
            old.GetComponent<BandSpawner>()?.ClearInstances();
            old.GetComponent<LocustSpawner>()?.PrepareObservation();
            old.SetActive(false);
            old.AddComponent<RecordedPendingDestroy>();
            // Destroy is deferred. New phase animations use sibling paths on this frame.
            old.transform.SetParent(null, false);
            Destroy(old);
        }
    }

    private void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }

    private void ConfigureRegularObjectInstance(GameObject instance, SceneObject obj)
    {
        if (!string.IsNullOrWhiteSpace(obj.modelPath) || !string.IsNullOrWhiteSpace(obj.animationClip) || obj.animationSpeed != 1)
            ExternalModelLibrary.ConfigureAnimation(instance, obj.animationClip, obj.animationSpeed);
        if (obj.groundOnTerrain) instance.transform.position = DesktopQuickStart.GroundPosition(instance.transform.position);
        Debug.Log("Instance position: " + instance.transform.position);

        if (obj.speed != 0)
        {
            var mover = instance.GetComponent<LocustMover>();
            if (mover != null) mover.speed = obj.speed;
        }

        if (
            string.IsNullOrWhiteSpace(obj.modelPath)
            && !string.IsNullOrEmpty(obj.material)
            && materialDict.TryGetValue(obj.material, out Material material)
        )
        {
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true)) renderer.sharedMaterial = material;
        }

        ScaleWithDistance scaleScript = instance.GetComponent<ScaleWithDistance>();
        if (scaleScript != null)
        {
            scaleScript.visualAngleDegrees = obj.visualAngleDegrees;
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

    public GameObject CreateRecordedBandVisual(string recordedName,Transform parent)
    {
        foreach(var candidate in prefabs??System.Array.Empty<GameObject>())
        {
            var spawner=candidate!=null?candidate.GetComponent<BandSpawner>():null;
            if(spawner?.instancePrefab==null)continue;
            if(recordedName.StartsWith(spawner.instancePrefab.name+"_"+candidate.name+"_",System.StringComparison.Ordinal))
                return Instantiate(spawner.instancePrefab,parent);
        }
        throw new System.IO.InvalidDataException("Recorded band visual is absent from its acquisition scene: "+recordedName);
    }

    private void InstantiateBand(SceneObject obj, int vrIndex, HeadingReferenceResult reference = null, Vector3 pivot = default)
    {
        if (prefabDict.TryGetValue(obj.type, out GameObject bandPrefab))
        {
            GameObject bandInstance = Instantiate(bandPrefab, spawnedObjectsRoot);
            ApplyResolvedTransform(bandInstance.transform, obj);
            if (reference != null)
            {
                bandInstance.transform.position += pivot;
                StimulusHeadingReference.RotateStimulus(bandInstance.transform, pivot, reference);
            }

            // Set a proper name for the band instance
            bandInstance.name = $"{bandPrefab.name}_{vrIndex}";

            // Set layer
            string layerName = $"SimulatedLocustsVR{vrIndex}";
            int layerIndex = RuntimeRigRegistry.StimulusLayer(vrIndex);
            if (layerIndex == -1)
            {
                Debug.LogError(
                    $"Layer {layerName} does not exist. Please create it in the Unity Layer settings."
                );
                return;
            }
            bandInstance.layer = layerIndex;
            // Older Choice scenes serialized every rig with VR1's band layer.
            // Select the matching band without altering system-config camera enablement.
            GameObject rig = RuntimeRigRegistry.Rigs(gameObject.scene).FirstOrDefault(r => Kannadi.ParseVRIndex(r.name) == vrIndex)?.gameObject;
            int bandLayers = RuntimeRigRegistry.StimulusMask;
            if (rig != null)
                foreach (Camera camera in rig.GetComponentsInChildren<Camera>(true))
                    camera.cullingMask = (camera.cullingMask & ~bandLayers) | (1 << layerIndex);

            BandSpawner spawner = bandInstance.GetComponent<BandSpawner>();
            if (spawner != null)
            {
                spawner.vrIndex = vrIndex;
                spawner.numberOfInstances = obj.numberOfInstances;
                spawner.spawnLengthX = obj.spawnLengthX;
                spawner.spawnLengthZ = obj.spawnLengthZ;
                spawner.gridType = obj.gridType;
                spawner.mu = reference == null ? obj.mu : 90f - reference.Resolve(obj.mu);
                spawner.kappa = obj.kappa;
                spawner.speed = obj.speed;
                spawner.visibleOffDuration = obj.visibleOffDuration;
                spawner.visibleOnDuration = obj.visibleOnDuration;
                spawner.boundaryLengthX = obj.boundaryLengthX;
                spawner.boundaryLengthZ = obj.boundaryLengthZ;
                spawner.rotationAngle = reference == null ? obj.rotationAngle : reference.Resolve(obj.rotationAngle);

                // Set the new locking properties
                spawner.lockBoundaryWithAnimalPosition = obj.lockBoundaryWithAnimalPosition;
                spawner.lockAgentWithAnimalPosition = obj.lockAgentWithAnimalPosition;
                spawner.prioritizeNumbers = obj.prioritizeNumbers;

                // Set custom parent transform if either locking is enabled
                if (obj.lockBoundaryWithAnimalPosition || obj.lockAgentWithAnimalPosition)
                {
                    GameObject vrObject = RuntimeRigRegistry.Rigs(gameObject.scene).FirstOrDefault(r => Kannadi.ParseVRIndex(r.name) == vrIndex)?.gameObject;
                    if (vrObject != null)
                    {
                        spawner.customParentTransform = vrObject.transform;
                    }
                    else
                    {
                        Debug.LogWarning($"VR{vrIndex} object not found in the scene.");
                    }
                }
                if (obj.gridType == SpawnGridType.Hexagonal)
                {
                    spawner.hexRadius = obj.hexRadius;
                }
                else if (obj.gridType == SpawnGridType.Manhattan)
                {
                    spawner.sectionLengthZ = obj.sectionLengthZ;
                    spawner.sectionLengthX = obj.sectionLengthX;
                }
            }

            // Set BandLogger properties
            BandLogger logger = bandInstance.GetComponent<BandLogger>();
            if (logger != null)
            {
                logger.targetLayerMask = 1 << layerIndex;
                logger.enabled = true; // Ensure logger is enabled
            }

            // TODO: Add individual datalogger to the band instance if needed
        }
        else
        {
            Debug.LogError($"Band prefab '{obj.type}' is not assigned in the ChoiceController.");
        }
    }

    // Coroutine to delay the execution of OnLoaded
    private IEnumerator DelayedOnLoaded(float delay)
    {
        yield return new WaitForSeconds(delay);
        OnLoaded();
    }

    private void OnLoaded()
    {
        ClosedLoop[] closedLoopComponents = RuntimeRigRegistry.Rigs(gameObject.scene);
        foreach (ClosedLoop cl in closedLoopComponents)
        {
            // cl.ResetPosition();
            // cl.ResetRotation();
            cl.ResetPositionAndRotation();
        }
    }

    private static Vector3 CalculatePosition(float radius, float angle, float height = 0)
    {
        // Use double-precision trig so mirrored angles stay symmetric when cast back to float.
        double angleRadians = angle * Mathf.Deg2Rad;
        float x = (float)(radius * System.Math.Sin(angleRadians));
        float z = (float)(radius * System.Math.Cos(angleRadians));
        return new Vector3(x, height, z); // Assuming y is always 0
    }

    public static Vector3 ResolvePosition(Position position)
    {
        if (position == null)
        {
            return Vector3.zero;
        }

        if (position.HasExplicitCoordinates())
        {
            return new Vector3(position.x.Value, position.y.Value, position.z.Value);
        }

        return CalculatePosition(position.radius, position.angle, position.height);
    }

    public static Vector3 ResolveScale(SceneObject obj)
    {
        if (obj?.scale == null)
        {
            return Vector3.one;
        }

        float x = obj.flip ? -obj.scale.x : obj.scale.x;
        return new Vector3(x, obj.scale.y, obj.scale.z);
    }

    public static Quaternion ResolveRotation(SceneObject obj)
    {
        if (obj?.rotation != null && obj.rotation.HasExplicitRotation())
        {
            return Quaternion.Euler(obj.rotation.x.Value, obj.rotation.y.Value, obj.rotation.z.Value);
        }

        if (obj != null && obj.mu != 0)
        {
            return Quaternion.Euler(0, obj.mu, 0);
        }

        return Quaternion.identity;
    }

    public static void ApplyResolvedTransform(Transform target, SceneObject obj)
    {
        if (target == null)
        {
            return;
        }

        // Apply the final transform values directly so the spawned object's own Transform matches JSON.
        target.position = ResolvePosition(obj.position);
        target.rotation = ResolveRotation(obj);
        target.localScale = ResolveScale(obj);
    }

    private void SetSkybox(string skyboxPath)
    {
        if (string.IsNullOrEmpty(skyboxPath))
        {
            return;
        }

        // Construct full path in StreamingAssets
        string fullPath = Path.Combine(RuntimePaths.ConfigRoot, skyboxPath);
        byte[] imageBytes = ExperimentConfigFiles.ReadAllBytes(fullPath,"skybox");
        {
            try
            {
                // Load the image bytes
                // Create texture with explicit settings for panoramic skyboxes
                Texture2D skyboxTexture = new Texture2D(
                    width: 2,
                    height: 2,
                    textureFormat: TextureFormat.RGBA32,
                    mipChain: false,
                    linear: true
                );

                // Load the image data into the texture
                if (skyboxTexture.LoadImage(imageBytes))
                {
                    ClearRuntimeSkybox();

                    // Create a new material using the skybox shader
                    Shader skyboxShader = Shader.Find("Skybox/Panoramic");
                    if (skyboxShader == null)
                    {
                        Debug.LogError("Could not find Skybox/Panoramic shader!");
                        return;
                    }

                    Material skyboxMaterial = new Material(skyboxShader);
                    skyboxMaterial.mainTexture = skyboxTexture;
                    runtimeSkyboxMaterial = skyboxMaterial;
                    runtimeSkyboxTexture = skyboxTexture;

                    // Apply the skybox material to the scene
                    RenderSettings.skybox = skyboxMaterial;
                    ApplySkyboxToRigCameras();

                    // Force refresh the skybox
                    DynamicGI.UpdateEnvironment();

                    Debug.Log($"Skybox loaded successfully: {skyboxPath}");
                }
                else
                {
                    Debug.LogWarning($"Failed to load skybox texture from: {fullPath}");
                }
            }
            catch (System.Exception e)
            {
                Debug.LogError($"Error loading skybox: {e.Message}");
            }
        }
    }

    private void ApplySkyboxToRigCameras()
    {
        // Legacy faces (especially Up) can override the scene skybox locally.
        // Include inactive faces so later panel-layout changes use the same image.
        foreach (ViewportSetter rig in FindObjectsByType<ViewportSetter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (rig.gameObject.scene != gameObject.scene) continue;
            foreach (Camera camera in rig.GetComponentsInChildren<Camera>(true))
            {
                skyboxCameraFlags[camera] = camera.clearFlags;
                camera.clearFlags = CameraClearFlags.Skybox;
                Skybox local = camera.GetComponent<Skybox>();
                if (local == null) continue;
                cameraSkyboxOverrides[local] = local.enabled;
                local.enabled = false;
            }
        }
    }

    private void OnDestroy()
    {
        StopAllCoroutines();
        foreach (StimulusHeadingReference heading in headingReferences)
            if (heading != null) heading.Cancel();
        headingReferences.Clear();
        NightSkyController.Apply(gameObject, null, null);
        ClearRuntimeSkybox();
    }

    private void ClearRuntimeSkybox()
    {
        if (runtimeSkyboxMaterial != null && RenderSettings.skybox == runtimeSkyboxMaterial)
        {
            RenderSettings.skybox = defaultSkyboxMaterial;
        }

        foreach (var entry in skyboxCameraFlags)
            if (entry.Key != null) entry.Key.clearFlags = entry.Value;
        foreach (var entry in cameraSkyboxOverrides)
            if (entry.Key != null) entry.Key.enabled = entry.Value;
        skyboxCameraFlags.Clear();
        cameraSkyboxOverrides.Clear();

        if (runtimeSkyboxMaterial != null)
        {
            Destroy(runtimeSkyboxMaterial);
            runtimeSkyboxMaterial = null;
        }

        if (runtimeSkyboxTexture != null)
        {
            Destroy(runtimeSkyboxTexture);
            runtimeSkyboxTexture = null;
        }
    }

    // Update SceneConfig and other classes as needed to reflect JSON changes
}

// Update SceneConfig and other classes as needed to reflect JSON changes

[System.Serializable]
public class SceneConfig
{
    public SunConfig sun;
    public RugosityConfig rugosity;
    public bool resetPositionOnStart = true;
    public bool resetRotationOnStart = true;
    public ColorConfig uniformSkyColor;
    public SwarmConfig swarm;
    public HeadingReferenceConfig headingReference;
    public SceneObject[] objects = System.Array.Empty<SceneObject>();
    public bool closedLoopOrientation;
    public bool closedLoopPosition;

    public Vector3 initialPosition;
    public Vector3 initialRotation;

    public bool randomInitialRotation;
    public float? walkingPositionGain;
    public float? walkingOrientationGain;
    public ColorConfig backgroundColor;

    public string skyboxPath;
    public NightSkyConfig nightSky;
    public float windSpeed = 0f;
    public float windDirection = 0f;
    public float aglHeight = 0f;
    public int groundLayerMask = 1;
    public bool autopilotEnabled = false;
    public float autopilotSpeed = 10f;
}

[System.Serializable]
public class SceneObject
{
    public bool enabled = true;
    public string modelPath;
    public string animationClip;
    public float animationSpeed = 1f;
    public bool groundOnTerrain = false;
    public bool useHeadingReference = false;
    public string type;
    public Position position;
    public string material;
    public ModelAppearanceConfig appearance;
    public ScaleConfig scale;
    public RotationConfig rotation;
    public bool flip;

    public float speed;

    public float mu;

    // New field for visual angle
    public float visualAngleDegrees;

    // Include other properties as before
    // Optional: add these for your dynamic cylinder
    public float meanBlueA;
    public float meanBlueB;
    public float switchInterval;

    // Band properties
    public int numberOfInstances;
    public float spawnLengthX;
    public float spawnLengthZ;
    public SpawnGridType gridType;
    public float kappa;
    public float visibleOffDuration;
    public float visibleOnDuration;
    public float boundaryLengthZ;
    public float boundaryLengthX;
    public bool lockBoundaryWithAnimalPosition; // Renamed from moveWithTransform
    public bool lockAgentWithAnimalPosition; // Renamed from agentsMoveWithParent
    public bool prioritizeNumbers;
    public float hexRadius;
    public float sectionLengthZ;
    public float sectionLengthX;
    public float rotationAngle;
}

[System.Serializable]
public class Position
{
    public float radius;
    public float angle;
    public float height;
    public float? x;
    public float? y;
    public float? z;

    public bool HasExplicitCoordinates()
    {
        return x.HasValue && y.HasValue && z.HasValue;
    }
}

[System.Serializable]
public class ScaleConfig
{
    public float x;
    public float y;
    public float z;
}

[System.Serializable]
public class RotationConfig
{
    public float? x;
    public float? y;
    public float? z;

    public bool HasExplicitRotation()
    {
        return x.HasValue && y.HasValue && z.HasValue;
    }
}

[System.Serializable]
public class ColorConfig
{
    public float r;
    public float g;
    public float b;
    public float a;
}
