using System;
using UnityEngine;

/// <summary>
/// Full 360x180 degree closed-sphere optomotor stimulus surface driven by the
/// alias-free GPU <c>Optomotor/Grating</c> shader (with CPU texture fallback for headless contexts).
/// Supports Sine, Square (vertical bars), Sawtooth, Checkerboard, and RandomDots waveforms
/// with true linear Michelson contrast by default and optional legacy sigmoid compatibility.
/// </summary>
public class SinusoidalGrating : MonoBehaviour
{
    [Header("Fallback Texture Settings")]
    [SerializeField]
    [Tooltip("Width of the fallback CPU texture in pixels")]
    private int textureWidth = 512;

    [SerializeField]
    [Tooltip("Height of the fallback CPU texture in pixels")]
    private int textureHeight = 64;

    [Header("Grating Settings")]
    [SerializeField]
    [Range(0f, 180f)]
    [Tooltip("Spatial frequency of the grating in cycles per 360-degree revolution")]
    private float frequency = 4f;

    [SerializeField]
    [Range(0f, 1f)]
    [Tooltip("Michelson contrast of the grating (0 = uniform mean color, 1 = full contrast)")]
    private float contrast = 0.5f;

    [SerializeField]
    [Range(0f, 1f)]
    [Tooltip("Duty cycle in [0, 1] for Square / Checkerboard / RandomDots waveforms")]
    private float dutyCycle = 0.5f;

    [SerializeField]
    [Tooltip("Waveform type: Sine, Square, Sawtooth, Checkerboard, or RandomDots")]
    private string waveform = "Sine";

    [SerializeField]
    [Tooltip("Contrast transfer curve: linear (true Michelson) or legacy (historical sigmoid)")]
    private string contrastCurve = "linear";

    [Header("Color Settings")]
    [SerializeField]
    [Tooltip("First color of the grating (typically dark color)")]
    private Color color1 = Color.black;

    [SerializeField]
    [Tooltip("Second color of the grating (typically light color)")]
    private Color color2 = Color.white;

    [Header("Spherical Enclosure Settings")]
    [SerializeField]
    [Tooltip("Radius of the closed spherical optomotor enclosure in scene units")]
    private float cylinderRadius = 5f;

#pragma warning disable 0414
    [SerializeField]
    [Tooltip("Legacy height field retained for prefab serialization compatibility")]
    private float cylinderHeight = 10f;
#pragma warning restore 0414

    [SerializeField]
    [Tooltip("Longitude segments around the 360-degree azimuth")]
    private int cylinderSegments = 64;

    [SerializeField]
    [Tooltip("Latitude rings from south pole (-90 deg) to north pole (+90 deg)")]
    private int cylinderStacks = 32;

    private Texture2D fallbackTexture;
    private Mesh mesh;
    private Material material;
    private bool usesGpuShader;
    private bool needsUpdate;
    public static int ActiveResourceSets { get; private set; }
    private bool countedResources;

    /// <summary>Active spatial frequency in cycles per 360-degree revolution.</summary>
    public float Frequency => frequency;

    /// <summary>Active Michelson contrast in [0, 1].</summary>
    public float Contrast => contrast;

    /// <summary>Active duty cycle in [0, 1].</summary>
    public float DutyCycle => dutyCycle;

    /// <summary>Active first (dark) grating color.</summary>
    public Color Color1 => color1;

    /// <summary>Active second (light) grating color.</summary>
    public Color Color2 => color2;

    /// <summary>Active waveform name ("Sine", "Square", "Sawtooth", "Checkerboard", or "RandomDots").</summary>
    public string Waveform => waveform;

    /// <summary>Active contrast transfer mode ("linear" or "legacy").</summary>
    public string ContrastCurve => contrastCurve;

    private void Awake()
    {
        EnsureResources();
    }

