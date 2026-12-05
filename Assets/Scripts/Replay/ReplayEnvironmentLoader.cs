using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Restores saved objects, built scene geometry and sky images without starting acquisition or rerunning random populations.</summary>
public class ReplayEnvironmentLoader : MonoBehaviour
{
    public string designFileName;
    public GameObject[] prefabs = Array.Empty<GameObject>();
    public Material[] materials = Array.Empty<Material>();
    public Transform environmentRoot;
    public string FidelityStatus { get; private set; } = "No session loaded";
    public bool Loading { get; private set; }
    public Material RecordedSky => Loading ? null : skyMaterial;
    public int ContextVersion { get; private set; }
    public string ExperimentTitle => (string)currentConfig?["title"];
    public IReadOnlyDictionary<string,Transform> RecordedRigs => importedRigs;

    [Serializable]
    public class CameraSpec
    {
        public string vrId;
        public CameraClearFlags clearFlags = CameraClearFlags.SolidColor;
        public float[] bgColor;
    }

    private readonly Dictionary<string,GameObject> prefabDict = new Dictionary<string,GameObject>();
    private readonly Dictionary<string,Material> materialDict = new Dictionary<string,Material>();
    private readonly Dictionary<string,Transform> importedRigs = new Dictionary<string,Transform>();
    private readonly Dictionary<string,Camera> importedFrontCameras = new Dictionary<string,Camera>();
    private readonly Dictionary<string,int> recordedFieldCameraMasks = new Dictionary<string,int>(StringComparer.Ordinal);
    private readonly Dictionary<string,string> cameraStateKeys = new Dictionary<string,string>();
    private readonly Dictionary<Camera, Vector2> unmatchedCameraClipPlanes = new Dictionary<Camera, Vector2>();
    private readonly List<string> rigIds = new List<string>();
    private readonly Dictionary<Light,bool> previewLights = new Dictionary<Light,bool>();
    private readonly Dictionary<string,JObject> legacySteps = new Dictionary<string,JObject>();
    private readonly Dictionary<string,string> asynchronousKeys = new Dictionary<string,string>();
    private readonly Dictionary<string,ReplaySessionArchive.Sample> latestAsynchronousSamples = new Dictionary<string,ReplaySessionArchive.Sample>();
    private readonly Dictionary<string,Transform> asynchronousRoots = new Dictionary<string,Transform>();
    private readonly Dictionary<string,string> archivedModelKeys = new Dictionary<string,string>();
    private readonly Dictionary<string,Texture2D> archivedTextures = new Dictionary<string,Texture2D>(StringComparer.Ordinal);
    private readonly Dictionary<ReplayAnimationDriver,double> objectAnimations = new Dictionary<ReplayAnimationDriver,double>();
    private ReplaySessionArchive archive;
    private ReplaySessionArchive.Sample requested;
    private Scene importedScene;
    private string importedName, loadedSceneName, appliedKey;
    private JObject currentConfig, currentVisualConfig;
    private Material skyMaterial, previousSky;
    private Texture2D skyTexture;
    private string currentSky;
    private Material importedDefaultSky;
    private Color importedAmbientLight, importedAmbientSky, importedAmbientEquator, importedAmbientGround, importedFogColor;
    private RecordedWorldStateReader worldFrames;
    private JObject currentPresentation;
    private Vector2? periodicViewArenaSize;
    private UnityEngine.Rendering.AmbientMode importedAmbientMode;
    private bool importedFog;
    private float importedFogDensity, importedFogStart, importedFogEnd;

    private void Awake()
    {
        IndexAssets(prefabs,materials);
        if(environmentRoot==null)
        {
            environmentRoot=new GameObject("Replay environment objects").transform;
            environmentRoot.SetParent(transform,false);
        }
        previousSky=RenderSettings.skybox;
        foreach(var root in gameObject.scene.GetRootGameObjects())
            foreach(var light in root.GetComponentsInChildren<Light>(true))previewLights[light]=light.enabled;
    }

    public void BeginSession(ReplaySessionArchive session,IEnumerable<string> ids,RecordedWorldStateReader frames=null)
    {
        if (!session.PlaybackPrepared) session.RequireCompatibleBuild();
        worldFrames?.Dispose();worldFrames=frames??(session.Presentations.IsCurrentContract?new RecordedWorldStateReader(session.DirectoryPath):null);
        archive=session;SetRigIds(ids);requested=null;appliedKey=null;currentConfig=currentVisualConfig=currentPresentation=null;importedName=null;cameraStateKeys.Clear();recordedFieldCameraMasks.Clear();latestAsynchronousSamples.Clear();
        periodicViewArenaSize = null;
        unmatchedCameraClipPlanes.Clear();
        ClearEnvironment();ReleaseSky();archivedModelKeys.Clear();
        ModelTextureLibrary.Clear(archivedTextures);
        FidelityStatus="Saved configurations loaded; waiting for recorded scene";
    }
    public void SetRigIds(IEnumerable<string> ids){rigIds.Clear();if(ids!=null)rigIds.AddRange(ids);}
    private void IndexAssets(IEnumerable<GameObject> objects,IEnumerable<Material> sourceMaterials)
    {
        foreach(var prefab in objects??Array.Empty<GameObject>())if(prefab!=null)prefabDict[prefab.name]=prefab;
        foreach(var material in sourceMaterials??Array.Empty<Material>())if(material!=null)materialDict[material.name]=material;
    }

    public void ApplyRecordedSample(ReplaySessionArchive.Sample sample)
    {
        requested=sample;
        if(!Loading && requested!=null && (appliedKey!=requested.ContextKey || currentSky!=requested.skyboxId)) StartCoroutine(Rebuild());
    }

    private ReplayController ResolveReplayController()
    {
        var controller = GetComponent<ReplayController>();
        if (controller == null) controller = FindFirstObjectByType<ReplayController>();
        return controller;
    }

