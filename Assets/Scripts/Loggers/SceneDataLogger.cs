using UnityEngine;

/// <summary>Scene-level diagnostic logger recording active hierarchy object counts alongside base pose columns.</summary>
public class SceneDataLogger : DataLogger
{
    /// <inheritdoc />
    protected override void Start()
    {
        AddColumns("Active GameObjects");
        base.Start();
    }

    /// <inheritdoc />
    protected override void CollectAdditionalData()
    {
        int activeGameObjectCount = FindObjectsByType<GameObject>(FindObjectsSortMode.None).Length;
        SetData("Active GameObjects", activeGameObjectCount);
    }
}
