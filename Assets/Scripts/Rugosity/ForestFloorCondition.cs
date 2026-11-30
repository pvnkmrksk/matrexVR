using System;
using UnityEngine;

/// <summary>A reusable forest-floor treatment. Layout meshes belong to the scene; cues and choice landmarks belong to this prefab.</summary>
public sealed class ForestFloorCondition : MonoBehaviour
{
    public const string HiddenTerrain = "terrain-following-over-flat-ground";
    public const string LegacyTilt = "terrain-tilt-over-flat-ground";
    public const string LowPlane = "LowPlane";
    public string presetId;
    [Tooltip("Flat visual ground at the layout's baked lower first percentile.")]
    public bool lowerFlatVisual;
    public bool showTerrain, collideWithTerrain, followTerrainHeight, followTerrainTilt;
    public Transform leftTree, rightTree;

    public void ApplyRoles(RugositySettings settings, string layout)
    {
        // Old saved trials used the same landmarks with a level track at runway height.
        bool legacyTilt = settings.conditionPrefab == LegacyTilt && presetId == HiddenTerrain;
        string collision = collideWithTerrain && !legacyTilt ? layout : "Flat";
        string height = followTerrainHeight && !legacyTilt ? layout : "Flat";
        settings.visualSurface = showTerrain ? layout : lowerFlatVisual && !legacyTilt ? LowPlane : "Flat";
        settings.collisionSurface = collision;
        settings.heightSurface = height == collision ? "" : height;
        settings.normalSurface = followTerrainTilt && layout != collision ? layout : "";
        settings.heightMode = RugosityHeightMode.AboveGround;
        settings.orientationMode = followTerrainTilt ? RugosityOrientationMode.SurfaceNormal : RugosityOrientationMode.WorldUp;
    }

    public void GroundTrees(RugositySurface visible)
    {
        GroundTree(leftTree, visible);
        GroundTree(rightTree, visible);
    }

    static void GroundTree(Transform tree, RugositySurface visible)
    {
        if (tree == null) throw new InvalidOperationException("Forest-floor condition is missing a choice tree.");
        Vector3 p = tree.position;
        if (!visible.Sample(p, out p.y, out _))
            throw new InvalidOperationException("Choice tree is outside the visible forest floor: " + tree.name);
        tree.position = p; // The authored Tree01 trunk base is at its local origin.
    }
}
