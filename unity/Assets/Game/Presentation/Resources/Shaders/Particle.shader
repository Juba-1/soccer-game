// جزيئات المؤثرات (ParticleSystem وTrailRenderer): لون الجزيء من الرؤوس، والشكل يترسم رياضياً بدون خامات.
// _Shape: 0 = نقطة ناعمة (توهج، شرار، غبار)، 1 = حلقة (موجة صدمة)، 2 = نجمة ضربة، 3 = خط (أثر وسرعة، التلاشي من ألوان الأثر)، 4 = شق أرض.
// عناصر الفرق (D-080): 5 = شظية جليد (معين حاد بحافة لامعة)، 6 = صقيع على الأرض (ريش ثلج من نقطة)، 7 = ندفة ثلج،
// 8 = لسان نار (قطرة مقلوبة بقلب أفتح)، 9 = شريط صقيع للأثر الأرضي (حواف متعرجة مثل الثلج).
// _Additive: 1 = يجمع الضوء (نار وشرار وتوهج)، 0 = شفافية عادية (غبار ودخان).
Shader "Game/Particle"
{
    Properties
    {
        _Shape ("Shape", Float) = 0
        _Intensity ("Intensity", Range(0, 8)) = 1.5
        _SrcBlend ("Src", Float) = 1
        _DstBlend ("Dst", Float) = 1
        _Softness ("Softness", Range(0.05, 1)) = 0.6
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            half _Shape, _Intensity, _Softness, _DstBlend;
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.color = v.color; o.uv = v.uv; return o; }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = length(p);
                float a;
                if (_Shape < 0.5)
                {
                    a = pow(saturate(1 - r), 1.0 / _Softness);
                }
                else if (_Shape < 1.5)
                {
                    a = smoothstep(0.62, 0.86, r) * (1 - smoothstep(0.9, 1.0, r));
                }
                else if (_Shape < 2.5)
                {
                    // نجمة 4 أطراف + قلب ساطع
                    float star = saturate(1 - abs(p.x * p.y) * 18) * saturate(1 - r);
                    a = saturate(star * 1.4 + pow(saturate(1 - r * 1.8), 2));
                }
                else if (_Shape < 3.5)
                {
                    // خط: ناعم بالعرض، والتلاشي بالطول يجي من تدرج ألوان الأثر
                    a = 1 - abs(p.y);
                    a = a * a;
                }
                else if (_Shape > 8.5)
                {
                    // شريط صقيع (TrailRenderer): العرض ينبض بالطول بأسنان ثلج، وخط لامع في النص
                    float cell = floor(i.uv.x * 7.0);
                    float h1 = frac(sin(cell * 12.9898) * 43758.55);
                    float saw = abs(frac(i.uv.x * 7.0) - 0.5) * 2.0;
                    float w = 0.42 + 0.5 * h1 * (1 - saw);
                    a = (1 - smoothstep(w - 0.18, w, abs(p.y))) * 0.75 + (1 - smoothstep(0.0, 0.12, abs(p.y))) * 0.5;
                }
                else if (_Shape > 7.5)
                {
                    // لسان نار: قاعدة مدورة تحت، ورأس مدبب فوق، وقلب أصفر أبيض داخله
                    float y = p.y * 0.5 + 0.5;
                    float wid = pow(saturate(1 - y), 0.75) * (0.62 + 0.2 * sin(y * 9.0 + p.x * 3.0)) * saturate(y * 4.0 + 0.25);
                    float outer = 1 - smoothstep(wid * 0.55, wid, abs(p.x + 0.12 * y * y));
                    float core = 1 - smoothstep(wid * 0.15, wid * 0.42, abs(p.x)) * 1.0;
                    core *= 1 - smoothstep(0.25, 0.7, y);
                    a = saturate(outer);
                    float3 hot = i.color.rgb * (1 + core * 1.8) + core * float3(0.5, 0.45, 0.25);
                    return _DstBlend > 1.5 ? fixed4(hot * _Intensity, a * i.color.a) : fixed4(hot * _Intensity * a * i.color.a, a * i.color.a);
                }
                else if (_Shape > 6.5)
                {
                    // ندفة ثلج: 6 أذرع، وفروع صغيرة على كل ذراع
                    float ang = atan2(p.y, p.x);
                    float sector = 1.0472;
                    float la = abs(frac(ang / sector + 0.5) - 0.5) * sector;
                    float2 q = float2(cos(la), sin(la)) * r;
                    float arm = (1 - smoothstep(0.03, 0.07, abs(q.y))) * (1 - smoothstep(0.82, 0.95, q.x));
                    float2 b = float2(q.x - 0.5, abs(q.y));
                    float twig = (1 - smoothstep(0.025, 0.06, abs(b.y - abs(b.x) * 0.9) )) * step(abs(b.x), 0.2) * step(0, b.x + 0.2);
                    a = saturate(arm + twig * 0.8 + pow(saturate(1 - r * 4), 2));
                }
                else if (_Shape > 5.5)
                {
                    // صقيع على الأرض: ريش ثلج يطلع من النقطة (أطوال مختلفة حسب الدوران العشوائي)، وقلب أبيض ناعم
                    float ang = atan2(p.y, p.x) * (9.0 / 6.2832);
                    float k = floor(ang + 0.5);
                    float local = (frac(ang + 0.5) - 0.5) * (6.2832 / 9.0) * r;
                    float len = 0.5 + 0.5 * frac(sin(k * 78.233) * 43758.55);
                    float spine = (1 - smoothstep(0.01, 0.035, abs(local))) * (1 - smoothstep(len * 0.8, len, r));
                    float fern = (1 - smoothstep(0.02, 0.05, abs(abs(local) - frac(r * 9.0) * 0.08))) * (1 - smoothstep(len * 0.5, len * 0.9, r)) * 0.55;
                    a = saturate(spine + fern + pow(saturate(1 - r * 1.6), 2) * 0.55) * (1 - smoothstep(0.85, 1.0, r));
                }
                else if (_Shape > 4.5)
                {
                    // شظية جليد: معين طويل حاد، حافته أفتح من قلبه (يبان زجاجي)
                    float d = abs(p.x) * 2.2 + abs(p.y);
                    float body = 1 - smoothstep(0.86, 0.94, d);
                    float edge = smoothstep(0.62, 0.86, d) * body;
                    a = saturate(body * 0.55 + edge * 0.9);
                }
                else
                {
                    // شق على الأرض: 7 شقوق متعرجة من نقطة الضربة بأطوال مختلفة، وقلب حار (الدوران العشوائي يغير شكله)
                    float ang = atan2(p.y, p.x) * (7.0 / 6.2832);
                    float k = floor(ang + 0.5);
                    float wob = sin(r * 13.0 + k * 2.7) * 0.18;
                    float dLin = abs(frac(ang + wob + 0.5) - 0.5) * (6.2832 / 7.0) * r;
                    float len = 0.55 + 0.45 * frac(sin(k * 12.9898) * 43758.55);
                    float spoke = (1 - smoothstep(0.012, 0.04, dLin)) * (1 - smoothstep(len * 0.75, len, r));
                    a = saturate(spoke * (1 - r * 0.5) + pow(saturate(1 - r * 3.2), 2));
                }
                float3 c = i.color.rgb * _Intensity;
                // في وضع الجمع: الشفافية تضرب اللون. في العادي: ألفا عادية
                return _DstBlend > 1.5 ? fixed4(c, a * i.color.a) : fixed4(c * a * i.color.a, a * i.color.a);
            }
            ENDCG
        }
    }
}
