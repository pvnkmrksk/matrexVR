using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public static class ForestFloorShelf
{
    public sealed class Measurement
    {
        public string layout;
        public float gridSpacingCm, planeCm, eyeHeightCm, minGroundCm, minEyeAbovePlaneCm;
        public int validSamples, eyesBelowPlane;
        public double eyesBelowPlaneFraction => (double)eyesBelowPlane / validSamples;
    }

    public static Measurement Measure(RugositySurface layoutSurface, float eyeHeightCm)
    {
        var filter = layoutSurface.meshes.Single();
        var meshBounds = filter.sharedMesh.bounds;
        var bounds = new Bounds(filter.transform.TransformPoint(meshBounds.center), Vector3.zero);
        for (int corner = 0; corner < 8; corner++)
        {
            var point = new Vector3(
                (corner & 1) == 0 ? meshBounds.min.x : meshBounds.max.x,
                (corner & 2) == 0 ? meshBounds.min.y : meshBounds.max.y,
                (corner & 4) == 0 ? meshBounds.min.z : meshBounds.max.z);
            bounds.Encapsulate(filter.transform.TransformPoint(point));
        }

        // Every supported 1 cm square gets one vote, including the runway.
        // Sample returns the uppermost ground under the centre of a square.
        int x0 = Mathf.FloorToInt(bounds.min.x), x1 = Mathf.CeilToInt(bounds.max.x);
        int z0 = Mathf.FloorToInt(bounds.min.z), z1 = Mathf.CeilToInt(bounds.max.z);
        var heights = new List<float>((x1 - x0) * (z1 - z0));
        for (int z = z0; z < z1; z++)
            for (int x = x0; x < x1; x++)
                if (layoutSurface.Sample(new Vector3(x + .5f, 0, z + .5f), out float y, out _))
                    heights.Add(y);
        if (heights.Count == 0)
            throw new InvalidOperationException("No forest-floor grid samples in " + layoutSurface.surfaceId);

        heights.Sort();
        double rank = (heights.Count - 1) * .01;
        int lower = (int)rank;
        float plane = Mathf.Lerp(heights[lower], heights[(int)Math.Ceiling(rank)], (float)(rank - lower));
        return new Measurement {
            layout = layoutSurface.surfaceId, gridSpacingCm = 1, planeCm = plane, eyeHeightCm = eyeHeightCm,
            validSamples = heights.Count, minGroundCm = heights[0], minEyeAbovePlaneCm = heights[0] + eyeHeightCm - plane,
            eyesBelowPlane = heights.TakeWhile(y => y + eyeHeightCm < plane).Count()
        };
    }
}