    private IEnumerator Rebuild()
    {
        Loading=true;
        while(requested!=null && (appliedKey!=requested.ContextKey || currentSky!=requested.skyboxId))
        {
            var target=requested;
            if(importedName!=target.scene)
            {
                ClearEnvironment();importedRigs.Clear();importedFrontCameras.Clear();recordedFieldCameraMasks.Clear();cameraStateKeys.Clear();
                if(importedScene.IsValid() && importedScene.isLoaded)yield return SceneManager.UnloadSceneAsync(importedScene);
                importedScene=default;importedName=target.scene;importedFailure=null;
                loadedSceneName = Application.CanStreamedLevelBeLoaded(target.scene) ? target.scene : archive.Presentations.IsCurrentContract ? null : SceneCompatibility.Resolve(target.scene);
                foreach(string key in prefabDict.Where(p=>p.Value==null).Select(p=>p.Key).ToArray())prefabDict.Remove(key);
                foreach(string key in materialDict.Where(p=>p.Value==null).Select(p=>p.Key).ToArray())materialDict.Remove(key);
                if(!string.IsNullOrEmpty(loadedSceneName) && loadedSceneName!="ReplayScene" && loadedSceneName!="ControlScene" && Application.CanStreamedLevelBeLoaded(loadedSceneName))
                {
                    SceneManager.sceneLoaded+=FreezeLoadedScene;
                    AsyncOperation load=null;
                    try {load=SceneManager.LoadSceneAsync(loadedSceneName,LoadSceneMode.Additive);}
                    catch(Exception error){Warn("Could not load recorded scene: "+error.Message);}
                    if(load!=null)yield return load;
                    SceneManager.sceneLoaded-=FreezeLoadedScene;
                    importedScene=SceneManager.GetSceneByName(loadedSceneName);
                    if(importedScene.IsValid() && importedScene.isLoaded)FreezeLoadedScene(importedScene,LoadSceneMode.Additive);
                    if (loadedSceneName != target.scene) Warn("Historical " + target.scene + " geometry is unavailable in this build; using the shared Kannadi world with recorded population poses.");
                }
                else if(target.scene!="ReplayScene")Warn("Recorded scene is not included in this build: "+target.scene+". Showing trajectories and available saved objects.");
            }
            JObject savedConfig = null, visualConfig = null;
            if (appliedKey != target.ContextKey)
            {
                savedConfig = archive?.ExperimentFor(target);
                visualConfig = savedConfig;
                if (savedConfig != null && archive?.Presentations.IsCurrentContract == true && (target.scene == "Kannadi" || target.scene == "Swarm") &&
                    archive.Presentations.For(target.presentationId)["parameters"] is JObject authoredParameters)
                {
                    visualConfig = (JObject)savedConfig.DeepClone();
                    KannadiConfig.MergeInline(visualConfig, authoredParameters.ToObject<Dictionary<string, object>>());
                }
                foreach (string reference in ExternalModelLibrary.CollectReferences(visualConfig).Distinct())
                {
                    archivedModelKeys.Remove(reference);
                    string path = archive?.Resolve(reference);
                    if (path == null) { Warn("Archived external model is unavailable: " + reference); continue; }
                    System.Threading.Tasks.Task preload = null;
                    try { preload = ExternalModelLibrary.PreloadAsync(path, File.ReadAllBytes(path)); }
                    catch (Exception error) { Warn("Archived model: " + error.Message); }
                    if (preload == null) continue;
                    while (!preload.IsCompleted) yield return null;
                    if (preload.IsFaulted) Warn("Archived model: " + preload.Exception.GetBaseException().Message);
                    else archivedModelKeys[reference] = path;
                }
            }
            try
            {
                if(importedFailure!=null)throw new InvalidDataException("Recorded scene isolation failed.",importedFailure);
                if(appliedKey!=target.ContextKey)
                {
                    ClearEnvironment();
                    currentConfig=savedConfig;
                    currentVisualConfig=visualConfig;
                    using (new ReplayExecutionContext(archive, currentPresentation, archivedModelKeys, archivedTextures))
                        foreach (string reference in ModelTextureLibrary.CollectReferences(currentVisualConfig).Distinct())
                            ReplayExecutionContext.Texture(reference);
                    if(archive.Presentations.IsCurrentContract)RestoreCanonicalPresentation(target);
                    else if(!(currentConfig?["steps"] is JArray))RestoreObjects(currentConfig,target);
                    else foreach(var sample in latestAsynchronousSamples.Values.Where(sample=>sample.scene==target.scene).ToArray())RestoreAsynchronousSample(sample);
                    RestoreRugosity(currentConfig);
                    if (importedScene.IsValid() && importedScene.isLoaded) ExperimentSun.Apply(importedScene, currentConfig);
                    currentSky=null;
                    ContextVersion++;
                    appliedKey=target.ContextKey;
                }
                RestoreSky(target.skyboxId,currentConfig);
                currentSky=target.skyboxId;
                FidelityStatus=(importedScene.IsValid()?"Built scene geometry; ":"Trajectory view; ")+
                    (currentConfig!=null?"saved experiment JSON; ":"experiment JSON unavailable; ")+
                    (!string.IsNullOrEmpty(target.skyboxId) && skyTexture!=null?"recorded sky image.":"no managed sky on this row.");
            }
            catch(Exception error)
            {
                if(archive?.Presentations.IsCurrentContract==true)
                {
                    Loading=false;requested=null;FidelityStatus="Same-build replay stopped: "+error.Message;
                    var controller=ResolveReplayController();
                    if(controller!=null)controller.StopForFidelityError(error.Message);
                }
                else
                {
                    Warn("Replay reconstruction: "+error.Message);
                    appliedKey=target.ContextKey;currentSky=target.skyboxId;
                    FidelityStatus="Partial reconstruction: "+error.Message;
                }
            }
            yield return null;
        }
        Loading=false;
        var replayController=ResolveReplayController();
        if(replayController!=null)replayController.NotifyEnvironmentRestored();
    }

