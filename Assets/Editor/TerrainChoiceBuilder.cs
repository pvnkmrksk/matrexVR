using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TerrainChoiceBuilder
{
    public const string SharedPrefab = ForestFloorBuilder.Prefab;
    public static readonly string[] Patterns = { "RoughSmooth", "SmoothRough", "SmoothSmooth", "RoughRough" };
    public static readonly string[] Scenes = { "TerrainChoice_RoughLeft_SmoothRight", "TerrainChoice_SmoothLeft_RoughRight", "TerrainChoice_BothSmooth", "TerrainChoice_BothRough" };

    [MenuItem("Tools/Rugosity/Create configured terrain choice scenes")]
    public static void Build()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var shared = AssetDatabase.LoadAssetAtPath<GameObject>(SharedPrefab);
        if (shared == null) throw new InvalidOperationException("Import the four Blender layouts with ForestFloorBuilder.Import first.");
        for (int i = 0; i < Scenes.Length; i++)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(shared, scene);
            var world = instance.GetComponentInChildren<RugosityWorld>(true);
            ForestFloorBuilder.SetLowPlaneHeight(world, Patterns[i]);
            world.settings.visualSurface = world.settings.collisionSurface = Patterns[i];
            PrefabUtility.RecordPrefabInstancePropertyModifications(world);
            world.ApplyLiveSettings();
            if (world.ActiveForestCondition != null)
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(world.ActiveForestCondition.leftTree);
                PrefabUtility.RecordPrefabInstancePropertyModifications(world.ActiveForestCondition.rightTree);
            }
            foreach (var surface in world.surfaces)
            {
                foreach (var renderer in surface.renderers) PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                foreach (var collider in surface.colliders) PrefabUtility.RecordPrefabInstancePropertyModifications(collider);
            }
            RenderSettings.skybox = null;
            RenderSettings.ambientLight = new Color(.45f, .45f, .45f);
            if (!EditorSceneManager.SaveScene(scene, "Assets/Scenes/" + Scenes[i] + ".unity"))
                throw new InvalidOperationException("Cannot save " + Scenes[i]);
        }
        var registered = EditorBuildSettings.scenes;
        var missing = Scenes.Select(s => "Assets/Scenes/" + s + ".unity").Where(p => !registered.Any(s => s.path == p));
        EditorBuildSettings.scenes = registered.Concat(missing.Select(p => new EditorBuildSettingsScene(p, true))).ToArray();
        AssetDatabase.SaveAssets();
    }
}
