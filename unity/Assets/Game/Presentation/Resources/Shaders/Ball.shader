// الكرة: نمط الكرة الكلاسيكي (12 خماسي أسود على رؤوس عشريني الوجوه)، مرسوم من اتجاه السطح بدون صور.
Shader "Game/Ball"
{
    Properties
    {
        _Color ("Panel", Color) = (0.97, 0.97, 0.97, 1)
        _Spot ("Spot", Color) = (0.08, 0.08, 0.1, 1)
        _Glow ("Special glow", Color) = (0, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        // Screen-space keyline stays legible over hot seams and pale pitch markings.
        Pass
        {
            Cull Front
            ZWrite Off
            CGPROGRAM
            #pragma vertex outlineVert
            #pragma fragment outlineFrag
            #include "UnityCG.cginc"
            float4 outlineVert(appdata_base v) : SV_POSITION
            {
                float4 clipPos = UnityObjectToClipPos(v.vertex);
                float2 normal = mul((float3x3)UNITY_MATRIX_IT_MV, v.normal).xy;
                float width = clamp(_ScreenParams.y * 0.0018, 1.1, 3.2);
                clipPos.xy += normal * rsqrt(max(dot(normal, normal), 1e-6)) * width * 2 * clipPos.w / _ScreenParams.xy;
                return clipPos;
            }
            fixed4 outlineFrag() : SV_Target { return fixed4(0.025, 0.035, 0.085, 1.0); }
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "ArenaLighting.cginc"
            fixed4 _Color, _Spot, _Glow;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 on : TEXCOORD0; float3 wn : TEXCOORD1; float3 v : TEXCOORD2; };
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.on = normalize(v.normal);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.v = normalize(WorldSpaceViewDir(v.vertex));
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                const float t = 1.618034;
                float3 ico[6] = { float3(-1, t, 0), float3(1, t, 0), float3(0, -1, t), float3(0, 1, t), float3(t, 0, -1), float3(t, 0, 1) };
                float3 n = normalize(i.on);
                // Sort the nearest icosahedron directions. The first pair bounds each
                // pentagon. Ties for third place trace the adjoining hexagon seams.
                float4 nearest = 0;
                [unroll] for (int k = 0; k < 6; k++)
                {
                    float score = abs(dot(n, ico[k])) * 0.5257311;
                    nearest = max(nearest, min(float4(score, score, score, score), float4(1.0, nearest.xyz)));
                }
                float panel = nearest.y - 0.705 * nearest.x;
                float aa = max(fwidth(panel) * 0.55, 0.001);
                float spot = 1 - smoothstep(-aa, aa, panel);
                float seam = nearest.z - nearest.w;
                float sw = max(fwidth(seam), 0.001);
                float stitch = (1 - smoothstep(0, 0.013 + sw, seam)) * saturate(0.028 / sw);
                float3 leather = _Color.rgb * (1 - 0.24 * stitch);
                float piping = (1 - smoothstep(0, 0.018 + aa, abs(panel + 0.043))) * saturate(0.025 / aa);
                float3 c = lerp(leather, _Spot.rgb + float3(0.04, 0.45, 0.63) * piping, spot);
                float3 L = ArenaLightDir();
                float3 wn = normalize(i.wn);
                float lit = 0.74 + 0.30 * smoothstep(-0.3, 0.6, dot(wn, L));
                float spec = pow(saturate(dot(reflect(-L, wn), normalize(i.v))), 24) * 0.35;
                float rim = 1 - saturate(dot(wn, normalize(i.v)));
                c = c * lit + spec + float3(0.62, 0.85, 1.0) * smoothstep(0.48, 0.91, rim);
                c += _Glow.rgb * (0.3 + 0.65 * rim) * (1 - 0.45 * spot);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
