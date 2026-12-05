using System;
using UnityEngine;

/// <summary>
/// Wind drift and height-above-ground (AGL) surface follower for Choice, Kannadi, and Swarm experiments.
/// Prefers walkable floors at or below the animal's current eye height + step-up margin when navigating
/// inside 3D-scanned hangars, caves, or forest canopies so roofs/ceilings never snap the animal upward.
/// </summary>
[DefaultExecutionOrder(110)]
public class MigrationMotion : MonoBehaviour
{
    public float WindSpeed { get; private set; }
    public float WindDirection { get; private set; }
    public float AglHeight { get; private set; }
    public int GroundLayerMask { get; private set; } = 1;

    private readonly RaycastHit[] raycastBuffer = new RaycastHit[32];

    /// <summary>Configure meteorological wind drift and AGL terrain-following height.</summary>
    public void Configure(float speed, float direction, float height, int groundLayerMask = 1)
    {
        if (!Finite(speed) || speed < 0 || !Finite(direction) || !Finite(height) || height < 0)
            throw new ArgumentException("Migration wind speed and AGL must be finite and nonnegative; direction must be finite.");
        WindSpeed = speed;
        WindDirection = direction;
        AglHeight = height;
        GroundLayerMask = groundLayerMask;
        enabled = speed > 0 || height > 0;
    }

    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

    private void LateUpdate() => Advance(Time.deltaTime);

    /// <summary>Advance wind drift and conform vertical AGL height over active Terrain or 3D mesh colliders.</summary>
    public void Advance(float seconds)
    {
        if (!enabled) return;
        // Meteorological convention: direction indicates where the wind comes FROM.
        float angle = (WindDirection + 180f) * Mathf.Deg2Rad;
        Vector3 position = transform.position + new Vector3(Mathf.Sin(angle), 0, Mathf.Cos(angle)) * (WindSpeed * seconds);
        if (AglHeight > 0 && !(GetComponent<RugosityRig>()?.ControlsPose ?? false) && TryGroundHeight(position, out float ground))
            position.y = ground + AglHeight;
        transform.position = position;
    }

    private bool TryGroundHeight(Vector3 position, out float height)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain == null || terrain.terrainData == null) continue;
            if ((GroundLayerMask & (1 << terrain.gameObject.layer)) == 0) continue;
            Vector3 local = position - terrain.transform.position;
            Vector3 size = terrain.terrainData.size;
            if (local.x >= 0 && local.z >= 0 && local.x <= size.x && local.z <= size.z)
            {
                height = terrain.SampleHeight(position) + terrain.transform.position.y;
                return true;
            }
        }

        // Cast from high above to collect all vertical layers at (x, z), then prefer the highest walkable
        // surface at or below the animal's current ground + generous step-up margin (avoiding hangar roofs/canopies).
        int hitCount = Physics.RaycastNonAlloc(
            new Vector3(position.x, position.y + 10000f, position.z),
            Vector3.down,
            raycastBuffer,
            20000f,
            GroundLayerMask,
            QueryTriggerInteraction.Ignore);

        float referenceGround = position.y - AglHeight;
        float walkableCeiling = Mathf.Max(position.y, referenceGround + Mathf.Max(AglHeight * 0.75f, 1.5f));
        float bestBelow = float.NegativeInfinity;
        float lowestOverall = float.PositiveInfinity;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = raycastBuffer[i];
            if (hit.transform == null || hit.transform.IsChildOf(transform)) continue;
            float y = hit.point.y;
            if (y <= walkableCeiling && y > bestBelow) bestBelow = y;
            if (y < lowestOverall) lowestOverall = y;
        }

        if (!float.IsNegativeInfinity(bestBelow))
        {
            height = bestBelow;
            return true;
        }

        if (!float.IsPositiveInfinity(lowestOverall))
        {
            height = lowestOverall;
            return true;
        }

        height = 0;
        return false;
    }
}
