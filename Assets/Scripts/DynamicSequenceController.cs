using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using InSceneSequence;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

/// <summary>
/// Per-rig trial sequencer for Choice_desync / DynamicChoice assays, supporting
/// time and spatial-area triggers, adaptive staircases, color swaps, Ant PathGround,
/// custom .glb models, heading-referenced stimuli/triggers, and per-rig skyboxes.
/// </summary>
public partial class DynamicSequenceController : MonoBehaviour, IInSceneSequencer
{
#pragma warning disable CS0649
    [Serializable]
    private class DesignFile
    {
        public double sessionSeconds = 0;
        public string groundAppearance;
        public int seed = -1;
        public int repetitions = 1;
        public bool sync = true;
        public Step intertrial;
        public Step[] steps;
        public float size = 1.5f;
        public float[] boxSize;
        public AdaptiveDecisionConfig adaptiveDecision;
    }
#pragma warning restore CS0649

    [Serializable]
    private class AdaptiveDecisionConfig
    {
        public bool enabled = false;
        public float startGray = 0.5f;
        public float grayStep = 0.05f;
        public int controlEvery = 5;
        public float noBarControlSeconds = 20f;
    }

    [Serializable]
    private class Step
    {
        public bool resetPositionOnStart = true;
        public bool resetRotationOnStart = true;
        public PathGroundConfig pathGround;
        public string name = "";
        public Trigger trigger;
        public SceneObjectSpec[] objects;
        public CameraSpec[] camera;
        public string skybox;
        public string[] resetVR;
        public bool closedLoopOrientation;
        public bool closedLoopPosition;
        public Vector3 initialPosition = Vector3.zero;
        public Vector3 initialRotation = Vector3.zero;
        public bool randomInitialRotation = false;
        public float swapAfterSeconds = 0f;
    }

    [Serializable]
    public class Trigger
    {
        public string type;
        public float seconds;
        public string areaTag;
        public string vrId;
        public string shape = "box";
        public float size = 1.5f;
        public float[] boxSize;
        public float radius;
        public float height;
        public float timeoutSeconds = 0f;
        public bool triggerOnExit = false;
        public bool advanceOnTrigger = true;
    }

    [Serializable]
    public class SceneObjectSpec
    {
        public bool enabled = true;
        public string modelPath;
        public string animationClip;
        public float animationSpeed = 1f;
        public float? targetSizeMeters;
        public bool enableCollider = false;
        public bool groundOnTerrain = false;
        public bool lockAgentWithAnimalPosition = false;
        public bool useHeadingReference = false;
        public string headingReferenceId = "";
        public ModelAppearanceConfig appearance;
        public string type;
        public Polar polar;
        public Scale scale;
        public string material;
        public float[] color;
        public float[] swapColor;
        public bool flip;
        public float visualAngleDegrees;

        public bool randomInitialRotation = false;
        public float mu = 0f;

        public string prefab;
        public float[] pos;
        public float[] rot;
        public string mat;
        public string role;
    }

    [Serializable]
    public class Polar
    {
        public float radius, angle, height;
    }

    [Serializable]
    public class Scale
    {
        public float x, y, z;
    }

    [Serializable]
    public class CameraSpec
    {
        public string vrId;
        public CameraClearFlags clearFlags = CameraClearFlags.SolidColor;
        public float[] bgColor;
    }

    private class RigState
    {
        public string id;
        public Transform rig;
        public List<Step> steps;
        public int index = -1;
        public int loopCount = 0;
        public int cumulativeStep = 0;
        public Transform container;
        public Coroutine routine;
        public float adaptiveGray;
        public int adaptiveTrialCount = 0;
    }

    private class AreaWaitResult
    {
        public bool Triggered;
        public int TriggeredObjectIndex = -1;
        public bool TimedOut;
    }

    private class SpawnedObject
    {
        public SceneObjectSpec Spec;
        public Renderer Renderer;
        public Renderer[] Renderers;
    }

    private DesignFile designFile;
    private List<Step> orderedSteps;
    private readonly Dictionary<string, Transform> players = new();
    private readonly Dictionary<string, RigState> rigStates = new();
    private readonly Dictionary<string, Material> rigSkyboxMaterials = new();
    private readonly Dictionary<string, Texture2D> rigSkyboxTextures = new();

    [Header("Drag every prefab that can appear in a step")]
    public GameObject[] prefabs;

    [Header("Drag every material that can appear in a step")]
    public Material[] materials;

    [Header("Sequencer")]
    [Tooltip("If true, when a rig reaches the end of its sequence it will loop from the start.")]
    public bool loopSequence = true;

    private readonly Dictionary<string, GameObject> prefabDict = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Material> materialDict = new(StringComparer.OrdinalIgnoreCase);

    private void Awake()
    {
        if (prefabs != null)
            foreach (var p in prefabs)
                if (p != null) prefabDict[p.name] = p;
        if (materials != null)
            foreach (var m in materials)
                if (m != null) materialDict[m.name] = m;
    }

    public void InitializeScene(Dictionary<string, object> parameters)
    {
        string design = parameters != null && parameters.TryGetValue("design", out var p)
            ? p.ToString()
            : "dynamicSequenceDesign.json";

        CleanupScene();
        if (ExperimentPhases.IsPhase(parameters))
        {
            designFile = ExperimentPhases.Read(parameters).ToObject<DesignFile>();
            orderedSteps = IsAdaptiveDecisionEnabled() ? new List<Step>() : BuildOrdered(designFile, null);
        }
        else LoadDesign(design);
        InitializePilotSession();
        CachePlayers();
        InitRigStates();

        foreach (var state in rigStates.Values)
            state.routine = StartCoroutine(RunRigSequence(state));
    }

