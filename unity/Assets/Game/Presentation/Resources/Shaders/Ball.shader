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
        Pass
        {
            CGPROGRAM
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
                float best = 0;
                for (int k = 0; k < 6; k++) best = max(best, abs(dot(n, normalize(ico[k]))));
                // الخماسي: حواف مضلعة تقريبية، حادة بالمشتقات
                float aa = fwidth(best) * 1.5;
                float spot = smoothstep(0.915 - aa, 0.915 + aa, best);
                float seam = 1 - smoothstep(0.0, aa * 2 + 0.004, abs(best - 0.80)) * 0.35;
                float3 c = lerp(_Color.rgb, _Spot.rgb, spot) * seam;
                float3 L = ArenaLightDir();
                float3 wn = normalize(i.wn);
                float lit = 0.55 + 0.45 * smoothstep(-0.1, 0.4, dot(wn, L)) * _ArenaLightColor.r + ArenaUnderGlow(wn).r * 0.4;
                float spec = pow(saturate(dot(reflect(-L, wn), normalize(i.v))), 24) * 0.35;
                c = c * lit + spec + _Glow.rgb * (0.6 + 0.4 * pow(1 - saturate(dot(wn, normalize(i.v))), 2));
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
