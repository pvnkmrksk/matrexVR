using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Pure GPU star-map projection shared by stimulus recording and idle setup thumbnails.
/// Applies optional celestial Euler overrides (<see cref="NightSkyConfig.skyEulerOffset"/>) and
/// arbitrary elevation horizon masks (<see cref="NightSkyConfig.horizonMaskDegrees"/>) directly into
/// the baked equirectangular image so archived replay reproduces them pixel-for-pixel.
/// </summary>
public sealed class NightSkyImageRenderer : IDisposable
{
    private Material material;
    public Matrix4x4 WorldToEquatorial { get; private set; }

    public Texture2D Render(NightSkyConfig config, DateTimeOffset sample, int width = 0)
    {
        config.Validate();
        var source = Resources.Load<Texture2D>("NightSky/starmap_2020_4k");
        if (source == null) throw new FileNotFoundException("Bundled NASA night-sky map is missing.");
        int size = width == 0 ? config.imageWidth : width;
        if (size < 2 || size % 2 != 0 || size > SystemInfo.maxTextureSize)
            throw new ArgumentException("Night sky image width is outside this device's texture limit.");

        Matrix4x4 worldToEq = NightSkyOrientation.WorldToEquatorial(config, sample);
        if (config.skyEulerOffset != null &&
            (config.skyEulerOffset.x != 0f || config.skyEulerOffset.y != 0f || config.skyEulerOffset.z != 0f))
        {
            worldToEq *= Matrix4x4.Rotate(Quaternion.Euler(config.skyEulerOffset.ToVector3()));
        }
        WorldToEquatorial = worldToEq;

        if (material == null)
        {
            var shader = Resources.Load<Shader>("NightSky/Bake");
            if (shader == null || !shader.isSupported)
                throw new InvalidOperationException("NightSky/Bake shader is unavailable on this device.");
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        bool applyZeroHorizonInShader = config.maskBelowHorizon && Mathf.Approximately(config.horizonMaskDegrees, 0f);
        material.SetMatrix("_WorldToEquatorial", WorldToEquatorial);
        material.SetFloat("_Exposure", config.exposure);
        material.SetFloat("_FaintDetailCutoff", config.faintDetailCutoff);
        material.SetFloat("_MaskBelowHorizon", applyZeroHorizonInShader ? 1f : 0f);

        int height = size / 2;
        var target = RenderTexture.GetTemporary(size, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var previous = RenderTexture.active;
        bool srgb = GL.sRGBWrite;
        Texture2D image = null;
        try
        {
            GL.sRGBWrite = false;
            Graphics.Blit(source, target, material, 0);
            RenderTexture.active = target;
            image = new Texture2D(size, height, TextureFormat.RGBA32, false, false);
            image.ReadPixels(new Rect(0, 0, size, height), 0, 0);

            bool applyCustomElevationMask = (config.maskBelowHorizon && !Mathf.Approximately(config.horizonMaskDegrees, 0f)) ||
                                            (!config.maskBelowHorizon && config.horizonMaskDegrees != 0f);
            if (applyCustomElevationMask)
            {
                // Row y corresponds to elevation ((y + 0.5)/height - 0.5) * 180 deg.
                int cutoffRow = Mathf.Clamp(Mathf.RoundToInt(((config.horizonMaskDegrees / 180f) + 0.5f) * height), 0, height);
                if (cutoffRow > 0)
                {
                    Color32[] pixels = image.GetPixels32();
                    Color32 black = new Color32(0, 0, 0, 255);
                    int maskCount = cutoffRow * size;
                    for (int idx = 0; idx < maskCount; idx++)
                        pixels[idx] = black;
                    image.SetPixels32(pixels);
                }
            }

            image.Apply(false, false);
            image.wrapModeU = TextureWrapMode.Repeat;
            image.wrapModeV = TextureWrapMode.Clamp;
            image.filterMode = FilterMode.Bilinear;
            var result = image;
            image = null;
            return result;
        }
        finally
        {
            RenderTexture.active = previous;
            GL.sRGBWrite = srgb;
            RenderTexture.ReleaseTemporary(target);
            if (image != null) Release(image);
        }
    }

    private static void Release(UnityEngine.Object target)
    {
        if (target == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(target);
        else UnityEngine.Object.DestroyImmediate(target);
    }

    public void Dispose()
    {
        Release(material);
        material = null;
    }
}