    public void CleanupScene()
    {
        EndPilotSession("scene-cleanup");
        pilotRandom = null;
        pilotAppearance = null;
        StopAllCoroutines();
        ReleaseRigSkyboxes();
        foreach (var state in rigStates.Values)
            if (state.container != null) { state.container.gameObject.SetActive(false); Destroy(state.container.gameObject); }
        rigStates.Clear();
    }

    private void ReleaseRigSkyboxes()
    {
        foreach (var rig in players.Values)
        {
            if (rig == null) continue;
            foreach (var sky in rig.GetComponentsInChildren<Skybox>(true))
                sky.enabled = false;
        }
        foreach (var mat in rigSkyboxMaterials.Values)
            if (mat != null) Destroy(mat);
        foreach (var tex in rigSkyboxTextures.Values)
            if (tex != null) Destroy(tex);
        rigSkyboxMaterials.Clear();
        rigSkyboxTextures.Clear();
    }

    private void OnDestroy() => CleanupScene();

    public void AdvanceStep(Dictionary<string, object> parameters)
    {
        if (ExperimentPhases.IsPhase(parameters)) InitializeScene(parameters);
    }

    private void LoadDesign(string file)
    {
        designFile = JsonConvert.DeserializeObject<DesignFile>(ExperimentConfigFiles.ReadAllText(file, "design"));
        orderedSteps = IsAdaptiveDecisionEnabled() ? new List<Step>() : BuildOrdered(designFile, null);
    }

    private bool IsAdaptiveDecisionEnabled() =>
        designFile?.adaptiveDecision != null && designFile.adaptiveDecision.enabled;

    private List<Step> BuildOrdered(DesignFile design, int? seedOverride)
    {
        int seed = pilotRandom != null ? pilotRandom.Next() : seedOverride ?? design.seed;
        var rng = new System.Random(seed < 0 ? ExperimentRandom.NextSeed("dynamic-choice-order") : seed);
        var list = new List<Step>();

        for (int rep = 0; rep < design.repetitions; ++rep)
        {
            var trials = new List<Step>(design.steps ?? Array.Empty<Step>());
            for (int n = trials.Count; n > 1; --n)
            {
                int k = rng.Next(n);
                (trials[k], trials[n - 1]) = (trials[n - 1], trials[k]);
            }

            foreach (var t in trials)
            {
                if (design.intertrial != null)
                    list.Add(design.intertrial);
                list.Add(t);
            }
        }
        return list;
    }

    private void CachePlayers()
    {
        players.Clear();
        foreach (var dl in FindObjectsByType<DataLogger>(FindObjectsSortMode.None))
        {
            int index = RuntimeRigRegistry.ParseIndex(dl.name);
            if (index > 0 && dl.gameObject.scene == gameObject.scene && dl.GetComponent<ClosedLoop>() != null)
                players["VR" + index] = dl.transform;
        }
    }

    private void InitRigStates()
    {
        float startGray = designFile?.adaptiveDecision != null ? designFile.adaptiveDecision.startGray : 0.5f;

        foreach (var kv in players)
        {
            var container = new GameObject($"Rig_{kv.Key}_Objects").transform;
            container.gameObject.AddComponent<RecordedWorldStateTarget>().Key = "dynamic:" + kv.Key;
            container.SetParent(transform);

            rigStates[kv.Key] = new RigState
            {
                id = kv.Key,
                rig = kv.Value,
                steps = new List<Step>(orderedSteps),
                container = container,
                adaptiveGray = Mathf.Clamp01(startGray)
            };
        }
    }

    private IEnumerator RunRigSequence(RigState state)
    {
        if (IsAdaptiveDecisionEnabled())
        {
            yield return RunAdaptiveSequence(state);
            yield break;
        }

        while (true)
        {
            state.index++;
            if (state.index >= state.steps.Count)
            {
                if (loopSequence)
                {
                    if (designFile != null)
                        state.steps = BuildOrdered(designFile, ExperimentRandom.NextSeed("dynamic-reshuffle:" + state.id));
                    state.loopCount++;
                    state.index = -1;
                    continue;
                }
                yield break;
            }

            var step = state.steps[state.index];
            if (pilotActive && state.index == 0) PilotBlockStarted(state);
            yield return RunSingleStep(state, step, null, null);
        }
    }

    private IEnumerator RunAdaptiveSequence(RigState state)
    {
        var cfg = designFile.adaptiveDecision;

        while (true)
        {
            if (designFile.intertrial != null)
            {
                state.index++;
                var intertrialStep = CloneStep(designFile.intertrial);
                intertrialStep.name = $"{designFile.intertrial.name}_adaptive";
                yield return RunSingleStep(state, intertrialStep, null, null);
            }

            state.adaptiveTrialCount++;
            bool isControlTrial = cfg.controlEvery > 0 && state.adaptiveTrialCount % cfg.controlEvery == 0;

            string blackSideAtTrialStart;
            Step trialStep = isControlTrial
                ? BuildAdaptiveControlStep(state, cfg, out blackSideAtTrialStart)
                : BuildAdaptiveNormalStep(state, out blackSideAtTrialStart);

            state.index++;
            var areaResult = new AreaWaitResult();
            yield return RunSingleStep(
                state,
                trialStep,
                areaResult,
                () => LogAdaptiveTrialStart(state, state.adaptiveGray, blackSideAtTrialStart)
            );

            if (isControlTrial || !areaResult.Triggered || areaResult.TriggeredObjectIndex < 0)
                continue;

            if (trialStep.objects == null || areaResult.TriggeredObjectIndex >= trialStep.objects.Length)
                continue;

            string role = trialStep.objects[areaResult.TriggeredObjectIndex].role ?? "";
            if (string.Equals(role, "black", StringComparison.OrdinalIgnoreCase))
                state.adaptiveGray = Mathf.Clamp01(state.adaptiveGray - cfg.grayStep);
            else if (string.Equals(role, "gray", StringComparison.OrdinalIgnoreCase))
                state.adaptiveGray = Mathf.Clamp01(state.adaptiveGray + cfg.grayStep);
        }
    }