    private void EnsureResources()
    {
        if (material != null && mesh != null) return;

        Shader gpuShader = Resources.Load<Shader>("Optomotor/OptomotorGrating");
        if (gpuShader == null) gpuShader = Shader.Find("Optomotor/Grating");

        if (gpuShader != null && gpuShader.isSupported)
        {
            usesGpuShader = true;
            material = new Material(gpuShader) { name = "Optomotor GPU Grating" };
        }
        else
        {
            usesGpuShader = false;
            fallbackTexture = new Texture2D(Mathf.Max(64, textureWidth), Mathf.Max(2, textureHeight), TextureFormat.RGBA32, false)
            {
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            Shader unlit = Shader.Find("Unlit/Texture");
            material = new Material(unlit) { mainTexture = fallbackTexture, name = "Optomotor Fallback Grating" };
        }

        float radius = cylinderRadius > 0.1f ? Mathf.Max(cylinderRadius, 5f) : 5f;
        mesh = CreateInwardSphereMesh(radius, Mathf.Max(32, cylinderSegments), Mathf.Max(16, cylinderStacks));

        MeshFilter meshFilter = GetComponent<MeshFilter>();
        if (meshFilter == null) meshFilter = gameObject.AddComponent<MeshFilter>();
        meshFilter.sharedMesh = mesh;

        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer == null) meshRenderer = gameObject.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        if (!countedResources)
        {
            ActiveResourceSets++;
            countedResources = true;
        }
    }

    private void Start()
    {
        CommitConfiguredTexture();
    }

