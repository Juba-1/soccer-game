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
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "ArenaLighting.cginc"

            fixed4 _Color;
            fixed4 _RimColor;
            fixed4 _KeyTarget;
            float4 _KeyHue;
            half _Flash;
            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float2 uv : TEXCOORD2; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.v = normalize(WorldSpaceViewDir(v.vertex));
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

            fixed4 frag (v2f i) : SV_Target
            {
                float3 albedo = tex2D(_MainTex, i.uv).rgb;
                if (_KeyHue.w > 0)
                {
                    float3 hsv = rgb2hsv(albedo);
                    float dh = abs(frac(hsv.x - _KeyHue.x + 0.5) - 0.5);
                    float k = (1 - smoothstep(_KeyHue.y * 0.7, _KeyHue.y, dh)) * smoothstep(_KeyHue.z - 0.1, _KeyHue.z, hsv.y);
                    // نحافظ على الإضاءة المرسومة: لون الفريق × سطوع البكسل
                    float3 recolored = _KeyTarget.rgb * saturate(hsv.z * 1.35);
                    albedo = lerp(albedo, recolored, k * _KeyHue.w);
                }
                float3 L = ArenaLightDir();
                float3 n = normalize(i.n);
                float ndl = dot(n, L);
                // درجتين مع حافة ناعمة بينهم (ستايل كرتوني نظيف)
                float lit = smoothstep(-0.05, 0.12, ndl) * 0.55 + smoothstep(0.55, 0.7, ndl) * 0.15;
                float3 ambient = ArenaAmbient(n) * 0.55;
                float3 c = _Color.rgb * albedo * (ambient + lit * _ArenaLightColor.rgb + ArenaUnderGlow(n));
                // الحافة: في الكلاسيكي ضوء أبيض خفيف من فوق، وفي ملعب النار حافة برتقالية قوية من الحمم حوله
                float fres = pow(1.0 - saturate(dot(n, normalize(i.v))), 3.0);
                float rim = fres * lerp(saturate(ndl + 0.6), 1.0, saturate(_ArenaRim.a - 0.35));
                c += _RimColor.rgb * _ArenaRim.rgb * rim * _ArenaRim.a;
                c = lerp(c, float3(1, 1, 1), _Flash);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