    private IEnumerator RunSingleStep(RigState state, Step step, AreaWaitResult areaResult, Action onStepStarted)
    {
        foreach (Transform child in state.container)
        {
            child.gameObject.SetActive(false);
            child.gameObject.AddComponent<RecordedPendingDestroy>();
            Destroy(child.gameObject);
        }

        var clearedTarget = state.container.GetComponent<RecordedWorldStateTarget>();
        if (clearedTarget != null) { clearedTarget.Configuration = null; clearedTarget.Invalidate(); }
        yield return null;

        if (TickPilotSession()) yield break;
        ResetVR(state.id, step);
        var stateTarget = state.container.GetComponent<RecordedWorldStateTarget>();
        if (stateTarget != null) { stateTarget.Configuration = CaptureStepConfiguration(step); stateTarget.Invalidate(); }
        float stepStartTime = Time.time;
        var spawned = SpawnObjects(state.id, step.objects, state.container);
        if (step.pathGround != null)
            PathGround.Create(state.container, ResolveChoiceLayer(state.id), step.pathGround, pilotAppearance);

        ApplyCameraSettings(state.id, step.camera);
        ApplyRigSkybox(state.id, step.skybox);
        ApplyClosedLoopFlags(state.id, step);

        state.rig.GetComponent<DataLogger>()?.SetStep(state.index, step.name, state.loopCount, state.cumulativeStep);
        PilotStepStarted(state, step);
        onStepStarted?.Invoke();

        if (step.swapAfterSeconds > 0f && spawned.Count > 0)
            StartCoroutine(SwapAfterDelay(state, step, spawned, stepStartTime));

        if (step.trigger == null)
        {
            Debug.LogWarning($"[DynamicSequence] {state.id} step {step.name} missing trigger -> advancing immediately");
        }
        else if (step.trigger.type == "time")
        {
            if (pilotActive)
            {
                double end = PilotNow + step.trigger.seconds;
                while (PilotNow < end) yield return null;
            }
            else yield return new WaitForSeconds(step.trigger.seconds);
        }
        else
        {
            if (areaResult == null)
                areaResult = new AreaWaitResult();
            yield return WaitForArea(state, step, areaResult);
        }

        if (TickPilotSession()) yield break;
        PilotStepEnded(state, step, areaResult);
        state.cumulativeStep++;
    }

    private JObject CaptureStepConfiguration(Step step)
    {
        var configuration = ReplayConfigurationJson.Capture(step);
        configuration["sync"] = designFile == null || designFile.sync;
        if (step.pathGround != null)
            configuration["pathGroundAppearance"] = ReplayConfigurationJson.Capture(pilotAppearance);
        return configuration;
    }

    public Transform RecreateRecordedStep(string vrId, JObject recordedStep, Transform parent, Transform trackedRig)
    {
        var step = recordedStep.ToObject<Step>();
        if (trackedRig != null) players[vrId] = trackedRig;
        var container = new GameObject("Rig_" + vrId + "_Objects").transform;
        container.SetParent(parent, false);
        var target = container.gameObject.AddComponent<RecordedWorldStateTarget>();
        target.Key = "dynamic:" + vrId;
        target.Configuration = (JObject)recordedStep.DeepClone();
        SpawnObjects(vrId, step.objects, container);
        if (step.pathGround != null)
        {
            var appearance = recordedStep["pathGroundAppearance"]?.ToObject<PathGroundAppearance>()
                ?? throw new InvalidDataException("Recorded pilot ground appearance is missing.");
            PathGround.Create(container, ResolveChoiceLayer(vrId), step.pathGround, appearance);
        }
        ApplyCameraSettings(vrId, step.camera);
        bool perRigReplay = recordedStep?["sync"] != null ? !(bool)recordedStep["sync"] : (designFile != null ? !designFile.sync : true);
        ApplyRigSkybox(vrId, step.skybox, archive: false, perRigOverride: perRigReplay);
        return container;
    }

    private HeadingReferenceResult ResolveSpecHeadingReference(string vrId, SceneObjectSpec obj)
    {
        if (obj == null || !players.TryGetValue(vrId, out var observer) || observer == null) return null;
        if (ReplayExecutionContext.Active)
        {
            ClosedLoop replayRig = observer.GetComponent<ClosedLoop>();
            return replayRig != null ? ReplayExecutionContext.Heading(replayRig) : null;
        }
        if (!string.IsNullOrWhiteSpace(obj.headingReferenceId) && MainController.Instance != null)
            return MainController.Instance.ResolveHeadingReference(observer.gameObject, obj.headingReferenceId);
        return obj.useHeadingReference ? observer.GetComponent<StimulusHeadingReference>()?.Result : null;
    }

    private bool ResolveSpecPrefab(SceneObjectSpec obj, out GameObject prefab)
    {
        prefab = null;
        if (obj == null) return false;
        if (!string.IsNullOrWhiteSpace(obj.modelPath))
        {
            prefab = ExternalModelLibrary.GetPrefab(obj.modelPath);
            return prefab != null;
        }
        string prefabName = string.IsNullOrEmpty(obj.type) ? obj.prefab : obj.type;
        if (string.IsNullOrEmpty(prefabName)) return false;
        if (prefabDict.TryGetValue(prefabName, out prefab) && prefab != null) return true;
        var catalog = Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog");
        prefab = catalog != null ? catalog.Find(prefabName) : null;
        if (prefab != null) return true;
        if (ExternalModelLibrary.TryGetSimpleShapePrefab(prefabName, out prefab)) return true;
        Debug.LogWarning($"Prefab '{prefabName}' missing");
        return false;
    }

