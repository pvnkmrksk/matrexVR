using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// <summary>Bake the evaluated Blender export into native readable Unity meshes once, at authoring time.</summary>
public static class ForestFloorBuilder
{
    public const string Folder = "Assets/ForestFloor";
    public const string Prefab = Folder + "/ForestFloorWorld.prefab";
    public const float AntClearance = 1.7f;
    public const string TreePrefab = "Assets/Prefabs/tree01.prefab";
    public const string Conditions = Folder + "/Conditions";
    public static readonly string[] PresetIds = {
        "terrain-following-walk", "flat-level-walk", "level-gaze-over-terrain", ForestFloorCondition.HiddenTerrain
    };
    static readonly string[] Titles = {
        "Terrain-following walk", "Flat level walk", "Level gaze over terrain", "Terrain-following over flat ground"
    };

    public static string SourceDirectory()
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-forestFloorSource");
        if (index < 0 || index + 1 >= args.Length)
            throw new ArgumentException("Pass -forestFloorSource and the directory written by export_forest_floor.py.");
        return args[index + 1];
    }

    public static void Import()
    {
        if (!File.Exists("KANNADI_VALIDATION_COPY")) throw new InvalidOperationException("Use a marked disposable import project.");
        string source = SourceDirectory();
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "ForestFloor");
        foreach (string layout in TerrainChoiceBuilder.Patterns)
            SaveMesh(ReadMesh(Path.Combine(source, layout + ".mesh"), layout));
        SaveMesh(ReadMesh(Path.Combine(source, "Flat.mesh"), "Flat"));

        BuildWorld();
    }

    public static void BuildWorld()
    {
        if (!File.Exists("KANNADI_VALIDATION_COPY")) throw new InvalidOperationException("Use a marked disposable project.");
        if (!AssetDatabase.IsValidFolder(Conditions)) AssetDatabase.CreateFolder(Folder, "Conditions");
        var presets = PresetIds.Select((id, index) => ConditionPrefab(id, index)).ToArray();

        // All four scans share the original forest-floor albedo already packaged in the project.
        // Load the old shared environment solely for its standard VR rig, lighting and scene controller.
        const string template = "Assets/TerrainCueLab/TerrainChoiceWorld.prefab";
        var root = PrefabUtility.LoadPrefabContents(template);
        try
        {
            root.name = "ForestFloorWorld";
            var world = root.GetComponentInChildren<RugosityWorld>(true);
            foreach (var surface in world.surfaces)
            {
                var filter = surface.meshes.Single();
                filter.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "/" + surface.surfaceId + ".asset");
                var collider = (MeshCollider)surface.colliders.Single();
                collider.sharedMesh = filter.sharedMesh;
                collider.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation |
                    MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices |
                    MeshColliderCookingOptions.UseFastMidphase;
                // The source has a finite footprint. Remove the old artificial horizon skirt.
                foreach (var child in surface.renderers.Where(r => r.gameObject != filter.gameObject))
                    Object.DestroyImmediate(child.gameObject);
                surface.renderers = new Renderer[] { filter.GetComponent<Renderer>() };
            }
            var flat = world.surfaces.Single(s => s.surfaceId == "Flat");
            var shelf = Object.Instantiate(flat, flat.transform.parent);
            shelf.name = "Low plane geometry";
            shelf.surfaceId = ForestFloorCondition.LowPlane;
            world.surfaces = world.surfaces.Concat(new[] { shelf }).ToArray();
            SetLowPlaneHeight(world, world.settings.visualSurface);
            foreach (string target in new[] { "Left choice target", "Right choice target" })
                Object.DestroyImmediate(root.transform.Find(target).gameObject);
            world.forestConditions = presets.Select((preset, index) => {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(preset, root.transform);
                instance.SetActive(index == 0);
                PrefabUtility.RecordPrefabInstancePropertyModifications(instance);
                return instance.GetComponent<ForestFloorCondition>();
            }).ToArray();
            world.settings.clearanceCm = AntClearance;
            world.settings.normalRadiusCm = 0;
            var rig = root.GetComponentInChildren<ClosedLoop>(true).transform;
            rig.SetPositionAndRotation(Vector3.up * AntClearance, Quaternion.identity);
            PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
            world.ApplyLiveSettings();
            if (!world.IsReady) throw new InvalidOperationException(world.LastError);
            var markers = world.ActiveForestCondition;
            PrefabUtility.RecordPrefabInstancePropertyModifications(markers.leftTree);
            PrefabUtility.RecordPrefabInstancePropertyModifications(markers.rightTree);
            if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null) throw new IOException("Cannot save forest-floor prefab.");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
        TerrainChoiceBuilder.Build();
    }

    public static void SetLowPlaneHeight(RugosityWorld world, string layout)
    {
        var terrain = world.surfaces.Single(s => s.surfaceId == layout);
        var shelf = world.surfaces.Single(s => s.surfaceId == ForestFloorCondition.LowPlane);
        var position = shelf.transform.position;
        position.y = ForestFloorShelf.Measure(terrain, AntClearance).planeCm;
        shelf.transform.position = position;
        if (PrefabUtility.IsPartOfPrefabInstance(shelf.transform))
            PrefabUtility.RecordPrefabInstancePropertyModifications(shelf.transform);
    }

    static GameObject ConditionPrefab(string id, int index)
    {
        string path = Conditions + "/" + Titles[index] + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null) return prefab; // Existing authoring edits belong to the condition.
        var root = new GameObject(Titles[index]);
        try
        {
            var condition = root.AddComponent<ForestFloorCondition>();
            condition.presetId = id;
            condition.showTerrain = index == 0 || index == 2;
            condition.lowerFlatVisual = index == 3;
            condition.followTerrainHeight = index != 1;
            condition.collideWithTerrain = index == 0 || index == 3;
            condition.followTerrainTilt = index == 0 || index == 3;
            var tree = AssetDatabase.LoadAssetAtPath<GameObject>(TreePrefab);
            if (tree == null) throw new InvalidOperationException("The authored Tree01 choice landmark is missing.");
            condition.leftTree = AddTree(root.transform, tree, -1);
            condition.rightTree = AddTree(root.transform, tree, 1);
            return PrefabUtility.SaveAsPrefabAsset(root, path) ?? throw new IOException("Cannot create " + path);
        }
        finally { Object.DestroyImmediate(root); }
    }

    static Transform AddTree(Transform parent, GameObject prefab, int side)
    {
        var tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        tree.name = side < 0 ? "Left Tree01" : "Right Tree01";
        tree.transform.localPosition = new Vector3(side * 100, 0, 220);
        tree.transform.localRotation = Quaternion.identity;
        // The 10.13-unit Tree01 is 40.53 cm tall at this choice-stimulus scale.
        tree.transform.localScale = new Vector3(side * 4, 4, 4);
        foreach (var collider in tree.GetComponentsInChildren<Collider>(true))
        {
            collider.enabled = false; // Landmarks are visible only; terrain supplies experimental collision.
            PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
        }
        PrefabUtility.RecordPrefabInstancePropertyModifications(tree);
        PrefabUtility.RecordPrefabInstancePropertyModifications(tree.transform);
        return tree.transform;
    }

    static Mesh ReadMesh(string source, string name)
    {
        using var data = new BinaryReader(File.OpenRead(source));
        if (Encoding.ASCII.GetString(data.ReadBytes(4)) != "FF01") throw new InvalidDataException(source);
        int vertices = data.ReadInt32(), indices = data.ReadInt32();
        if (vertices <= 0 || indices <= 0 || indices % 3 != 0 ||
            data.BaseStream.Length != 12L + 32L * vertices + 4L * indices) throw new InvalidDataException(source);
        var positions = new Vector3[vertices];
        var normals = new Vector3[vertices];
        var uv = new Vector2[vertices];
        for (int i = 0; i < vertices; ++i)
        {
            positions[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
            normals[i] = new Vector3(data.ReadSingle(), data.ReadSingle(), data.ReadSingle());
            uv[i] = new Vector2(data.ReadSingle(), data.ReadSingle());
        }
        var triangles = new int[indices];
        for (int i = 0; i < indices; ++i) triangles[i] = data.ReadInt32();
        return new Mesh { name = name, indexFormat = IndexFormat.UInt32, vertices = positions,
            normals = normals, uv = uv, triangles = triangles };
    }

    static void SaveMesh(Mesh mesh)
    {
        string path = Folder + "/" + mesh.name + ".asset";
        // Write a transient mesh as a binary Unity asset. Existing .meta files retain the asset GUID.
        // A temporary output also keeps a failed conversion from truncating an existing mesh.
        string scratch = Path.Combine("Temp", "ForestFloor-" + mesh.name + ".asset");
        UnityEditorInternal.InternalEditorUtility.SaveToSerializedFileAndForget(new Object[] { mesh }, scratch, false);
        File.Copy(scratch, path, true);
        File.Delete(scratch);
        Object.DestroyImmediate(mesh);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imported = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (imported == null || !imported.isReadable || imported.vertexCount == 0)
            throw new InvalidDataException("Invalid baked forest-floor mesh: " + path);
    }
}
