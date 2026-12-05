using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Spawns and manages generated or CSV-recorded swarms (SimulatedLocust, Bogong dots/moths, or custom .glb models),
/// automatically adapting agent scale and 2D ground elevation between centimetre-scale arenas and metre-scale terrains.
/// </summary>
public class LocustSpawner : MonoBehaviour
{
    public GameObject locustPrefab;

    [Tooltip("The number of locusts to spawn")]
    public int numberOfLocusts = 50;

    [Tooltip("The size of the area in which the locusts will be spawned")]
    public float spawnAreaSize = 200;
    public SwarmSpawnType spawnType;
    private float? sceneSpawnAreaSize;
    internal float SceneSpawnAreaSize => sceneSpawnAreaSize ??= spawnAreaSize;

    private bool HasActiveSceneTerrain()
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
            if (terrain != null && terrain.terrainData != null && terrain.gameObject.scene == gameObject.scene)
                return true;
        return false;
    }

    internal Vector3 SpawnOrigin
    {
        get
        {
            Vector3 center = useSpawnCenter ? spawnCenter : transform.position;
            if (!Is3D())
            {
                if (HasActiveSceneTerrain())
                    center.y = DesktopQuickStart.GroundPosition(new Vector3(center.x, 0f, center.z)).y - 0.25f * (worldUnitsPerMetre / 100f);
                else if (!useSpawnCenter || Mathf.Approximately(spawnCenter.y, 0f))
                    center.y = -0.25f;
            }
            return center;
        }
    }

    [Tooltip("The mu value for the Van Mises distribution in degrees (0 to 360)")]
    [Range(0.0f, 360.0f)]
    [System.NonSerialized] public float? authoredMu;
    [System.NonSerialized] public Quaternion spawnRotation = Quaternion.identity;
    public float mu = 0.0f;

    [Tooltip("The kappa value for the Van Mises distribution (0 to infinity).")]
    public float kappa = 10000f;
    public string directionDistribution = "Legacy";

    [Tooltip("The speed of the locusts")]
    public float locustSpeed = 3.0f;
    public float locustSpeedStdDev;
    public bool periodicBoundary = true;
    [System.NonSerialized] public int RuntimeLayer = -1;
    public int ResolvedLayer => RuntimeLayer >= 0 ? RuntimeLayer : LayerMask.NameToLayer(layerName);
    public string layerName = "LocustLayer";
    public BoundaryManager boundaryManager;

    [Tooltip("2D preserves the historical X/Z swarm. 3D samples a volume and wraps Y when enabled.")]
    public string dimension = "2D";
    public bool useSpawnCenter;
    public Vector3 spawnCenter;
    public bool useSpawnVolume;
    public Vector3 spawnVolumeSize = new Vector3(200f, 200f, 200f);
    public float muElevation;
    public float kappaElevation = 10000f;
    public float boundaryHeight;
    public bool wrapY;
    [Tooltip("ScenePrefab uses the existing prefab. Bogong creates an unlit circular patch or 3D moth at runtime.")]
    public string agentVisual = "ScenePrefab";
    public BogongVisualConfig bogongVisual = new BogongVisualConfig();
    [Tooltip("Render Bogong dots in one draw per swarm/camera. Disable only for reference comparisons.")]
    public bool useBatchedBogongRendering = true;

    public bool animateOnMove;
    public ModelAppearanceConfig modelAppearance;
    [System.NonSerialized] public float? targetSizeMeters;
    public float animationSpeedThreshold = 0.5f;
    public bool loadConfigFromJsonFile = true;

    private readonly System.Collections.Generic.List<GameObject> spawned = new System.Collections.Generic.List<GameObject>();
    public System.Collections.Generic.IReadOnlyList<GameObject> Spawned => spawned;
    public int SpawnRevision { get; private set; }
    internal int PopulationCount => removalOrder == null ? spawned.Count : numberOfLocusts;
    private int[] removalOrder;
    private bool initialized;
    private GameObject batchedVisual;
    private Material sharedAppearance;
    private readonly System.Collections.Generic.List<GameObject> nativeBatches = new System.Collections.Generic.List<GameObject>();
    [System.NonSerialized] public SwarmAgentGroupConfig[] agentGroups;
    [System.NonSerialized] public string trajectoryFile;
    [System.NonSerialized] public SwarmPlaybackConfig playbackSettings;
    [System.NonSerialized] public Transform playbackTarget;
    [System.NonSerialized] public Vector3 playbackOffset;
    [System.NonSerialized] public bool playbackVolumeSpecified;
    [System.NonSerialized] public float worldUnitsPerMetre = 100f;
    private SwarmTrajectoryPlayback playback;
    private GeneratedSwarmMotion generatedMotion;
    private readonly System.Collections.Generic.Dictionary<Camera, Vector2> originalClipPlanes = new System.Collections.Generic.Dictionary<Camera, Vector2>();

    public void OverrideClipPlanes(Camera[] cameras, float? near, float? far)
    {
        foreach (Camera camera in cameras)
        {
            if (!camera.name.StartsWith("Main Camera ")) continue;
            float nearPlane = near ?? camera.nearClipPlane;
            float farPlane = far ?? camera.farClipPlane;
            if (nearPlane <= 0 || farPlane <= nearPlane || float.IsInfinity(farPlane))
                throw new System.ArgumentException("Swarm camera clip planes require a positive near plane and a larger finite far plane (" + camera.name + ").");
        }
        foreach (Camera camera in cameras)
        {
            if (!camera.name.StartsWith("Main Camera ")) continue;
            if (!originalClipPlanes.ContainsKey(camera))
                originalClipPlanes.Add(camera, new Vector2(camera.nearClipPlane, camera.farClipPlane));
            SetClipPlanes(camera, near ?? camera.nearClipPlane, far ?? camera.farClipPlane);
        }
    }

    private static void SetClipPlanes(Camera camera, float near, float far)
    {
        if (near >= camera.farClipPlane) camera.farClipPlane = far;
        camera.nearClipPlane = near;
        camera.farClipPlane = far;
    }

    private void Awake() => RuntimeStatusOverlay.RegisterStatusSource(this);

    private void Start()
    {
        if (initialized) return;
        if (loadConfigFromJsonFile) LoadConfig();
        Rebuild();
    }

    private void LoadConfig()
    {
        TextAsset jsonFile = Resources.Load<TextAsset>("LocustConfig");
        if (jsonFile == null) { Debug.LogWarning("LocustConfig was not found; using scene parameters."); return; }
        JObject config = JObject.Parse(jsonFile.text);
        numberOfLocusts = (int)config["numberOfLocusts"];
        spawnAreaSize = (float)config["spawnAreaSize"];
        mu = (float)config["mu"];
        kappa = (float)config["kappa"];
        locustSpeed = (float)config["locustSpeed"];
    }

    public void PrepareObservation()
    {
        Cleanup();
        initialized = true;
    }

    internal void InitializeRemovalOrder()
    {
        removalOrder = new int[spawned.Count];
        for (int i = 0; i < removalOrder.Length; i++) removalOrder[i] = i;
        var random = ExperimentRandom.ForComponent(this, "shared-swarm-removal");
        for (int i = removalOrder.Length - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (removalOrder[i], removalOrder[j]) = (removalOrder[j], removalOrder[i]);
        }
    }

    internal void ReduceGeneratedPopulationTo(int count)
    {
        if (removalOrder == null || count < 0 || count > numberOfLocusts)
            throw new System.InvalidOperationException("The shared swarm can only remove generated locusts from its initial population.");
        if (count == numberOfLocusts) return;
        for (int i = removalOrder.Length - numberOfLocusts; i < removalOrder.Length - count; i++)
            spawned[removalOrder[i]].SetActive(false);
        numberOfLocusts = count;
        SpawnRevision++;
        if (count != 0) return;
        if (generatedMotion != null) generatedMotion.enabled = false;
        foreach (var batch in nativeBatches)
            if (batch != null) batch.SetActive(false);
    }

    public void Rebuild()
    {
        using (ExperimentRandom.ScopeFor(this, "swarm-initialization"))
        {
            Cleanup();
            initialized = true;
            if (locustPrefab == null && !UsesBogongVisual())
            {
                Debug.LogError("LocustSpawner requires a locust prefab unless agentVisual is Bogong.");
                return;
            }
            if (!string.IsNullOrWhiteSpace(trajectoryFile)) { SpawnPlayback(); return; }
            SpawnLocusts();
        }
    }

    private void Cleanup()
    {
        foreach (var entry in originalClipPlanes)
            if (entry.Key != null) SetClipPlanes(entry.Key, entry.Value.x, entry.Value.y);
        originalClipPlanes.Clear();
        if (playback != null) { playback.enabled = false; Release(playback); playback = null; }
        if (generatedMotion != null) { generatedMotion.enabled = false; Release(generatedMotion); generatedMotion = null; }
        if (batchedVisual != null) { batchedVisual.SetActive(false); Release(batchedVisual); batchedVisual = null; }
        foreach (var batch in nativeBatches)
        {
            if (batch == null) continue;
            batch.GetComponent<StockLocustPlayback>()?.Discard();
            batch.SetActive(false);
            Release(batch);
        }
        nativeBatches.Clear();
        foreach (GameObject locust in spawned)
            if (locust != null) { locust.SetActive(false); Release(locust); }
        spawned.Clear();
        removalOrder = null;
        ModelAppearance.ReleaseMaterial(sharedAppearance);
        sharedAppearance = null;
        SpawnRevision++;
    }

    private void OnDestroy()
    {
        RuntimeStatusOverlay.UnregisterStatusSource(this);
        Cleanup();
    }

    private static void Release(Object obj) { if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj); }

    private void ApplyAgentWorldScale(GameObject agent)
    {
        if (agent == null || UsesBogongVisual()) return;
        if (targetSizeMeters.HasValue && targetSizeMeters.Value > 0f)
        {
            ExternalModelLibrary.ApplyTargetSize(agent, targetSizeMeters, agent.transform.localScale, worldUnitsPerMetre);
            return;
        }
        // Built-in stock prefabs (e.g. SimulatedLocust) are authored at 100 units = 1 metre (cm scale).
        // Scale proportionally when embedded in metre-scale Terrain scenes (worldUnitsPerMetre != 100).
        bool isGlb = locustPrefab != null && locustPrefab.GetComponent<UnityGLTF.InstantiatedGLTFObject>() != null;
        if (!isGlb && worldUnitsPerMetre > 0f && !Mathf.Approximately(worldUnitsPerMetre, 100f))
            agent.transform.localScale *= (worldUnitsPerMetre / 100f);
    }

    private void SpawnLocusts()
    {
        int locustLayer = ResolvedLayer;
        if (locustLayer == -1)
        {
            Debugger.Log("Layer " + layerName + " not found. Defaulting to object's layer.", 2);
            locustLayer = gameObject.layer;
        }
        bool is3D = Is3D();
        bool hasTerrain = !is3D && HasActiveSceneTerrain();
        bool grid = spawnType == SwarmSpawnType.Grid;
        var gridSpeedRandom = grid && locustSpeedStdDev > 0 ? new System.Random(0) : null;
        Vector3 center = SpawnOrigin;
        Vector3 size = useSpawnVolume ? spawnVolumeSize : Vector3.one * spawnAreaSize;
        BoundaryManager bounds = periodicBoundary ? boundaryManager : null;
        Vector2 wrap = bounds != null ? new Vector2(bounds.LengthX, bounds.LengthZ) : Vector2.zero;
        bool hasAgentGroups = agentGroups?.Length > 0;
        int groups = hasAgentGroups ? agentGroups.Length : 1;
        bool bogong = UsesBogongVisual();
        Material sourceAppearance = null;
        bool resolvedSharedAppearance = false;

        for (int groupIndex = 0; groupIndex < groups; groupIndex++)
        {
            var group = hasAgentGroups ? agentGroups[groupIndex] : null;
            int count = group?.count ?? numberOfLocusts;
            bool black = group?.appearance == SwarmAgentAppearance.Black;
            if (!bogong && !black && count > 0 && !resolvedSharedAppearance)
            {
                sharedAppearance = StockLocustAppearance.TryCreateSharedVariant(locustPrefab, modelAppearance, out sourceAppearance);
                resolvedSharedAppearance = true;
            }
            Vector3 groupCenter = center + spawnRotation * (group?.spawnOffset?.ToVector3() ?? Vector3.zero);
            var groupAgents = new GameObject[count];
            var phases = new float[count];
            for (int i = 0; i < count; i++)
            {
                int globalIndex = spawned.Count;
                Vector3 offset = grid ? Vector3.Scale(size, GridOffset(i, count, is3D)) : new Vector3(
                    Random.Range(-size.x / 2f, size.x / 2f),
                    is3D ? Random.Range(-size.y / 2f, size.y / 2f) : 0f,
                    Random.Range(-size.z / 2f, size.z / 2f));
                Vector3 spawnPosition = groupCenter + spawnRotation * offset;
                if (hasTerrain)
                    spawnPosition.y = DesktopQuickStart.GroundPosition(new Vector3(spawnPosition.x, 0f, spawnPosition.z)).y;

                GameObject locust = bogong
                    ? CreateBogongAgent(spawnPosition, globalIndex)
                    : ExternalModelLibrary.InstantiatePrefab(locustPrefab);
                locust.transform.SetPositionAndRotation(spawnPosition, Quaternion.identity);
                ApplyAgentWorldScale(locust);

                if (!bogong && locustPrefab.GetComponent<UnityGLTF.InstantiatedGLTFObject>() != null)
                {
                    ExternalModelLibrary.ConfigureAnimation(locust);
                    if (locust.GetComponent<LocustMover>() == null) locust.AddComponent<LocustMover>();
                }
                spawned.Add(locust);
                groupAgents[i] = locust;
                if (black) StockLocustAppearance.ApplyBlack(locust);
                else if (!bogong && !StockLocustAppearance.ApplySharedVariant(locust, sourceAppearance, sharedAppearance))
                    ModelAppearance.Apply(locust, modelAppearance);
                locust.layer = locustLayer;
                SetLayerRecursively(locust.transform, locustLayer);
                locust.transform.localRotation = grid
                    ? Quaternion.Euler(is3D ? muElevation : 0f, mu + 360f * i / count, 0f)
                    : GenerateSwarmRotation();
                LocustMover mover = locust.GetComponent<LocustMover>();
                if (mover != null)
                {
                    mover.speed = GeneratedSwarmMotion.SampleSpeed(locustSpeed, locustSpeedStdDev, gridSpeedRandom);
                    mover.boundaryManager = bounds;
                }
                locust.name = layerName + "_Locust_" + globalIndex;
                locust.tag = "SimulatedLocust";
                AnimateOnMove.ConfigureHierarchy(locust, locust.transform, animateOnMove, animationSpeedThreshold, wrap);
                if (locust.GetComponent<Animator>() != null)
                    phases[i] = grid ? (float)i / count : Random.value;
            }

            if (bogong) continue;
            var batch = NativeLocustBatchRenderer.TryCreate(transform, locustLayer, locustPrefab, groupAgents, phases);
            if (batch != null) nativeBatches.Add(batch);
            if (batch != null && batch.GetComponent<StockLocustPlayback>()?.UsesCache == true) continue;
            for (int i = 0; i < count; i++)
            {
                var animator = groupAgents[i].GetComponent<Animator>();
                if (animator != null) animator.Play(animator.GetCurrentAnimatorStateInfo(0).fullPathHash, -1, phases[i]);
            }
        }
        BuildBatch(locustLayer);
        if (spawned.Count > 0)
        {
            generatedMotion = gameObject.AddComponent<GeneratedSwarmMotion>();
            bool stockAnimation = animateOnMove && locustPrefab != null &&
                Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog")?.Find("SimulatedLocust") == locustPrefab;
            generatedMotion.Configure(spawned, bounds, stockAnimation);
        }
    }

    private static Vector3 GridOffset(int index, int count, bool is3D)
    {
        int layers = is3D ? Mathf.CeilToInt(Mathf.Pow(count, 1f / 3f)) : 1;
        int layer = GridGroup(ref index, ref count, layers);
        int rows = Mathf.CeilToInt(Mathf.Sqrt(count));
        int row = GridGroup(ref index, ref count, rows);
        return new Vector3((index + .5f) / count - .5f, (layer + .5f) / layers - .5f, (row + .5f) / rows - .5f);
    }

    private static int GridGroup(ref int index, ref int count, int groups)
    {
        int shortSize = count / groups;
        int longGroups = count % groups;
        int longEnd = longGroups * (shortSize + 1);
        int group = index < longEnd ? index / (shortSize + 1) : longGroups + (index - longEnd) / shortSize;
        index -= group * shortSize + Mathf.Min(group, longGroups);
        count = shortSize + (group < longGroups ? 1 : 0);
        return group;
    }

    private void BuildBatch(int locustLayer)
    {
        if (UsesBogongVisual() && (useBatchedBogongRendering || UsesMothVisual()) && spawned.Count > 0)
        {
            batchedVisual = new GameObject(layerName + "_BogongBatch");
            batchedVisual.layer = locustLayer;
            batchedVisual.transform.SetParent(transform, false);
            batchedVisual.AddComponent<BogongSwarmRenderer>().Configure(spawned, bogongVisual, worldUnitsPerMetre);
        }
    }

    private GameObject GrowPlaybackPool()
    {
        GameObject agent = UsesBogongVisual() ? CreateBogongAgent(Vector3.zero, spawned.Count) : ExternalModelLibrary.InstantiatePrefab(locustPrefab);
        ApplyAgentWorldScale(agent);
        if (!UsesBogongVisual() && locustPrefab.GetComponent<UnityGLTF.InstantiatedGLTFObject>() != null) ExternalModelLibrary.ConfigureAnimation(agent);
        if (!UsesBogongVisual()) ModelAppearance.Apply(agent, modelAppearance);
        agent.name = layerName + "_ID_pool"; agent.tag = "SimulatedLocust";
        int layer = ResolvedLayer; if (layer < 0) layer = gameObject.layer;
        SetLayerRecursively(agent.transform, layer);
        foreach (LocustMover mover in agent.GetComponentsInChildren<LocustMover>(true)) mover.enabled = false;
        agent.SetActive(false); spawned.Add(agent);
        return agent;
    }

    private void SpawnPlayback()
    {
        SwarmTrajectoryData data = SwarmTrajectoryData.Load(ExperimentConfigFiles.Resolve(trajectoryFile));
        int layer = ResolvedLayer;
        if (layer < 0) layer = gameObject.layer;
        numberOfLocusts = data.Tracks.Length;
        for (int i = 0; i < data.Tracks.Length; i++)
        {
            GameObject agent = UsesBogongVisual() ? CreateBogongAgent(Vector3.zero, i) : ExternalModelLibrary.InstantiatePrefab(locustPrefab);
            ApplyAgentWorldScale(agent);
            if (!UsesBogongVisual() && locustPrefab.GetComponent<UnityGLTF.InstantiatedGLTFObject>() != null) ExternalModelLibrary.ConfigureAnimation(agent);
            if (!UsesBogongVisual()) ModelAppearance.Apply(agent, modelAppearance);
            agent.name = layerName + "_ID_" + data.Tracks[i].id;
            agent.tag = "SimulatedLocust";
            SetLayerRecursively(agent.transform, layer);
            foreach (LocustMover mover in agent.GetComponentsInChildren<LocustMover>(true)) mover.enabled = false;
            spawned.Add(agent);
        }
        if (boundaryManager != null)
        {
            float scale = worldUnitsPerMetre / (playbackSettings?.dataUnitsPerMetre ?? 1f);
            Vector3 size = playbackVolumeSpecified ? spawnVolumeSize : data.Bounds.size * scale;
            boundaryManager.boundaryLengthX = Mathf.Max(.01f * worldUnitsPerMetre, size.x);
            boundaryManager.boundaryLengthZ = Mathf.Max(.01f * worldUnitsPerMetre, size.z);
            boundaryManager.boundaryHeight = Mathf.Max(.01f * worldUnitsPerMetre, size.y);
            boundaryManager.wrapY = true;
            boundaryManager.useCenterOverride = true;
            boundaryManager.centerOverride = (playbackTarget != null ? playbackTarget.position : transform.position) + playbackOffset;
            boundaryManager.followTarget = playbackSettings?.centerOnAnimal == false ? null : playbackTarget;
            boundaryManager.followOffset = playbackOffset;
            boundaryManager.referenceRotation = spawnRotation * Quaternion.Euler(0, playbackSettings?.yawOffsetDegrees ?? 0, 0);
        }
        playback = gameObject.AddComponent<SwarmTrajectoryPlayback>();
        playback.Configure(data, playbackSettings, spawned, playbackTarget, boundaryManager, playbackOffset, spawnRotation, worldUnitsPerMetre,
            GrowPlaybackPool, () => SpawnRevision++);
        BuildBatch(layer);
    }

    internal bool Is3D() => string.Equals(dimension, "3D", System.StringComparison.OrdinalIgnoreCase);
    private bool UsesBogongVisual() => string.Equals(agentVisual, "Bogong", System.StringComparison.OrdinalIgnoreCase);
    private bool UsesMothVisual() => string.Equals(bogongVisual?.shape, "Moth", System.StringComparison.OrdinalIgnoreCase);

    private GameObject CreateBogongAgent(Vector3 position, int index)
    {
        if (useBatchedBogongRendering || UsesMothVisual())
        {
            var root = new GameObject(layerName + "_Bogong_" + index);
            root.transform.position = position;
            root.AddComponent<LocustMover>();
            return root;
        }
        GameObject agent = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Collider collider = agent.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        agent.AddComponent<LocustMover>();
        agent.transform.position = position;
        agent.name = layerName + "_Bogong_" + index;
        Bogong bogong = agent.AddComponent<Bogong>();
        bogong.Configure(bogongVisual ?? new BogongVisualConfig());
        return agent;
    }

    private void SetLayerRecursively(Transform parent, int layer)
    {
        parent.gameObject.layer = layer;
        foreach (Transform child in parent)
            SetLayerRecursively(child, layer);
    }

    private Quaternion GenerateVanMisesRotation(float muAngle, float kappaValue)
    {
        if (string.Equals(directionDistribution, "VonMises", System.StringComparison.OrdinalIgnoreCase))
            return Quaternion.Euler(0, CircularDirectionDistribution.Sample(muAngle, kappaValue), 0);
        if (kappaValue <= 0) kappaValue = 0.0001f;
        else if (kappaValue >= 10000) return Quaternion.Euler(0, muAngle, 0);
        float angle = VanMisesDistribution.Generate(Mathf.Deg2Rad * muAngle, kappaValue);
        return Quaternion.Euler(0, angle * Mathf.Rad2Deg, 0);
    }

    private Quaternion GenerateSwarmRotation()
    {
        Quaternion yaw = GenerateVanMisesRotation(mu, kappa);
        if (!Is3D()) return yaw;
        float elevation = muElevation;
        if (string.Equals(directionDistribution, "VonMises", System.StringComparison.OrdinalIgnoreCase))
            elevation = CircularDirectionDistribution.Sample(muElevation, kappaElevation);
        else if (kappaElevation <= 0) elevation = Random.Range(-90f, 90f);
        else if (kappaElevation < 10000f)
            elevation = VanMisesDistribution.Generate(Mathf.Deg2Rad * muElevation, kappaElevation) * Mathf.Rad2Deg;
        return Quaternion.Euler(elevation, yaw.eulerAngles.y, 0f);
    }
}

public static class VanMisesDistribution
{
    public static float Generate(float mu, float kappa)
    {
        float s = 0.5f / kappa;
        float r = s + Mathf.Sqrt(1 + s * s);

        while (true)
        {
            float u1 = Random.value;
            float z = Mathf.Cos(Mathf.PI * u1);
            float f = (1 + r * z) / (r + z);
            float c = kappa * (r - f);
            float u2 = Random.value;

            if (u2 < c)
            {
                float u3 = Random.value;
                float sign = (u3 > 0.5f) ? 1.0f : -1.0f;
                return mu + sign * Mathf.Acos(f);
            }
            else if (u2 <= c + Mathf.Exp(-kappa))
            {
                float u3 = Random.value;
                return mu + Mathf.PI * (2 * u3 - 1);
            }
        }
    }
}
