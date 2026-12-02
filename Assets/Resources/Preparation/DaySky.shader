Shader "Preparation/Day Sky"
{
    Properties
    {
        _ZenithColor ("Blue overhead", Color) = (0.16, 0.43, 0.79, 1)
        _HorizonColor ("Horizon haze", Color) = (0.70, 0.83, 0.95, 1)
        _CloudColor ("Clouds", Color) = (0.98, 0.98, 0.97, 1)
        _SunColor ("Sun", Color) = (1, 0.96, 0.78, 1)
        _SunDirection ("Sun world direction", Vector) = (0.664463, 0.342020, 0.664463, 0)
        _SunRadius ("Sun angular radius", Range(0.1, 5)) = 0.9
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _ZenithColor, _HorizonColor, _CloudColor, _SunColor;
            float4 _SunDirection;
            float _SunRadius;
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; float3 direction : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float3 p)
            {
                float3 cell = floor(p);
                float3 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                float nearPlane = lerp(
                    lerp(Hash(cell), Hash(cell + float3(1, 0, 0)), t.x),
                    lerp(Hash(cell + float3(0, 1, 0)), Hash(cell + float3(1, 1, 0)), t.x), t.y);
                float farPlane = lerp(
                    lerp(Hash(cell + float3(0, 0, 1)), Hash(cell + float3(1, 0, 1)), t.x),
                    lerp(Hash(cell + float3(0, 1, 1)), Hash(cell + float3(1, 1, 1)), t.x), t.y);
                return lerp(nearPlane, farPlane, t.z);
            }

            float CloudNoise(float3 direction)
            {
                // Sampling a sphere in 3-D keeps neighbouring face cameras seamless.
                float3 p = direction * float3(4.6, 3.4, 4.6) + float3(14.7, 3.1, -8.3);
                float result = 0.0;
                float amplitude = 0.533333;
                [unroll] for (int octave = 0; octave < 4; octave++)
                {
                    result += amplitude * Noise(p);
                    p = p * 2.03 + float3(5.2, 1.3, 3.7);
                    amplitude *= 0.5;
                }
                return result;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 direction = normalize(i.direction);
                float elevation = saturate(direction.y);
                float3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, pow(elevation, 0.55));

                // Fixed clouds and sun act as world landmarks while tracking is checked.
                float cloudDetail = CloudNoise(direction);
                float cloud = smoothstep(0.51, 0.68, cloudDetail) * smoothstep(0.035, 0.18, elevation);
                float3 cloudColor = _CloudColor.rgb * lerp(0.88, 1.0, smoothstep(0.48, 0.73, cloudDetail));
                sky = lerp(sky, cloudColor, cloud * 0.91);

                float alignment = dot(direction, normalize(_SunDirection.xyz));
                float glow = exp2(-max(0.0, 1.0 - alignment) * 95.0);
                sky = lerp(sky, _SunColor.rgb, glow * 0.20);
                float edge = cos(radians(_SunRadius));
                float softEdge = max(fwidth(alignment), 0.000005);
                float disc = smoothstep(edge - softEdge, edge + softEdge, alignment);
                sky = lerp(sky, _SunColor.rgb, disc);
                return float4(saturate(sky), 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
