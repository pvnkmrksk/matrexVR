using System;
using System.Linq;
using UnityEngine;

/// <summary>
/// Dynamically scales a stimulus object so its horizontal extent subtends a constant
/// visual angle (<see cref="visualAngleDegrees"/>) from its owning rig camera while
/// preserving the object's authored aspect ratio across primitives and multi-mesh GLBs.
/// </summary>
public class ScaleWithDistance : MonoBehaviour
{
    public Transform playerCamera;
    public float visualAngleDegrees = 15f;

    private Vector3 aspectRatio = new Vector3(1f, 7f, 1f);
    private float unitHorizontalWidth = 1f;
    private bool baselineCaptured;

    /// <summary>Capture the object's current transform scale and unscaled horizontal width as the aspect baseline.</summary>
    public void CaptureBaseline()
    {
        Vector3 s = transform.localScale;
        float absX = Mathf.Abs(s.x);
        float signX = s.x < 0f ? -1f : 1f;

        if (absX < 1e-5f)
        {
            aspectRatio = Vector3.one;
        }
        else if (gameObject.name.StartsWith("ScalingCylinder", StringComparison.OrdinalIgnoreCase) &&
                 Mathf.Approximately(absX, Mathf.Abs(s.y)))
        {
            // Preserve historical 1:7 bar aspect when legacy JSON supplies uniform {x:2,y:2,z:2} on ScalingCylinder.
            aspectRatio = new Vector3(signX, 7f, Mathf.Abs(s.z) / absX);
        }
        else
        {
            aspectRatio = new Vector3(signX, s.y / absX, s.z / absX);
        }

        unitHorizontalWidth = ComputeUnscaledHorizontalWidth();
        baselineCaptured = true;
    }

    private float ComputeUnscaledHorizontalWidth()
    {
        Vector3 savedScale = transform.localScale;
        Quaternion savedRot = transform.rotation;
        transform.localScale = Vector3.one;
        transform.rotation = Quaternion.identity;

        float width = 1f;
        var renderers = GetComponentsInChildren<Renderer>(true);
        if (renderers.Length > 0)
        {
            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);
            float horizontal = Mathf.Max(combined.size.x, combined.size.z);
            if (horizontal > 1e-5f) width = horizontal;
        }

        transform.SetPositionAndRotation(transform.position, savedRot);
        transform.localScale = savedScale;
        return width;
    }

    private void Start()
    {
        if (!baselineCaptured) CaptureBaseline();
        ResolvePlayerCamera();
    }

    private void ResolvePlayerCamera()
    {
        if (playerCamera != null) return;

        string objectTag = gameObject.tag ?? "";
        if (objectTag.StartsWith("ChoiceVR", StringComparison.Ordinal))
        {
            if (int.TryParse(objectTag.Substring("ChoiceVR".Length), out int tagIndex) && tagIndex > 0)
            {
                var taggedRig = RuntimeRigRegistry.Rigs(gameObject.scene)
                    .FirstOrDefault(r => RuntimeRigRegistry.ParseIndex(r.name) == tagIndex);
                if (taggedRig != null)
                {
                    playerCamera = taggedRig.transform;
                    return;
                }
            }
        }

        // Match per-rig isolated stimulus layer (ChoiceVRn or SimulatedLocustsVRn).
        var rigs = RuntimeRigRegistry.Rigs(gameObject.scene);
        foreach (ClosedLoop rig in rigs)
        {
            int idx = RuntimeRigRegistry.ParseIndex(rig.name);
            if (idx > 0 && (gameObject.layer == RuntimeRigRegistry.StimulusLayer(idx) ||
                            gameObject.layer == LayerMask.NameToLayer("ChoiceVR" + idx)))
            {
                playerCamera = rig.transform;
                return;
            }
        }

        if (rigs.Length == 1 && rigs[0] != null)
        {
            playerCamera = rigs[0].transform;
            return;
        }

        try
        {
            GameObject cameraObject = GameObject.FindGameObjectWithTag("ScaleReference");
            if (cameraObject != null) playerCamera = cameraObject.transform;
            else if (rigs.Length > 0 && rigs[0] != null) playerCamera = rigs[0].transform;
        }
        catch (UnityException)
        {
            if (rigs.Length > 0 && rigs[0] != null) playerCamera = rigs[0].transform;
        }
    }

    private void Update()
    {
        if (visualAngleDegrees <= 0f || visualAngleDegrees >= 179.9f)
            return;

        if (!baselineCaptured) CaptureBaseline();
        if (playerCamera == null) ResolvePlayerCamera();
        if (playerCamera == null) return;

        float distance = Vector3.Distance(transform.position, playerCamera.position);
        if (distance <= 1e-4f) return;

        float desiredWorldWidth = 2f * distance * Mathf.Tan(0.5f * visualAngleDegrees * Mathf.Deg2Rad);
        float baseScale = desiredWorldWidth / Mathf.Max(1e-5f, unitHorizontalWidth);
        transform.localScale = aspectRatio * baseScale;
    }
}