    private void OnDestroy()
    {
        var filter = GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh == mesh) filter.sharedMesh = null;
        var renderer = GetComponent<Renderer>();
        if (renderer != null && renderer.sharedMaterial == material) renderer.sharedMaterial = null;
        if (material != null) Destroy(material);
        if (fallbackTexture != null) Destroy(fallbackTexture);
        if (mesh != null) Destroy(mesh);
        material = null;
        fallbackTexture = null;
        mesh = null;
        if (countedResources)
        {
            ActiveResourceSets--;
            countedResources = false;
        }
    }

    /// <summary>Backwards-compatible 5-parameter grating update (uses linear Sine defaults).</summary>
    public void SetGratingParameters(float newFrequency, float newContrast, float newDutyCycle, Color newColor1, Color newColor2)
    {
        SetGratingParameters(newFrequency, newContrast, newDutyCycle, newColor1, newColor2, "Sine", "linear");
    }

    /// <summary>Update all spatial, chromatic, waveform, and contrast-curve grating parameters immediately.</summary>
    public void SetGratingParameters(
        float newFrequency,
        float newContrast,
        float newDutyCycle,
        Color newColor1,
        Color newColor2,
        string newWaveform,
        string newContrastCurve = "linear")
    {
        frequency = Mathf.Max(0f, newFrequency);
        contrast = Mathf.Clamp01(newContrast);
        dutyCycle = Mathf.Clamp01(newDutyCycle);
        color1 = newColor1;
        color2 = newColor2;
        waveform = NormalizeWaveform(newWaveform);
        contrastCurve = NormalizeContrastCurve(newContrastCurve);
        needsUpdate = true;
        CommitConfiguredTexture();
    }

    /// <summary>Normalize waveform string to one of the five canonical names.</summary>
    public static string NormalizeWaveform(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "Sine";
        if (string.Equals(value, "Square", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "Bars", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "VerticalBars", StringComparison.OrdinalIgnoreCase))
            return "Square";
        if (string.Equals(value, "Sawtooth", StringComparison.OrdinalIgnoreCase)) return "Sawtooth";
        if (string.Equals(value, "Checkerboard", StringComparison.OrdinalIgnoreCase)) return "Checkerboard";
        if (string.Equals(value, "RandomDots", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(value, "Dots", StringComparison.OrdinalIgnoreCase))
            return "RandomDots";
        return "Sine";
    }

    /// <summary>Normalize contrast curve string ("linear" default or "legacy").</summary>
    public static string NormalizeContrastCurve(string value)
    {
        return string.Equals(value, "legacy", StringComparison.OrdinalIgnoreCase) ? "legacy" : "linear";
    }

    /// <summary>Map canonical waveform name to shader integer index.</summary>
    public static int WaveformIndex(string normalizedWaveform)
    {
        switch (NormalizeWaveform(normalizedWaveform))
        {
            case "Square": return 1;
            case "Sawtooth": return 2;
            case "Checkerboard": return 3;
            case "RandomDots": return 4;
            default: return 0;
        }
    }

    /// <summary>Evaluate normalized grating luminance factor in [0, 1] at normalized coordinates (u, v).</summary>
    public static float EvaluateGratingSample(float u, float v, float freq, float contrastAmount, float duty, string waveformName, string curveName = "linear")
    {
        freq = Mathf.Max(0f, freq);
        contrastAmount = Mathf.Clamp01(contrastAmount);
        duty = Mathf.Clamp01(duty);
        int wf = WaveformIndex(waveformName);
        if (freq <= 0f && wf != 4) return 0.5f;

        if (wf == 0)
        {
            float s = Mathf.Sin(u * freq * 2f * Mathf.PI);
            if (string.Equals(curveName, "legacy", StringComparison.OrdinalIgnoreCase))
            {
                if (contrastAmount >= 0.99f)
                    return Mathf.Repeat(u * freq, 1f) < duty ? 1f : 0f;
                if (contrastAmount <= 0.01f)
                    return 0.5f;
                float x = s;
                float factor = (1f / (1f - contrastAmount)) - 1f;
                return (x / Mathf.Sqrt(1f + factor * x * x)) * 0.5f + 0.5f;
            }
            return 0.5f + 0.5f * contrastAmount * s;
        }
        if (wf == 1)
        {
            float bar = duty <= 0f ? 0f : (duty >= 1f ? 1f : (Mathf.Repeat(u * freq, 1f) < duty ? 1f : 0f));
            return 0.5f + contrastAmount * (bar - 0.5f);
        }
        if (wf == 2)
        {
            float ramp = Mathf.Repeat(u * freq, 1f);
            return 0.5f + contrastAmount * (ramp - 0.5f);
        }
        if (wf == 3)
        {
            float elevCycles = Mathf.Max(1f, Mathf.Round(freq * 0.5f));
            float pu = Mathf.Repeat(u * freq, 1f) < duty ? 1f : 0f;
            float pv = Mathf.Repeat(v * elevCycles, 1f) < 0.5f ? 1f : 0f;
            return 0.5f + contrastAmount * (Mathf.Abs(pu - pv) - 0.5f);
        }
        // RandomDots deterministic CPU evaluation
        float rings = Mathf.Max(4f, Mathf.Round(Mathf.Max(1f, freq) * 2f));
        float ringIndex = Mathf.Floor(v * rings);
        float ringV = Mathf.Repeat(v * rings, 1f);
        float ringLat = ((ringIndex + 0.5f) / rings - 0.5f) * Mathf.PI;
        float cols = Mathf.Max(1f, Mathf.Round(rings * 2f * Mathf.Max(0.08f, Mathf.Cos(ringLat))));
        float colIndex = Mathf.Floor(u * cols);
        float cellU = Mathf.Repeat(u * cols, 1f);
        float hx = Mathf.Repeat(Mathf.Sin(colIndex * 12.9898f + ringIndex * 78.233f) * 43758.5453f, 1f);
        float hy = Mathf.Repeat(Mathf.Sin(colIndex * 39.3468f + ringIndex * 11.135f) * 24634.6345f, 1f);
        float dist = Vector2.Distance(new Vector2(cellU, ringV), new Vector2(0.25f + 0.5f * hx, 0.25f + 0.5f * hy));
        float dotRadius = Mathf.Lerp(0.06f, 0.44f, duty);
        float dot = dist <= dotRadius ? 1f : 0f;
        return 0.5f + contrastAmount * (dot - 0.5f);
    }

    /// <summary>Realize shader properties or fallback CPU texture synchronously within the current frame.</summary>
    public void CommitConfiguredTexture()
    {
        EnsureResources();
        if (usesGpuShader)
        {
            material.SetColor("_Color1", color1);
            material.SetColor("_Color2", color2);
            material.SetFloat("_Frequency", frequency);
            material.SetFloat("_Contrast", contrast);
            material.SetFloat("_DutyCycle", dutyCycle);
            material.SetFloat("_Waveform", WaveformIndex(waveform));
            material.SetFloat("_ContrastCurve", string.Equals(contrastCurve, "legacy", StringComparison.OrdinalIgnoreCase) ? 1f : 0f);
        }
        else if (fallbackTexture != null)
        {
            UpdateFallbackTexture();
        }
        needsUpdate = false;
    }

    private void Update()
    {
        if (needsUpdate)
            CommitConfiguredTexture();
    }

    private void UpdateFallbackTexture()
    {
        int w = fallbackTexture.width;
        int h = fallbackTexture.height;
        var pixels = new Color[w * h];
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h;
            for (int x = 0; x < w; x++)
            {
                float u = (float)x / w;
                float t = EvaluateGratingSample(u, v, frequency, contrast, dutyCycle, waveform, contrastCurve);
                pixels[y * w + x] = Color.Lerp(color1, color2, t);
            }
        }
        fallbackTexture.SetPixels(pixels);
        fallbackTexture.Apply(false, false);
    }

    /// <summary>
    /// Build a closed 360x180 degree UV sphere with inward-facing winding so all 6 cubemap faces
    /// see seamless optic flow with no polar openings while external overhead cameras see inside.
    /// </summary>
    public static Mesh CreateInwardSphereMesh(float radius, int lonSegments, int latRings)
    {
        var sphere = new Mesh { name = "Optomotor Spherical Enclosure" };
        int vertCount = (lonSegments + 1) * (latRings + 1);
        var vertices = new Vector3[vertCount];
        var normals = new Vector3[vertCount];
        var uvs = new Vector2[vertCount];
        var triangles = new int[lonSegments * latRings * 6];

        for (int lon = 0; lon <= lonSegments; lon++)
        {
            float u = (float)lon / lonSegments;
            float azimuth = u * 2f * Mathf.PI;
            float cosAz = Mathf.Cos(azimuth);
            float sinAz = Mathf.Sin(azimuth);

            for (int lat = 0; lat <= latRings; lat++)
            {
                float v = (float)lat / latRings;
                float elevation = (v - 0.5f) * Mathf.PI;
                float cosEl = Mathf.Cos(elevation);
                float sinEl = Mathf.Sin(elevation);

                Vector3 outward = new Vector3(cosEl * cosAz, sinEl, cosEl * sinAz);
                int idx = lon * (latRings + 1) + lat;
                vertices[idx] = outward * radius;
                normals[idx] = -outward;
                uvs[idx] = new Vector2(u, v);

                if (lon < lonSegments && lat < latRings)
                {
                    int nextLon = idx + latRings + 1;
                    int t = (lon * latRings + lat) * 6;
                    // Clockwise from inside (origin looking outward) = front-facing inward in Unity's left-handed frame.
                    triangles[t] = idx;
                    triangles[t + 1] = nextLon;
                    triangles[t + 2] = nextLon + 1;
                    triangles[t + 3] = idx;
                    triangles[t + 4] = nextLon + 1;
                    triangles[t + 5] = idx + 1;
                }
            }
        }

        sphere.vertices = vertices;
        sphere.normals = normals;
        sphere.uv = uvs;
        sphere.triangles = triangles;
        sphere.RecalculateBounds();
        return sphere;
    }

    /// <summary>Force a parameter refresh on the next frame.</summary>
    public void ForceTextureUpdate()
    {
        needsUpdate = true;
    }

    /// <summary>Deterministic realized grating state signature covering GPU shader properties or fallback CPU pixels.</summary>
    public string CaptureRealizedSignature()
    {
        EnsureResources();
        var sb = new System.Text.StringBuilder(256);
        sb.Append(usesGpuShader ? "gpu:" : "cpu:");
        sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture,
            "f={0:R};c={1:R};d={2:R};w={3};curve={4};c1={5:R},{6:R},{7:R},{8:R};c2={9:R},{10:R},{11:R},{12:R};samples=",
            frequency, contrast, dutyCycle, waveform, contrastCurve,
            color1.r, color1.g, color1.b, color1.a,
            color2.r, color2.g, color2.b, color2.a);
        for (int i = 0; i < 16; i++)
        {
            float u = (i + 0.5f) / 16f;
            float v = ((i % 4) + 0.5f) / 4f;
            float s = EvaluateGratingSample(u, v, frequency, contrast, dutyCycle, waveform, contrastCurve);
            sb.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0:F5},", s);
        }
        return sb.ToString();
    }
}