    private Exception importedFailure;
    private void FreezeLoadedScene(Scene scene,LoadSceneMode mode)
    {
        if(scene.name!=loadedSceneName || scene==gameObject.scene)return;
        var roots=scene.GetRootGameObjects().Where(root=>root!=null).ToArray();
        var active=roots.ToDictionary(root=>root,root=>root.activeSelf);
        // Missing scripts and optional archived metadata must never leave a later
        // rig alive long enough to start acquisition in the replay scene.
        foreach(var root in roots)root.SetActive(false);
        bool isolated=false;
        try
        {
            foreach(var root in roots)FreezeHierarchy(root,false);
            try
            {
                if(archive?.SystemConfiguration?["configs"] is JArray savedRigs)
                {
                    var configurations=savedRigs.ToObject<SystemConfig[]>().Where(config=>config!=null).ToDictionary(config=>config.vrId,config=>config);
                    RuntimeRigRegistry.Configure(scene,configurations);
                    foreach(var root in roots)if(root.GetComponent<ClosedLoop>()!=null)active[root]=root.activeSelf;
                }
            }
            catch(Exception error){if(archive?.Presentations.IsCurrentContract==true)throw;Warn("Recorded rig layout unavailable: "+error.Message);}
            // Registry configuration can clone rigs. Templates were already
            // frozen, and this second pass also covers every generated child.
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root==null)continue;
                FreezeHierarchy(root,false);
                // Untag imported rig/scene cameras so Camera.main in ReplayScene always resolves to the ReplayController overview camera.
                foreach(var camera in root.GetComponentsInChildren<Camera>(true))
                    if(camera!=null && camera.CompareTag("MainCamera"))camera.tag="Untagged";
            }
            isolated=true;
            foreach(var light in previewLights.Keys)if(light!=null)light.enabled=false;
            Scene previous=SceneManager.GetActiveScene();
            if(SceneManager.SetActiveScene(scene))
            {
                try
                {
                    importedDefaultSky=RenderSettings.skybox;importedAmbientMode=RenderSettings.ambientMode;
                    importedAmbientLight=RenderSettings.ambientLight;importedAmbientSky=RenderSettings.ambientSkyColor;
                    importedAmbientEquator=RenderSettings.ambientEquatorColor;importedAmbientGround=RenderSettings.ambientGroundColor;
                    importedFog=RenderSettings.fog;importedFogColor=RenderSettings.fogColor;importedFogDensity=RenderSettings.fogDensity;
                    importedFogStart=RenderSettings.fogStartDistance;importedFogEnd=RenderSettings.fogEndDistance;
                }
                finally{if(previous.IsValid() && previous.isLoaded)SceneManager.SetActiveScene(previous);}
            }
            foreach(var root in scene.GetRootGameObjects())
            {
                if(root==null)continue;
                foreach(var choice in root.GetComponentsInChildren<ChoiceController>(true))if(choice!=null)IndexAssets(choice.prefabs,choice.materials);
                foreach(var dynamic in root.GetComponentsInChildren<DynamicSequenceController>(true))if(dynamic!=null)IndexAssets(dynamic.prefabs,dynamic.materials);
                foreach(var rig in root.GetComponentsInChildren<ClosedLoop>(true))
                {
                    if(rig==null)continue;
                    string id=CanonicalRig(rig.name);importedRigs[id]=rig.transform;
                    var front=rig.GetComponentsInChildren<Camera>(true).FirstOrDefault(camera=>camera!=null && camera.name=="Main Camera F");
                    if(front!=null)importedFrontCameras[id]=front;
                }
            }
        }
        catch(Exception error){if(archive?.Presentations.IsCurrentContract==true){importedFailure=error;isolated=false;}else Warn("Recorded scene isolation/reconstruction: "+error.Message);}
        finally
        {
            if(isolated){foreach(var root in roots)if(root!=null)root.SetActive(active[root]);}
            else foreach(var root in scene.GetRootGameObjects())if(root!=null)root.SetActive(false);
        }
    }

    private static void FreezeHierarchy(GameObject root,bool visual)
    {
        if(root==null)return;
        foreach(var script in root.GetComponentsInChildren<MonoBehaviour>(true))
            if(script!=null && (!visual || !(script is RuntimeMaterialOwner || script is BogongMoth || script is BogongSwarmRenderer)))
            {script.StopAllCoroutines();script.CancelInvoke();script.enabled=false;}
        foreach(var camera in root.GetComponentsInChildren<Camera>(true))if(camera!=null)camera.enabled=false;
        foreach(var listener in root.GetComponentsInChildren<AudioListener>(true))if(listener!=null)listener.enabled=false;
        foreach(var animator in root.GetComponentsInChildren<Animator>(true))if(animator!=null)animator.enabled=false;
        foreach(var animation in root.GetComponentsInChildren<Animation>(true))if(animation!=null)animation.enabled=false;
        foreach(var body in root.GetComponentsInChildren<Rigidbody>(true))if(body!=null)body.isKinematic=true;
        foreach(var collider in root.GetComponentsInChildren<Collider>(true))if(collider!=null)collider.enabled=false;
        if(visual)foreach(var renderer in root.GetComponentsInChildren<Renderer>(true))if(renderer!=null)renderer.enabled=true;
    }

    public void DriveRecordedRig(string id,Vector3 position,Quaternion rotation)
    {
        if(importedRigs.TryGetValue(CanonicalRig(id),out var rig) && rig!=null)rig.SetPositionAndRotation(position,rotation);
    }

    public void ConfigureAnimalCamera(string id,Camera target,ReplaySessionArchive.Sample sample=null)
    {
        id=CanonicalRig(id);
        if(target==null || !importedFrontCameras.TryGetValue(id,out var source) || source==null || !importedRigs.TryGetValue(id,out var rig))return;
        target.transform.localPosition=rig.InverseTransformPoint(source.transform.position);
        target.transform.localRotation=Quaternion.Inverse(rig.rotation)*source.transform.rotation;
        target.fieldOfView=source.fieldOfView;target.nearClipPlane=source.nearClipPlane;target.farClipPlane=source.farClipPlane;
        var mixedClipPlanes = currentPresentation?["mixedPopulation"]?["cameraClipPlanesByRig"]?[id] as JArray;
        if (mixedClipPlanes != null)
        {
            target.nearClipPlane = (float)mixedClipPlanes[0];
            target.farClipPlane = (float)mixedClipPlanes[1];
        }
        target.orthographic=source.orthographic;target.orthographicSize=source.orthographicSize;
        target.allowHDR=source.allowHDR;target.allowMSAA=source.allowMSAA;target.renderingPath=source.renderingPath;
        var saved=(archive?.SystemConfiguration?["configs"] as JArray)?.OfType<JObject>().FirstOrDefault(config=>(string)config["vrId"]==id);
        // The configured source camera also covers desktop previews and custom
        // projections; panel dimensions alone would turn a monitor view square.
        float aspect=source.aspect;
        if(float.IsNaN(aspect) || float.IsInfinity(aspect) || aspect<=0)
            aspect=Mathf.Max(.01f,((float?)saved?["ledPanelWidth"]??128)/Mathf.Max(1,(float?)saved?["ledPanelHeight"]??128));
        target.aspect=aspect;
        var projection=source.projectionMatrix;
        bool valid=true;
        for(int element=0;element<16;element++)
            if(float.IsNaN(projection[element])||float.IsInfinity(projection[element])){valid=false;break;}
        float determinant=valid?projection.determinant:0;
        valid=valid&&!float.IsNaN(determinant)&&!float.IsInfinity(determinant)&&Mathf.Abs(determinant)>1e-12f;
        // Frozen source viewports can have zero area before their disabled
        // ViewportSetter runs. Keep valid custom projections; otherwise use
        // the copied lens with the known original aspect instead of NaNs.
        // The imported Kannadi camera did not run the live swarm clip override.
        if(valid && mixedClipPlanes == null)target.projectionMatrix=projection;
        else target.ResetProjectionMatrix();
        if(ConfigurationUI.MonitorCalibrationProfile.Enabled(saved)) {
            var layout=saved["monitorLayout"].ToObject<MonitorLayoutConfig>();
            var face=layout.faces.FirstOrDefault(f=>f.face=="F");
            if(face!=null&&NativeMonitorLayout.Validate(layout).Count==0) {
                aspect=face.width/(float)face.height;target.aspect=aspect;
                target.fieldOfView=(float)NativeMonitorLayout.VerticalFieldOfView(layout.shape,face.width,face.height);target.ResetProjectionMatrix();
            }
        }
        float available=Mathf.Max(.01f,Screen.width/(Screen.height*.8f));
        target.rect=aspect<=available?new Rect((1-aspect/available)*.5f,.20f,aspect/available,.80f):new Rect(0,.20f+(.80f-.80f*available/aspect)*.5f,1,.80f*available/aspect);
        string key=ContextVersion+"|"+sample?.StimulusKey;
        if(cameraStateKeys.TryGetValue(id,out string previous) && previous==key)return;
        cameraStateKeys[id]=key;target.clearFlags=source.clearFlags;target.backgroundColor=source.backgroundColor;
        JObject step=sample!=null?ReplayStimulusState.Step(currentConfig,sample,out _):currentConfig;
        if(step?["backgroundColor"] is JObject background)
            target.backgroundColor=new Color((float?)background["r"]??0,(float?)background["g"]??0,(float?)background["b"]??0,(float?)background["a"]??1);
        if(step?["camera"] is JArray cameras)
            foreach(var camera in cameras.OfType<JObject>().Where(camera=>(string)camera["vrId"]==id))
            {
                if(camera["clearFlags"]!=null)target.clearFlags=camera["clearFlags"].ToObject<CameraClearFlags>();
                if(camera["bgColor"] is JArray color && color.Count>=3)target.backgroundColor=ColorValue(color);
            }
        if(skyTexture!=null)target.clearFlags=CameraClearFlags.Skybox;
        target.cullingMask = RecordedAnimalCameraMask(id, ReplayController.AnimalCameraMask(id));
    }

    internal void ConfigureAnimalPeriodicView(string id, Camera camera, bool matchRecordedCamera)
    {
        // An unmatched replay camera can keep its own framing. Its ordinary far
        // plane is much longer than an experiment rig's tiled view.
        if (periodicViewArenaSize.HasValue)
        {
            if (!matchRecordedCamera && !unmatchedCameraClipPlanes.ContainsKey(camera))
                unmatchedCameraClipPlanes.Add(camera, new Vector2(camera.nearClipPlane, camera.farClipPlane));
            if (!(currentPresentation["mixedPopulation"]?["cameraClipPlanesByRig"]?[id] is JArray recordedClips) || recordedClips.Count != 2)
                throw new InvalidDataException("Recorded periodic animal view has no clip planes for " + id + ".");
            float near = (float)recordedClips[0], far = (float)recordedClips[1];
            if (!(near > 0) || !(far > near) || float.IsInfinity(far))
                throw new InvalidDataException("Recorded periodic animal view has invalid clip planes for " + id + ".");
            if (near != camera.nearClipPlane || far != camera.farClipPlane)
            {
                camera.nearClipPlane = near;
                camera.farClipPlane = far;
                camera.ResetProjectionMatrix();
            }
        }
        else if (unmatchedCameraClipPlanes.TryGetValue(camera, out Vector2 clips))
        {
            unmatchedCameraClipPlanes.Remove(camera);
            if (!matchRecordedCamera)
            {
                camera.nearClipPlane = clips.x;
                camera.farClipPlane = clips.y;
                camera.ResetProjectionMatrix();
            }
        }
        Vector2 size = periodicViewArenaSize.GetValueOrDefault();
        PeriodicArenaView.Configure(camera, periodicViewArenaSize.HasValue, size.x, size.y);
    }

    /// <summary>Resolves the effective culling mask for animal camera <paramref name="id"/>, honoring per-frame recorded field camera masks when present.</summary>
    public int RecordedAnimalCameraMask(string id, int fallback)
    {
        string canonicalId = CanonicalRig(id);
        if (recordedFieldCameraMasks.TryGetValue(canonicalId, out int recordedMask))
            return recordedMask;
        bool kannadi = string.Equals(importedName, "Kannadi", StringComparison.OrdinalIgnoreCase);
        if (kannadi && currentPresentation?["mixedPopulation"] is JObject)
        {
            int observer = RuntimeRigRegistry.ParseIndex(CanonicalRig(id));
            return (fallback & ~RuntimeRigRegistry.StimulusMask) |
                RuntimeRigRegistry.PeerStimulusMask(observer) | Kannadi.SharedSwarmMask;
        }
        bool mirror = kannadi && !string.Equals((string)currentConfig?["populationMode"], "Swarm", StringComparison.OrdinalIgnoreCase);
        if (!mirror) return ExperimentVisibility.CameraMask(currentConfig, id, fallback);
        int index = RuntimeRigRegistry.ParseIndex(CanonicalRig(id));
        var own = (currentConfig?["vrConfigs"] as JArray)?.OfType<JObject>().FirstOrDefault(value => (int?)value["vrIndex"] == index);
        int? watch = (int?)own?["watchIndex"];
        int layer = watch.HasValue ? RuntimeRigRegistry.StimulusLayer(watch.Value) : -1;
        int peers = watch.HasValue ? (layer >= 0 ? 1 << layer : 0) : RuntimeRigRegistry.PeerStimulusMask(index);
        return ExperimentVisibility.CameraMask(currentConfig, id, (fallback & ~RuntimeRigRegistry.StimulusMask) | peers);
    }

    public void ApplyAsynchronousSample(ReplaySessionArchive.Sample sample)
    {
        latestAsynchronousSamples[sample.rig]=sample;
        if(Loading || !(currentConfig?["steps"] is JArray) || sample.scene!=importedName)return;
        RestoreAsynchronousSample(sample);
    }
    private void RestoreAsynchronousSample(ReplaySessionArchive.Sample sample)
    {
        JObject recordedStep=archive?.Presentations.IsCurrentContract==true?worldFrames.ConfigurationFor(sample.presentationId,sample.unityFrame,"dynamic:"+sample.rig):null;
        string stimulusKey=sample.StimulusKey+(archive?.Presentations.IsCurrentContract==true?"|inputs:"+(recordedStep?.ToString(Formatting.None)??"blank"):"");
        if(asynchronousKeys.TryGetValue(sample.rig,out string previous) && previous==stimulusKey)return;
        if(asynchronousRoots.TryGetValue(sample.rig,out var old) && old!=null){old.gameObject.SetActive(false);old.gameObject.AddComponent<RecordedPendingDestroy>();Destroy(old.gameObject);}
        var root=new GameObject("Recorded condition "+sample.rig).transform;root.SetParent(environmentRoot,false);
        asynchronousRoots[sample.rig]=root;asynchronousKeys[sample.rig]=stimulusKey;
        try
        {
            if(archive?.Presentations.IsCurrentContract==true)
            {
                var controller=importedScene.GetRootGameObjects().SelectMany(value=>value.GetComponentsInChildren<DynamicSequenceController>(true)).FirstOrDefault();
                // The recorded container's local TRS belongs to this original
                // controller's coordinate frame, never to the operator UI loader.
                root.SetParent(controller.transform,false);
                var step=recordedStep;
                if(step!=null)
                    using(new ReplayExecutionContext(archive,currentPresentation,archivedModelKeys,archivedTextures))
                        controller.RecreateRecordedStep(sample.rig,step,root,importedRigs.TryGetValue(sample.rig,out var rig)?rig:null);
                else root.gameObject.AddComponent<RecordedWorldStateTarget>().Key="dynamic:"+sample.rig;
            }
            else RestoreObjects(currentConfig,sample,root);
            // Seeking can create a new native stimulus without rebuilding the scene.
            // Freeze its scripts immediately; later Update callbacks must not overwrite
            // the realized pose/material checkpoint applied by the replay frame.
            if(archive?.Presentations.IsCurrentContract==true)FreezeHierarchy(root.gameObject,true);
        }
        catch(Exception error){if(archive?.Presentations.IsCurrentContract==true)throw;Warn("Recorded asynchronous condition: "+error.Message);}
    }
    public static string CanonicalRig(string name)=>ReplaySessionArchive.CanonicalRig(name);

    public static int ObjectLayerForRig(string id)
    {
        int layer=LayerMask.NameToLayer("Choice"+CanonicalRig(id));
        return layer>=0?layer:RuntimeRigRegistry.StimulusLayer(RuntimeRigRegistry.ParseIndex(CanonicalRig(id)));
    }

    public static Vector3 ResolveRecordedPosition(JObject specification)
    {
        if(specification["polar"] is JObject polar)return PolarPosition(polar);
        if(specification["position"] is JObject position)
        {
            if(position["x"]?.Type!=null && position["x"].Type!=JTokenType.Null && position["y"]?.Type!=null && position["y"].Type!=JTokenType.Null && position["z"]?.Type!=null && position["z"].Type!=JTokenType.Null)
                return new Vector3((float)position["x"],(float)position["y"],(float)position["z"]);
            return PolarPosition(position);
        }
        return Vector(specification["pos"]);
    }
    private static Vector3 GroundRecordedPosition(Vector3 position)
    {
        foreach(Terrain terrain in Terrain.activeTerrains)
        {
            if(terrain==null || terrain.terrainData==null)continue;
            Vector3 local=position-terrain.transform.position,size=terrain.terrainData.size;
            if(local.x>=0 && local.z>=0 && local.x<=size.x && local.z<=size.z)
            {position.y+=terrain.SampleHeight(position)+terrain.transform.position.y;break;}
        }
        return position;
    }
    private static Vector3 PolarPosition(JObject position)
    {
        double angle=((double?)position["angle"]??0)*Mathf.Deg2Rad,radius=(double?)position["radius"]??0;
        return new Vector3((float)(Math.Sin(angle)*radius),(float?)position["height"]??0,(float)(Math.Cos(angle)*radius));
    }

    private void RestoreObjects(JObject config,ReplaySessionArchive.Sample sample,Transform destination=null)
    {
        if(config==null)return;
        JObject step=ReplayStimulusState.Step(config,sample,out string decisionWarning);
        if(decisionWarning!=null)Warn(decisionWarning);
        if(step==null || !(step["objects"] is JArray objects))return;
        var rendered = new Dictionary<string,List<KeyValuePair<Renderer,JObject>>>();
        foreach(var spec in objects.OfType<JObject>())
        {
            if ((bool?)spec["enabled"] == false) continue;
            string modelPath = (string)spec["modelPath"];
            string prefabName=(string)spec["type"]??(string)spec["prefab"];
            if(string.IsNullOrEmpty(prefabName) && string.IsNullOrEmpty(modelPath))continue;
            GameObject prefab = null;
            if (!string.IsNullOrEmpty(modelPath))
            {
                if (!archivedModelKeys.TryGetValue(modelPath, out string key)) { Warn("Archived model unavailable: " + modelPath); continue; }
                prefab = ExternalModelLibrary.GetPrefab(key); prefabName = Path.GetFileNameWithoutExtension(modelPath);
            }
            if(prefabName.IndexOf("band",StringComparison.OrdinalIgnoreCase)>=0)
            {Warn("Band populations use their recorded agent tracks; live random band spawning is disabled.");continue;}
            if(prefab==null && (!prefabDict.TryGetValue(prefabName,out prefab) || prefab==null))
            {Warn("Replay prefab not present in built scene catalog: "+prefabName);continue;}
            foreach(string rig in config["steps"] is JArray?new List<string>{sample.rig}:rigIds.Count>0?rigIds:new List<string>{"VR1"})
            {
                var go=ExternalModelLibrary.InstantiatePrefab(prefab,destination??environmentRoot);go.name="Replay "+prefabName+" "+rig;
                if (!string.IsNullOrWhiteSpace(modelPath) || !string.IsNullOrWhiteSpace((string)spec["animationClip"]) || (float?)spec["animationSpeed"] is float animationSpeed && animationSpeed != 1)
                    ExternalModelLibrary.ConfigureAnimation(go, (string)spec["animationClip"], (float?)spec["animationSpeed"] ?? 1);
                FreezeVisual(go);
                go.transform.position=ResolveRecordedPosition(spec);
                if((bool?)spec["groundOnTerrain"]==true)go.transform.position=GroundRecordedPosition(go.transform.position);
                Vector3 rotation=spec["rotation"] is JObject r && r["x"]?.Type!=null && r["x"].Type!=JTokenType.Null && r["y"]?.Type!=null && r["y"].Type!=JTokenType.Null && r["z"]?.Type!=null && r["z"].Type!=JTokenType.Null?
                    new Vector3((float)r["x"],(float)r["y"],(float)r["z"]):new Vector3(0,(float?)spec["mu"]??0,0);
                go.transform.rotation=Quaternion.Euler(rotation);
                if(spec["scale"] is JObject scale)go.transform.localScale=new Vector3((float?)scale["x"]??1,(float?)scale["y"]??1,(float?)scale["z"]??1);
                if((bool?)spec["flip"]==true){var scaleValue=go.transform.localScale;scaleValue.x*=-1;go.transform.localScale=scaleValue;}
                int layer=ObjectLayerForRig(rig);if(layer>=0)SetLayer(go,layer);
                string materialName=(string)spec["material"]??(string)spec["mat"];
                materialDict.TryGetValue(materialName??"",out var material);
                foreach (var childRenderer in go.GetComponentsInChildren<Renderer>(true))
                {
                    if (material == null && !(spec["color"] is JArray)) continue;
                    var owned=RuntimeMaterialOwner.Assign(childRenderer, material ?? childRenderer.sharedMaterial);
                    if(owned!=null && spec["color"] is JArray color && color.Count>=3)owned.color=ColorValue(color);
                }
                var renderer=go.GetComponentInChildren<Renderer>(true);
                if(renderer!=null)
                {
                    if(!rendered.TryGetValue(rig,out var ordered))rendered[rig]=ordered=new List<KeyValuePair<Renderer,JObject>>();
                    ordered.Add(new KeyValuePair<Renderer,JObject>(renderer,spec));
                }
                if((bool?)spec["randomInitialRotation"]==true || (bool?)spec["useHeadingReference"]==true)
                    Warn("Randomized/heading-relative object onsets are not fully specified by static JSON. Refer to recorded onset logs; object reconstruction is approximate.");
                if (go.GetComponentInChildren<Animator>(true) != null || go.GetComponentInChildren<Animation>(true) != null || go.GetComponentInChildren<BogongSwarmRenderer>(true) != null)
                {
                    var animation = go.AddComponent<ReplayAnimationDriver>();
                    double onset = archive.Rigs.Values.SelectMany(samples => samples).Where(row => row.ContextKey == sample.ContextKey).Select(row => row.time).DefaultIfEmpty(sample.time).Min();
                    objectAnimations[animation] = onset;
                    Warn("Configured object animations are sampled from the saved condition clock. Historical unrecorded controller transitions or random phases may differ.");
                }
            }
        }
        if(sample.colorsSwapped)
            foreach(var rig in rendered.Values)
            {
                bool explicitColors=rig.Any(pair=>pair.Value["swapColor"] is JArray color && color.Count>=3);
                if(explicitColors)
                {
                    foreach(var pair in rig)
                        if(pair.Key!=null && pair.Key.sharedMaterial!=null && pair.Value["swapColor"] is JArray color && color.Count>=3)
                            pair.Key.sharedMaterial.color=ColorValue(color);
                }
                else if(rig.Count>=2 && rig[0].Key!=null && rig[1].Key!=null)
                {
                    Color first=rig[0].Key.sharedMaterial.color;
                    rig[0].Key.sharedMaterial.color=rig[1].Key.sharedMaterial.color;
                    rig[1].Key.sharedMaterial.color=first;
                }
            }
    }

    private void RestoreRugosity(JObject config)
    {
        if(archive?.Presentations.IsCurrentContract==true)
        {RugosityWorld.Apply(importedScene,config?["rugosity"]?.ToObject<RugosityConfig>());return;}
        if(!(config?["rugosity"] is JObject rugosity) || !importedScene.IsValid())return;
        string visual=(string)rugosity["visualSurface"];
        foreach(var root in importedScene.GetRootGameObjects())
        {
            foreach(var surface in root.GetComponentsInChildren<RugositySurface>(true))
            {
                string selected=string.IsNullOrEmpty(visual)?surface.GetComponentInParent<RugosityWorld>(true)?.settings.visualSurface:visual;
                if(!string.IsNullOrEmpty(selected))surface.SetRoles(surface.surfaceId==selected,false);
            }
            foreach(var world in root.GetComponentsInChildren<RugosityWorld>(true))world.ApplyReplayTextureScale((float?)rugosity["textureScale"]);
        }
    }

    private void RestoreSky(string id,JObject config)
    {
        if(currentSky==id && (skyTexture!=null || string.IsNullOrEmpty(id)))
        {
            // Two phases can reuse identical image bytes with a different
            // azimuth; only apply panorama rotation when a panorama material is active.
            if(skyMaterial!=null && RenderSettings.skybox==skyMaterial)
                ExperimentSky.Apply(config);
            return;
        }
        ReleaseSky();
        RenderSettings.ambientMode=importedAmbientMode;RenderSettings.ambientLight=importedAmbientLight;
        RenderSettings.ambientSkyColor=importedAmbientSky;RenderSettings.ambientEquatorColor=importedAmbientEquator;
        RenderSettings.ambientGroundColor=importedAmbientGround;RenderSettings.fog=importedFog;
        RenderSettings.fogColor=importedFogColor;RenderSettings.fogDensity=importedFogDensity;
        RenderSettings.fogStartDistance=importedFogStart;RenderSettings.fogEndDistance=importedFogEnd;
        string path=!string.IsNullOrEmpty(id)?archive?.SkyImage(id):null;
        if(path==null && string.IsNullOrEmpty(id) && config?["skyboxPath"]?.Type==JTokenType.String)path=archive?.Resolve((string)config["skyboxPath"]);
        if(path!=null)
        {
            // Decode panorama in sRGB (linear: false) on NightSky/Panorama to match NightSkyController acquisition.
            skyTexture=new Texture2D(2,1,TextureFormat.RGBA32,false,false){name="Recorded replay sky"};
            if(!skyTexture.LoadImage(File.ReadAllBytes(path)))throw new InvalidDataException("Saved sky image could not be decoded.");
            skyTexture.wrapModeU=TextureWrapMode.Repeat;skyTexture.wrapModeV=TextureWrapMode.Clamp;skyTexture.filterMode=FilterMode.Bilinear;
            Shader shader=Resources.Load<Shader>("NightSky/Panorama");
            if(shader==null)throw new InvalidOperationException("Recorded sky shader is missing.");
            skyMaterial=new Material(shader){name="Recorded replay sky material"};skyMaterial.mainTexture=skyTexture;
            NightSkyController.ConfigurePanoramaAspect(skyMaterial,skyTexture.width,skyTexture.height);
            RenderSettings.skybox=skyMaterial;
            ExperimentSky.Apply(config);
        }
        else
        {
            Material resourceSky=null;
            if(string.IsNullOrEmpty(id) && config?["skybox"]?.Type==JTokenType.String)
            {
                string skyName=(string)config["skybox"];
                if(!string.IsNullOrWhiteSpace(skyName))resourceSky=Resources.Load<Material>(skyName);
            }
            RenderSettings.skybox=string.IsNullOrEmpty(id)?(resourceSky??importedDefaultSky):null;
            if(!string.IsNullOrEmpty(id))Warn("The recorded sky could not be restored; no current-time sky is substituted.");
        }
    }
    private void ReleaseSky()
    {
        if(RenderSettings.skybox==skyMaterial)RenderSettings.skybox=previousSky;
        if(skyMaterial!=null)Destroy(skyMaterial);if(skyTexture!=null)Destroy(skyTexture);
        skyMaterial=null;skyTexture=null;currentSky=null;
    }

    public BogongSwarmRenderer CreateRecordedBogongBatch(string kind, string layer, Transform parent)
    {
        if (kind != "Swarm") return null;
        var visuals = currentVisualConfig ?? currentConfig;
        var swarm = visuals?["swarm"] as JObject ?? visuals;
        int layerId = RecordedLayer(layer);
        var resolved = (currentPresentation?["populationVisuals"] as JArray)?.OfType<JObject>()
            .FirstOrDefault(v => (string)v["kind"] == kind && (string)v["family"] == "Swarm" &&
                ((string)v["layer"] == layer || layerId >= 0 && RecordedLayer((string)v["layer"]) == layerId));
        if (!string.Equals((string)(resolved?["agentVisual"] ?? swarm?["agentVisual"]), "Bogong", StringComparison.OrdinalIgnoreCase)) return null;
        var config = (resolved?["bogongVisual"] ?? swarm?["bogongVisual"])?.ToObject<BogongVisualConfig>() ?? new BogongVisualConfig();
        float units = (float?)(resolved?["worldUnitsPerMetre"] ?? swarm?["worldUnitsPerMetre"]) ?? 1;
        var host = new GameObject("Recorded Bogong batch " + layer);
        host.transform.SetParent(parent, false);
        if (layerId >= 0) host.layer = layerId;
        var renderer = host.AddComponent<BogongSwarmRenderer>();
        renderer.ConfigureRecorded(config, units);
        return renderer;
    }

    public GameObject CreateAgentVisual(string kind,string name,string layer,Transform parent,float fallbackSize, bool batchedBogong = false)
    {
        if (batchedBogong)
        {
            // Keep individual positions for overview annotations. The shared layer mesh draws the moths.
            var marker = new GameObject("Recorded agent " + name);
            marker.transform.SetParent(parent, false);
            int markerLayer = RecordedLayer(layer);
            if (markerLayer >= 0) marker.layer = markerLayer;
            marker.AddComponent<ReplayAnimationDriver>();
            return marker;
        }
        if(kind=="Band"&&archive.Presentations.IsCurrentContract)
        {
            var original=importedScene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<ChoiceController>(true)).FirstOrDefault();
            if(original==null)throw new InvalidDataException("The acquisition Band controller is missing.");
            var band=original.CreateRecordedBandVisual(name,parent);FreezeVisual(band);band.AddComponent<ReplayAnimationDriver>();
            int bandLayer=RecordedLayer(layer);if(bandLayer>=0)SetLayer(band,bandLayer);return band;
        }
        JObject visuals = currentVisualConfig ?? currentConfig;
        JObject swarm=visuals?["swarm"] as JObject??visuals;
        var manifest=(currentPresentation?["populationVisuals"] as JArray??new JArray()).OfType<JObject>().Where(value=>(string)value["kind"]==kind&&((string)value["layer"]==layer||RecordedLayer((string)value["layer"])>=0&&RecordedLayer((string)value["layer"])==RecordedLayer(layer))).ToArray();
        var resolved=manifest.FirstOrDefault(value=>(string)value["family"]=="Kannadi")??manifest.FirstOrDefault();
        var resolvedSwarm=manifest.FirstOrDefault(value=>(string)value["family"]=="Swarm");
        if(kind=="Swarm" && string.Equals((string)(resolvedSwarm?["agentVisual"]??swarm?["agentVisual"]),"Bogong",StringComparison.OrdinalIgnoreCase))
        {
            var agent=new GameObject("Recorded agent "+name);agent.transform.SetParent(parent,false);
            var renderHost=new GameObject("Recorded Bogong visual");renderHost.transform.SetParent(agent.transform,false);
            int agentLayer=RecordedLayer(layer);if(agentLayer>=0){agent.layer=agentLayer;renderHost.layer=agentLayer;}
            var visual=(resolvedSwarm?["bogongVisual"]??swarm["bogongVisual"])?.ToObject<BogongVisualConfig>()??new BogongVisualConfig();
            renderHost.AddComponent<BogongSwarmRenderer>().Configure(new[]{agent},visual,(float?)(resolvedSwarm?["worldUnitsPerMetre"]??swarm["worldUnitsPerMetre"])??1);
            agent.AddComponent<ReplayAnimationDriver>();
            return agent;
        }
        var catalog=Resources.Load<KannadiPrefabCatalog>("KannadiPrefabCatalog");
        string externalPath = (string)visuals?["kannadiModelPath"];
        if (string.IsNullOrWhiteSpace(externalPath)) externalPath = (string)swarm?["modelPath"];
        string selection=kind=="Kannadi"?(string)visuals?["kannadiTilePrefab"]:(string)swarm?["locustPrefab"];
        GameObject prefab=!string.IsNullOrEmpty(selection)?catalog?.Find(selection):catalog?.Find("SimulatedLocust");
        if(archive.Presentations.IsCurrentContract&&resolved!=null)
        {
            if((string)resolved["family"]=="Kannadi")
            {
                string rigId=(string)resolved["rig"];
                var original=importedRigs.TryGetValue(rigId,out var rig)?rig.GetComponent<Kannadi>():null;
                if(original==null)throw new InvalidDataException("Original Kannadi population factory is missing: "+rigId);
                var settings=visuals.ToObject<KannadiConfig>();settings.kannadiTilePrefab=(string)resolved["prefab"];
                using(new ReplayExecutionContext(archive,currentPresentation,archivedModelKeys,archivedTextures))prefab=original.ResolvePrefab(settings);
            }
            else prefab=catalog?.Find((string)resolved["prefab"]);
        }
        if (!string.IsNullOrEmpty(externalPath))
        {
            if(archivedModelKeys.TryGetValue(externalPath,out string externalKey))prefab=ExternalModelLibrary.GetPrefab(externalKey);
            else if(archive.Presentations.IsCurrentContract)throw new InvalidDataException("Required archived population model was not loaded: "+externalPath);
        }
        if(prefab==null&&archive.Presentations.IsCurrentContract)throw new InvalidDataException("Required original population prefab is missing: "+selection);
        GameObject go=prefab!=null?ExternalModelLibrary.InstantiatePrefab(prefab,parent):GameObject.CreatePrimitive(PrimitiveType.Capsule);
        if (!string.IsNullOrWhiteSpace(externalPath) && prefab != null) ExternalModelLibrary.ConfigureAnimation(go);
        JArray groups = kind == "Swarm" ? (resolvedSwarm?["agentGroups"] ?? swarm?["agentGroups"]) as JArray : null;
        if (groups != null && groups.Count > 0 && GroupAppearance(name, groups) == SwarmAgentAppearance.Black)
            StockLocustAppearance.ApplyBlack(go);
        else
            using (new ReplayExecutionContext(archive, currentPresentation, archivedModelKeys, archivedTextures))
                ModelAppearance.Apply(go, (kind == "Kannadi" ? visuals?["modelAppearance"] : swarm?["modelAppearance"])?.ToObject<ModelAppearanceConfig>());
        if(prefab==null){go.transform.SetParent(parent,false);go.transform.localScale=Vector3.one*fallbackSize;Warn("An agent model was unavailable; pose markers are shown.");}
        go.name="Recorded agent "+name;FreezeVisual(go);
        go.AddComponent<ReplayAnimationDriver>();
        int layerId=RecordedLayer(layer);if(layerId>=0)SetLayer(go,layerId);
        if (periodicViewArenaSize.HasValue)
            PeriodicArenaView.RegisterBody(go);
        return go;
    }
    private static SwarmAgentAppearance GroupAppearance(string name, JArray groups)
    {
        // The spawner retains its global index across material groups and across
        // packed/CSV readers. Replay uses the archived effective group order.
        int suffix = name?.LastIndexOf('_') ?? -1;
        if (suffix >= 0 && int.TryParse(name.Substring(suffix + 1), out int index) && index >= 0)
        {
            foreach (var group in groups)
            {
                int count = (int)group["count"];
                if (index < count) return group["appearance"]?.ToObject<SwarmAgentAppearance>() ?? SwarmAgentAppearance.Stock;
                index -= count;
            }
        }
        throw new InvalidDataException("Recorded agent has no archived swarm group: " + name);
    }

    private static int RecordedLayer(string label)
    {
        int layer=LayerMask.NameToLayer(label);
        if(layer>=0)return layer;
        if(label!=null && label.StartsWith("AgentsVR",StringComparison.Ordinal) && int.TryParse(label.Substring(8),out int index))return RuntimeRigRegistry.StimulusLayer(index);
        if(label!=null && label.StartsWith("SimulatedLocustsVR",StringComparison.Ordinal) && int.TryParse(label.Substring(18),out int source))return RuntimeRigRegistry.StimulusLayer(source);
        return -1;
    }
    public static void FreezeVisual(GameObject visual) => FreezeHierarchy(visual,true);

    private static void SetLayer(GameObject root,int layer){root.layer=layer;foreach(Transform child in root.transform)SetLayer(child.gameObject,layer);}
    private static Vector3 Vector(JToken value) => value is JArray array && array.Count>=3?new Vector3((float)array[0],(float)array[1],(float)array[2]):Vector3.zero;
    private static Color ColorValue(JArray array)=>new Color((float)array[0],(float)array[1],(float)array[2],array.Count>3?(float)array[3]:1);
    private void Warn(string message){archive?.Warn(message);}
    private void ClearEnvironment()
    {
        objectAnimations.Clear();
        if(environmentRoot!=null)foreach(Transform child in environmentRoot){child.gameObject.SetActive(false);child.gameObject.AddComponent<RecordedPendingDestroy>();Destroy(child.gameObject);}
        foreach(var root in asynchronousRoots.Values)
            if(root!=null&&root.GetComponent<RecordedPendingDestroy>()==null)
            {root.gameObject.SetActive(false);root.gameObject.AddComponent<RecordedPendingDestroy>();Destroy(root.gameObject);}
        asynchronousKeys.Clear();asynchronousRoots.Clear();
    }
    public void ApplyAnimationClock(double seconds)
    {
        if (Loading) return;
        foreach (var pair in objectAnimations) if (pair.Key != null) pair.Key.Sample(null, Math.Max(0, seconds - pair.Value));
    }

    private void RestoreCanonicalPresentation(ReplaySessionArchive.Sample sample)
    {
        if(!importedScene.IsValid()||!importedScene.isLoaded)throw new InvalidDataException("Acquisition scene is missing from its own build.");
        currentPresentation=archive.Presentations.For(sample.presentationId);
        periodicViewArenaSize = null;
        if (currentPresentation["mixedPopulation"]?["periodicView"] is JToken periodicView)
        {
            if (!(periodicView is JObject bounds))
                throw new InvalidDataException("Recorded periodic animal view settings are invalid.");
            float width = (float?)bounds["width"] ?? 0;
            float depth = (float?)bounds["depth"] ?? 0;
            if (!(width > 0) || !(depth > 0) || float.IsInfinity(width) || float.IsInfinity(depth))
                throw new InvalidDataException("Recorded periodic animal view requires finite positive arena dimensions.");
            periodicViewArenaSize = new Vector2(width, depth);
        }
        else if ((bool?)currentVisualConfig?[nameof(KannadiConfig.seamlessPeriodicView)] == true)
            throw new InvalidDataException("Recorded periodic animal view settings are missing.");
        var parameters=currentPresentation["parameters"].ToObject<Dictionary<string,object>>();
        parameters[ExperimentPhases.PayloadKey]=currentConfig.DeepClone();
        foreach(var saved in currentPresentation["rigsBeforeApply"] as JArray??new JArray())
            if(importedRigs.TryGetValue((string)saved["id"],out var rig))
            {var p=(JArray)saved["position"];var r=(JArray)saved["rotation"];rig.SetPositionAndRotation(new Vector3((float)p[0],(float)p[1],(float)p[2]),new Quaternion((float)r[0],(float)r[1],(float)r[2],(float)r[3]));}
        Scene prior=SceneManager.GetActiveScene();SceneManager.SetActiveScene(importedScene);
        try
        {
            using(new ReplayExecutionContext(archive,currentPresentation,archivedModelKeys,archivedTextures))
            using(ExperimentRandom.RestoreCheckpoint((JObject)currentPresentation["initializationRandom"]))
            {
                ExperimentVisibility.Restore(importedScene);
                var roots=importedScene.GetRootGameObjects();
                var choice=roots.SelectMany(root=>root.GetComponentsInChildren<ChoiceController>(true)).FirstOrDefault();
                var optomotor=roots.SelectMany(root=>root.GetComponentsInChildren<OptomotorSceneController>(true)).FirstOrDefault();
                if(choice!=null)choice.InitializeScene(parameters);
                else if(optomotor!=null)optomotor.InitializeScene(parameters);
                else if(currentConfig["steps"] is JArray)
                    foreach(var row in latestAsynchronousSamples.Values.Where(row=>row.scene==sample.scene).ToArray())RestoreAsynchronousSample(row);
                else
                {
                    var host=roots.FirstOrDefault(root=>root.GetComponentInChildren<Kannadi>(true)!=null);
                    if(host!=null)
                    {
                        var worldObjects=host.GetComponent<KannadiWorldObjects>();
                        if(worldObjects==null)worldObjects=host.AddComponent<KannadiWorldObjects>();
                        worldObjects.Apply(currentVisualConfig?["objects"]?.ToObject<SceneObject[]>(),ReplayExecutionContext.Rigs(importedScene));
                    }
                }
                LocustGround.Apply(importedScene, currentVisualConfig?[LocustGroundConfig.Field]?.ToObject<LocustGroundConfig>());
                ExperimentWorldObjects.Apply(importedScene,currentConfig);
                RestoreRugosity(currentConfig);ExperimentSun.Apply(importedScene,currentConfig);
                ExperimentVisibility.Apply(importedScene,currentConfig);
                importedAmbientMode=RenderSettings.ambientMode;importedAmbientLight=RenderSettings.ambientLight;
                importedAmbientSky=RenderSettings.ambientSkyColor;importedAmbientEquator=RenderSettings.ambientEquatorColor;importedAmbientGround=RenderSettings.ambientGroundColor;
                importedFog=RenderSettings.fog;importedFogColor=RenderSettings.fogColor;importedFogDensity=RenderSettings.fogDensity;importedFogStart=RenderSettings.fogStartDistance;importedFogEnd=RenderSettings.fogEndDistance;
                foreach(var root in importedScene.GetRootGameObjects())
                {
                    if(root==null)continue;
                    FreezeHierarchy(root,false);
                    foreach(var camera in root.GetComponentsInChildren<Camera>(true))
                        if(camera!=null && camera.CompareTag("MainCamera"))camera.tag="Untagged";
                }
                foreach(var root in asynchronousRoots.Values)if(root!=null)FreezeHierarchy(root.gameObject,true);
            }
        }
        finally{if(prior.IsValid()&&prior.isLoaded)SceneManager.SetActiveScene(prior);}
    }
    /// <summary>Applies per-rendered-frame world targets, shader clocks, and recorded camera culling masks from <c>world_state.jsonl</c>.</summary>
    public void ApplyRecordedWorldFrame(ReplaySessionArchive.Sample sample)
    {
        if(Loading||worldFrames==null||sample==null)return;
        try
        {
            JObject clock;
            using(new ReplayExecutionContext(archive,currentPresentation,archivedModelKeys,archivedTextures))
                clock=worldFrames.Apply(sample.presentationId,sample.unityFrame,FindObjectsByType<RecordedWorldStateTarget>(FindObjectsInactive.Include,FindObjectsSortMode.None));
            foreach(var camera in gameObject.scene.GetRootGameObjects().SelectMany(root=>root.GetComponentsInChildren<Camera>(true)))
            {
                if(camera==null)continue;
                var renderClock=camera.GetComponent<ReplayRenderClock>();
                if(renderClock==null)renderClock=camera.gameObject.AddComponent<ReplayRenderClock>();
                renderClock.SetClock((JObject)clock["shaderGlobals"]);
            }
            bool hadRecordedMasks = recordedFieldCameraMasks.Count > 0;
            recordedFieldCameraMasks.Clear();
            if (clock["renderEnvironment"]?["cameras"] is JArray recordedCameras)
            {
                int overlayMask = LayerMask.GetMask("OverheadCameraMarkers", "UI");
                foreach (var entry in recordedCameras.OfType<JObject>())
                {
                    string rig = CanonicalRig((string)entry["rig"]);
                    string camName = (string)entry["camera"];
                    if (string.IsNullOrEmpty(rig) || entry["cullingMask"] == null) continue;
                    if (camName == "Main Camera F" || !recordedFieldCameraMasks.ContainsKey(rig))
                        recordedFieldCameraMasks[rig] = ((int)entry["cullingMask"]) & ~overlayMask;
                }
            }
            if (hadRecordedMasks || recordedFieldCameraMasks.Count > 0)
            {
                var controller = ResolveReplayController();
                if (controller != null) controller.ApplyRecordedCameraMasks();
            }
        }
        catch(Exception error)
        {
            var controller=ResolveReplayController();
            if(controller!=null)controller.StopForFidelityError(error.Message);
        }
    }

    // Retain inspector/event integrations for older scenes; session replay reads saved JSON above.
    public void LoadDesign(string fileName=null)
    {
        if(!string.IsNullOrEmpty(fileName))designFileName=fileName;
        string path=archive?.Resolve(designFileName);
        if(path==null || !File.Exists(path))return;
        var document=JObject.Parse(File.ReadAllText(path));legacySteps.Clear();
        foreach(var step in (document["steps"] as JArray??new JArray()).OfType<JObject>())legacySteps[(string)step["name"]??""]=step;
    }
    public void ApplyStep(string stepName)
    {
        if(!legacySteps.TryGetValue(stepName,out var step))return;
        ClearEnvironment();RestoreObjects(step,new ReplaySessionArchive.Sample{stepName=stepName});
    }
    public CameraSpec[] GetCameraSpecs(string stepName)=>legacySteps.TryGetValue(stepName,out var step)?step["camera"]?.ToObject<CameraSpec[]>():null;
    private void OnDestroy()
    {
        worldFrames?.Dispose();worldFrames=null;
        ModelTextureLibrary.Clear(archivedTextures);
        SceneManager.sceneLoaded-=FreezeLoadedScene;ReleaseSky();
        foreach(var light in previewLights)if(light.Key!=null)light.Key.enabled=light.Value;
        if(importedScene.IsValid() && importedScene.isLoaded)SceneManager.UnloadSceneAsync(importedScene);
    }
}
