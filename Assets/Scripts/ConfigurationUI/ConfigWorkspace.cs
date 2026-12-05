using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace ConfigurationUI
{
    public sealed class ConfigWorkspace
    {
        private static readonly Regex HexColorPattern = new Regex(@"^#?(?:[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$", RegexOptions.Compiled);
        private static readonly string[] UnsupportedGlbExtensions = { "KHR_draco_mesh_compression", "KHR_texture_basisu", "EXT_meshopt_compression" };
        public ConfigSchema Schemas { get; }
        public ConfigDocument System { get; private set; }
        public ConfigDocument Sequence { get; private set; }
        public List<ConfigDocument> Documents { get; } = new List<ConfigDocument>();
        public List<string> ReferenceErrors { get; } = new List<string>();
        private readonly HashSet<string> active=new HashSet<string>(StringComparer.Ordinal);
        public ConfigWorkspace(string system,string sequence,ConfigSchema schemas)
        { Schemas=schemas; System=Open(system,"system"); Sequence=Open(sequence,"sequence"); RefreshReferences(); }
        public ConfigDocument Open(string reference,string schema)
        {
            string path=ExperimentConfigFiles.Resolve(reference);
            path=Path.GetFullPath(path);
            var existing=Documents.FirstOrDefault(d=>d.Path==path);
            if(existing!=null)
            {
                if(existing.SchemaId!=schema) throw new ArgumentException("The same file is referenced with incompatible schemas: "+reference);
                return existing;
            }
            var doc=new ConfigDocument(path,schema); Documents.Add(doc); return doc;
        }
        public void SelectPrimary(string role,string reference)
        { if(role=="system") System=Open(reference,role); else Sequence=Open(reference,"sequence"); RefreshReferences(); }
        public void RefreshReferences()
        {
            ReferenceErrors.Clear(); active.Clear(); active.Add(System.Path); active.Add(Sequence.Path);
            var resolved=new Dictionary<string,string>(StringComparer.Ordinal);
            if(!(Sequence.Root["sequences"] is JArray steps)) return;
            foreach(var step in steps.OfType<JObject>())
            {
                string schema=ConfigSchema.ForScene((string)step["sceneName"]);
                string key=schema=="dynamic-choice"?"design":"configFile";
                var value=step["parameters"]?[key];
                if(value?.Type!=JTokenType.String || string.IsNullOrWhiteSpace((string)value))
                { ReferenceErrors.Add("Sequence "+step["sceneName"]+": parameters."+key+" is required."); continue; }
                string cacheKey=schema+"|"+(string)value;
                if(!resolved.TryGetValue(cacheKey,out string path))
                {
                    try { path=Open((string)value,schema).Path; }
                    catch(Exception error) { ReferenceErrors.Add(error.Message); path=null; }
                    resolved[cacheKey]=path;
                }
                if(path!=null) active.Add(path);
            }
        }
        public List<string> Validate(bool scenes=true)
        {
            RefreshReferences(); var errors=new List<string>(ReferenceErrors);
            foreach(var doc in Documents.Where(d=>active.Contains(d.Path)))
            {
                string label=Path.GetFileName(doc.Path);
                if(doc.LoadError!=null)errors.Add(label+": invalid JSON; inherited defaults are displayed. Repair the JSON before running. "+doc.LoadError);
                errors.AddRange(ConfigSchema.Validate(doc.Root,Schemas.Get(doc.SchemaId)).Select(e=>label+": "+e));
                try
                {
                    // Use the production parser too, including cross-field constraints.
                    JObject json=JObject.Parse(doc.Root.ToString());
                    if(doc.SchemaId!="system" && doc.SchemaId!="sequence")
                    {
                        int largestRig=(System.Root["configs"] as JArray??new JArray()).OfType<JObject>()
                            .Select(rig=>RuntimeRigRegistry.ParseIndex((string)rig["vrId"])).DefaultIfEmpty(0).Max();
                        bool phasedCommon=json["stimulus"]!=null||json["preStimulus"]!=null||json["postStimulus"]!=null;
                        foreach(var payload in phasedCommon?ExperimentPhase.Parse(json).Select(phase=>phase.Config):new[]{json}.AsEnumerable())
                        {
                            ExperimentSky.Rotation(payload);
                            ExperimentVisibility.Validate(payload,largestRig);
                            ValidateAdditiveSceneFields(payload,errors,label);
                        }
                    }
                    if(doc.SchemaId=="system")
                    {
                        var ids=new HashSet<string>();
                        foreach(var rig in (json["configs"] as JArray??new JArray()).OfType<JObject>())
                        {
                            string id=(string)rig["vrId"];
                            if(string.IsNullOrWhiteSpace(id) || !ids.Add(id)) errors.Add(label+": unique nonempty vrId required.");
                            int index=RuntimeRigRegistry.ParseIndex(id);
                            if(index<1 || index>16 || id!="VR"+index) errors.Add(label+": vrId must be VR1 through VR16.");
                            string order=(string)rig["displayOrder"]??"";
                            if(order.Any(c=>"DRBLFU".IndexOf(c)<0) || order.Distinct().Count()!=order.Length) errors.Add(label+": displayOrder uses each D/R/B/L/F/U at most once.");
                        }
                        var stimulusLayers=new Dictionary<int,string>();
                        foreach(string id in ids)
                        {
                            int index=RuntimeRigRegistry.ParseIndex(id);if(index<1||index>16)continue;
                            int layer=RuntimeRigRegistry.StimulusLayer(index);
                            if(layer<8||layer>31)errors.Add(label+": "+id+" has no valid isolated stimulus layer in this build.");
                            else if(stimulusLayers.TryGetValue(layer,out string previous))errors.Add(label+": "+id+" and "+previous+" share stimulus layer "+layer+".");
                            else stimulusLayers.Add(layer,id);
                        }
                        int fps=(int?)json["targetFrameRate"]??60;
                        if(fps!=-1 && fps<=0) errors.Add(label+": targetFrameRate must be positive or -1.");
                        json["telemetry"]?.ToObject<TelemetryConfig>()?.Validate();
                    }
                    else if(doc.SchemaId=="sequence")
                    {
                        var sequence=json.ToObject<SequenceConfig>();
                        sequence.ValidateLoop();
                        if(sequence.sequences==null || sequence.sequences.Length==0) errors.Add(label+": add at least one sequence step.");
                        foreach(var step in sequence.sequences??Array.Empty<SequenceItem>())
                        {
                            if(step==null) { errors.Add(label+": null sequence step."); continue; }
                            if(scenes && !Application.CanStreamedLevelBeLoaded(SceneCompatibility.Resolve(step.sceneName))) errors.Add(label+": scene unavailable in this build: "+step.sceneName);
                            step.autoTrimSettings?.Validate();
                            if(step.parameters!=null && step.parameters.TryGetValue("configFile",out object reference) && reference!=null)
                            {
                                var experiment=Documents.FirstOrDefault(d=>d.Path==Path.GetFullPath(ExperimentConfigFiles.Resolve(reference.ToString())));
                                if(experiment?.Root is JObject payload) ExperimentBlocks.TimingWarnings(payload,step.duration);
                            }
                        }
                    }
                    else if(doc.SchemaId!="dynamic-choice")
                    {
                        bool phased=json["stimulus"]!=null || json["preStimulus"]!=null || json["postStimulus"]!=null;
                        var payloads=phased?ExperimentPhase.Parse(json).Select(p=>p.Config):new[]{json}.AsEnumerable();
                        foreach(var payload in payloads)
                        {
                            payload["autoTrimSettings"]?.ToObject<AutoTrimConfig>()?.Validate();
                            var sky=payload["nightSky"]?.ToObject<NightSkyConfig>();
                            if(sky?.enabled==true && string.IsNullOrWhiteSpace((string)payload["skyboxPath"]))
                            {
                                sky.Validate();
                                sky.ResolveStartUtc(DateTimeOffset.UtcNow);
                                if(TryOptionalNumber(payload["nightSky"]?["horizonMaskDegrees"],out double horizonMask) && (horizonMask<-90 || horizonMask>90))
                                    errors.Add(label+": nightSky.horizonMaskDegrees must be in [-90, 90].");
                            }
                            if(doc.SchemaId=="swarm" || doc.SchemaId=="kannadi")
                                KannadiConfig.LoadSwarm(new Dictionary<string,object> { [ExperimentPhases.PayloadKey]=payload }).Validate();
                            else if(doc.SchemaId=="choice")
                            {
                                var config=payload.ToObject<SceneConfig>(); config.headingReference?.Validate(); config.swarm?.ValidateSwarm();
                            }
                            else if(doc.SchemaId=="optomotor")
                            {
                                payload["headingReference"]?.ToObject<HeadingReferenceConfig>()?.Validate();
                                ValidateOptomotorPayload(payload,errors,label);
                            }
                        }
                    }
                    CheckFiles(json,"$",errors,label,true,doc.SchemaId=="sequence");
                }
                catch(Exception e) { errors.Add(label+": "+e.GetBaseException().Message); }
                if(doc.Conflict) errors.Add(label+": external edit conflict.");
            }
            ValidateTerrainSceneCompatibility(errors);
            ValidateHeadingReferences(errors);
            return errors;
        }
        private static bool TryOptionalNumber(JToken token,out double result)
        {
            result=0;
            if(token==null || token.Type==JTokenType.Null) return false;
            return double.TryParse(token.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out result) && !double.IsNaN(result) && !double.IsInfinity(result);
        }
        private static void ValidateAdditiveSceneFields(JObject payload,List<string> errors,string label)
        {
            bool hasNear=TryOptionalNumber(payload["nearClipPlane"],out double nearClip);
            bool hasFar=TryOptionalNumber(payload["farClipPlane"],out double farClip);
            if(hasNear && nearClip<=0) errors.Add(label+": nearClipPlane must be greater than 0.");
            if(hasFar && farClip<=0) errors.Add(label+": farClipPlane must be greater than 0.");
            if(hasNear && hasFar && farClip<=nearClip) errors.Add(label+": farClipPlane must be greater than nearClipPlane.");
            if(payload["objects"] is JArray objects)
            {
                for(int i=0;i<objects.Count;i++)
                {
                    if(!(objects[i] is JObject item)) continue;
                    if((bool?)item["enabled"]==false) continue;
                    if(TryOptionalNumber(item["targetSizeMeters"],out double targetSize) && targetSize<=0)
                        errors.Add(label+": objects["+i+"].targetSizeMeters must be greater than 0.");
                }
            }
        }
        private static void ValidateOptomotorPayload(JObject payload,List<string> errors,string label)
        {
            if(!(payload["stimuli"] is JArray stimuli) || stimuli.Count==0)
            {
                errors.Add(label+": optomotor stimuli must contain at least one stimulus.");
                return;
            }
            for(int i=0;i<stimuli.Count;i++)
            {
                if(!(stimuli[i] is JObject item)) { errors.Add(label+": stimuli["+i+"] must be an object."); continue; }
                if(TryOptionalNumber(item["duration"],out double duration) && duration<=0)
                    errors.Add(label+": stimuli["+i+"].duration must be greater than 0.");
                if(TryOptionalNumber(item["frequency"],out double frequency) && frequency<0)
                    errors.Add(label+": stimuli["+i+"].frequency must be nonnegative.");
                if(TryOptionalNumber(item["speed"],out double speed) && speed<0)
                    errors.Add(label+": stimuli["+i+"].speed must be nonnegative (use clockwise=false for counter-clockwise rotation).");
                foreach(string colorKey in new[]{"color1","color2"})
                {
                    if(item[colorKey]?.Type==JTokenType.String)
                    {
                        string hex=((string)item[colorKey]).Trim();
                        if(!HexColorPattern.IsMatch(hex))
                            errors.Add(label+": stimuli["+i+"]."+colorKey+" must be a 6- or 8-digit hex color (e.g. #000000).");
                    }
                }
            }
        }
        private void ValidateTerrainSceneCompatibility(List<string> errors)
        {
            if(!(Sequence.Root["sequences"] is JArray steps))return;
            for(int index=0;index<steps.Count;index++)
            {
                if(!(steps[index] is JObject step))continue;
                string scene=(string)step["sceneName"],file=(string)step["parameters"]?["configFile"];
                if((scene!="Rugosity_RS" && scene!="TerrainCueLab") || string.IsNullOrWhiteSpace(file))continue;
                string resolved;
                try { resolved=Path.GetFullPath(ExperimentConfigFiles.Resolve(file)); }
                catch { continue; } // RefreshReferences already reports invalid file paths.
                var doc=Documents.FirstOrDefault(d=>d.Path==resolved);
                if(!(doc?.Root is JObject root))continue;
                // The document validator above reports malformed phase data.
                IEnumerable<JObject> payloads;
                try { payloads=ExperimentBlocks.Phased(root)?ExperimentPhase.Parse(root).Select(p=>p.Config).ToArray():new[]{root}; }
                catch { continue; }
                foreach(var payload in payloads)
                {
                    string error=TerrainSurfaceCompatibilityError(scene,payload["rugosity"] as JObject,step["parameters"]?["rugosity"] as JObject);
                    if(error!=null)errors.Add("Sequence block "+(index+1)+" ("+scene+"), "+Path.GetFileName(file)+": "+error);
                }
            }
        }
        private static string TerrainSurfaceCompatibilityError(string scene,JObject config,JObject overrides)
        {
            // Only diagnose the known stock legacy/new-family mismatch. Custom
            // scenes and custom surface IDs retain their runtime world validation.
            if(scene!="Rugosity_RS" && scene!="TerrainCueLab")return null;
            var effective=config!=null?(JObject)config.DeepClone():new JObject();
            if(overrides!=null)effective.Merge(overrides,new JsonMergeSettings { MergeNullValueHandling=MergeNullValueHandling.Ignore });
            if(effective["enabled"]?.Type==JTokenType.Boolean&&!(bool)effective["enabled"])return null;
            if(effective["conditionPrefab"]?.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)effective["conditionPrefab"]))
                return "The stock "+scene+" scene has no forest-floor condition prefabs. Choose a TerrainChoice layout for this experiment.";
            var newSurfaces=new HashSet<string>(StringComparer.Ordinal) { "RoughSmooth","SmoothRough","SmoothSmooth","RoughRough" };
            var incompatible=new List<string>();
            string heightMode=effective["heightMode"]?.ToString(),orientationMode=effective["orientationMode"]?.ToString();
            foreach(string role in new[]{"visualSurface","collisionSurface","heightSurface","normalSurface"})
            {
                if(role=="heightSurface"&&(string.Equals(heightMode,"Absolute",StringComparison.OrdinalIgnoreCase)||heightMode=="1"))continue;
                if(role=="normalSurface"&&(string.Equals(orientationMode,"WorldUp",StringComparison.OrdinalIgnoreCase)||orientationMode=="0"))continue;
                if(effective[role]?.Type!=JTokenType.String)continue;
                string surface=(string)effective[role];
                if(surface=="LowPlane")return role+"='LowPlane' is available only in the stock TerrainChoice layouts. Choose a TerrainChoice layout for the lowered floor.";
                if(scene=="Rugosity_RS"&&newSurfaces.Contains(surface))incompatible.Add(role+"='"+surface+"'");
            }
            if(incompatible.Count==0)return null;
            return string.Join(", ",incompatible)+" is unavailable in the stock legacy Rugosity_RS scene (RS and Flat). Choose TerrainCueLab or a TerrainChoice scene for the new terrain surfaces, or retain a legacy RS configuration.";
        }
        private void ValidateHeadingReferences(List<string> errors)
        {
            var saved = new HashSet<string>(StringComparer.Ordinal);
            if (!(Sequence.Root["sequences"] is JArray steps)) return;
            int index = 0;
            foreach (var step in steps.OfType<JObject>())
            {
                if (index++ == (int?)Sequence.Root["loopStartIndex"] && ExperimentBlocks.Flag(Sequence.Root["loop"])) saved.Clear();
                string file = (string)step["parameters"]?["configFile"];
                if (string.IsNullOrWhiteSpace(file)) continue;
                string resolved;
                try { resolved = Path.GetFullPath(ExperimentConfigFiles.Resolve(file)); }
                catch { continue; } // RefreshReferences already reports invalid file paths.
                var doc = Documents.FirstOrDefault(d => d.Path == resolved);
                if (doc == null) continue;
                var root = doc.Root as JObject;
                if (root == null) continue;
                IEnumerable<JObject> payloads = ExperimentBlocks.Phased(root)
                    ? new[] { "preStimulus", "stimulus", "postStimulus" }.Select(p => root[p] as JObject)
                        .Where(p => p != null && ExperimentBlocks.Flag(p["enabled"], ReferenceEquals(p, root["stimulus"])))
                    : new[] { root };
                foreach (var payload in payloads)
                {
                    var swarm = payload["swarm"] as JObject;
                    var references = new List<string>();
                    string primary = (string)(swarm?["headingReferenceId"] ?? payload["headingReferenceId"]);
                    if (!string.IsNullOrWhiteSpace(primary)) references.Add(primary);
                    if (payload["objects"] is JArray objects)
                        foreach (var obj in objects.OfType<JObject>().Where(o => ExperimentBlocks.Flag(o["enabled"], true)))
                        {
                            string objRef = (string)obj["headingReferenceId"];
                            if (!string.IsNullOrWhiteSpace(objRef) && !references.Contains(objRef)) references.Add(objRef);
                        }
                    foreach (string reference in references)
                    {
                        if (ExperimentBlocks.Flag(Sequence.Root["randomise"]))
                            errors.Add("Named heading references require randomise=false so the measurement runs first.");
                        if (!saved.Contains(reference))
                            errors.Add(Path.GetFileName(file) + ": headingReferenceId '" + reference + "' must be saved by an earlier block in this cycle.");
                    }
                    var heading = payload["headingReference"] as JObject;
                    string saveAs = (string)heading?["saveAs"];
                    if (ExperimentBlocks.Flag(heading?["enabled"]) && !string.IsNullOrWhiteSpace(saveAs)) saved.Add(saveAs);
                }
            }
        }
        private static void ValidateGlbReference(string reference,string path,List<string> errors,string label)
        {
            if(!string.Equals(Path.GetExtension(reference),".glb",StringComparison.OrdinalIgnoreCase))
            {
                errors.Add(label+": "+path+" must reference a self-contained .glb file.");
                return;
            }
            string resolved=ExperimentConfigFiles.Resolve(reference);
            if(!File.Exists(resolved))
            {
                errors.Add(label+": "+path+" file does not exist: "+reference);
                return;
            }
            try
            {
                using(var stream=new FileStream(resolved,FileMode.Open,FileAccess.Read,FileShare.Read))
                using(var reader=new BinaryReader(stream))
                {
                    if(stream.Length<20) throw new InvalidDataException("Invalid GLB 2.0 header.");
                    uint magic=reader.ReadUInt32(),version=reader.ReadUInt32(),totalLength=reader.ReadUInt32();
                    uint jsonLength=reader.ReadUInt32(),chunkType=reader.ReadUInt32();
                    if(magic!=0x46546c67 || version!=2 || totalLength!=stream.Length || chunkType!=0x4e4f534a)
                        throw new InvalidDataException("Invalid GLB 2.0 header.");
                    if(jsonLength>stream.Length-20 || jsonLength>16*1024*1024)
                        throw new InvalidDataException("Invalid or oversized GLB JSON chunk.");
                    byte[] chunk=reader.ReadBytes((int)jsonLength);
                    var gltf=JObject.Parse(Encoding.UTF8.GetString(chunk).TrimEnd('\0',' '));
                    foreach(string ext in (gltf["extensionsRequired"] as JArray??new JArray()).Values<string>())
                        if(UnsupportedGlbExtensions.Contains(ext,StringComparer.Ordinal))
                            throw new InvalidDataException("Unsupported required GLB compression '"+ext+"'; export an uncompressed embedded .glb.");
                    foreach(var uri in gltf.Descendants().OfType<JProperty>().Where(p=>p.Name=="uri"))
                        if(uri.Value.Type==JTokenType.String && !((string)uri.Value).StartsWith("data:",StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("GLB contains external URI '"+uri.Value+"'; embed all buffers and textures inside the .glb.");
                }
            }
            catch(Exception error)
            {
                errors.Add(label+": "+path+" ("+reference+"): "+error.GetBaseException().Message);
            }
        }
        private static void CheckFiles(JToken token,string path,List<string> errors,string label,bool enabled,bool sequenceDocument)
        {
            if(token is JObject obj)
            {
                enabled &= (bool?)obj["enabled"]??true;
                foreach(var p in obj.Properties())
                {
                    if(enabled && new[]{"trajectoryFile","skyboxPath"}.Contains(p.Name) && p.Value.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)p.Value) && !File.Exists(ExperimentConfigFiles.Resolve((string)p.Value))) errors.Add(label+": "+path+"."+p.Name+" file does not exist.");
                    if(enabled && (p.Name=="modelPath" || p.Name=="kannadiModelPath") && p.Value.Type==JTokenType.String && !string.IsNullOrWhiteSpace((string)p.Value))
                        ValidateGlbReference((string)p.Value,path+"."+p.Name,errors,label);
                    if (enabled && p.Name == "groundTexturePath" && p.Value.Type == JTokenType.String &&
                        !string.IsNullOrWhiteSpace((string)p.Value))
                    {
                        string reference = (string)p.Value;
                        ModelTextureLibrary.ValidateReference(reference);
                        if (!File.Exists(ExperimentConfigFiles.Resolve(reference)))
                            errors.Add(label + ": " + path + "." + p.Name + " file does not exist.");
                    }
                    if (enabled && ModelTextureLibrary.IsAppearance(p.Name) && p.Value is JObject appearance)
                    {
                        var settings = appearance.ToObject<ModelAppearanceConfig>();
                        if (sequenceDocument) settings.ValidateTextureVariants();
                        else settings.Validate();
                        foreach (var variant in settings.textureVariants ?? Array.Empty<ModelTextureVariantConfig>())
                            if (!File.Exists(ExperimentConfigFiles.Resolve(variant.texturePath)))
                                errors.Add(label + ": texture variant '" + variant.name + "' file does not exist.");
                    }
                    CheckFiles(p.Value,path+"."+p.Name,errors,label,enabled,sequenceDocument);
                }
            }
            else if(token is JArray array) foreach(var value in array) CheckFiles(value,path+"[]",errors,label,enabled,sequenceDocument);
        }
        public void SaveAll()
        {
            foreach(var doc in Documents.Where(d=>d.Dirty)) doc.EnsureSaveable();
            foreach(var doc in Documents.Where(d=>d.Dirty)) doc.Save();
        }
    }
}
