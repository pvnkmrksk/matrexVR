using UnityEngine;

/// <summary>Translate a private Choice model with its focal animal on the walking plane.</summary>
[DefaultExecutionOrder(1120)]
public sealed class ChoicePlanarAnchor : MonoBehaviour
{
    private Transform rig;
    private Vector2 offset;

    public static void Place(Transform model, Transform rig)
    {
        Vector3 authored = model.position;
        model.position = new Vector3(rig.position.x + authored.x, authored.y, rig.position.z + authored.z);
        // Replay restores the realized model transform on every recorded frame.
        if (ReplayExecutionContext.Active) return;
        var anchor = model.gameObject.AddComponent<ChoicePlanarAnchor>();
        anchor.rig = rig;
        anchor.offset = new Vector2(authored.x, authored.z);
    }

    private void LateUpdate()
    {
        if (rig == null) return;
        Vector3 location = rig.position;
        transform.position = new Vector3(location.x + offset.x, transform.position.y, location.z + offset.y);
    }
}
