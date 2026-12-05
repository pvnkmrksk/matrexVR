Shader "NightSky/Panorama"
{
    Properties
    {
        _MainTex ("Panorama", 2D) = "black" {}
        _Rotation ("Rotation", Range(0, 360)) = 0
        _VerticalFovRadians ("Vertical Span Radians", Float) = 3.14159265
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        // Same panorama convention as Unity Skybox/Panoramic: +X at u=.5, +Z at u=.25.
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Rotation;
            float _VerticalFovRadians;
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
            float4 frag(v2f i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float angle = radians(_Rotation);
                float sine, cosine;
                sincos(angle, sine, cosine);
                d.xz = mul(float2x2(cosine, sine, -sine, cosine), d.xz);
                float span = _VerticalFovRadians > 0.05 ? min(UNITY_PI, _VerticalFovRadians) : UNITY_PI;
                float lat = asin(clamp(d.y, -1.0, 1.0));
                float v = clamp(0.5 + lat / span, 0.0, 1.0);
                float2 uv = float2(0.5 - atan2(d.z, d.x) / (2.0 * UNITY_PI), v);
                return float4(tex2D(_MainTex, uv).rgb, 1.0);
            }
            ENDCG
        }
    }
    Fallback Off
}
