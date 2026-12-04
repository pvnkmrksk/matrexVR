using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>The shipped four scenes, independent collider rays and optional Blender reference rays.</summary>
public static class TerrainTreatmentValidation
{
    static readonly string[] Modes = { "terrain-height-and-tilt", "flat-level", "terrain-height-level-gaze", "terrain-height-and-tilt-over-low-plane" };
    // Independent 1 cm raster of the four original Blender meshes, in TerrainChoiceBuilder.Patterns order.
    static readonly float[] ShelfCm = { -11.00448f, -11.07422f, -5.38058f, -12.62638f };
    static int checks;
    static void Check(bool ok, string label) { ++checks; if (!ok) throw new InvalidDataException(label); }

    public static void Run()
    {
        if (!File.Exists("KANNADI_VALIDATION_COPY")) throw new InvalidOperationException("Use a marked disposable project.");
        string output = Path.GetFullPath("forest-floor-validation");
        Directory.CreateDirectory(output);
        var rows = new List<object>();
        var beacons = new List<object>();
        var footprint = new List<ForestFloorShelf.Measurement>();
        var missing = new List<object>();
        int trials = 0;
        var args = Environment.GetCommandLineArgs();
        JArray reference = args.Contains("-forestFloorSource")
            ? JArray.Parse(File.ReadAllText(Path.Combine(ForestFloorBuilder.SourceDirectory(), "reference.json"))) : null;
        bool oldBackfaces = Physics.queriesHitBackfaces;
        try
        {
            Physics.queriesHitBackfaces = true;
            string folder = Path.Combine(Application.streamingAssetsPath, "Examples/Rugosity");
            for (int i = 0; i < TerrainChoiceBuilder.Scenes.Length; ++i)
            {
                string layout = TerrainChoiceBuilder.Patterns[i];
                string scene = TerrainChoiceBuilder.Scenes[i];
                EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity");
                var world = Object.FindFirstObjectByType<RugosityWorld>();
                var rig = Object.FindFirstObjectByType<RugosityRig>();
                var matching = world.surfaces.Single(s => s.surfaceId == layout);
                var flat = world.surfaces.Single(s => s.surfaceId == "Flat");
                var shelf = world.surfaces.Single(s => s.surfaceId == ForestFloorCondition.LowPlane);
                var measurement = ForestFloorShelf.Measure(matching, ForestFloorBuilder.AntClearance);
                footprint.Add(measurement);
                Check(shelf.Sample(Vector3.zero, out float shelfY, out var shelfUp) &&
                    Mathf.Abs(shelfY - measurement.planeCm) < .001f &&
                    Mathf.Abs(shelfY - ShelfCm[i]) < .003f && Vector3.Angle(shelfUp, Vector3.up) < .02f,
                    scene + " baked low plane from the layout's lower first percentile");
                var source = reference?.Single(l => (string)l["layout"] == layout);
                var mesh = matching.meshes.Single().sharedMesh;
                Check(world.settings.visualSurface == layout && world.settings.collisionSurface == layout, scene + " authored roles");
                Check(mesh.isReadable && mesh.vertexCount >= 138808 && Mathf.Abs(mesh.bounds.size.x - 566.10f) < .1f &&
                    Mathf.Abs(mesh.bounds.size.z - 679.98f) < .1f, scene + " scan extent in cm");
                Check(world.settings.clearanceCm == 1.7f && world.settings.centimetersPerUnit == 1, scene + " authored ant height");
                if (source != null)
                    Check(mesh.vertexCount == (int)source["unityVertices"] && mesh.GetIndexCount(0) == 3L * (int)source["triangles"], layout + " source topology");
                for (int condition = 1; condition <= 4; ++condition)
                {
                    string mode = Modes[condition - 1];
                    string preset = ForestFloorBuilder.PresetIds[condition - 1];
                    var sequence = JObject.Parse(File.ReadAllText(Path.Combine(folder, "sequence-" + preset + ".json")));
                    var parameters = sequence["sequences"].Single(row => (string)row["sceneName"] == scene)["parameters"];
                    var trial = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, (string)parameters["configFile"])));
                    var config = trial["rugosity"].ToObject<RugosityConfig>();
                    var patch = (JObject)parameters["rugosity"];
                    // Isolate the original mesh and renderer/collider roles. Moving
                    // trajectories exercise the packaged filters against Blender.
                    config.heightSmoothingCm = config.normalRadiusCm = config.tiltResponse = 0;
                    world.ApplyConfiguration(config, patch);
                    var visualSurface = world.surfaces.Single(s => s.surfaceId == world.settings.visualSurface);
                    beacons.Add(ValidateBeacons(world, rig, trial, visualSurface, preset, layout,
                        args.Contains("-renderForestBeacons") ? output : null));
                    bool visibleTerrain = condition == 1 || condition == 3;
                    var heightSurface = condition == 2 ? flat : matching;
                    var collisionSurface = condition == 1 || condition == 4 ? matching : flat;
                    bool followsSlope = condition == 1 || condition == 4;
                    Check(world.IsReady && world.HeightSurface == heightSurface, mode + " height reference");
                    var expectedVisual = visibleTerrain ? matching : condition == 4 ? shelf : flat;
                    Check(visualSurface == expectedVisual, mode + " visible reference");
                    Check(!followsSlope || world.NormalSurface == matching, mode + " slope reference");
                    Check(world.surfaces.All(s => s.renderers.All(r => r.enabled == (s == visualSurface)) &&
                        s.colliders.All(c => c.enabled == (s == collisionSurface))), mode + " render and collider roles");
                    var collider = collisionSurface.colliders.Single();
                    float minTilt = 90, maxTilt = 0;
                    Physics.SyncTransforms();
                    int sampleIndex = 0;
                    for (int z = 0; z <= 400; z += 5)
                    foreach (int x in new[] { -100, 0, 100 })
                    {
                        var point = new Vector3(x, 0, z);
                        string label = layout + "/" + mode + " at " + x + "," + z;
                        var expected = source?["samples"][sampleIndex++];
                        bool exists = matching.Sample(point, out float authored, out var terrainNormal);
                        if (expected != null)
                        {
                            Check((int)expected["x"] == x && (int)expected["z"] == z, label + " Blender reference coordinate");
                            Check(exists == (expected["y"].Type != JTokenType.Null), label + " Blender footprint");
                            if (exists) Check(Mathf.Abs((float)expected["y"] - authored) < .02f, label + " Blender world height");
                        }
                        bool hasGround = heightSurface.Sample(point, out float ground, out _);
                        bool collisionExists = collisionSurface.Sample(point, out float collisionY, out _);
                        bool hasVisible = visualSurface.Sample(point, out float visual, out _);
                        var ray = new Ray(point + Vector3.up * 100, Vector3.down);
                        bool hit = collider.Raycast(ray, out var collision, 200);
                        Check(hit == collisionExists && (!hit || Mathf.Abs(collisionY - collision.point.y) < .02f), label + " independent cooked collider");
                        if (!hasGround || !hasVisible || (followsSlope && !exists))
                        {
                            missing.Add(new { layout, condition, mode, x, z });
                            continue;
                        }
                        rig.transform.SetPositionAndRotation(point, Quaternion.identity);
                        Check(rig.Conform(0, true), label + " pose");
                        float eye = rig.transform.position.y;
                        Check(Mathf.Abs(eye - ground - 1.7f) < .001f, label + " vertical clearance");
                        if (condition == 4)
                            Check(Mathf.Abs(visual - shelfY) < .001f && Mathf.Abs(eye - authored - 1.7f) < .001f,
                                label + " planar visual and hidden terrain-relative eye");
                        else
                            Check(Mathf.Abs(eye - visual - 1.7f) < .001f, label + " eye clearance above the visible floor");
                        var expectedUp = followsSlope ? terrainNormal : Vector3.up;
                        Check(Vector3.Angle(rig.transform.up, expectedUp) < .12f, label + " eye tilt");
                        if (condition == 2) Check(Mathf.Abs(ground) < .001f, label + " constant runway-height track");
                        if (visualSurface == flat) Check(Mathf.Abs(visual) < .001f, label + " planar appearance");
                        float tilt = Vector3.Angle(rig.transform.up, Vector3.up);
                        minTilt = Mathf.Min(minTilt, tilt); maxTilt = Mathf.Max(maxTilt, tilt);
                        var forward = rig.transform.forward;
                        rows.Add(new { layout, condition, mode, x, z, ground, visual, eye, collisionY,
                            slopeGround = followsSlope ? (float?)authored : null, forwardY = forward.y, forwardZ = forward.z });
                    }
                    Check(followsSlope ? maxTilt - minTilt > 2f : maxTilt < .02f, mode + " measured contrast in inclination");
                    if (condition == 4)
                    {
                        // These scan troughs are in the bottom 1%; preserve the hidden-terrain path across the plane.
                        var trough = new Vector3(layout.StartsWith("Smooth", StringComparison.Ordinal) ? 24.5f : -23.5f,
                            0, layout == "SmoothSmooth" ? 280.5f : 275.5f);
                        rig.transform.SetPositionAndRotation(trough, Quaternion.identity);
                        Check(matching.Sample(trough, out float troughY, out _) && rig.Conform(0, true) &&
                            Mathf.Abs(rig.transform.position.y - troughY - 1.7f) < .001f && rig.transform.position.y < shelfY,
                            scene + " unclamped pose in a deep trough");
                    }
                    trials++;
                }
                world.ApplyConfiguration(new RugosityConfig { enabled = true, conditionPrefab = ForestFloorBuilder.PresetIds[1],
                    collisionSurface = layout, visualSurface = layout }); // The actual selected prefab owns its role switches.
                Check(world.settings.visualSurface == "Flat" && world.settings.collisionSurface == "Flat", scene + " prefab resolves custom inputs");
                world.ApplyConfiguration(new RugosityConfig { enabled = true, visualSurface = layout, collisionSurface = "Flat" });
                Check(world.IsReady && world.settings.visualSurface == layout && world.settings.collisionSurface == "Flat", scene + " custom raw roles");
                world.ApplyConfiguration(new RugosityConfig { enabled = true, collisionSurface = layout, visualSurface = layout });
                RugosityValidation.ValidateAglHeight(world, rig);
                world.ApplyConfiguration(new RugosityConfig { enabled = false });
                Check(!world.IsReady && shelf.renderers.All(r => !r.enabled) && shelf.colliders.All(c => !c.enabled),
                    scene + " disabled treatment restores authored low-plane roles");
                ValidateSavedConditions(folder, scene, layout, world, matching, flat, shelf);
            }
            Check(trials == 16, "Four modes per layout");
            File.WriteAllText(Path.Combine(output, "results.json"), JsonConvert.SerializeObject(
                new { passed = true, checks, trials, unity = Application.unityVersion, blenderReference = reference != null, rows, missing, beacons, footprint }));
            Debug.Log("FOREST FLOOR PASSED " + trials + " trials, " + checks + " checks.");
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
        finally { Physics.queriesHitBackfaces = oldBackfaces; }
    }

    static void ValidateSavedConditions(string folder, string scene, string layout, RugosityWorld world,
        RugositySurface terrain, RugositySurface flat, RugositySurface shelf)
    {
        // Replay restores recorded configuration on an imported, disabled world, then freezes the hierarchy.
        world.enabled = false;
        using (new ReplayExecutionContext(null, null, null, null))
        {
            foreach (string preset in new[] { ForestFloorCondition.HiddenTerrain, ForestFloorCondition.LegacyTilt,
                ForestFloorCondition.HiddenTerrain })
            {
                var sequence = JObject.Parse(File.ReadAllText(Path.Combine(folder, "sequence-" + preset + ".json")));
                var row = sequence["sequences"].Single(item => (string)item["sceneName"] == scene);
                string file = (string)row["parameters"]["configFile"];
                var saved = JObject.Parse(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, file)));
                RugosityWorld.Apply(world.gameObject.scene, saved["rugosity"].ToObject<RugosityConfig>());
                var visible = preset == ForestFloorCondition.LegacyTilt ? flat : shelf;
                var height = preset == ForestFloorCondition.LegacyTilt ? flat : terrain;
                Check(!world.enabled && world.IsReady && world.settings.conditionPrefab == preset &&
                    world.HeightSurface == height && world.NormalSurface == terrain &&
                    world.settings.collisionSurface == height.surfaceId &&
                    world.surfaces.All(s => s.renderers.All(r => r.enabled == (s == visible))),
                    layout + " restore saved " + preset + " geometry and eye references");
                var condition = world.ActiveForestCondition;
                Check(condition != null && visible.Sample(condition.leftTree.position, out float y, out _) &&
                    Mathf.Abs(y - condition.leftTree.position.y) < .002f, layout + " restore saved choice beacons");
            }
        }
    }

    static object ValidateBeacons(RugosityWorld world, RugosityRig rig, JObject trial, RugositySurface visible,
        string preset, string layout, string output)
    {
        string label = layout + "/" + preset;
        var active = world.ActiveForestCondition;
        Check(active != null && active.presetId == preset && world.settings.conditionPrefab == preset &&
            world.forestConditions.Count(p => p.gameObject.activeInHierarchy) == 1 && active.gameObject.activeInHierarchy,
            label + " selects exactly one condition");
        string asset = AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromOriginalSource(active));
        Check(asset == ForestFloorBuilder.Conditions + "/" + active.gameObject.name + ".prefab", label + " linked condition asset: " + asset);
        var pos = trial["initialPosition"].ToObject<Vector3>();
        var rotation = trial["initialRotation"].ToObject<Vector3>();
        Check((bool)trial["resetPositionOnStart"] && (bool)trial["resetRotationOnStart"] && !(bool)trial["randomInitialRotation"] &&
            (pos - Vector3.up * 1.7f).sqrMagnitude < .000001f && rotation == Vector3.zero, label + " repeatable midpoint start");
        rig.transform.SetPositionAndRotation(pos, Quaternion.Euler(rotation));
        Check(rig.Conform(0, true) && (pos - rig.transform.position).sqrMagnitude < .0001f, label + " runway start pose");
        var left = active.leftTree; var right = active.rightTree;
        var delta = (left.position + right.position) * .5f - rig.transform.position;
        float yawError = Vector3.Angle(Vector3.ProjectOnPlane(delta, Vector3.up), Vector3.ProjectOnPlane(rig.transform.forward, Vector3.up));
        Check(yawError < .02f && left.position.x < 0 && right.position.x > 0 && left.position.z > 0 &&
            Mathf.Abs(left.position.x + right.position.x) < .001f && Mathf.Abs(left.position.z - right.position.z) < .001f &&
            left.localScale == Vector3.Scale(right.localScale, new Vector3(-1, 1, 1)) &&
            Quaternion.Angle(left.rotation, right.rotation) < .01f, label + " mirrored crowns and equal choice angles");
        var treeAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ForestFloorBuilder.TreePrefab);
        foreach (var tree in new[] { left, right })
        {
            var renderer = tree.GetComponent<MeshRenderer>();
            Check(PrefabUtility.GetCorrespondingObjectFromOriginalSource(tree.gameObject) == treeAsset &&
                renderer.enabled && renderer.sharedMaterials.SequenceEqual(treeAsset.GetComponent<MeshRenderer>().sharedMaterials) &&
                tree.GetComponent<MeshFilter>().sharedMesh == treeAsset.GetComponent<MeshFilter>().sharedMesh &&
                tree.GetComponentsInChildren<Collider>().All(c => !c.enabled), label + " original visible Tree01 and disabled tree collision");
            Check(visible.Sample(tree.position, out float y, out _) && Mathf.Abs(y - tree.position.y) < .002f &&
                Mathf.Abs(y - renderer.bounds.min.y) < .002f, label + " trunk base on rendered forest floor");
        }
        var camera = rig.GetComponentsInChildren<Camera>(true).Single(c => c.name == "Main Camera F");
        int[] pixels = output == null ? null : RenderBeacons(camera, left.GetComponent<MeshRenderer>(), right.GetComponent<MeshRenderer>(),
            Path.Combine(output, layout + "-" + preset + "-start.png"));
        return new { layout, preset, asset, yawErrorDegrees = yawError, leftY = left.position.y,
            rightY = right.position.y, trunkHeightCm = left.GetComponent<MeshRenderer>().bounds.size.y, changedTreePixels = pixels };
    }

    static int[] RenderBeacons(Camera camera, MeshRenderer left, MeshRenderer right, string path)
    {
        const int size = 384;
        var previous = camera.targetTexture; var rect = camera.rect; var previousActive = RenderTexture.active;
        var target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
        var frame = new Texture2D(size, size, TextureFormat.RGB24, false);
        try
        {
            target.Create(); camera.targetTexture = target; camera.rect = new Rect(0, 0, 1, 1);
            Color32[] Capture()
            {
                camera.Render(); RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, size, size), 0, 0); frame.Apply();
                return frame.GetPixels32();
            }
            var all = Capture();
            File.WriteAllBytes(path, frame.EncodeToPNG());
            var changed = new int[2];
            var trees = new[] { left, right };
            for (int side = 0; side < trees.Length; ++side)
            {
                trees[side].enabled = false;
                var without = Capture();
                trees[side].enabled = true;
                for (int i = 0; i < all.Length; ++i)
                {
                    if (i % size / (size / 2) != side) continue;
                    var a = all[i]; var b = without[i];
                    if (Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b) > 24) ++changed[side];
                }
                Check(changed[side] >= 12, path + " shows " + trees[side].name + " at ant height, changed pixels: " + changed[side]);
            }
            return changed;
        }
        finally
        {
            left.enabled = right.enabled = true;
            camera.targetTexture = previous; camera.rect = rect; RenderTexture.active = previousActive;
            Object.DestroyImmediate(frame); target.Release(); Object.DestroyImmediate(target);
        }
    }
}
