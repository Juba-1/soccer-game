// شيدر الشخصيات: تظليل كرتوني بدرجتين + إضاءة حافة + ضوء سماء/أرض، بنفس اتجاه ضوء الملعب.
// ما يعتمد على أضواء المشهد (الشكل نفسه على كل جهاز). في Resources عشان يدخل نسخة الويب دائماً.
// _MainTex اختيارية (أبيض افتراضياً): للشخصيات اللي لها خامة مرسومة.
// تبديل اللون (_KeyAmount > 0): لون الطقم في الخامة (نطاق Hue) يتحول للون الفريق مع الحفاظ على الإضاءة المرسومة.
// _Flash: وميض أبيض عند الضربة (0..1)، تحكمه طبقة العرض.
Shader "Game/CharacterToon"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _MainTex ("Texture", 2D) = "white" {}
        _Garment ("Wind / fire kit (+/-), shirt 1, keeper 2, socks 3", Float) = 0
        _Jersey ("Squad number", Float) = 0
        _Trim ("Jersey trim", Color) = (1,1,1,1)
        _Flash ("Flash", Range(0, 1)) = 0
        _RimColor ("Rim", Color) = (1, 0.97, 0.9, 1)
        _KeyTarget ("Recolor target", Color) = (1, 1, 1, 1)
        _KeyHue ("Recolor hue center (0..1), half width, min saturation, amount", Vector) = (0.12, 0.06, 0.5, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            // _LOW: الجوال. الطقم بلونه وخطوطه البسيطة، بدون الرقم والزخرفة (حساب أقل على كل بكسل لاعب)
            #pragma multi_compile_local _ _LOW
            #include "UnityCG.cginc"
            #include "ArenaLighting.cginc"

            fixed4 _Color, _Trim;
            float _Garment, _Jersey;
            fixed4 _RimColor;
            fixed4 _KeyTarget;
            float4 _KeyHue;
            half _Flash;
            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; float3 rest : TEXCOORD2; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float2 uv : TEXCOORD2; float3 rest : TEXCOORD3; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.v = normalize(WorldSpaceViewDir(v.vertex));
                o.rest = v.rest;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            float3 rgb2hsv(float3 c)
            {
                float4 K = float4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
                float4 p = lerp(float4(c.bg, K.wz), float4(c.gb, K.xy), step(c.b, c.g));
                float4 q = lerp(float4(p.xyw, c.r), float4(c.r, p.yzx), step(p.x, c.r));
                float d = q.x - min(q.w, q.y);
                return float3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-10)), d / (q.x + 1e-10), q.x);
            }

            // Single-digit, chamfered block numerals. Coordinates are in metres in the
            // imported T-pose. No bitmap atlas, instances or additional decal passes.
            float digitDistance(float2 p, float digit)
            {
                p.x -= p.y * 0.07;
                float2 a = abs(p);
                float d = 1.0;
                if (digit == 1) return max(abs(p.x) - 0.022, a.y - 0.119);
                if (digit != 4) d = min(d, max(a.x - 0.069, abs(p.y - 0.10) - 0.019));
                if (digit != 7) d = min(d, max(a.x - 0.069, a.y - 0.019));
                if (digit != 4 && digit != 7) d = min(d, max(a.x - 0.069, abs(p.y + 0.10) - 0.019));
                float2 y = abs(p.y - float2(0.05, -0.05)) - 0.056;
                float2 x = abs(p.x - float2(-0.056, 0.056)) - 0.019;
                if (digit != 2 && digit != 3 && digit != 7) d = min(d, max(x.x, y.x));
                if (digit != 5 && digit != 6) d = min(d, max(x.y, y.x));
                if (digit == 2 || digit == 6 || digit == 8) d = min(d, max(x.x, y.y));
                if (digit != 2) d = min(d, max(x.y, y.y));
                return max(d, a.x + a.y - 0.18);
            }

            float3 kitPrint(float3 baseColor, float3 p)
            {
                float ax = abs(p.x);
                float aa = max(0.001, 0.55 * max(fwidth(p.x), fwidth(p.y)));
                if (abs(_Garment) > 2.5)
                {
                    float band = min(abs(p.y - 0.446) - 0.023, abs(p.y - 0.393) - 0.008);
                    return lerp(baseColor, _Trim.rgb, 1 - smoothstep(-aa, aa, band));
                }
                bool keeper = abs(_Garment) > 1.5;
                float front = smoothstep(0.02, 0.07, p.z);
                float cuff = keeper ? 0.544 : 0.248;
                float3 ink = float3(0.055, 0.085, 0.18);
                float3 cloth = baseColor * lerp(0.70, 1.09, smoothstep(1.04, 1.46, p.y));
                #if defined(_LOW)
                float lowTrim = min(abs(ax - cuff) - 0.018, abs(p.y - 1.051) - 0.012);
                return lerp(cloth, _Trim.rgb, 1 - smoothstep(-aa, aa, lowTrim));
                #endif
                // Wind: swept twin wings. Fire: asymmetric sash and a dark shoulder.
                float motif = _Garment > 0 ? p.y - 1.308 - ax * 0.64 : p.y - 1.343 - p.x * 0.86;
                float field = min(abs(motif) - 0.031, abs(motif + 0.064) - 0.009);
                float shoulder = smoothstep(1.463 - aa, 1.463 + aa, p.y + 0.23 * ax);
                cloth = lerp(cloth, _Garment > 0 ? baseColor * 0.55 : ink, shoulder * 0.81);
                cloth = lerp(cloth, _Trim.rgb, front * (1 - smoothstep(-aa, aa, field)));
                float collar = abs(p.y - 1.487 - 0.48 * ax) - 0.014;
                float trim = min(min(collar, abs(ax - cuff) - 0.018), abs(p.y - 1.051) - 0.012);
                cloth = lerp(cloth, _Trim.rgb, 1 - smoothstep(-aa, aa, trim));
                if (_Jersey > 0)
                {
                    float d = digitDistance(p.xy - float2(0, 1.294), _Jersey);
                    float back = 1 - smoothstep(-0.015, 0.03, p.z);
                    cloth = lerp(cloth, ink, back * (1 - smoothstep(0.008-aa, 0.008+aa, d)));
                    cloth = lerp(cloth, keeper ? ink : float3(1.0, 0.99, 0.93), back * (1 - smoothstep(-aa, aa, d)));
                }
                return cloth;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 albedo = tex2D(_MainTex, i.uv).rgb;
                if (_KeyHue.w > 0)
                {
                    float3 hsv = rgb2hsv(albedo);
                    float dh = abs(frac(hsv.x - _KeyHue.x + 0.5) - 0.5);
                    float k = (1 - smoothstep(_KeyHue.y * 0.7, _KeyHue.y, dh)) * smoothstep(_KeyHue.z - 0.1, _KeyHue.z, hsv.y);
                    // نحافظ على الإضاءة المرسومة: لون الفريق × سطوع البكسل
                    float3 recolored = _KeyTarget.rgb * (0.16 + 0.94 * hsv.z);
                    albedo = lerp(albedo, recolored, k * _KeyHue.w);
                }
                albedo *= _Color.rgb;
                if (abs(_Garment) > 0.5) albedo = kitPrint(albedo, i.rest);
                float3 L = ArenaLightDir();
                float3 n = normalize(i.n);
                float ndl = dot(n, L);
                // درجتين مع حافة ناعمة بينهم (ستايل كرتوني نظيف)
                float lit = smoothstep(-0.13, 0.09, ndl) * 0.42 + smoothstep(0.52, 0.72, ndl) * 0.18;
                float3 ambient = 0.24 + ArenaAmbient(n) * 0.46;
                float3 c = albedo * (ambient + lit * _ArenaLightColor.rgb + ArenaUnderGlow(n) * 0.55);
                // A cool bounce on the shadow side separates dark hair from the stands.
                float3 view = normalize(i.v);
                float glance = 1.0 - saturate(dot(n, view));
                c += float3(0.12, 0.21, 0.32) * glance * glance * saturate(0.45 - ndl);
                // الحافة: في الكلاسيكي ضوء أبيض خفيف من فوق، وفي ملعب النار حافة برتقالية قوية من الحمم حوله
                float fres = glance * glance * glance;
                float rim = fres * lerp(saturate(ndl + 0.6), 1.0, saturate(_ArenaRim.a - 0.35));
                c += _RimColor.rgb * _ArenaRim.rgb * rim * _ArenaRim.a;
                c *= 1.0 - 0.48 * smoothstep(0.82, 1.0, glance);
                c = lerp(c, float3(1, 1, 1), _Flash);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
