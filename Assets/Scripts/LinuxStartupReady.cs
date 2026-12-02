#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

internal static class LinuxStartupReady
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Signal()
    {
        string path = Environment.GetEnvironmentVariable("MATREX_LINUX_STARTUP_READY");
        if (string.IsNullOrEmpty(path)) return;
        try { File.WriteAllText(path, SystemInfo.graphicsDeviceType.ToString()); }
        catch (IOException error) { Debug.LogWarning("Could not signal Linux launch readiness. " + error.Message); }
        catch (UnauthorizedAccessException error) { Debug.LogWarning("Could not signal Linux launch readiness. " + error.Message); }
    }
}
#endif
