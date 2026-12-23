// حمم تتحرك: ضجيج مشوّه (domain warp) يمشي مع الوقت، قشرة غامقة متشققة فوق نهر لامع.
// الإضاءة فوق 1 (HDR) عشان التوهج (Bloom) يلقطها. للأنهار والبرك وشلالات الحمم.
// _Flow: اتجاه الجريان (xy) وسرعته (z). _Crust: كمية القشرة الغامقة (0 = حمم صافية).
Shader "Game/Lava"
{
    Properties
    {
        _Hot ("Hot", Color) = (1.0, 0.85, 0.35, 1)
        _Mid ("Mid", Color) = (1.0, 0.32, 0.04, 1)
        _Cool ("Crust", Color) = (0.09, 0.03, 0.03, 1)
        _Intensity ("Emission intensity", Range(0, 6)) = 2.6
        _Flow ("Flow dir xy, speed z, scale w", Vector) = (1, 0, 0.35, 0.22)
        _Crust ("Crust amount", Range(0, 1)) = 0.45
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
            fixed4 _Hot, _Mid, _Cool;
            half _Intensity, _Crust;
            float4 _Flow;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float fog : TEXCOORD1; float4 color : COLOR; };

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += noise(p) * a; p = p * 2.02 + 7.1; a *= 0.5; } return s; }

            v2f vert (appdata v)
            {
                v2f o;
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                // تموج خفيف على السطح
                v.vertex.y += (noise(o.w.xz * 0.6 + _Time.y * 0.4) - 0.5) * 0.06;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.fog = ArenaFogAmount(o.w);
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _Time.y * _Flow.z;
                float2 p = i.w.xz * _Flow.w;
                // اتجاه الجريان: من الرؤوس لو موجود (شلالات)، وإلا من _Flow
                float2 dir = normalize(_Flow.xy + 1e-4);
                float2 q = float2(fbm(p + dir * t), fbm(p + float2(5.2, 1.3) - dir * t * 0.7));
                float n = fbm(p * 1.7 + q * 2.4 + dir * t * 1.6);
                // شقوق القشرة: حواف الخلايا تلمع والوسط يبرد
                float cells = abs(noise(p * 3.1 + q) - 0.5) * 2;
                float crust = smoothstep(0.35, 0.75, n) * smoothstep(0.15, 0.55, cells) * _Crust * 1.8;
                float heat = saturate(n * 1.25 - 0.1);
                float3 c = lerp(_Mid.rgb, _Hot.rgb, smoothstep(0.55, 0.95, heat));
                c *= 0.6 + 0.6 * sin(_Time.y * 1.7 + n * 9) * 0.25 + 0.4;
                c = lerp(c * _Intensity, _Cool.rgb, saturate(crust));
                c = lerp(c, _ArenaFog.rgb, i.fog * 0.6);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