    private List<SpawnedObject> SpawnObjects(string vrId, SceneObjectSpec[] specs, Transform parent)
    {
        var spawned = new List<SpawnedObject>();
        if (specs == null) return spawned;

        foreach (var obj in specs)
        {
            if (obj == null || !obj.enabled) continue;
            if (!ResolveSpecPrefab(obj, out GameObject prefab)) continue;

            int vrIndex = RuntimeRigRegistry.ParseIndex(vrId);
            string layerName = $"ChoiceVR{vrIndex}";
            int layerId = ResolveChoiceLayer(vrId);
            if (layerId < 0) throw new InvalidOperationException("No isolated stimulus layer is allocated for " + vrId);

            Vector3 position = obj.polar != null ? PolarToXZ(obj.polar) : ToVector3(obj.pos);
            Quaternion rotation = obj.randomInitialRotation
                ? Quaternion.Euler(0, UnityEngine.Random.Range(0f, 360f), 0)
                : obj.rot != null && obj.rot.Length >= 3 ? Quaternion.Euler(ToVector3(obj.rot)) : Quaternion.Euler(0, obj.mu, 0);

            bool isCustomGlb = !string.IsNullOrWhiteSpace(obj.modelPath);
            GameObject instance = ExternalModelLibrary.InstantiatePrefab(prefab, parent);
            instance.transform.SetPositionAndRotation(position, rotation);

            if (isCustomGlb || !string.IsNullOrWhiteSpace(obj.animationClip) || obj.animationSpeed != 1f)
                ExternalModelLibrary.ConfigureAnimation(instance, obj.animationClip, obj.animationSpeed);

            HeadingReferenceResult reference = ResolveSpecHeadingReference(vrId, obj);
            bool hasObserver = players.TryGetValue(vrId, out var observer) && observer != null;

            if (obj.lockAgentWithAnimalPosition && hasObserver)
            {
                if (reference != null)
                    StimulusHeadingReference.RotateStimulus(instance.transform, Vector3.zero, reference);
                ChoicePlanarAnchor.Place(instance.transform, observer);
            }
            else if (reference != null && hasObserver)
            {
                instance.transform.position += observer.position;
                StimulusHeadingReference.RotateStimulus(instance.transform, observer.position, reference);
            }

            if (vrIndex >= 1 && vrIndex <= 4)
            {
                try { instance.tag = layerName; } catch (UnityException) { instance.tag = "Untagged"; }
            }
            else instance.tag = "Untagged";
            SetLayerRecursively(instance, layerId);

            Vector3 scale = obj.scale != null
                ? new Vector3(obj.scale.x, obj.scale.y, obj.scale.z)
                : instance.transform.localScale;
            if (obj.flip)
                scale.x *= -1;
            instance.transform.localScale = scale;

            if (obj.targetSizeMeters.HasValue && obj.targetSizeMeters.Value > 0f)
                ExternalModelLibrary.ApplyTargetSize(instance, obj.targetSizeMeters, scale, SwarmConfiguration.SceneUnitsPerMetre(gameObject));

            if (isCustomGlb && obj.enableCollider)
                ExternalModelLibrary.EnsureMeshColliders(instance, true);

            if (obj.groundOnTerrain)
                ExternalModelLibrary.GroundInstanceOnTerrain(instance, alignMeshBottom: isCustomGlb);

            Renderer[] allRenderers = instance.GetComponentsInChildren<Renderer>(true);
            Renderer rend = allRenderers.Length > 0 ? allRenderers[0] : null;
            foreach (var childRenderer in allRenderers)
            {
                string matName = !string.IsNullOrEmpty(obj.material) ? obj.material : obj.mat;
                materialDict.TryGetValue(matName ?? "", out var mat);
                if (mat == null && obj.color == null) continue;
                Material instanceMaterial = RuntimeMaterialOwner.Assign(childRenderer, mat ?? childRenderer.sharedMaterial);
                if (obj.color != null && obj.color.Length >= 3 && instanceMaterial != null)
                    instanceMaterial.color = ToColor(obj.color);
            }

            if (obj.appearance != null)
                ModelAppearance.Apply(instance, obj.appearance);

            ScaleWithDistance swd = instance.GetComponent<ScaleWithDistance>();
            if (obj.visualAngleDegrees > 0f && swd == null)
                swd = instance.AddComponent<ScaleWithDistance>();

            if (swd != null)
            {
                if (obj.visualAngleDegrees <= 0f)
                {
                    swd.enabled = false;
                }
                else
                {
                    swd.visualAngleDegrees = obj.visualAngleDegrees;
                    if (hasObserver) swd.playerCamera = observer;
                    swd.CaptureBaseline();
                    swd.enabled = true;
                }
            }

            spawned.Add(new SpawnedObject
            {
                Spec = obj,
                Renderer = rend,
                Renderers = allRenderers
            });
        }

        return spawned;
    }

    private static int ResolveChoiceLayer(string vrId)
    {
        int index = RuntimeRigRegistry.ParseIndex(vrId);
        int layer = LayerMask.NameToLayer("ChoiceVR" + index);
        return layer >= 0 ? layer : RuntimeRigRegistry.StimulusLayer(index);
    }

