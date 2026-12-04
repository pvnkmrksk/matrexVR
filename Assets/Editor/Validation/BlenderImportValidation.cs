#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Real Blender conversion and production UnityGLTF import; disposable projects only.</summary>
public static class BlenderImportValidation
{
    public static async void Run()
    {
        string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        if (!File.Exists(Path.Combine(project, "KANNADI_VALIDATION_COPY"))) throw new Exception("Disposable project only.");
        string[] args = Environment.GetCommandLineArgs();
        string Arg(string key) { int i = Array.IndexOf(args, key); return i >= 0 && i + 1 < args.Length ? args[i + 1] : ""; }
        string result = Path.Combine(project, "blender-import-validation.json");
        try
        {
            string source = Arg("-blendSource"), executable = Arg("-blenderExecutable"), texture = Arg("-blendTexture");
            string before = RunConfigArchive.Hash(File.ReadAllBytes(source));
            string converted = await BlenderModelImporter.ConvertAsync(executable, source, texture, Application.streamingAssetsPath,
                Resources.Load<TextAsset>("ModelImport/BlenderExport").text, CancellationToken.None);
            byte[] bytes = File.ReadAllBytes(converted);
            await ExternalModelLibrary.PreloadAsync(converted, bytes);
            var prefab = ExternalModelLibrary.GetPrefab(converted);
            var instance = ExternalModelLibrary.InstantiatePrefab(prefab);
            try
            {
                var renderers = instance.GetComponentsInChildren<Renderer>(true);
                if (!renderers.Any()) throw new Exception("Converted model has no renderer.");
                if (!instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any()) throw new Exception("Locusta lost its skin.");
                if (!instance.GetComponentsInChildren<Animation>(true).Any(a => a.GetClipCount() > 0)) throw new Exception("Locusta lost its animation.");
                bool textured = renderers.SelectMany(r => r.sharedMaterials).Any(m => m != null &&
                    ((m.HasProperty("_BaseColorTexture") && m.GetTexture("_BaseColorTexture") != null) ||
                     (m.HasProperty("_MainTex") && m.GetTexture("_MainTex") != null) ||
                     (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null) ||
                     (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null)));
                if (!textured) throw new Exception("Imported locust has no base-color texture.");
                if (before != RunConfigArchive.Hash(File.ReadAllBytes(source))) throw new Exception("Source was changed.");
                File.WriteAllText(result, new JObject { ["passed"] = true, ["model"] = converted,
                    ["renderers"] = renderers.Length, ["textured"] = textured, ["sourceUnchanged"] = true,
                    ["skinAndAnimation"] = true }.ToString());
            }
            finally { UnityEngine.Object.DestroyImmediate(instance); }
            EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            File.WriteAllText(result, new JObject { ["passed"] = false, ["error"] = error.ToString() }.ToString());
            Debug.LogException(error); EditorApplication.Exit(1);
        }
    }
}
#endif
