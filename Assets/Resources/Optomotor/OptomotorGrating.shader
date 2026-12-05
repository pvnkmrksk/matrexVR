Shader "Optomotor/Grating"
{
    Properties
    {
        _Color1 ("Dark / First Color", Color) = (0, 0, 0, 1)
        _Color2 ("Light / Second Color", Color) = (1, 1, 1, 1)
        _Frequency ("Spatial Frequency (cycles / rev)", Float) = 4.0
        _Contrast ("Michelson Contrast", Range(0, 1)) = 0.5
        _DutyCycle ("Duty Cycle", Range(0, 1)) = 0.5
        _Waveform ("Waveform (0=Sine,1=Square,2=Sawtooth,3=Checkerboard,4=RandomDots)", Float) = 0
        _ContrastCurve ("Contrast Curve (0=Linear,1=Legacy)", Float) = 0
        _DotSeed ("Dot Pattern Seed", Float) = 1.0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull [_Cull]
        ZWrite On
        ZTest LEqual

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Color1;
            float4 _Color2;
            float _Frequency;
            float _Contrast;
            float _DutyCycle;
            float _Waveform;
            float _ContrastCurve;
            float _DotSeed;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 localDir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.localDir = v.vertex.xyz;
                return o;
            }

            float2 hash22(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973) + _DotSeed * 0.137);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.xx + p3.yz) * p3.zy);
            }

            float ApplyLegacySigmoid(float normalSine, float c)
            {
                if (c >= 0.99)
                    return normalSine >= 0.5 ? 1.0 : 0.0;
                if (c <= 0.01)
                    return 0.5;
                float x = (normalSine - 0.5) * 2.0;
                float factor = (1.0 / (1.0 - c)) - 1.0;
                float sigmoid = x / sqrt(1.0 + factor * x * x);
                return sigmoid * 0.5 + 0.5;
            }

            // Analytical anti-aliased periodic box wave on phase in [0, 1).
            float BoxWaveAA(float phaseScaled, float duty)
            {
                duty = saturate(duty);
                if (duty <= 0.0) return 0.0;
                if (duty >= 1.0) return 1.0;
                float p = frac(phaseScaled);
                float fw = max(fwidth(phaseScaled), 1e-4);
                // Distance to rising edge at 0/1 and falling edge at duty.
                float rise = smoothstep(-0.5 * fw, 0.5 * fw, p) * (1.0 - smoothstep(1.0 - 0.5 * fw, 1.0 + 0.5 * fw, p))
                           + smoothstep(1.0 - 0.5 * fw, 1.0 + 0.5 * fw, p);
                float fall = 1.0 - smoothstep(duty - 0.5 * fw, duty + 0.5 * fw, p);
                return saturate(min(rise, fall));
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.localDir);
                // Azimuth u in [0, 1) around local +Y axis; elevation lat in [-pi/2, +pi/2].
                float angle = atan2(d.z, d.x);
                float u = frac(angle / (2.0 * UNITY_PI) + 1.0);
                float lat = asin(clamp(d.y, -1.0, 1.0));
                float v = lat / UNITY_PI + 0.5;

                float freq = max(0.0, _Frequency);
                float contrast = saturate(_Contrast);
                float duty = saturate(_DutyCycle);
                int wf = (int)round(_Waveform);
                int legacyCurve = (int)round(_ContrastCurve);

                // Unwrapped continuous angular coordinate for derivative-clean fwidth across seam.
                float continuousCycles = (angle / (2.0 * UNITY_PI)) * freq;
                // Use min of wrapped and shifted derivatives to avoid atan2 branch-cut spike at +/-pi.
                float angleShifted = atan2(-d.z, -d.x);
                float fw = min(fwidth(continuousCycles), fwidth((angleShifted / (2.0 * UNITY_PI)) * freq));
                fw = max(fw, 1e-4);

                float t = 0.5;
                if (freq <= 0.0 && wf != 4)
                {
                    t = 0.5;
                }
                else if (wf == 0) // Sine
                {
                    float s = sin(u * freq * 2.0 * UNITY_PI);
                    if (legacyCurve == 1)
                    {
                        if (contrast >= 0.99)
                        {
                            float p = frac(u * freq);
                            t = p < duty ? 1.0 : 0.0;
                        }
                        else
                        {
                            t = ApplyLegacySigmoid(s * 0.5 + 0.5, contrast);
                        }
                    }
                    else
                    {
                        // Exact linear Michelson contrast around midpoint 0.5.
                        t = 0.5 + 0.5 * contrast * s;
                    }
                }
                else if (wf == 1) // Square / Vertical Bars
                {
                    float p = frac(u * freq);
                    float edgeFall = 1.0 - smoothstep(duty - 0.5 * fw, duty + 0.5 * fw, p);
                    float edgeWrap = smoothstep(0.0, fw, p) + (1.0 - smoothstep(1.0 - fw, 1.0, p)) - 1.0;
                    float bar = duty <= 0.0 ? 0.0 : (duty >= 1.0 ? 1.0 : saturate(edgeFall * saturate(edgeWrap + 1.0)));
                    t = 0.5 + contrast * (bar - 0.5);
                }
                else if (wf == 2) // Sawtooth
                {
                    float p = frac(u * freq);
                    // Smooth flyback over 1 pixel width to eliminate aliasing shimmer.
                    float ramp = lerp(p, 0.5, saturate(fw * 2.0));
                    if (p > 1.0 - fw)
                        ramp = lerp(p, 0.0, (p - (1.0 - fw)) / fw);
                    t = 0.5 + contrast * (ramp - 0.5);
                }
                else if (wf == 3) // Checkerboard (isotropic squares at equator)
                {
                    float elevCycles = max(1.0, round(freq * 0.5));
                    float pu = frac(u * freq) < duty ? 1.0 : 0.0;
                    float pv = frac(v * elevCycles) < 0.5 ? 1.0 : 0.0;
                    float cell = abs(pu - pv);
                    t = 0.5 + contrast * (cell - 0.5);
                }
                else // 4 = RandomDots (equal-solid-angle spherical dot bands)
                {
                    float rings = max(4.0, round(max(1.0, freq) * 2.0));
                    float ringIndex = floor(v * rings);
                    float ringV = frac(v * rings);
                    float ringLat = ((ringIndex + 0.5) / rings - 0.5) * UNITY_PI;
                    float cols = max(1.0, round(rings * 2.0 * max(0.08, cos(ringLat))));
                    float colIndex = floor(u * cols);
                    float cellU = frac(u * cols);
                    float2 jitter = hash22(float2(colIndex, ringIndex));
                    float2 center = 0.25 + 0.5 * jitter;
                    float dist = length(float2(cellU, ringV) - center);
                    // DutyCycle controls dot coverage radius in [0.05, 0.45].
                    float dotRadius = lerp(0.06, 0.44, duty);
                    float dotVal = 1.0 - smoothstep(dotRadius - 0.02, dotRadius + 0.02, dist);
                    t = 0.5 + contrast * (dotVal - 0.5);
                }

                float3 rgb = lerp(_Color1.rgb, _Color2.rgb, saturate(t));
                return float4(rgb, 1.0);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