    private static void SetLayerRecursively(GameObject root, int layer)
    {
        root.layer = layer;
        foreach (Transform child in root.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    private void ApplyCameraSettings(string vrId, CameraSpec[] specs)
    {
        if (specs == null || !players.TryGetValue(vrId, out var rig))
            return;

        var selected = specs.Where(spec => spec != null && spec.vrId == vrId).ToArray();
        // Original designs repeat one shared appearance for VR1–VR4. Preserve
        // saved files while extending that uniform appearance to additional rigs.
        // Mixed or partial per-rig lists remain explicit; never guess their intent.
        if (selected.Length == 0 && UniformLegacyCameraSettings(specs))
            selected = new[] { specs[0] };

        foreach (var spec in selected)
            foreach (var cam in rig.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = spec.clearFlags;
                if (spec.bgColor != null && spec.bgColor.Length >= 3)
                    cam.backgroundColor = ToColor(spec.bgColor);
            }
    }

    private static bool UniformLegacyCameraSettings(CameraSpec[] specs)
    {
        if (specs.Length != 4 || specs.Any(spec => spec == null)) return false;
        if (!Enumerable.Range(1, 4).All(index => specs.Count(spec => spec.vrId == "VR" + index) == 1)) return false;
        var first = specs[0];
        return specs.All(spec => spec.clearFlags == first.clearFlags &&
            (spec.bgColor == null ? first.bgColor == null :
                first.bgColor != null && spec.bgColor.SequenceEqual(first.bgColor)));
    }

    private void ApplyClosedLoopFlags(string vrId, Step s)
    {
        if (players.TryGetValue(vrId, out var rig))
        {
            foreach (var cl in rig.GetComponentsInChildren<ClosedLoop>())
            {
                cl.SetClosedLoopOrientation(s.closedLoopOrientation);
                cl.SetClosedLoopPosition(s.closedLoopPosition);
            }
        }
    }

    private void ResetVR(string vrId, Step step)
    {
        if (!players.TryGetValue(vrId, out var rig))
            return;

        Quaternion initialRotation = step.randomInitialRotation
            ? Quaternion.Euler(step.initialRotation.x, UnityEngine.Random.Range(0f, 360f), step.initialRotation.z)
            : Quaternion.Euler(step.initialRotation);

        ClosedLoop cl = rig.GetComponent<ClosedLoop>();
        if (cl != null)
            cl.ApplyStartPose(step.initialPosition, initialRotation, step.resetPositionOnStart, step.resetRotationOnStart);
    }

    private void ApplyRigSkybox(string vrId, string skyboxName, bool archive = true, bool? perRigOverride = null)
    {
        if (string.IsNullOrEmpty(skyboxName))
        {
            if (players.TryGetValue(vrId, out var rigTransform) && rigTransform != null)
            {
                foreach (var localSky in rigTransform.GetComponentsInChildren<Skybox>(true))
                    localSky.enabled = false;
            }
            return;
        }

        bool perRig = perRigOverride ?? (designFile != null && !designFile.sync);
        Material resolvedMaterial = Resources.Load<Material>(skyboxName);

        if (resolvedMaterial == null)
        {
            if (!perRig && archive && !ReplayExecutionContext.Active)
            {
                NightSkyController.Apply(gameObject, null, skyboxName);
                return;
            }

            byte[] bytes = null;
            if (ReplayExecutionContext.Active)
            {
                try
                {
                    bytes = ExperimentConfigFiles.ReadAllBytes(skyboxName, "skybox");
                }
                catch (FileNotFoundException) when (!perRig && RenderSettings.skybox != null)
                {
                    // Synchronized skybox already restored from Skyboxes/<id>.png by ReplayEnvironmentLoader.
                    return;
                }
            }
            else
            {
                string resolvedPath = ExperimentConfigFiles.Resolve(skyboxName);
                if (File.Exists(resolvedPath))
                {
                    bytes = archive
                        ? ExperimentConfigFiles.ReadAllBytes(skyboxName, "skybox")
                        : File.ReadAllBytes(resolvedPath);
                }
            }

            if (bytes != null)
            {
                Shader shader = Resources.Load<Shader>("NightSky/Panorama");
                if (shader != null)
                {
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                    if (tex.LoadImage(bytes))
                    {
                        tex.wrapModeU = TextureWrapMode.Repeat;
                        tex.wrapModeV = TextureWrapMode.Clamp;
                        tex.filterMode = FilterMode.Bilinear;
                        var mat = new Material(shader) { name = "DynamicSequence Skybox (" + vrId + ")", mainTexture = tex };
                        NightSkyController.ConfigurePanoramaAspect(mat, tex.width, tex.height);

                        if (rigSkyboxMaterials.TryGetValue(vrId, out var oldMat) && oldMat != null) Destroy(oldMat);
                        if (rigSkyboxTextures.TryGetValue(vrId, out var oldTex) && oldTex != null) Destroy(oldTex);
                        rigSkyboxMaterials[vrId] = mat;
                        rigSkyboxTextures[vrId] = tex;
                        resolvedMaterial = mat;
                    }
                    else Destroy(tex);
                }
            }
        }

        if (resolvedMaterial == null)
        {
            Debug.LogWarning($"Skybox '{skyboxName}' not found in Resources or ConfigRoot.");
            return;
        }

        if (perRig && players.TryGetValue(vrId, out var targetRig) && targetRig != null)
        {
            foreach (Camera cam in targetRig.GetComponentsInChildren<Camera>(true))
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                var local = cam.GetComponent<Skybox>();
                if (local == null) local = cam.gameObject.AddComponent<Skybox>();
                local.material = resolvedMaterial;
                local.enabled = true;
            }
        }
        else
        {
            RenderSettings.skybox = resolvedMaterial;
        }
    }

    private IEnumerator WaitForArea(RigState state, Step step, AreaWaitResult result)
    {
        bool done = false;
        var triggers = new List<GameObject>();
        var specs = step.objects ?? Array.Empty<SceneObjectSpec>();

        if (specs.Length == 0)
        {
            specs = new[] { new SceneObjectSpec { polar = new Polar { radius = 0, angle = 0, height = 0 } } };
        }

        int i = 0;
        foreach (var obj in specs)
        {
            if (obj == null || !obj.enabled) continue;
            int localIndex = i;
            var go = new GameObject($"Trigger_{state.id}_{state.index}_{i++}");
            go.transform.parent = state.container;
            string targetTag = string.IsNullOrEmpty(step.trigger.areaTag) ? "Untagged" : step.trigger.areaTag;
            try { go.tag = targetTag; }
            catch (UnityException) { go.tag = "Untagged"; }

            go.transform.position = obj.polar != null ? PolarToXZ(obj.polar) : ToVector3(obj.pos);
            HeadingReferenceResult reference = ResolveSpecHeadingReference(state.id, obj);
            if (reference != null && players.TryGetValue(state.id, out var observer) && observer != null)
            {
                if (obj.lockAgentWithAnimalPosition)
                {
                    StimulusHeadingReference.RotateStimulus(go.transform, Vector3.zero, reference);
                    ChoicePlanarAnchor.Place(go.transform, observer);
                }
                else
                {
                    go.transform.position += observer.position;
                    StimulusHeadingReference.RotateStimulus(go.transform, observer.position, reference);
                }
            }
            else if (obj.lockAgentWithAnimalPosition && players.TryGetValue(state.id, out var trackingObserver) && trackingObserver != null)
            {
                ChoicePlanarAnchor.Place(go.transform, trackingObserver);
            }

            bool useCylinder = string.Equals(step.trigger.shape, "cylinder", StringComparison.OrdinalIgnoreCase);
            if (useCylinder)
            {
                var cap = go.AddComponent<CapsuleCollider>();
                cap.isTrigger = true;
                cap.direction = 1;

                float baseSize = Mathf.Max(0.5f, step.trigger.size);
                float radius = step.trigger.radius > 0 ? step.trigger.radius : baseSize * 0.5f;
                float height = step.trigger.height > 0 ? step.trigger.height : baseSize;

                if (obj.scale != null)
                {
                    radius = Mathf.Max(radius, Mathf.Max(Mathf.Abs(obj.scale.x), Mathf.Abs(obj.scale.z)) * 0.5f);
                    height = Mathf.Max(height, Mathf.Abs(obj.scale.y));
                }

                cap.radius = radius;
                cap.height = Mathf.Max(cap.radius * 2f, height);
            }
            else
            {
                var box = go.AddComponent<BoxCollider>();
                box.isTrigger = true;

                Vector3 size = Vector3.one * Mathf.Max(0.5f, step.trigger.size);
                if (step.trigger.boxSize != null && step.trigger.boxSize.Length >= 3)
                {
                    size = new Vector3(step.trigger.boxSize[0], step.trigger.boxSize[1], step.trigger.boxSize[2]);
                }
                else if (obj.scale != null)
                {
                    size = new Vector3(
                        Mathf.Max(size.x, Mathf.Abs(obj.scale.x)),
                        Mathf.Max(size.y, Mathf.Abs(obj.scale.y)),
                        Mathf.Max(size.z, Mathf.Abs(obj.scale.z))
                    );
                }
                box.size = size;
            }

            void Handler(Collider c)
            {
                string targetVr = string.IsNullOrEmpty(step.trigger.vrId) || step.trigger.vrId == "any"
                    ? state.id
                    : step.trigger.vrId;

                int targetIndex = RuntimeRigRegistry.ParseIndex(targetVr);
                if (targetIndex > 0 && c && c.transform.root && RuntimeRigRegistry.ParseIndex(c.transform.root.name) == targetIndex)
                {
                    result.Triggered = true;
                    result.TriggeredObjectIndex = localIndex;
                    if (!step.trigger.advanceOnTrigger)
                        ResetVR(targetVr, step);
                    else
                        done = true;
                }
            }

            bool useExit = step.trigger != null && step.trigger.triggerOnExit;
            go.AddComponent<TriggerRelay>().Init(useExit ? null : Handler, useExit ? Handler : null);
            triggers.Add(go);
        }

        float deadline = step.trigger.timeoutSeconds > 0
            ? Time.time + step.trigger.timeoutSeconds
            : float.PositiveInfinity;
        bool pilotTiming = pilotActive;
        double pilotDeadline = pilotTiming && step.trigger.timeoutSeconds > 0
            ? PilotNow + step.trigger.timeoutSeconds : double.PositiveInfinity;

        while (!done)
        {
            if (pilotTiming ? PilotNow >= pilotDeadline : Time.time >= deadline)
            {
                result.TimedOut = true;
                break;
            }
            yield return null;
        }

        foreach (var go in triggers)
            Destroy(go);
    }

    private IEnumerator SwapAfterDelay(RigState state, Step step, List<SpawnedObject> spawned, float stepStartTime)
    {
        yield return new WaitForSeconds(step.swapAfterSeconds);

        ApplySwapColors(spawned, step);
        float elapsed = Time.time - stepStartTime;
        LogSwapEvent(state, elapsed);
    }

    private void ApplySwapColors(List<SpawnedObject> spawned, Step step)
    {
        if (spawned == null || spawned.Count == 0) return;

        bool hasExplicit = spawned.Any(s => s.Spec.swapColor != null && s.Spec.swapColor.Length >= 3);
        if (hasExplicit)
        {
            foreach (var so in spawned)
            {
                if (so.Spec.swapColor == null || so.Spec.swapColor.Length < 3)
                    continue;
                Color targetColor = ToColor(so.Spec.swapColor);
                Renderer[] targets = so.Renderers != null && so.Renderers.Length > 0
                    ? so.Renderers
                    : (so.Renderer != null ? new[] { so.Renderer } : Array.Empty<Renderer>());
                foreach (var r in targets)
                {
                    if (r == null) continue;
                    Material owned = RuntimeMaterialOwner.Assign(r, r.sharedMaterial);
                    if (owned != null) owned.color = targetColor;
                }
            }
        }
        else if (spawned.Count >= 2)
        {
            Color c0 = spawned[0].Renderer != null && spawned[0].Renderer.sharedMaterial != null
                ? spawned[0].Renderer.sharedMaterial.color
                : Color.black;
            Color c1 = spawned[1].Renderer != null && spawned[1].Renderer.sharedMaterial != null
                ? spawned[1].Renderer.sharedMaterial.color
                : Color.black;

            Renderer[] r0 = spawned[0].Renderers != null && spawned[0].Renderers.Length > 0
                ? spawned[0].Renderers
                : (spawned[0].Renderer != null ? new[] { spawned[0].Renderer } : Array.Empty<Renderer>());
            foreach (var r in r0)
            {
                if (r == null) continue;
                Material owned = RuntimeMaterialOwner.Assign(r, r.sharedMaterial);
                if (owned != null) owned.color = c1;
            }

            Renderer[] r1 = spawned[1].Renderers != null && spawned[1].Renderers.Length > 0
                ? spawned[1].Renderers
                : (spawned[1].Renderer != null ? new[] { spawned[1].Renderer } : Array.Empty<Renderer>());
            foreach (var r in r1)
            {
                if (r == null) continue;
                Material owned = RuntimeMaterialOwner.Assign(r, r.sharedMaterial);
                if (owned != null) owned.color = c0;
            }
        }
    }

    private void LogSwapEvent(RigState state, float elapsedSeconds)
    {
        var logger = state.rig.GetComponent<DataLogger>();
        if (logger == null) return;
        logger.SetData("swapElapsedSec", elapsedSeconds);
        logger.SetData("swapWallClock", DateTime.Now.ToString("HH:mm:ss.fff"));
        logger.UpdateLogger();
    }

    private void LogAdaptiveTrialStart(RigState state, float gray, string blackSide)
    {
        var logger = state.rig.GetComponent<DataLogger>();
        if (logger == null) return;
        logger.SetData("grayAtTrialStart", gray);
        logger.SetData("blackSideAtTrialStart", blackSide);
        logger.UpdateLogger();
    }

    private Step BuildAdaptiveNormalStep(RigState state, out string blackSide)
    {
        Step step = CloneStep(GetAdaptiveTemplateStep());
        bool blackOnLeft = UnityEngine.Random.value < 0.5f;
        blackSide = blackOnLeft ? "left" : "right";
        step.name = $"AdaptiveDecision_Normal_{state.adaptiveTrialCount:D4}_{(blackOnLeft ? "blackL" : "blackR")}";

        if (step.objects == null || step.objects.Length < 2)
            step.objects = BuildDefaultPairObjects();

        int leftIndex = GetLeftObjectIndex(step.objects);
        int rightIndex = leftIndex == 0 ? 1 : 0;

        float[] black = { 0f, 0f, 0f, 1f };
        float g = Mathf.Clamp01(state.adaptiveGray);
        float[] gray = { g, g, g, 1f };

        if (blackOnLeft)
        {
            step.objects[leftIndex].color = black;
            step.objects[leftIndex].role = "black";
            step.objects[rightIndex].color = gray;
            step.objects[rightIndex].role = "gray";
        }
        else
        {
            step.objects[leftIndex].color = gray;
            step.objects[leftIndex].role = "gray";
            step.objects[rightIndex].color = black;
            step.objects[rightIndex].role = "black";
        }
        return step;
    }

    private Step BuildAdaptiveControlStep(RigState state, AdaptiveDecisionConfig cfg, out string blackSide)
    {
        blackSide = "control";
        Step step = CloneStep(GetAdaptiveTemplateStep());
        int controlType = UnityEngine.Random.Range(0, 3);
        float[] black = { 0f, 0f, 0f, 1f };

        switch (controlType)
        {
            case 0:
                step.name = $"AdaptiveDecision_Control_twoBlack_{state.adaptiveTrialCount:D4}";
                if (step.objects == null || step.objects.Length < 2)
                    step.objects = BuildDefaultPairObjects();
                foreach (var obj in step.objects.Take(2))
                {
                    obj.color = black;
                    obj.role = "black";
                }
                break;

            case 1:
                step.name = $"AdaptiveDecision_Control_singleBlack0deg_{state.adaptiveTrialCount:D4}";
                var source = step.objects != null && step.objects.Length > 0
                    ? CloneObject(step.objects[0])
                    : BuildDefaultObject(-20f);
                source.polar.radius = ResolveTemplateRadius(step.objects);
                source.polar.angle = 0f;
                source.color = black;
                source.role = "black";
                step.objects = new[] { source };
                break;

            default:
                step.name = $"AdaptiveDecision_Control_noBar_{state.adaptiveTrialCount:D4}";
                step.objects = Array.Empty<SceneObjectSpec>();
                step.trigger = new Trigger
                {
                    type = "time",
                    seconds = Mathf.Max(0.1f, cfg.noBarControlSeconds)
                };
                break;
        }
        return step;
    }

    private Step GetAdaptiveTemplateStep()
    {
        if (designFile?.steps != null && designFile.steps.Length > 0 && designFile.steps[0] != null)
            return designFile.steps[0];

        return new Step
        {
            name = "AdaptiveDecisionTemplate",
            trigger = new Trigger
            {
                type = "area",
                areaTag = "Goal",
                vrId = "any",
                shape = "cylinder",
                size = 5f,
                radius = 2.5f,
                height = 5f,
                timeoutSeconds = 180f
            },
            closedLoopOrientation = true,
            closedLoopPosition = true,
            randomInitialRotation = false,
            objects = BuildDefaultPairObjects(),
            camera = BuildDefaultCameraSpecs()
        };
    }

    private SceneObjectSpec[] BuildDefaultPairObjects() =>
        new[] { BuildDefaultObject(-20f), BuildDefaultObject(20f) };

    private SceneObjectSpec BuildDefaultObject(float angleDeg)
    {
        return new SceneObjectSpec
        {
            type = "ScalingCylinder",
            material = "SetColor",
            polar = new Polar { radius = 60f, angle = angleDeg, height = 0f },
            scale = new Scale { x = 7f, y = 100f, z = 7f },
            visualAngleDegrees = 10f
        };
    }

    private CameraSpec[] BuildDefaultCameraSpecs()
    {
        return players.Keys.Select(id => new CameraSpec {
            vrId = id, clearFlags = CameraClearFlags.SolidColor,
            bgColor = new[] { 0.8f, 0.8f, 0.8f, 1f }
        }).ToArray();
    }

    private float ResolveTemplateRadius(SceneObjectSpec[] objects)
    {
        if (objects == null || objects.Length == 0) return 60f;
        foreach (var obj in objects)
            if (obj?.polar != null && obj.polar.radius > 0f)
                return obj.polar.radius;
        return 60f;
    }

    private int GetLeftObjectIndex(SceneObjectSpec[] objects)
    {
        if (objects == null || objects.Length < 2) return 0;
        float a0 = objects[0]?.polar != null ? objects[0].polar.angle : 0f;
        float a1 = objects[1]?.polar != null ? objects[1].polar.angle : 0f;
        return a0 <= a1 ? 0 : 1;
    }

    private Step CloneStep(Step s)
    {
        if (s == null) return null;
        return new Step
        {
            name = s.name,
            pathGround = s.pathGround,
            trigger = s.trigger == null
                ? null
                : new Trigger
                {
                    type = s.trigger.type,
                    seconds = s.trigger.seconds,
                    areaTag = s.trigger.areaTag,
                    vrId = s.trigger.vrId,
                    shape = s.trigger.shape,
                    size = s.trigger.size,
                    boxSize = s.trigger.boxSize != null ? (float[])s.trigger.boxSize.Clone() : null,
                    radius = s.trigger.radius,
                    height = s.trigger.height,
                    timeoutSeconds = s.trigger.timeoutSeconds,
                    triggerOnExit = s.trigger.triggerOnExit,
                    advanceOnTrigger = s.trigger.advanceOnTrigger
                },
            objects = s.objects?.Select(CloneObject).ToArray(),
            camera = s.camera?.Select(c => new CameraSpec
            {
                vrId = c.vrId,
                clearFlags = c.clearFlags,
                bgColor = c.bgColor != null ? (float[])c.bgColor.Clone() : null
            }).ToArray(),
            skybox = s.skybox,
            resetVR = s.resetVR != null ? (string[])s.resetVR.Clone() : null,
            closedLoopOrientation = s.closedLoopOrientation,
            closedLoopPosition = s.closedLoopPosition,
            resetPositionOnStart = s.resetPositionOnStart,
            resetRotationOnStart = s.resetRotationOnStart,
            initialPosition = s.initialPosition,
            initialRotation = s.initialRotation,
            randomInitialRotation = s.randomInitialRotation,
            swapAfterSeconds = s.swapAfterSeconds
        };
    }

    private SceneObjectSpec CloneObject(SceneObjectSpec obj)
    {
        if (obj == null) return null;
        return new SceneObjectSpec
        {
            enabled = obj.enabled,
            modelPath = obj.modelPath,
            animationClip = obj.animationClip,
            animationSpeed = obj.animationSpeed,
            targetSizeMeters = obj.targetSizeMeters,
            enableCollider = obj.enableCollider,
            groundOnTerrain = obj.groundOnTerrain,
            lockAgentWithAnimalPosition = obj.lockAgentWithAnimalPosition,
            useHeadingReference = obj.useHeadingReference,
            headingReferenceId = obj.headingReferenceId,
            appearance = obj.appearance,
            type = obj.type,
            polar = obj.polar == null ? null : new Polar { radius = obj.polar.radius, angle = obj.polar.angle, height = obj.polar.height },
            scale = obj.scale == null ? null : new Scale { x = obj.scale.x, y = obj.scale.y, z = obj.scale.z },
            material = obj.material,
            color = obj.color != null ? (float[])obj.color.Clone() : null,
            swapColor = obj.swapColor != null ? (float[])obj.swapColor.Clone() : null,
            flip = obj.flip,
            visualAngleDegrees = obj.visualAngleDegrees,
            randomInitialRotation = obj.randomInitialRotation,
            mu = obj.mu,
            prefab = obj.prefab,
            pos = obj.pos != null ? (float[])obj.pos.Clone() : null,
            rot = obj.rot != null ? (float[])obj.rot.Clone() : null,
            mat = obj.mat,
            role = obj.role
        };
    }

    private static Vector3 ToVector3(float[] arr) =>
        arr != null && arr.Length >= 3 ? new Vector3(arr[0], arr[1], arr[2]) : Vector3.zero;

    private static Color ToColor(float[] arr) =>
        arr != null && arr.Length >= 3
            ? new Color(arr[0], arr[1], arr[2], arr.Length > 3 ? arr[3] : 1)
            : Color.black;

    private static Vector3 PolarToXZ(Polar p)
    {
        if (p == null) return Vector3.zero;
        float x = p.radius * Mathf.Sin(p.angle * Mathf.Deg2Rad);
        float z = p.radius * Mathf.Cos(p.angle * Mathf.Deg2Rad);
        return new Vector3(x, p.height, z);
    }
}

public class TriggerRelay : MonoBehaviour
{
    private Action<Collider> onEnter;
    private Action<Collider> onExit;

    public void Init(Action<Collider> enter, Action<Collider> exit = null)
    {
        onEnter = enter;
        onExit = exit;
    }

    private void OnTriggerEnter(Collider other) => onEnter?.Invoke(other);

    private void OnTriggerExit(Collider other) => onExit?.Invoke(other);
}
