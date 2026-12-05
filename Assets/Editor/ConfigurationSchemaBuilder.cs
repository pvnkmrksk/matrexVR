#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>Regenerate JSON Schema from the same contracts that the experiment loaders consume.</summary>
public sealed class ConfigurationSchemaBuilder : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;
    public void OnPreprocessBuild(BuildReport report) => Generate();
    private static readonly DefaultContractResolver Resolver = new DefaultContractResolver();
    private const double FloatSchemaLimit = 3.40282347E+38d;
    private static string FormatEnumDefault(Enum value) =>
        value is CameraClearFlags flags && flags == CameraClearFlags.SolidColor
            ? nameof(CameraClearFlags.SolidColor)
            : value.ToString();
    [MenuItem("Tools/Experiment setup/Open setup screen (Play)")]
    public static void Preview()
    {
        if(EditorApplication.isPlaying) return;
        if(!UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Generate();
        UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/ControlScene.unity");
        SessionState.SetBool("ConfigWorkbench.Preview",true);
        EditorApplication.isPlaying=true;
    }
    [InitializeOnLoadMethod]
    private static void ClearPreviewOnStop()
    { EditorApplication.playModeStateChanged+=s=>{ if(s==PlayModeStateChange.EnteredEditMode) SessionState.SetBool("ConfigWorkbench.Preview",false); }; }
    [MenuItem("Tools/Experiment setup/Regenerate JSON schemas")]
    public static void Generate()
    {
        var schemas = BuildSchemas(Application.streamingAssetsPath);
        string root=Path.Combine(Application.dataPath,"Resources/ConfigurationUI"); Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root,"schemas.json"),schemas.ToString(Formatting.Indented)+"\n");
        AssetDatabase.Refresh();
    }
    public static JObject BuildSchemas(string streamingAssetsPath)
    {
        var schemas = new JObject {
            ["system"] = new JObject { ["type"]="object", ["additionalProperties"]=true, ["properties"]=new JObject {
                ["targetDisplay"]=Schema(typeof(int)), ["targetFrameRate"]=Schema(typeof(int)), ["vSyncCount"]=Schema(typeof(int)),
                [StimulusResolutionConfig.Field]=Schema(typeof(StimulusResolutionConfig)),
                ["saveSwarmData"]=Schema(typeof(bool)), ["saveTrackerVideo"]=Schema(typeof(bool)), ["configs"]=Schema(typeof(SystemConfig[])), ["telemetry"]=Schema(typeof(TelemetryConfig)),
                ["statusOverlay"]=Schema(typeof(StatusOverlayConfig)), ["overheadCamera"]=Schema(typeof(OverheadCameraConfig)),
                ["frameOverlay"]=Schema(typeof(OverlayPlacementConfig)),["desktopControls"]=Schema(typeof(OverlayPlacementConfig)),
                ["apparatusConfiguration"]=ApparatusConfigurationSchema(),
                ["desktopQuickStart"]=QuickStartMarkerSchema(),
                ["quickStart"]=QuickStartMarkerSchema() } },
            ["sequence"]=Schema(typeof(SequenceConfig)), ["choice"]=Schema(typeof(SceneConfig)),
            ["swarm"]=Schema(typeof(KannadiConfig)), ["kannadi"]=Schema(typeof(KannadiConfig)),
            ["optomotor"]=Schema(typeof(OptomotorConfig)),
            ["rugosity"]=Schema(typeof(RugosityConfig)),
            ["dynamic-choice"]=Schema(typeof(DynamicSequenceController).GetNestedType("DesignFile",BindingFlags.NonPublic))
        };
        foreach (var property in schemas.Properties().ToList())
        {
            var schema=(JObject)property.Value;
            schema["$schema"]="https://json-schema.org/draft/2020-12/schema";
            schema["$id"]="urn:matrex:config:"+property.Name;
            schema["title"]=property.Name;
            if(property.Name!="system"&&property.Name!="rugosity")
            {
                schema["properties"]["title"]=new JObject { ["type"]="string",["default"]="",["x-ui"]=new JObject { ["help"]="Optional human-readable experiment or paradigm name. The file path remains visible separately." } };
                schema["properties"]["comments"]=new JObject { ["type"]="string",["default"]="",["x-ui"]=new JObject { ["help"]="Optional notes retained in this configuration and the run archive." } };
                if(property.Name!="sequence")schema["properties"]["sun"]=Schema(typeof(SunConfig));
                if(property.Name!="sequence")
                {
                    var common=(JObject)schema["properties"];
                    if(common["nightSky"]==null)common["nightSky"]=Schema(typeof(NightSkyConfig));
                    EnsureNightSkyExtensions(common["nightSky"] as JObject);
                    if(common["uniformSkyColor"]==null)common["uniformSkyColor"]=Schema(typeof(ColorConfig));
                    if(common["skyboxPath"]==null)common["skyboxPath"]=new JObject { ["type"]="string",["default"]="" };
                    EnsureClipPlaneExtensions(common);
                }
                EnsureObjectExtensions(schema["properties"]["objects"]?["items"] as JObject);
                if(property.Name=="optomotor") EnsureOptomotorExtensions(schema["properties"]["stimuli"]?["items"] as JObject);
                if(property.Name!="sequence")schema["properties"][ExperimentSky.RotationField]=new JObject {
                    ["type"]="number",["minimum"]=0,["maximum"]=360,["default"]=0,
                    ["x-ui"]=new JObject { ["unit"]="degrees",["help"]="Rotate an imported panorama horizontally. Zero preserves its original orientation; 360 is one complete turn." }
                };
                if(property.Name!="sequence")
                {
                    var visibility=Schema(typeof(VisibilityMatrixConfig));
                    visibility["default"]=ExperimentVisibility.Default();
                    visibility["properties"]["enabled"]["default"]=false;
                    visibility["properties"]["rows"]["maxItems"]=RuntimeRigRegistry.MaximumRigCount;
                    visibility["properties"]["rows"]["items"]["maxItems"]=RuntimeRigRegistry.MaximumRigCount;
                    visibility["x-ui"]=new JObject { ["help"]="Rows are observers VR1–VR16; columns are the VR population layers they see. The matrix changes no ground, sky, or private Choice-object layers. Disabled preserves the normal scene visibility." };
                    schema["properties"][ExperimentVisibility.Field]=visibility;
                }
            }
            string template=property.Name=="system"?"system_config":property.Name;
            string path=Path.Combine(streamingAssetsPath,"Templates",template+".template.json");
            if(File.Exists(path)) schema["default"]=JObject.Parse(File.ReadAllText(path));
            if(property.Name=="choice" || property.Name=="swarm" || property.Name=="kannadi" || property.Name=="optomotor")
            {
                schema["properties"]["autoTrimSettings"]=Schema(typeof(AutoTrimConfig));
                var phase=(JObject)schema.DeepClone(); phase.Remove("$id"); phase.Remove("$schema"); phase.Remove("default");
                var props=(JObject)phase["properties"];
                props.Remove("title");props.Remove("comments");
                props["enabled"]=new JObject { ["type"]="boolean",["default"]=true };
                props["durationSeconds"]=new JObject { ["type"]="number",["exclusiveMinimum"]=0,["default"]=10,["x-ui"]=new JObject { ["unit"]="seconds",["slider"]=new JObject { ["min"]=1,["max"]=3600,["step"]=1 } } };
                props["autoTrimSettings"]=Schema(typeof(AutoTrimConfig));
                props["headingReference"]=Schema(typeof(HeadingReferenceConfig));
                if(property.Name=="swarm"||property.Name=="kannadi") props["swarm"]=Schema(typeof(SwarmConfig));
                schema["properties"]["preStimulus"]=phase.DeepClone();
                schema["properties"]["preStimulus"]["properties"]["enabled"]["default"]=false;
                schema["properties"]["stimulus"]=phase.DeepClone();
                schema["properties"]["postStimulus"]=phase.DeepClone();
                schema["properties"]["postStimulus"]["properties"]["enabled"]["default"]=false;
            }
        }
        var system=schemas["system"];
        system["required"]=new JArray("configs"); system["properties"]["configs"]["minItems"]=1;
        system["properties"]["configs"]["type"]="array";
        // Top-level monitoring objects are optional, but have real runtime defaults.
        // Expose those to the form without inserting them into the user's JSON.
        system["properties"]["telemetry"]["default"]=JToken.FromObject(new TelemetryConfig());
        system["properties"]["statusOverlay"]["default"]=JToken.FromObject(new StatusOverlayConfig());
        system["properties"]["frameOverlay"]["default"]=JToken.FromObject(new OverlayPlacementConfig());
        system["properties"]["desktopControls"]["default"]=JToken.FromObject(new OverlayPlacementConfig { targetDisplay=-1 });
        system["properties"]["desktopControls"]["properties"]["targetDisplay"]["default"]=-1;
        system["properties"]["overheadCamera"]["default"]=JToken.FromObject(new OverheadCameraConfig());
        system["properties"]["targetDisplay"]["minimum"]=0;
        system["properties"]["targetDisplay"]["default"]=1;
        system["properties"]["targetFrameRate"]["default"]=60;
        system["properties"]["vSyncCount"]["default"]=0;
        system["properties"]["saveSwarmData"]["default"]=true;
        system["properties"]["saveTrackerVideo"]["default"]=true;
        system["properties"]["saveTrackerVideo"]["x-ui"]=new JObject { ["help"]="Permit automatic camera video for this experiment. Individual tracker video settings still apply. Turning this off leaves tracking and VR data recording active." };
        system["properties"]["vSyncCount"]["minimum"]=0; system["properties"]["vSyncCount"]["maximum"]=4;
        var stimulusResolution = system["properties"][StimulusResolutionConfig.Field];
        stimulusResolution["default"] = JToken.FromObject(new StimulusResolutionConfig());
        stimulusResolution["x-ui"] = new JObject { ["help"] = StimulusResolutionConfig.Help };
        var resolutionFields = stimulusResolution["properties"];
        resolutionFields["mode"]["enum"] = new JArray(StimulusResolutionConfig.Modes);
        foreach (string field in new[] { "width", "height" })
        {
            resolutionFields[field]["minimum"] = 1;
            resolutionFields[field]["maximum"] = StimulusResolutionConfig.MaximumDimension;
            resolutionFields[field]["x-ui"] = new JObject { ["unit"] = "px", ["visibleWhen"] = Rule("mode", StimulusResolutionConfig.CustomMode) };
        }
        system["properties"]["targetFrameRate"]["x-ui"]=new JObject { ["enabledWhen"]=Rule("vSyncCount",0),["help"]="Positive FPS, or -1 for uncapped. vSync overrides this value." };
        system["properties"]["targetFrameRate"]["x-ui"]["slider"]=new JObject { ["min"]=30,["max"]=240,["step"]=1 };
        var rig=system["properties"]["configs"]["items"];
        rig["required"]=new JArray("vrId");
        rig["properties"]["sphereDiameter"]["x-ui"]=new JObject { ["visibleWhen"]=Rule("closedLoopMode","FicTrac","Hejjetrac","HejjéTrac","hejjetrak",0,3),["help"]="Walking ball diameter in centimetres. Hidden in wing-angle flight mode." };
        rig["properties"]["targetDisplay"]["x-ui"]=new JObject { ["readOnly"]=true,["help"]="An explicit rig display takes precedence. Omission inherits the top-level or command-line display; effective JSON preserves that inheritance." };
        schemas["sequence"]["required"]=new JArray("sequences");
        schemas["sequence"]["properties"]["sequences"]["type"]="array";
        schemas["swarm"]["properties"]["swarm"]=Schema(typeof(SwarmConfig));
        schemas["kannadi"]["properties"]["swarm"]=Schema(typeof(SwarmConfig));
        var item=schemas["sequence"]["properties"]["sequences"]["items"];
        item["required"]=new JArray("sceneName","duration","parameters");
        item["properties"]["duration"]["exclusiveMinimum"]=0;
        item["properties"]["autoTrimSettings"]["x-ui"]=new JObject { ["enabledWhen"]=Rule("autoTrim",true) };
        item["properties"]["parameters"]=new JObject { ["type"]="object", ["additionalProperties"]=true, ["properties"]=new JObject {
            ["rugosity"]=Schema(typeof(RugosityConfig)),
            ["configFile"]=new JObject { ["type"]="string",["default"]="Templates/experiment.template.json",["x-ui"]=new JObject { ["visibleWhen"]=new JObject { ["ancestorProperty"]="sceneName",["notEquals"]="Choice_desync" } } },
            ["design"]=new JObject { ["type"]="string",["default"]="Templates/dynamic-choice.template.json",["x-ui"]=new JObject { ["visibleWhen"]=new JObject { ["ancestorProperty"]="sceneName",["equals"]="Choice_desync" } } }
        } };
        return schemas;
    }
    private static JObject ApparatusConfigurationSchema() => new JObject
    {
        ["type"] = new JArray("object", "null"),
        ["additionalProperties"] = true,
        ["properties"] = new JObject
        {
            ["version"] = new JObject { ["type"] = "integer", ["minimum"] = 1, ["default"] = 1 },
            ["configured"] = new JObject { ["type"] = "boolean", ["default"] = false },
            ["presentation"] = new JObject { ["type"] = new JArray("string", "null"), ["enum"] = new JArray("led", "desktop", "monitors", JValue.CreateNull()), ["default"] = "desktop" },
            ["monitorCount"] = new JObject { ["type"] = "integer", ["minimum"] = 1, ["default"] = 1 },
            ["launchInstalledTrackers"] = new JObject { ["type"] = "boolean", ["default"] = false }
        },
        ["x-ui"] = new JObject { ["help"] = "Hardware and display profile marker saved by Apparatus setup (version=1, configured=true)." }
    };
    private static JObject QuickStartMarkerSchema() => new JObject
    {
        ["type"] = new JArray("object", "null"),
        ["additionalProperties"] = true,
        ["properties"] = new JObject
        {
            ["version"] = new JObject { ["type"] = "integer", ["minimum"] = 1, ["default"] = 1 },
            ["mode"] = new JObject { ["type"] = new JArray("string", "null"), ["default"] = "flying" },
            ["scene"] = new JObject { ["type"] = new JArray("string", "null"), ["default"] = "night-sky" },
            ["demo"] = new JObject { ["type"] = "boolean", ["default"] = true }
        },
        ["x-ui"] = new JObject { ["help"] = "Hardware-free quick-start profile metadata managed by the demo launcher." }
    };
    private static void EnsureClipPlaneExtensions(JObject properties)
    {
        if (properties == null) return;
        if (properties["nearClipPlane"] == null)
            properties["nearClipPlane"] = new JObject { ["type"] = new JArray("number", "null"), ["exclusiveMinimum"] = 0, ["x-ui"] = new JObject { ["unit"] = "scene units", ["help"] = "Optional rig camera near clip plane override (e.g. 0.05 m on continental terrains)." } };
        else properties["nearClipPlane"]["exclusiveMinimum"] = 0;
        if (properties["farClipPlane"] == null)
            properties["farClipPlane"] = new JObject { ["type"] = new JArray("number", "null"), ["exclusiveMinimum"] = 0, ["x-ui"] = new JObject { ["unit"] = "scene units", ["help"] = "Optional rig camera far clip plane override (e.g. 65000 m on continental terrains)." } };
        else properties["farClipPlane"]["exclusiveMinimum"] = 0;
    }
    private static void EnsureNightSkyExtensions(JObject nightSky)
    {
        var props = nightSky?["properties"] as JObject;
        if (props == null) return;
        if (props["horizonMaskDegrees"] == null)
            props["horizonMaskDegrees"] = new JObject { ["type"] = "number", ["minimum"] = -90, ["maximum"] = 90, ["default"] = 0, ["x-ui"] = new JObject { ["unit"] = "degrees", ["help"] = "Elevation angle below which the night sky or panorama is masked when maskBelowHorizon is enabled." } };
        else { props["horizonMaskDegrees"]["minimum"] = -90; props["horizonMaskDegrees"]["maximum"] = 90; }
    }
    private static void EnsureObjectExtensions(JObject itemSchema)
    {
        var props = itemSchema?["properties"] as JObject;
        if (props == null) return;
        if (props["targetSizeMeters"] == null)
            props["targetSizeMeters"] = new JObject { ["type"] = new JArray("number", "null"), ["exclusiveMinimum"] = 0, ["x-ui"] = new JObject { ["unit"] = "metres", ["help"] = "Optional physical bounding-box longest-dimension target size for imported .glb or scene objects." } };
        else props["targetSizeMeters"]["exclusiveMinimum"] = 0;
        if (props["headingReferenceId"] == null)
            props["headingReferenceId"] = new JObject { ["type"] = new JArray("string", "null"), ["default"] = "", ["x-ui"] = new JObject { ["help"] = "Optional saved per-animal heading reference ID used to rotate this object's placement." } };
        if (props["enableCollider"] == null)
            props["enableCollider"] = new JObject { ["type"] = "boolean", ["default"] = false, ["x-ui"] = new JObject { ["help"] = "Generate MeshColliders on imported .glb geometry so walking or AGL rigs can navigate inside/over scanned meshes." } };
        if (props["groundOnTerrain"] == null)
            props["groundOnTerrain"] = new JObject { ["type"] = "boolean", ["default"] = false, ["x-ui"] = new JObject { ["help"] = "Place the object's bottom mesh bound onto the sampled terrain surface below its X/Z coordinates." } };
    }
    private static void EnsureOptomotorExtensions(JObject stimulusSchema)
    {
        var props = stimulusSchema?["properties"] as JObject;
        if (props == null) return;
        if (props["duration"] != null) props["duration"]["exclusiveMinimum"] = 0;
        if (props["frequency"] != null) props["frequency"]["minimum"] = 0;
        if (props["speed"] != null) props["speed"]["minimum"] = 0;
        if (props["waveform"] == null)
            props["waveform"] = new JObject { ["type"] = "string", ["enum"] = new JArray("Sine", "Square", "Sawtooth", "Checkerboard", "RandomDots"), ["default"] = "Sine", ["x-ui"] = new JObject { ["help"] = "Spatial pattern waveform rendered across the 360-degree optomotor enclosure." } };
        else props["waveform"]["enum"] = new JArray("Sine", "Square", "Sawtooth", "Checkerboard", "RandomDots");
        if (props["contrastCurve"] == null)
            props["contrastCurve"] = new JObject { ["type"] = "string", ["enum"] = new JArray("linear", "legacy"), ["default"] = "linear", ["x-ui"] = new JObject { ["help"] = "Linear uses true Michelson contrast I(theta) = I_mean * (1 + c * waveform); legacy retains the older algebraic sigmoid." } };
        else props["contrastCurve"]["enum"] = new JArray("linear", "legacy");
        if (props["resetPhase"] == null)
            props["resetPhase"] = new JObject { ["type"] = "boolean", ["default"] = false, ["x-ui"] = new JObject { ["help"] = "Reset grating angular phase to zero at the start of this stimulus step instead of preserving continuous drum angle." } };
    }
    private static JObject Rule(string name,params object[] values) => new JObject { ["property"]=name,["oneOf"]=JArray.FromObject(values) };
    private static JObject Schema(Type original)
    {
        Type type=Nullable.GetUnderlyingType(original)??original;
        bool nullable=Nullable.GetUnderlyingType(original)!=null || !original.IsValueType;
        var result=new JObject();
        if(type==typeof(object)) return result;
        if(type==typeof(string)) result["type"]="string";
        else if(type==typeof(bool)) result["type"]="boolean";
        else if(type.IsEnum) { result["type"]=new JArray("string","integer"); result["enum"]=new JArray(Enum.GetNames(type).Cast<object>().Concat(Enum.GetValues(type).Cast<object>().Select(v=>(object)Convert.ToInt32(v)))); if(type==typeof(ClosedLoopMode)) { ((JArray)result["enum"]).Add("HejjéTrac");((JArray)result["enum"]).Add("hejjetrak"); } }
        else if(type==typeof(int) || type==typeof(long) || type==typeof(uint) || type==typeof(short))
        {
            result["type"]="integer";
            if(type==typeof(int)) { result["minimum"]=int.MinValue; result["maximum"]=int.MaxValue; }
            if(type==typeof(short)) { result["minimum"]=short.MinValue; result["maximum"]=short.MaxValue; }
            if(type==typeof(uint)) { result["minimum"]=0; result["maximum"]=uint.MaxValue; }
        }
        else if(type==typeof(float) || type==typeof(double) || type==typeof(decimal))
        {
            result["type"]="number";
            if(type==typeof(float)) { result["minimum"]=-FloatSchemaLimit; result["maximum"]=FloatSchemaLimit; }
        }
        else if(typeof(IDictionary).IsAssignableFrom(type)) { result["type"]="object"; result["additionalProperties"]=true; }
        else if(type.IsArray || (type.IsGenericType && typeof(IEnumerable).IsAssignableFrom(type)))
        { result["type"]="array"; result["items"]=Schema(type.IsArray?type.GetElementType():type.GetGenericArguments()[0]); }
        else
        {
            result["type"]="object"; result["additionalProperties"]=true;
            var props=new JObject(); result["properties"]=props;
            if(type==typeof(Vector3)) { foreach(string axis in new[]{"x","y","z"}) props[axis]=new JObject { ["type"]="number",["default"]=0 }; }
            else
            {
                object instance=null;
                try { instance=Activator.CreateInstance(type,true); } catch { }
                var contract=(JsonObjectContract)Resolver.ResolveContract(type);
                foreach(var property in contract.Properties.Where(p=>!p.Ignored && p.Writable))
                {
                    JObject child=Schema(property.PropertyType); props[property.PropertyName]=child;
                    try
                    {
                        object value=instance==null?null:property.ValueProvider.GetValue(instance);
                        if(value==null || value is string || value.GetType().IsPrimitive || value is Enum)
                            child["default"]=value==null?JValue.CreateNull():value is Enum?new JValue(FormatEnumDefault((Enum)value)):value is float f?(f>=float.MaxValue?new JValue(FloatSchemaLimit):f<=-float.MaxValue?new JValue(-FloatSchemaLimit):JToken.FromObject(f)):JToken.FromObject(value);
                        else if(value is Vector3 vector)
                            child["default"]=new JObject { ["x"]=vector.x,["y"]=vector.y,["z"]=vector.z };
                        else if(!property.PropertyType.IsArray && !typeof(IEnumerable).IsAssignableFrom(property.PropertyType))
                            child["default"]=JToken.FromObject(value);
                    } catch { }
                    if(property.Converter is LocustGainConverter)
                        child["type"]=new JArray("number","boolean","null");
                    Annotate(child,property.PropertyName,type);
                }
            }
        }
        if(nullable && result["type"]!=null)
        { var types=result["type"] is JArray arr?arr:new JArray(result["type"]); if(!types.Any(v=>v.ToString()=="null")) types.Add("null"); result["type"]=types; }
        if(nullable && result["enum"] is JArray values && !values.Any(v=>v.Type==JTokenType.Null)) values.Add(JValue.CreateNull());
        return result;
    }
    private static void Annotate(JObject child,string name,Type owner)
    {
        if(owner==typeof(ModelAppearanceConfig) && (name=="metallic"||name=="smoothness"))
        { child["minimum"]=0;child["maximum"]=1; }
        var ui=new JObject();
        var attribute=owner.GetField(name)?.GetCustomAttribute<TooltipAttribute>();
        if(attribute!=null) ui["help"]=attribute.tooltip;
        if(name=="speed" && owner==typeof(OptomotorStimulus)) { ui["unit"]="degrees / s"; ui["help"]="Angular drum speed in degrees per second. Use nonnegative speed and the clockwise switch to choose direction."; }
        if(name=="speed" && owner==typeof(SwarmPlaybackConfig)) { ui["unit"]="× time"; ui["help"]="Playback time multiplier. 1 reproduces recorded timing; 2 runs twice as fast. This is not a speed in metres per second."; }
        if(name=="loop" && owner==typeof(OptomotorConfig)) ui["help"]="Repeat the configured optomotor stimuli while this scene runs. The sequence block's duration still ends the scene.";
        if(name=="loop" && owner==typeof(SwarmPlaybackConfig)) ui["help"]="Repeat the recorded swarm timeline. Continued agents keep moving according to the continuation settings; this does not change the outer scene duration.";
        if(name=="autopilotSpeed") ui["enabledWhen"]=Rule("autopilotEnabled",true);
        if(owner==typeof(SceneConfig) && new[]{"windSpeed","windDirection"}.Contains(name))
            ui["visibleWhen"]=new JObject { ["contextProperty"]="flight",["equals"]=true };
        if(owner==typeof(SceneConfig) && name=="aglHeight")
        {
            ui["unit"]="scene units";
            ui["help"]="Positive height above the selected ground for walking or flying. Zero uses the rugosity eye clearance in AboveGround mode.";
        }
        if(name=="animationSpeedThreshold") ui["enabledWhen"]=Rule("animateOnMove",true);
        if(name=="initialPosition" && owner.GetField("resetPositionOnStart")!=null) ui["enabledWhen"]=Rule("resetPositionOnStart",true);
        if(name=="initialRotation" && owner.GetField("randomInitialRotation")!=null)
            ui["enabledWhen"]=owner.GetField("resetRotationOnStart")!=null?new JObject { ["all"]=new JArray(Rule("randomInitialRotation",false),Rule("resetRotationOnStart",true)) }:Rule("randomInitialRotation",false);
        if(name=="initialHeadingDistribution")
        {
            ui["enabledWhen"]=new JObject { ["all"]=new JArray(Rule("randomInitialRotation",true),Rule("resetRotationOnStart",true)) };
            ui["help"]="Random starting yaw for Swarm/Kannadi. Cardinal independently samples 0, 90, 180 or 270 degrees for each rig; Continuous preserves the historical 0–360 degree draw. Used only when random rotation and reset rotation are enabled.";
        }
        if(name=="playback") ui["enabledWhen"]=new JObject { ["property"]="trajectoryFile",["nonEmpty"]=true };
        if(name=="speciesName") ui["help"]="Common or scientific name of the real animal controlling this rig. Saved with its AnimalID in run metadata.";
        if(owner==typeof(TelemetryConfig) && name=="contextIntervalSeconds")
        {
            child["minimum"]=.25;child["maximum"]=60;child["default"]=2;
            ui["unit"]="seconds";ui["help"]="Compact session context heartbeat for late-joining dashboards. Topic matrex.telemetry.v2.context uses schema 1/kind matrex.context; normal frame snapshots retain schema 2.";
        }
        if(owner==typeof(TrackerLaunchConfig)) ui["help"]=name=="executablePath"?"Absolute installed native executable. On macOS choose Contents/MacOS inside the app. Nothing launches automatically.":name=="configFile"?"Existing tracker calibration file. Relative paths resolve inside the MATREX config folder; MATREX never rewrites this file.":name=="device"?"Optional Rekkefly device override. HejjéTrac source selection stays in its calibration config.":"Optional headless Rekkefly launch. HejjéTrac uses its native desktop window.";
        if(owner==typeof(TrackerLaunchConfig) && name=="saveVideo") ui["help"]="Save supported bundled tracker camera footage for replay; enabled when omitted. Explicit false disables it. Close an already open tracker normally before changing this option, then restart it. Footage remains pending until the independent recorder finishes saving.";
        if(owner==typeof(VRConfig) && (name=="vrIndex" || name=="watchIndex")) child["minimum"]=1;
        if(new[]{"agentSpeed","locoSpeed","agentSpeedStdDev","locustSpeedStdDev","volumeHalfExtentMetres","preserveBoundaryOvershoot"}.Contains(name))
            ui["visibleWhen"]=Rule("trajectoryFile","");
        if(new[]{"agentCount","agentSpeed","locoSpeed"}.Contains(name)) child["minimum"]=0;
        if(name=="agentCount") ui["help"]="Number of simulated agents. A nonempty agent groups list supplies the total instead.";
        if(name=="agentGroups")
        {
            child["default"]=new JArray();
            ui["help"]="Optional generated stock-locust groups. Each group can have its own count, position offset and appearance. Groups share motion and the periodic arena.";
        }
        if(owner==typeof(SwarmAgentGroupConfig))
        {
            if(name=="count") child["minimum"]=1;
            if(name=="spawnOffset")
            {
                ui["unit"]="scene units";
                ui["help"]="Offset from the shared spawn center. Use X for left/right and Z for front/back. Y is available for 3D swarms.";
            }
            if(name=="appearance") ui["help"]="Stock uses the original textured locust. Black uses an opaque flat silhouette of the same animated model.";
        }
        if(name=="agentSpeed") ui["help"]="Generated agent speed in scene units/s. Takes precedence over locustSpeed and locoSpeed. Recorded trajectory timing is controlled by playback.speed.";
        if(name=="locoSpeed") ui["help"]="Legacy agent-speed spelling. Used only when agentSpeed and locustSpeed are omitted.";
        if(name=="locustSpeedStdDev" || name=="agentSpeedStdDev")
        {
            child["minimum"]=0;
            ui["help"]="Generated speed standard deviation, not variance. Sampled once per agent; zero retains constant speed.";
        }
        if(name=="volumeHalfExtentMetres")
        {
            child["exclusiveMinimum"]=0;
            ui["help"]="Physical half extent of the generated arena. 2 gives +/-2 m, a 4 m span. Supplies default periodic lengths and spawn size. Explicit lengths and spawn dimensions take precedence.";
        }
        if(name=="preserveBoundaryOvershoot") ui["help"]="Retained in existing files. Generated agents always retain excess travel across periodic edges.";
        if((owner==typeof(SwarmConfig)||owner==typeof(KannadiConfig)) && new[]{"boundaryLengthX","boundaryLengthZ","boundaryHeight","spawnAreaSize"}.Contains(name))
        {
            child["exclusiveMinimum"]=0;
            ui["unit"]="scene units";
        }
        if(name=="headingReferenceId")
        {
            ui["enabledWhen"]=Rule("useHeadingReference",true);
            ui["help"]="Named per-animal mean saved by headingReference.saveAs in an earlier block of this cycle. Empty uses the current experiment's result. Missing named references stop the run.";
        }
        if(owner==typeof(HeadingReferenceConfig) && name=="measureDuringPresentation")
            ui["help"]="Retained legacy setting. Observation now fits within the configured scene duration; it never extends a scene. False still permits spawners to reapply the completed reference.";
        if(owner==typeof(HeadingReferenceConfig) && name=="saveAs")
            ui["help"]="Save this mean separately for each VR, for later swarm.headingReferenceId. Cleared at restart and each sequence loop.";
        if(name=="directionDistribution") ui["help"]="Legacy retains historical scatter and kappa>=10000 point motion. VonMises uses a normalized sampler; yaw/elevation kappa=100 each gives approximately 99% 3D directional order.";
        if(name=="loopStartIndex")
        {
            child["minimum"]=0;
            ui["help"]="Zero-based row to restart after the final row: 0 repeats everything; 1 runs row 0 once, then repeats rows 1 onward. Requires fixed order when nonzero.";
        }
        if(name=="preExperimentScene")
            ui["help"]="Show a live closed-loop world for animal placement and tracking checks. The operator starts the recorded sequence from the setup scene.";
        if(name=="title"||name=="comments"||name=="group")child["default"]="";
        if(name=="group")ui["help"]="Optional group name for adjacent sequence blocks. Blocks with the same group stay in order and are shuffled together. Reuse the name only within that contiguous group.";
        if(name=="populationMode")
        { child["enum"]=new JArray("Mirror","Swarm","Mixed");ui["help"]="Kannadi multiplayer (Mirror) shows other tracked animals and their ring copies. Generated swarm (Swarm) supplies a private simulated or replayed population to each rig. Mixed shows a single shared generated swarm together with other tracked animals and their copies."; }
        if (owner == typeof(KannadiConfig) && name == "initialHeadingSeed")
            ui["help"] = "Optional seed for matching randomized per-rig headings across conditions within each sequence cycle. Headings are resampled when the cycle repeats.";
        if (owner == typeof(LocustGroundConfig))
        {
            if (name == "groundTexturePath")
                ui["help"] = "PNG or JPEG path relative to the configuration folder, or an absolute path. The file is archived for replay.";
            if (name == "tilingX" || name == "tilingY")
            {
                child["exclusiveMinimum"] = 0;
                child["default"] = 200;
                ui["help"] = "Number of texture repeats across this axis of the ground mesh. Leave blank for the material's authored repeat count.";
            }
        }
        if(owner==typeof(KannadiConfig) && name=="mirrorSpawn")
            ui["help"]="Optional layout for tracked animals. Grid places rigs in index order and spreads their headings over 360 degrees. Random samples each pose in the spawn area. Shared initial position sets the center; explicit per-rig poses override the layout. The position and rotation reset switches still apply.";
        if(owner==typeof(KannadiConfig) && name=="avatarCopyOffsets")
        {
            ui["visibleWhen"]=Rule("populationMode","Mixed");
            ui["unit"]="scene units";
            ui["help"]="Ordered X/Z offsets active for this step. Each tracked locust has a central avatar at zero plus one copy per offset. Keep earlier offsets in the same order when appending copies.";
        }
        if(owner==typeof(KannadiConfig) && name=="seamlessPeriodicView")
        {
            ui["visibleWhen"]=Rule("populationMode","Mixed");
            ui["help"]="Draw periodic images of locusts across arena borders in each rig's view. The viewing range and recorded populations stay the same.";
        }
        if(owner==typeof(KannadiConfig) && name=="hideInactiveAnimals")
        {
            ui["visibleWhen"]=Rule("populationMode","Mirror","Mixed");
            child["default"]=false;
            ui["help"]="Show a tracked animal and its copies only while its tracker is sending fresh poses. A tracker can go one second without a pose before its animal is hidden.";
        }
        if(owner==typeof(KannadiConfig) && name=="hideStationaryAnimals")
        {
            ui["visibleWhen"]=Rule("populationMode","Mirror","Mixed");
            child["default"]=false;
            ui["help"]="Show a tracked animal and its copies after one continuous second above the animation speed threshold. Hide them after one continuous second below 80% of that threshold. The visibility rule uses smoothed horizontal speed.";
        }
        if(owner==typeof(KannadiConfig) && name=="numberOfRings")
            ui["help"]="Extra hexagonal rings of copies that follow each tracked animal. Zero shows only its central body. One gives seven bodies per visible peer; two give nineteen.";
        if(owner==typeof(KannadiConfig) && name=="hexRadius")
        { ui["unit"]="scene units"; ui["help"]="Scale of the spacing between ring copies. The periodic arena can wrap these copies back into view."; }
        if(owner==typeof(KannadiSpawnConfig) && (name=="width" || name=="depth"))
        {
            child["exclusiveMinimum"]=0;
            ui["unit"]="scene units";
            ui["help"]=name=="width"?"Full X width of the tracked start area. Must fit inside the periodic X length when wrapping is enabled.":"Full Z depth of the tracked start area. Must fit inside the periodic Z length when wrapping is enabled.";
        }
        if(name=="modelPath"||name=="kannadiModelPath")
        {child["default"]="";ui["help"]="Optional embedded .glb model path relative to StreamingAssets. Overrides the built-in object/model. Model bytes are archived with the recording for replay.";}
        if(name=="animationClip")ui["help"]="Optional animation clip in the imported model. Leave blank to use its first clip.";
        if(name=="animationSpeed")ui["help"]="Model animation playback multiplier. 1 uses the model's authored timing; 0 freezes it.";
        if(owner==typeof(SunConfig))
        {
            if(name=="intensity"){child["minimum"]=0;ui["help"]="Brightness of the directional sun. Zero gives no direct illumination.";}
            if(name=="color")ui["help"]="Sunlight color. Choose a color or enter its hexadecimal RGB value.";
            if(name=="rotation")
            {ui["help"]="Sun direction as X/Y/Z Euler angles in degrees. Position does not affect directional lighting.";foreach(string axis in new[]{"x","y","z"}){child["properties"][axis]["minimum"]=0;child["properties"][axis]["maximum"]=360;}}
        }
        if(new[]{"muElevation","kappaElevation","boundaryHeight","wrapY"}.Contains(name)) ui["visibleWhen"]=Rule("dimension","3D");
        if(name=="bogongVisual") ui["visibleWhen"]=Rule("agentVisual","Bogong");
        if(owner==typeof(BogongVisualConfig))
        {
            if(name=="size") ui["visibleWhen"]=Rule("sizeMode","World");
            if(name=="angularSizeDegrees") ui["visibleWhen"]=Rule("sizeMode","Angular");
            if(new[]{"bodyLengthMetres","bodyDiameterMetres","wingSpanMetres","flapFrequencyHz","wingOpacity","subpixelVisibility"}.Contains(name)) ui["visibleWhen"]=Rule("shape","Moth");
        }
        if(owner==typeof(SwarmPlaybackConfig) && new[]{"despawnDistanceMetres","terminalVelocityWindowSeconds","continuationSpeedMetresPerSecond","preRollSeconds"}.Contains(name)) ui["enabledWhen"]=Rule("continueAfterTrack",true);
        if(owner==typeof(AutoTrimConfig) && name.StartsWith("flight") && name!="flightCheckEnabled") ui["enabledWhen"]=Rule("flightCheckEnabled",true);
        if(owner==typeof(DynamicSequenceController.Trigger))
        {
            if(name=="seconds") ui["visibleWhen"]=Rule("type","time");
            if(new[]{"areaTag","vrId","shape","size","boxSize","radius","height","triggerOnExit","timeoutSeconds"}.Contains(name)) ui["visibleWhen"]=Rule("type","area");
        }
        if (name == "rugosity") ui["help"] = "Independent visible, collision, height and normal surfaces. IDs refer to RugositySurface components in the scene; omitted values preserve scene tuning.";
        if (owner == typeof(RugosityConfig))
        {
            if (name.EndsWith("Cm")) ui["unit"] = "cm";
            if (name == "clearanceCm") ui["help"] = "Vertical eye clearance in centimeters. A positive Height above terrain value overrides this setting.";
            if (name == "conditionPrefab") ui["help"] = "Forest-floor cue preset used by the selected layout. Leave empty when specifying individual surface roles.";
            if (name == "absoluteHeight") ui["unit"] = "world Y (scene units)";
            if (name == "centimetersPerUnit") { child["exclusiveMinimum"] = 0; ui["help"] = "1 for centimeter scenes; 100 for meter terrain scenes."; }
            if (name == "textureScale") { child["exclusiveMinimum"] = 0; ui["unit"] = "× authored tiling"; ui["help"] = "Ground albedo texture repetition multiplier. Authored terrain scenes use 1; 4 makes texture features four times smaller. Omit to retain scene tuning. This does not change terrain height, navigation or camera clearance."; }
            if (name == "normalSamples") { child["minimum"] = 1; child["maximum"] = 32; }
            if (new[] { "clearanceCm", "heightSmoothingCm", "normalRadiusCm", "tiltResponse" }.Contains(name)) child["minimum"] = 0;
        }
        if(name.EndsWith("Seconds") || name=="duration") ui["unit"]="seconds";
        if(name.EndsWith("Degrees") || name=="mu" || name=="muElevation" || name=="windDirection") ui["unit"]="degrees";
        if(name.EndsWith("Metres")) ui["unit"]="metres";
        if(new[]{"autopilotSpeed","locustSpeed","locustSpeedStdDev","agentSpeed","agentSpeedStdDev","locoSpeed","translateSpeed"}.Contains(name)) ui["unit"]="scene units / s";
        if(name=="latitude") { child["minimum"]=-90; child["maximum"]=90; }
        if(name=="longitude") { child["minimum"]=-180; child["maximum"]=180; }
        if(owner==typeof(NightSkyConfig) && name=="imageWidth") child["enum"]=new JArray(1024,2048,4096);
        if(name=="port" || name=="zmqPort") { child["minimum"]=1; child["maximum"]=65535; }
        if(owner==typeof(ColorConfig) || name=="contrast" || name=="dutyCycle") { child["minimum"]=0; child["maximum"]=1; }
        Dictionary<string,string[]> enums=new Dictionary<string,string[]> {
            ["dimension"]=new[]{"2D","3D"},["directionDistribution"]=new[]{"Legacy","VonMises"},["agentVisual"]=new[]{"ScenePrefab","Bogong"},["sizeMode"]=new[]{"World","Angular"},
            ["centerStatistic"]=new[]{"mean","median"},["rotationAxis"]=new[]{"Yaw","Pitch","Roll"} };
        if(enums.TryGetValue(name,out var options)) child["enum"]=new JArray(options);
        if(owner==typeof(BogongVisualConfig) && name=="shape") child["enum"]=new JArray("Dot","Moth");
        if(owner==typeof(DynamicSequenceController.Trigger) && name=="type") child["enum"]=new JArray("time","area");
        if(ui.HasValues) child["x-ui"]=ui;
        var ranges=new Dictionary<string,double[]> {
            ["duration"]=new[]{1d,3600,1},["durationSeconds"]=new[]{1d,3600,1},["gain"]=new[]{0d,50,.1},
            ["autopilotSpeed"]=new[]{0d,30,.1},["locustSpeed"]=new[]{0d,30,.1},["agentSpeed"]=new[]{0d,30,.1},["locoSpeed"]=new[]{0d,30,.1},["windSpeed"]=new[]{0d,20,.1},["windDirection"]=new[]{0d,360,1},["aglHeight"]=new[]{0d,1000,.1},
            ["locustSpeedStdDev"]=new[]{0d,10,.01},["agentSpeedStdDev"]=new[]{0d,10,.01},["volumeHalfExtentMetres"]=new[]{.1d,10,.1},
            ["closedLoopPosition"]=new[]{0d,5,.1},["closedLoopOrientation"]=new[]{0d,5,.1},
            ["numberOfLocusts"]=new[]{0d,1000,1},["agentCount"]=new[]{0d,1000,1},["numberOfRings"]=new[]{0d,10,1},["mu"]=new[]{-180d,180,1},["muElevation"]=new[]{-90d,90,1},["kappa"]=new[]{0d,1000,1},["kappaElevation"]=new[]{0d,1000,1},
            ["angularSizeDegrees"]=new[]{.1d,10,.1},["size"]=new[]{.01d,5,.01},["contrast"]=new[]{0d,1,.01},["dutyCycle"]=new[]{0d,1,.01},
            ["frequency"]=new[]{0d,40,.1},["speed"]=new[]{0d,100,.1},["exposure"]=new[]{.1d,5,.1},["latitude"]=new[]{-90d,90,.01},["longitude"]=new[]{-180d,180,.01},
            ["northYawDegrees"]=new[]{0d,360,1},["windowSeconds"]=new[]{1d,180,1},["flightWindowSeconds"]=new[]{.2d,30,.1},["aggressiveness"]=new[]{.001d,1,.01},
            ["maxOffsetRadians"]=new[]{.01d,2,.01},["rateHz"]=new[]{1d,120,1},["targetFrameRate"]=new[]{30d,240,1},["translateSpeed"]=new[]{0d,100,1},["rotateSpeed"]=new[]{0d,300,1},
            ["wingOpacity"]=new[]{0d,1,.01},["faintDetailCutoff"]=new[]{0d,1,.01},["flickerDutyCycle"]=new[]{0d,1,.01},["flapFrequencyHz"]=new[]{0d,100,1},["animationSpeedThreshold"]=new[]{0d,5,.1}
        };
        double[] range=null;
        if(owner==typeof(ColorConfig)) range=new[]{0d,1,.01}; else ranges.TryGetValue(name,out range);
        if(owner==typeof(HeadingReferenceConfig) && name=="windowSeconds") range=new[]{1d,600,1};
        if(range!=null)
        {
            if(child["x-ui"]==null) child["x-ui"]=new JObject();
            child["x-ui"]["slider"]=new JObject { ["min"]=range[0],["max"]=range[1],["step"]=range[2] };
        }
    }
}
#endif
