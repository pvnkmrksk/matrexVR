using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ConfigurationUI
{
    public sealed class ExperimentPreset
    {
        public string Reference, Title, Schema, Scene, Category, LoadError;
        public JObject Config;
        public double Duration => ExperimentBlocks.EffectiveDuration(Config,ExperimentBlocks.FlatDuration(Config));
        public string Description => ExperimentBlocks.Describe(Config);
    }

    /// <summary>Presentation and sequence operations keep the existing JSON shape and reference ownership.</summary>
    public static class ExperimentBlocks
    {
        public static double Number(JToken token,double fallback=0)
        { return token!=null && double.TryParse(token.ToString(),NumberStyles.Float,CultureInfo.InvariantCulture,out double n) && !double.IsInfinity(n) && !double.IsNaN(n)?n:fallback; }
        public static bool Flag(JToken token,bool fallback=false) => token?.Type==JTokenType.Boolean?(bool)token:fallback;
        public static JObject Payload(JObject config) => config?["stimulus"] as JObject??config;
        public static bool Phased(JObject config) => config!=null && new[]{"preStimulus","stimulus","postStimulus"}.Any(k=>config[k] is JObject);
        public static double FlatDuration(JObject config)
        {
            var stimuli=config?["stimuli"] as JArray;
            return stimuli!=null && stimuli.Count>0?stimuli.Sum(s=>Number(s["duration"],10)):30;
        }
        public static double EffectiveDuration(JObject config,double outer)
        {
            if(config==null) return outer;
            if(config["steps"] is JArray && Number(config["sessionSeconds"])>0) return Number(config["sessionSeconds"]);
            if(!Phased(config))
            {
                var heading=config["headingReference"] as JObject;
                if(!Flag(heading?["enabled"])) return outer;
                double observation=Number(heading?["windowSeconds"],180)+Number(heading?["startOffsetSeconds"]);
                return outer;
            }
            double total=0;
            foreach(string phase in new[]{"preStimulus","stimulus","postStimulus"})
                if(config[phase] is JObject obj && Flag(obj["enabled"],phase=="stimulus"))
                { total+=Number(obj["durationSeconds"]); }
            return total;
        }
        public static List<string> TimingWarnings(JObject config,double duration)
        {
            var warnings=new List<string>();
            if(config==null) return warnings;
            Action<JObject,double,string> inspect=(payload,seconds,prefix)=>{
                var heading=(payload["headingReference"] as JObject)?.ToObject<HeadingReferenceConfig>();
                if(heading==null) return;
                heading.WithinDuration(seconds,out string warning);
                if(warning!=null) warnings.Add(prefix+warning);
            };
            var parsed=JObject.Parse(config.ToString());
            if(!Phased(parsed)) inspect(parsed,duration,"");
            else foreach(string phase in new[]{"preStimulus","stimulus","postStimulus"})
                if(parsed[phase] is JObject obj && Flag(obj["enabled"],phase=="stimulus")) inspect(obj,Number(obj["durationSeconds"]),PrettyPhase(phase)+": ");
            return warnings;
        }
        private static string PrettyPhase(string phase) => phase=="preStimulus"?"Before stimulus":phase=="postStimulus"?"After stimulus":"Stimulus";
        public static string Time(double seconds)
        {
            if(seconds<60) return seconds.ToString("0.###",CultureInfo.InvariantCulture)+" s";
            double hours=Math.Floor(seconds/3600),minutes=Math.Floor((seconds-hours*3600)/60),remaining=seconds-hours*3600-minutes*60;
            var parts=new List<string>(); if(hours>0) parts.Add(hours.ToString("0",CultureInfo.InvariantCulture)+" h"); if(minutes>0) parts.Add(minutes.ToString("0",CultureInfo.InvariantCulture)+" min"); if(remaining>0) parts.Add(remaining.ToString("0.###",CultureInfo.InvariantCulture)+" s");
            return string.Join(" ",parts);
        }
        public static string Title(string reference)
        {
            string normalized=(reference??"").Replace('\\','/');
            string leaf=Path.GetFileNameWithoutExtension(normalized);
            if((leaf=="design"||leaf=="sequence")&&normalized.Contains("/PathAnglePilot/"))return "Ant · path-angle pilot";
            if((leaf=="design"||leaf=="sequence")&&normalized.Contains("/HistoricalReplicationPreview/"))return "Ant · historical reproduction";
            string name=StripKnownSuffixes(leaf);
            if(name.StartsWith("__v2-",StringComparison.OrdinalIgnoreCase))name=name.Substring(5);
            else if(name.StartsWith("__stage3-",StringComparison.OrdinalIgnoreCase))name=name.Substring(9);
            else if(name.StartsWith("__",StringComparison.Ordinal))name=name.TrimStart('_');
            name=name.Replace('-',' ').Replace('_',' ').Trim();
            return string.IsNullOrEmpty(name)?"Untitled block":char.ToUpperInvariant(name[0])+name.Substring(1);
        }
        public static string Title(JObject document,string reference)
        { var value=document?["title"];return value?.Type!=JTokenType.String||string.IsNullOrWhiteSpace(value.ToString())?Title(reference):value.ToString().Trim(); }

        /// <summary>
        /// Resolves a clean human-readable experiment or protocol title without exposing
        /// generic JSON filenames like sequenceConfig.json, sequence.json, or __v2-*.json.
        /// </summary>
        public static string CleanTitle(string reference,JObject document=null,JArray sequenceSteps=null)
        {
            var explicitTitle=document?["title"];
            if(explicitTitle?.Type==JTokenType.String && !string.IsNullOrWhiteSpace(explicitTitle.ToString()))
                return explicitTitle.ToString().Trim();

            string normalized=(reference??"").Replace('\\','/');
            string leaf=StripKnownSuffixes(Path.GetFileNameWithoutExtension(normalized));
            if(string.Equals(leaf,"sequenceConfig",StringComparison.OrdinalIgnoreCase)||
               string.Equals(leaf,"sequence",StringComparison.OrdinalIgnoreCase)||
               string.Equals(leaf,"design",StringComparison.OrdinalIgnoreCase))
            {
                if(normalized.Contains("/PathAnglePilot/"))return "Ant · Path-Angle Pilot";
                if(normalized.Contains("/HistoricalReplicationPreview/"))return "Ant · Historical Reproduction";
                JArray steps=sequenceSteps??(document?["sequences"] as JArray);
                if(steps!=null && steps.Count>0 && steps[0] is JObject firstStep)
                {
                    string stepTitle=firstStep["title"]?.Type==JTokenType.String && !string.IsNullOrWhiteSpace(firstStep["title"].ToString())
                        ? firstStep["title"].ToString().Trim()
                        : null;
                    if(string.IsNullOrEmpty(stepTitle))
                    {
                        string blockRef=(string)(firstStep["parameters"]?["configFile"]??firstStep["parameters"]?["design"]);
                        stepTitle=!string.IsNullOrWhiteSpace(blockRef)?Title(blockRef):HumanSceneName((string)firstStep["sceneName"]);
                    }
                    return steps.Count==1?stepTitle:$"{stepTitle} + {steps.Count-1} more";
                }
                return "Experiment Sequence";
            }
            if(string.Equals(leaf,"system_config",StringComparison.OrdinalIgnoreCase)||
               string.Equals(leaf,"system",StringComparison.OrdinalIgnoreCase))
                return "Rig Setup";

            return Title(reference);
        }

        /// <summary>Canonical human-friendly scene / world display name (presentation only; never mutates JSON).</summary>
        public static string HumanSceneName(string scene)
        {
            if(string.IsNullOrWhiteSpace(scene))return "Unassigned World";
            switch(scene.Trim())
            {
                case "Choice": return "Flat Arena";
                case "Choice_Selwyn": return "Selwyn Satellite Terrain";
                case "Choice_desync": return "Independent Multi-Rig Arena";
                case "Choice_Forrest": return "Forest Landscape";
                case "Choice_Hangar3d": return "3D-Scanned Hangar Mesh";
                case "Optomotor": return "Optomotor Visual Drum";
                case "Kannadi": return "Kannadi Shared & Swarm Arena";
                case "Swarm": return "Swarm Arena";
                case "Rugosity_RS":
                case "TerrainCueLab": return "Forest Floor Rugosity Runway";
                case "TerrainChoice_RoughLeft_SmoothRight": return "Forest Floor · Rough Left / Smooth Right";
                case "TerrainChoice_SmoothLeft_RoughRight": return "Forest Floor · Smooth Left / Rough Right";
                case "TerrainChoice_BothSmooth":
                case "TerrainChoice_SmoothSmooth": return "Forest Floor · Both Smooth";
                case "TerrainChoice_BothRough":
                case "TerrainChoice_RoughRough": return "Forest Floor · Both Rough";
                default:
                    var matchedLayout=ForestFloorTreatment.Layouts.FirstOrDefault(l=>l.scene==scene);
                    if(!string.IsNullOrEmpty(matchedLayout.label))return matchedLayout.label;
                    return scene.Replace('_',' ');
            }
        }

        private static string StripKnownSuffixes(string name)
        {
            if(string.IsNullOrEmpty(name))return "";
            string result=name;
            foreach(string suffix in new[]{".sequence",".experiment",".example",".template",".phases",".metadata",".provenance",".apparatus-template",".preview"})
                if(result.EndsWith(suffix,StringComparison.OrdinalIgnoreCase))
                    result=result.Substring(0,result.Length-suffix.Length);
            return result;
        }
        public static string NextAnimalId(string value,int count,int ordinal)
        {
            if(string.IsNullOrWhiteSpace(value))return ordinal.ToString(CultureInfo.InvariantCulture);
            int first=value.Length;while(first>0&&value[first-1]>='0'&&value[first-1]<='9')first--;
            if(first==value.Length||!long.TryParse(value.Substring(first),out long number)||number>long.MaxValue-count)return value;
            return value.Substring(0,first)+(number+count).ToString(new string('0',value.Length-first),CultureInfo.InvariantCulture);
        }
        /// <summary>Explicit conversion only: the existing stimulus remains intact and optional phases start disabled.</summary>
        public static void AddPhaseTimeline(JObject document,double duration)
        {
            if(Phased(document)) throw new ArgumentException("This experiment already has a phase timeline.");
            if(double.IsNaN(duration)||double.IsInfinity(duration)||duration<=0)throw new ArgumentException("Stimulus duration must be positive and finite.");
            var stimulus=(JObject)document.DeepClone();
            foreach(string key in new[]{"title","comments","description"})stimulus.Remove(key);
            stimulus["enabled"]=true;stimulus["durationSeconds"]=duration;
            JObject observation=null;
            // A phased experiment measures heading in pre-stimulus. Copy its
            // original world there, then carry the measured pose into stimulus.
            if(Flag(stimulus["headingReference"]?["enabled"]))
            {
                observation=(JObject)stimulus.DeepClone();
                double seconds=Number(stimulus["headingReference"]?["windowSeconds"],180)+Number(stimulus["headingReference"]?["startOffsetSeconds"]);
                if(seconds<=0||double.IsNaN(seconds)||double.IsInfinity(seconds))throw new ArgumentException("Heading observation duration must be positive and finite.");
                observation["durationSeconds"]=seconds;
                stimulus.Remove("headingReference");
                stimulus["resetPositionOnStart"]=false;stimulus["resetRotationOnStart"]=false;
            }
            var optional=(JObject)stimulus.DeepClone();optional["enabled"]=false;optional["durationSeconds"]=10;
            optional["resetPositionOnStart"]=false;optional["resetRotationOnStart"]=false;
            foreach(var property in document.Properties().Where(p=>p.Name!="title"&&p.Name!="comments"&&p.Name!="description").ToList())property.Remove();
            document["preStimulus"]=observation??optional.DeepClone();document["stimulus"]=stimulus;document["postStimulus"]=optional.DeepClone();
        }
        public static string Schema(JObject config,string reference)
        {
            JObject p=Payload(config); string path=reference.Replace('\\','/').ToLowerInvariant();
            if(config["configs"] is JArray) return "system";
            if(config["sequences"] is JArray) return "sequence";
            if(config["steps"] is JArray || config["intertrial"]!=null) return "dynamic-choice";
            if(p?["stimuli"] is JArray) return "optomotor";
            if(path.Contains("kannadi") || path.Contains("kinematic") || p?["numberOfRings"]!=null) return "kannadi";
            if(path.Contains("/swarm/") || p?["agentCount"]!=null || p?["numberOfLocusts"]!=null || p?["agentVisual"]!=null || p?["vrConfigs"]!=null) return "swarm";
            return "choice";
        }
        public static ExperimentPreset Read(string reference,string fullPath)
        {
            var config=LosslessJson.Parse(RunConfigArchive.Decode(File.ReadAllBytes(fullPath))) as JObject;
            if(config==null) throw new ArgumentException("Experiment config must be an object.");
            string schema=Schema(config,reference); JObject p=Payload(config);
            bool flight=Number(p?["aglHeight"])>0 || reference.Replace('\\','/').Contains("/Flight/");
            string scene=schema=="swarm"?"Kannadi":schema=="kannadi"?"Kannadi":schema=="optomotor"?"Optomotor":schema=="dynamic-choice"?"Choice_desync":flight?"Choice_Selwyn":"Choice";
            string category=schema=="swarm"?"Swarm":schema=="optomotor"?"Optomotor":schema=="dynamic-choice"?"Dynamic choice":schema=="kannadi"?"Walking":flight?"Flight":"Choice";
            if(p?["rugosity"] is JObject terrain && Flag(terrain["enabled"]))
            {
                bool legacy=(string)terrain["visualSurface"]=="RS" || (string)terrain["collisionSurface"]=="RS";
                int namedLayout=ForestFloorTreatment.PresetLayout(reference);
                bool authored=reference.Replace('\\','/').EndsWith("/terrain-treatment.json",StringComparison.Ordinal)
                    ||reference.Replace('\\','/').EndsWith("/forest-floor.experiment.json",StringComparison.Ordinal);
                scene=legacy?"Rugosity_RS":namedLayout>=0?ForestFloorTreatment.Layouts[namedLayout].scene:
                    authored?"TerrainChoice_RoughLeft_SmoothRight":"TerrainCueLab";
                category="Terrain";
            }
            if(!reference.StartsWith("Templates/",StringComparison.Ordinal) && !reference.StartsWith("Examples/",StringComparison.Ordinal)) category="Custom";
            return new ExperimentPreset { Reference=reference,Title=Title(config,reference),Schema=schema,Scene=scene,Category=category,Config=config };
        }
        public static List<ExperimentPreset> Catalog(string streaming,bool includeArchive=false)
        {
            var result=new List<ExperimentPreset>();
            foreach(string file in Directory.EnumerateFiles(streaming,"*.json",SearchOption.AllDirectories))
            {
                string reference=Path.GetRelativePath(streaming,file).Replace('\\','/');
                if(ForestFloorTreatment.IsRetiredPreset(reference)) continue; // Existing sequences can still open the retired rows by reference.
                if((!includeArchive && reference.StartsWith("Archive/")) || reference.Contains("/NightSky/") || reference.EndsWith(".metadata.json") || reference.Contains(".before-")) continue;
                try { var preset=Read(reference,file); if(reference.StartsWith("Archive/")) preset.Category="Archive"; if(preset.Schema!="system" && preset.Schema!="sequence" && preset.Config["pathWidthCm"]==null) result.Add(preset); }
                catch { /* Malformed files can still be selected explicitly and show their parse error. */ }
            }
            return result.OrderBy(p=>p.Category).ThenBy(p=>p.Title).ThenBy(p=>p.Reference).ToList();
        }
        public static string Describe(JObject config)
        {
            JObject p=Payload(config); if(p==null) return "Configuration unavailable";
            var details=new List<string>();
            if(p["rugosity"] is JObject terrain && Flag(terrain["enabled"]))
                details.Add("Visual "+terrain["visualSurface"]+" · navigation "+terrain["collisionSurface"]);
            if(Flag(p["autopilotEnabled"])) details.Add("Autopilot "+p["autopilotSpeed"]+" units/s");
            else if(p["closedLoopPosition"]!=null) details.Add("Closed loop position "+(Flag(p["closedLoopPosition"],Number(p["closedLoopPosition"],1)!=0)?"ON":"OFF"));
            if(p["closedLoopOrientation"]!=null) details.Add("Closed loop orientation "+(Flag(p["closedLoopOrientation"],Number(p["closedLoopOrientation"],1)!=0)?"ON":"OFF"));
            JObject swarm=p["swarm"] as JObject??(p["agentCount"]!=null || p["numberOfLocusts"]!=null?p:null);
            JToken count=swarm?["agentCount"];
            if(count==null || count.Type==JTokenType.Null) count=swarm?["numberOfLocusts"];
            if(swarm!=null) details.Add(!string.IsNullOrWhiteSpace((string)swarm["trajectoryFile"])?"Recorded swarm":(count==null || count.Type==JTokenType.Null?"Scene default":count.ToString())+" agents · "+(string)(swarm["dimension"]??new JValue("2D")));
            if(p["objects"] is JArray objects && objects.Count>0) details.Add(objects.Count+" objects");
            if(p["stimuli"] is JArray stimuli)
            { details.Add(stimuli.Count+" gratings"); if(stimuli.First is JObject first) { details.Add((first["rotationAxis"]?.ToString()??"Yaw")+" · "+first["speed"]+" deg/s"); if(first["contrast"]!=null) details.Add((Number(first["contrast"])*100).ToString("0.#",CultureInfo.InvariantCulture)+"% contrast"); } }
            if(p["steps"] is JArray && Number(p["sessionSeconds"])>0)
                return ((JArray)p["steps"]).Count+" conditions · randomized complete blocks · "+Time(Number(p["sessionSeconds"]))+" hard stop";
            if(p["steps"] is JArray steps) details.Add(steps.Count+" decision steps · "+(Flag(p["sync"],true)?"synchronized":"independent"));
            if(p["adaptiveDecision"] is JObject adaptive && Flag(adaptive["enabled"])) details.Add("Adaptive decision ON");
            if(p["uniformSkyColor"] is JObject) details.Add("Uniform sky");
            else if(!string.IsNullOrWhiteSpace((string)p["skyboxPath"])) details.Add("Panorama");
            else if(p["nightSky"] is JObject sky && Flag(sky["enabled"])) details.Add(Flag(sky["advanceWithRealTime"],true)?"Live sky":"Fixed sky");
            if(Number(p["aglHeight"])>0) details.Add(p["aglHeight"]+" units AGL");
            return details.Count==0?"Scene defaults · open to inspect":string.Join("  ·  ",details);
        }
        public static JArray Steps(JToken root) => root["sequences"] as JArray??throw new ArgumentException("Sequence must have a sequences array.");
        public static JObject NewBlock(ExperimentPreset preset,string scene=null)
        {
            var block=new JObject { ["sceneName"]=scene??preset.Scene,["duration"]=new JRaw(Math.Max(.001,preset.Duration+(Number(preset.Config["sessionSeconds"])>0?1:0)).ToString("R",CultureInfo.InvariantCulture)),["gain"]=1,["autoTrim"]=false,["reloadScene"]=true,
                ["parameters"]=new JObject { [preset.Schema=="dynamic-choice"?"design":"configFile"]=preset.Reference } };
            if(preset.Schema=="swarm"){block["parameters"]["populationMode"]="Swarm";block["parameters"]["worldUnitsPerMetre"]=100;}
            if(scene!=null)ForestFloorTreatment.ChangeScene(block,preset.Config,scene);
            return block;
        }
        public static void Move(JToken root,int from,int to)
        { var steps=Steps(root); if(from<0 || to<0 || from>=steps.Count || to>=steps.Count || from==to) return; JToken step=steps[from]; steps.RemoveAt(from); steps.Insert(to,step); }
    }
}
