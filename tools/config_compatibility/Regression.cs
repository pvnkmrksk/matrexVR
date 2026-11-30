using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ConfigurationUI;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public static class Regression
{
    private static readonly List<string> checks = new List<string>();
    private static void Check(bool value, string name)
    { if (!value) throw new Exception(name); checks.Add(name); }
    private static void Reject(Action action, string name)
    {
        bool rejected = false;
        try { action(); } catch (ArgumentException) { rejected = true; }
        Check(rejected, name);
    }
    public static int Main(string[] args)
    {
        string scratch = Path.Combine(Path.GetTempPath(), "matrex-contracts-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(scratch);
        try
        {
            Metadata(); Swarms(); MultiplayerSpawn(); Descriptions(); ForestFloor(args[0],scratch); Documents(scratch); Schemas(args[0]);
            Console.WriteLine(JsonConvert.SerializeObject(new { checks = checks.Count, passed = checks }, Formatting.Indented));
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { Directory.Delete(scratch, true); }
    }
    private static void Descriptions()
    {
        foreach(string optional in new[]{"nightSky","adaptiveDecision"})
        {
            Check(ExperimentBlocks.Describe(JObject.Parse("{\""+optional+"\":null}"))=="Scene defaults · open to inspect", "Explicit null optional config is safe in setup summary: "+optional);
            Check(ExperimentBlocks.Describe(JObject.Parse("{\"stimulus\":{\""+optional+"\":null}}"))=="Scene defaults · open to inspect", "Explicit null optional phase config is safe in setup summary: "+optional);
        }
        Check(ExperimentBlocks.Describe(JObject.Parse("{\"nightSky\":{\"enabled\":true}}"))=="Live sky", "Object-valued sky summary retains behavior");
    }
    private static void ForestFloor(string repo,string scratch)
    {
        const string reference = "Examples/Worlds/forest-floor.experiment.json";
        var preset = ExperimentBlocks.Read(reference,Path.Combine(repo,"Assets/StreamingAssets",reference));
        var config = preset.Config;
        var initial = config.ToString();
        var step = ExperimentBlocks.NewBlock(preset);
        Check(ForestFloorTreatment.LayoutIndex((string)step["sceneName"]) == 1 && ForestFloorTreatment.ModeIndex(step,config,1) == 0,
            "Adding the forest-floor experiment from the library starts on the rough-left/smooth-right layout with both cues");
        step["parameters"]["rugosity"] = JObject.Parse("{\"extension\":null,\"clearanceCm\":0,\"visualSurface\":null}");
        step["_comment"] = "RoughSmooth";
        for (int mode = 0; mode < ForestFloorTreatment.Modes.Length; mode++)
        {
            ForestFloorTreatment.Apply(step,config,0,mode);
            for (int layout = 0; layout < ForestFloorTreatment.Layouts.Length; layout++)
            {
                var selected = ForestFloorTreatment.Layouts[layout];
                ForestFloorTreatment.ChangeScene(step,config,selected.scene);

                var roles = step["parameters"]["rugosity"];
                Check((string)step["sceneName"] == selected.scene && (string)step["_comment"] == selected.surface && ForestFloorTreatment.ModeIndex(step,config,layout) == mode &&
                    (string)roles["conditionPrefab"] == ForestFloorTreatment.Modes[mode].id &&
                    (string)roles["visualSurface"] == (mode == 0 || mode == 2 ? selected.surface : mode == 3 ? "LowPlane" : "Flat") &&
                    (string)roles["collisionSurface"] == (mode == 0 || mode == 3 ? selected.surface : "Flat") &&
                    (string)roles["heightSurface"] == (mode == 2 ? selected.surface : "") && (string)roles["normalSurface"] == "" &&
                    (string)roles["heightMode"] == "AboveGround" &&
                    (string)roles["orientationMode"] == (mode == 0 || mode == 3 ? "SurfaceNormal" : "WorldUp"),
                    "Choose "+selected.label+" with condition "+(mode+1));
                Check((int)roles["clearanceCm"] == 0 && roles["extension"].Type == JTokenType.Null && (string)step["parameters"]["configFile"] == reference,
                    "Changing forest-floor layout or mode retains clearance, extensions and source reference");
            }
        }
        var legacy = ExperimentBlocks.NewBlock(preset);
        legacy["parameters"]["rugosity"] = new JObject { ["conditionPrefab"] = "", ["visualSurface"] = "RoughSmooth", ["collisionSurface"] = "Flat" };
        var legacyBefore = legacy.ToString();
        Check(ForestFloorTreatment.ModeIndex(legacy,config,1) == -1 && legacy.ToString() == legacyBefore,
            "Historical flat-height visual treatment is preserved as custom until explicit selection");
        legacy["parameters"]["rugosity"] = new JObject { ["conditionPrefab"] = "", ["visualSurface"] = "Flat", ["collisionSurface"] = "RoughSmooth" };
        Check(ForestFloorTreatment.ModeIndex(legacy,config,1) == -1,
            "Historical hidden terrain under a runway-height floor remains distinct from the lowered floor");
        const string retired = "Examples/Rugosity/terrain-tilt-over-flat-ground/RS.json";
        Check(ForestFloorTreatment.IsRetiredPreset(Path.Combine(repo,"Assets/StreamingAssets",retired)) &&
            ForestFloorTreatment.IsRetiredPreset(retired.Replace('/','\\')) &&
            !ForestFloorTreatment.IsRetiredPreset("MyExperiments/"+retired.Substring("Examples/Rugosity/".Length)),
            "Recognize retired shipped references across platforms without hiding operator-owned copies");
        var tiltOnly = ExperimentBlocks.Read(retired, Path.Combine(repo, "Assets/StreamingAssets", retired));
        Check(tiltOnly.Scene == ForestFloorTreatment.Layouts[1].scene && ForestFloorTreatment.ModeIndex(ExperimentBlocks.NewBlock(tiltOnly), tiltOnly.Config, 1) == -1,
            "An existing tilt-only experiment keeps its layout and opens as custom");
        Check(!ExperimentBlocks.Catalog(Path.Combine(repo,"Assets/StreamingAssets")).Any(row => ForestFloorTreatment.IsRetiredPreset(row.Reference)),
            "The normal block library offers only the current forest-floor experiments");
        legacy["parameters"]["rugosity"]["visualSurface"] = "LowPlane";
        Check(ForestFloorTreatment.ModeIndex(legacy, config, 1) == 3,
            "Custom LowPlane rendering with layout contact, eye height and tilt matches the fourth experiment");
        var phased = new JObject {
            ["stimulus"] = config.DeepClone(), ["postStimulus"] = new JObject { ["enabled"] = true, ["rugosity"] = new JObject { ["enabled"] = false, ["heightMode"] = "Absolute", ["normalSurface"] = "RoughSmooth" } }
        };
        Check(ForestFloorTreatment.ModeIndex(step,phased,3) == -1,"Recognize a custom phased treatment without changing it");
        ForestFloorTreatment.Apply(step,phased,1,2);
        Check(ForestFloorTreatment.ModeIndex(step,phased,1) == 2 && (bool)phased["postStimulus"]["rugosity"]["enabled"] == false,
            "Explicit treatment selection applies to each enabled phase without editing the shared experiment");
        var inserted = ExperimentBlocks.NewBlock(preset,ForestFloorTreatment.Layouts[3].scene);
        Check(ForestFloorTreatment.ModeIndex(inserted,config,3) == 0 && config.ToString() == initial,
            "Selecting a different environment in Add block applies the matching roles and preserves the shared config");
        foreach (var mode in ForestFloorTreatment.Modes)
            foreach (var layout in ForestFloorTreatment.Layouts)
            {
                string path = $"Examples/Rugosity/{mode.id}/{layout.code}.json";
                var row = ExperimentBlocks.Read(path,Path.Combine(repo,"Assets/StreamingAssets",path));
                Check(row.Scene == layout.scene && (string)row.Config["rugosity"]["conditionPrefab"] == mode.id,
                    "Selecting an individual experiment loads its own prefab and layout: "+path);
            }
        string nextPath = "Examples/Rugosity/flat-level-walk/SS.json";
        var nextPreset = ExperimentBlocks.Read(nextPath,Path.Combine(repo,"Assets/StreamingAssets",nextPath));
        ForestFloorTreatment.ReplaceExperiment(step,nextPreset,nextPreset.Scene);
        Check((string)step["sceneName"] == nextPreset.Scene && ForestFloorTreatment.ModeIndex(step,nextPreset.Config,3)==1 &&
            (int)step["parameters"]["rugosity"]["clearanceCm"]==0 && step["parameters"]["rugosity"]["extension"].Type==JTokenType.Null,
            "Replacing a customized sequence block selects the new experiment while preserving independent tweaks");
        var edited = (JObject)config.DeepClone();
        ForestFloorTreatment.PrepareFieldEdit((JObject)edited["rugosity"],"clearanceCm");
        Check((string)edited["rugosity"]["conditionPrefab"] == "terrain-following-walk","Editing eye height retains the prefab");
        ForestFloorTreatment.PrepareFieldEdit((JObject)edited["rugosity"],"normalSurface");
        Check((string)edited["rugosity"]["conditionPrefab"] == "","Manual role edit clears the active prefab");
        ((JObject)step["parameters"]["rugosity"]).Remove("conditionPrefab");
        ForestFloorTreatment.PrepareFieldEdit((JObject)step["parameters"]["rugosity"],"orientationMode");
        Check((string)step["parameters"]["rugosity"]["conditionPrefab"] == "","An inline custom role overrides an inherited prefab");
        var walkingWithAgl = (JObject)config.DeepClone();
        walkingWithAgl["aglHeight"] = 1.7;
        walkingWithAgl["rugosity"]["heightMode"] = "aboveground";
        string custom = Path.Combine(scratch,"walking-with-agl.json");
        File.WriteAllText(custom,walkingWithAgl.ToString());
        var walking = ExperimentBlocks.Read(reference,custom);
        Check(walking.Category == "Terrain" && walking.Scene == preset.Scene &&
            ForestFloorTreatment.ModeIndex(ExperimentBlocks.NewBlock(walking),walkingWithAgl,1) == 0,
            "A positive AGL preserves the working forest-floor selection on a walking experiment");
    }
    private static void Metadata()
    {
        var legacy = JsonConvert.DeserializeObject<AnimalData>("{\"customSession\":\"retain\",\"Flies\":[{\"VR\":\"VR10\",\"FlyID\":\"animal β / 001\",\"customAnimal\":true}],\"UsedFlyIDs\":[\"older\"]}");
        Check(legacy.Animals.Single().AnimalID == "animal β / 001" && legacy.UsedAnimalIDs.Single() == "older", "Legacy metadata migrates without numeric ID coercion");
        legacy.Animals[0].SpeciesName = "Agrotis infusa";
        var saved = JObject.Parse(JsonConvert.SerializeObject(legacy));
        Check((string)saved["Animals"][0]["AnimalID"] == "animal β / 001" && (string)saved["Animals"][0]["SpeciesName"] == "Agrotis infusa", "Canonical animal ID and species serialize");
        Check(JToken.DeepEquals(saved["Animals"], saved["Flies"]) && (string)saved["Flies"][0]["FlyID"] == "animal β / 001", "Legacy readers receive equivalent transitional aliases");
        Check((string)saved["customSession"] == "retain" && (bool)saved["Animals"][0]["customAnimal"], "Session and animal extensions survive migration");
        foreach (bool canonicalFirst in new[] { true, false })
        {
            string canonical = "\"Animals\":[{\"AnimalID\":\"canonical\"}],\"UsedAnimalIDs\":[\"canonical\"]";
            string old = "\"Flies\":[{\"FlyID\":\"legacy\"}],\"UsedFlyIDs\":[\"legacy\"]";
            var both = JsonConvert.DeserializeObject<AnimalData>("{" + (canonicalFirst ? canonical + "," + old : old + "," + canonical) + "}");
            Check(both.Animals.Count == 1 && both.Animals[0].AnimalID == "canonical" && both.UsedAnimalIDs.SequenceEqual(new[] { "canonical" }), "Canonical collections win regardless of alias order: " + canonicalFirst);
            string ids = canonicalFirst ? "\"AnimalID\":\"canonical\",\"FlyID\":\"legacy\"" : "\"FlyID\":\"legacy\",\"AnimalID\":\"canonical\"";
            Check(JsonConvert.DeserializeObject<AnimalMetadata>("{" + ids + "}").AnimalID == "canonical", "Canonical ID wins regardless of alias order: " + canonicalFirst);
        }
        var empty = JsonConvert.DeserializeObject<AnimalData>("{\"Animals\":[],\"Flies\":[{\"FlyID\":\"legacy\"}],\"UsedAnimalIDs\":null,\"UsedFlyIDs\":[\"legacy\"]}");
        Check(empty.Animals.Count == 0 && empty.UsedAnimalIDs.Count == 0, "Explicit empty/null canonical metadata suppresses legacy values");
        var again = JsonConvert.DeserializeObject<AnimalData>(saved.ToString());
        Check(again.Animals.Count == 1 && again.UsedAnimalIDs.Count == 1, "Dual alias output reloads without duplicating animals or IDs");
    }
    private static void Swarms()
    {
        var old = JsonConvert.DeserializeObject<SwarmConfig>("{\"numberOfLocusts\":150,\"locustSpeed\":6.17,\"locustSpeedStdDev\":1.24}");
        old.ValidateSwarm();
        Check(old.EffectiveAgentCount == 150 && Math.Abs(old.EffectiveAgentSpeed.Value - 6.17f) < .0001 && Math.Abs(old.EffectiveAgentSpeedStdDev - 1.24f) < .0001, "Existing swarm JSON keeps its exact runtime meanings");
        var modern = JsonConvert.DeserializeObject<SwarmConfig>("{\"agentCount\":0,\"numberOfLocusts\":150,\"agentSpeed\":0,\"locustSpeed\":6,\"locoSpeed\":7,\"agentSpeedStdDev\":0,\"locustSpeedStdDev\":1}");
        modern.ValidateSwarm();
        Check(modern.EffectiveAgentCount == 0 && modern.EffectiveAgentSpeed == 0 && modern.EffectiveAgentSpeedStdDev == 0, "Explicit canonical zero overrides all legacy swarm aliases");
        Check(JsonConvert.DeserializeObject<SwarmConfig>("{\"locoSpeed\":3}").EffectiveAgentSpeed == 3, "Historical locoSpeed spelling remains accepted");
        Check(JsonConvert.DeserializeObject<SwarmConfig>("{\"locustSpeed\":2,\"locoSpeed\":3}").EffectiveAgentSpeed == 2, "Legacy locustSpeed takes precedence over locoSpeed");
        Check(new SwarmConfig().EffectiveAgentCount == null && new SwarmConfig().EffectiveAgentSpeed == null, "Omitted canonical fields retain authored defaults");
        var phase = JObject.Parse("{\"swarm\":{\"agentCount\":12,\"agentSpeed\":4,\"agentSpeedStdDev\":0.5}}");
        var nested = KannadiConfig.LoadSwarm(new Dictionary<string, object> { [ExperimentPhases.PayloadKey] = phase });
        Check(nested.EffectiveAgentCount == 12 && nested.EffectiveAgentSpeed == 4 && nested.EffectiveAgentSpeedStdDev == .5f, "Nested phased Swarm configurations carry canonical settings into the runtime loader");
        foreach (string input in new[] { "{\"agentCount\":-1}", "{\"agentSpeed\":-1}", "{\"agentSpeedStdDev\":-1}", "{\"locoSpeed\":-1}" })
            Reject(() => JsonConvert.DeserializeObject<SwarmConfig>(input).ValidateSwarm(), "Reject invalid canonical/legacy speed or population: " + input);
        var rigs = new KannadiConfig { vrConfigs = new[] { new VRConfig { vrIndex = 10, watchIndex = 6 } } };
        rigs.Validate(); Check(true, "Kannadi config supports positive rig indexes beyond four");
        rigs.vrConfigs = new[] { new VRConfig { vrIndex = 10 }, new VRConfig { vrIndex = 10 } };
        Reject(rigs.Validate, "Duplicate Kannadi rig indexes are rejected");
        var headings = JsonConvert.DeserializeObject<KannadiConfig>("{\"randomInitialRotation\":true,\"initialHeadingDistribution\":\"Cardinal\",\"numberOfRings\":0}");
        headings.Validate();
        foreach (var sample in new[] { (0f,0f),(.24999f,0f),(.25f,90f),(.5f,180f),(.75f,270f),(1f,270f) })
            Check(headings.SampleInitialYaw(sample.Item1)==sample.Item2,"Cardinal quarter/end point maps to exact heading: "+sample.Item1);
        var continuous=new KannadiConfig();
        Check(continuous.initialHeadingDistribution==RandomInitialHeadingDistribution.Continuous && continuous.SampleInitialYaw(.125f)==45f,"Omitted heading mode preserves continuous historical distribution");
        Check(JObject.FromObject(headings)["initialHeadingDistribution"].ToString()=="Cardinal","Heading distribution round-trips as readable JSON enum");
        headings.initialHeadingDistribution=(RandomInitialHeadingDistribution)99;
        Reject(headings.Validate,"Invalid heading enum cannot start an experiment");
        Reject(()=>continuous.SampleInitialYaw(float.NaN),"Nonfinite random heading sample is rejected");
        var groups = JObject.Parse(@"{'populationMode':'Swarm','swarm':{'agentCount':9,'spawnAreaSize':8,'boundaryLengthX':20,'agentGroups':[{'count':3,'appearance':'Stock','spawnOffset':{'x':-6}},{'count':4,'appearance':'Black','spawnOffset':{'x':6}}]}}");
        var mixed = KannadiConfig.LoadSwarm(new Dictionary<string, object> { [ExperimentPhases.PayloadKey] = groups });
        Check(mixed.EffectiveAgentCount == 7 && mixed.agentGroups[1].appearance == SwarmAgentAppearance.Black,
            "Nested groups supply the total and retain their ordered stock and black appearances");
        Check((string)JObject.FromObject(mixed)["agentGroups"][1]["appearance"] == "Black", "Group appearance remains a readable JSON enum");
        mixed.agentGroups[1].spawnOffset.x = 7;
        Reject(mixed.ValidateSwarm, "An offset group must fit inside the periodic arena");
        mixed.periodicBoundary = false;
        mixed.ValidateSwarm();
        mixed.agentGroups[1].count = 0;
        Reject(mixed.ValidateSwarm, "Agent group counts must be positive");
    }
    private static void MultiplayerSpawn()
    {
        var config = KannadiConfig.Load(new Dictionary<string, object> { [ExperimentPhases.PayloadKey] =
            JObject.Parse(@"{'periodicBoundary':true,'boundaryLengthX':100,'boundaryLengthZ':60,
                'mirrorSpawn':{'layout':'Grid','width':100,'depth':60}}") });
        var center = new UnityEngine.Vector3(0, 3, 0);
        var grid = Enumerable.Range(0, 16).Select(i => config.mirrorSpawn.Position(center, i, 16)).ToArray();
        Check(grid.Select(point => (point.x, point.z)).Distinct().Count() == 16 && grid.All(point => point.y == 3) &&
            grid[0].x == -37.5f && grid[0].z == -22.5f && grid[15].x == 37.5f && grid[15].z == 22.5f,
            "Multiplayer grid places 16 tracked sources inside the arena without changing eye height");
        Check(Enumerable.Range(0, 16).All(i => config.mirrorSpawn.Yaw(15, i, 16) == 15 + i * 22.5f),
            "Multiplayer grid headings cover the circle evenly from the shared initial heading");
        config.mirrorSpawn.layout = SwarmSpawnType.Random;
        var random = config.mirrorSpawn.Position(center, 3, 16, .25f, .75f);
        Check(random.x == -25 && random.y == 3 && random.z == 15 && config.mirrorSpawn.Yaw(15, 3, 16, .25f) == 105,
            "Seeded samples map to the configured multiplayer spawn box and full heading range");
        config.mirrorSpawn.width = 101;
        Reject(config.Validate, "A multiplayer spawn area cannot exceed the periodic arena");
        config.periodicBoundary = false;
        config.Validate();
        Check(new KannadiConfig().mirrorSpawn == null, "Omitting the multiplayer spawn layout keeps existing authored pose behavior");
    }

    private static void Documents(string scratch)
    {
        string path = Path.Combine(scratch, "experiment.json");
        string original = "{\n  \"future\": {\"precise\": 1.2345678901234567890123456789, \"exponent\": 1e999, \"negativeZero\": -0}, \"enabled\":false, \"unset\":null\n}\n";
        byte[] bytes = new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(original)).ToArray();
        File.WriteAllBytes(path, bytes);
        var doc = new ConfigDocument(path, "swarm"); doc.Save();
        Check(File.ReadAllBytes(path).SequenceEqual(bytes), "No-op save preserves BOM, whitespace and exact bytes");
        try { doc.Edit(root => { root["partial"] = true; throw new InvalidOperationException("Interrupted UI callback"); }); } catch (InvalidOperationException) { }
        Check(doc.Root["partial"] == null && !doc.Dirty && !doc.CanUndo, "Failed UI transaction rolls back every mutation without creating undo history");
        doc.Edit(root => root["enabled"] = true); doc.Undo();
        try { doc.Edit(root => { root["partial"] = true; throw new InvalidOperationException(); }); } catch (InvalidOperationException) { }
        Check(doc.CanRedo && doc.Root["partial"] == null, "Failed edit also preserves existing redo history"); doc.Redo(); doc.Save();
        string saved = File.ReadAllText(path);
        Check(saved.Contains("1.2345678901234567890123456789") && saved.Contains("1e999") && saved.Contains("-0") && doc.Root["unset"].Type == JTokenType.Null, "Form save preserves future fields, arbitrary numeric lexemes, null and false");
        Check(File.ReadAllBytes(path + ".bak").SequenceEqual(bytes), "Saving retains the previous exact file as a recoverable backup");
        doc.Edit(root => root["draft"] = "retain me"); doc.RevertToSaved();
        Check(doc.Root["draft"] == null && !doc.Dirty, "Revert restores the saved JSON"); doc.Undo();
        Check((string)doc.Root["draft"] == "retain me", "Revert itself is undoable");
        File.WriteAllText(path, "{\"external\":true}"); bool conflict = false;
        try { doc.Save(); } catch (IOException) { conflict = true; }
        Check(conflict && File.ReadAllText(path) == "{\"external\":true}", "External conflicts never overwrite disk");
        doc.Reload(true); Check(doc.Root["external"] != null && !doc.Conflict, "Explicit disk reload resolves conflict");
        doc.Undo(); Check((string)doc.Root["draft"] == "retain me", "Disk reload keeps the prior draft available through Undo");
        File.WriteAllText(path, "{\"external\":true}"); doc.CheckExternalChange();
        Check(!doc.Conflict, "A conflict clears when disk again matches the accepted baseline");
        doc.ApplyJson("{\"agentSpeed\":3,\"unknown\":[null,false,-0,1e999]}"); doc.Undo();
        Check((string)doc.Root["draft"] == "retain me", "Raw JSON replacement shares the same undoable document");
    }
    private static void Schemas(string repo)
    {
        var schemas = JObject.Parse(File.ReadAllText(Path.Combine(repo, "Assets/Resources/ConfigurationUI/schemas.json")));
        Check(schemas["system"]["properties"]["configs"]["items"]["properties"]["speciesName"] != null, "Shipped system schema exposes speciesName");
        var choice = schemas["choice"]["properties"];
        foreach (var fields in new[] {choice, choice["stimulus"]["properties"]})
        {
            Check(fields["aglHeight"]["x-ui"]["visibleWhen"] == null && fields["groundLayerMask"]["x-ui"]?["visibleWhen"] == null &&
                (string)fields["aglHeight"]["x-ui"]["unit"] == "scene units", "Walking and flight expose AGL in scene units");
            Check((string)fields["rugosity"]["properties"]["clearanceCm"]["x-ui"]["unit"] == "cm",
                "Eye clearance is labelled in centimetres");
        }
        foreach (string schema in new[] { "swarm", "kannadi" })
            foreach (string key in new[] { "agentCount", "agentSpeed", "agentSpeedStdDev", "locoSpeed" })
                Check(schemas[schema]["properties"][key] != null, "Shipped schema exposes " + schema + "." + key);
    }
}
