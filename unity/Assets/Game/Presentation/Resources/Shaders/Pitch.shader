// أرضية الملعب: عشب بخطوط قص، وكل علامات الملعب مرسومة رياضياً (حادة على أي دقة، بدون صور).
// الأبعاد تجي من الكود (MatchConfig للملعب والمرمى، والمناطق مقاسة من الأصلية: research/notes/04).
Shader "Game/Pitch"
{
    Properties
    {
        _GrassA ("Grass A", Color) = (0.16, 0.47, 0.2, 1)
        _GrassB ("Grass B", Color) = (0.13, 0.41, 0.17, 1)
        _LineColor ("Lines", Color) = (0.95, 0.97, 0.95, 1)
        _Half ("Half length, half width, penalty spot distance, arc radius", Vector) = (30, 18, 5.5, 4.6)
        _Box ("Big box depth, half width; small box depth, half width", Vector) = (8.3, 8.2, 2.9, 4.6)
        _Circle ("Center circle radius, unused, line width, stripe width", Vector) = (4.9, 0, 0.14, 4)
        _Scorch ("Scorch (fire arena): burnt patches + ember cracks near the edges", Range(0, 1)) = 0
        _EmberColor ("Ember cracks", Color) = (1, 0.35, 0.05, 1)
        _LineGlow ("Line emission", Range(1, 4)) = 1
        _Rock ("Volcanic rock ground instead of grass (fire arena)", Range(0, 1)) = 0
        _RockA ("Rock A", Color) = (0.16, 0.13, 0.13, 1)
        _RockB ("Rock B", Color) = (0.11, 0.09, 0.1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            // _LOW: الجوال. بدون طبقة التفاصيل الدقيقة وحواف الألواح، والشقوق قرب الجدار بس (نفس الشكل، حساب أقل بكثير)
            #pragma multi_compile_local _ _LOW
            #include "UnityCG.cginc"

            fixed4 _GrassA, _GrassB, _LineColor, _EmberColor, _RockA, _RockB;
            float4 _Half, _Box, _Circle;
            half _Scorch, _LineGlow, _Rock;

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 w : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            // هاش بدون sin (Dave Hoskins): sin بأرقام كبيرة يطلع أنماط مكررة على كروت جوال كثيرة
            float hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }

            // مسافة لأقرب حافة خلية (Voronoi): شقوق متعرجة طبيعية
            float cracks(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8, d2 = 8;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = float2(hash(i + g), hash(i + g + 17.3));
                        float d = length(g + o - f);
                        if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) d2 = d;
                    }
                return d2 - d1;
            }

            // ألواح صخر (Voronoi): xy = هوية اللوح (لونه)، z = المسافة لحافته
            float3 plates(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8, d2 = 8; float2 id = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = float2(hash(i + g), hash(i + g + 17.3)) * 0.85 + 0.075;
                        float d = length(g + o - f);
                        if (d < d1) { d2 = d1; d1 = d; id = i + g; } else if (d < d2) d2 = d;
                    }
                return float3(id, d2 - d1);
            }

            // مسافة لقطعة مستقيمة
            float seg(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }
            // مستطيل مفتوح من جهة خط المرمى (المنطقة): 3 أضلاع
            float boxLines(float2 p, float side, float depth, float halfW, float hl)
            {
                float x0 = side * hl, x1 = side * (hl - depth);
                float d = seg(p, float2(x0, -halfW), float2(x1, -halfW));
                d = min(d, seg(p, float2(x0, halfW), float2(x1, halfW)));
                d = min(d, seg(p, float2(x1, -halfW), float2(x1, halfW)));
                return d;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 p = i.w.xz;
                float hl = _Half.x, hw = _Half.y;
                float lw = _Circle.z * 0.5;

                // العشب: خطوط قص بالعرض + تموج خفيف عشان ما يبان مسطح
                float stripe = step(0.5, frac(p.x / (_Circle.w * 2)));
                // التفاصيل الصغيرة تختفي بعيد (لما تصير أصغر من بكسل) بدل ما تلمع وتزحف مع الكاميرا
                float fp = max(fwidth(p.x), fwidth(p.y));
                float detail = saturate(1 - fp * 18.0);
                float3 grass;
                [branch] if (_Rock > 0)
                {
                    grass = 0;   // ينحسب تحت (الصخر بداله)، ما نضيع وقت على العشب
                }
                else
                {
                    grass = lerp(_GrassA.rgb, _GrassB.rgb, stripe);
                    float n = noise(p * 1.7) * 0.6 + lerp(0.5, noise(p * 7.3), detail) * 0.4;
                    grass *= 0.92 + n * 0.14;
                }

                // كل الخطوط: مسافة أقرب خط
                float d = abs(max(abs(p.x) - hl, abs(p.y) - hw));                   // الحدود
                d = min(d, seg(p, float2(0, -hw), float2(0, hw)));                  // خط النص
                d = min(d, abs(length(p) - _Circle.x));                             // الدائرة
                d = min(d, length(p) - 0.22 + lw);                                  // نقطة النص
                for (int s = -1; s <= 1; s += 2)
                {
                    d = min(d, boxLines(p, s, _Box.x, _Box.y, hl));
                    d = min(d, boxLines(p, s, _Box.z, _Box.w, hl));
                    float2 spot = float2(s * (hl - _Half.z), 0);
                    d = min(d, length(p - spot) - 0.18 + lw);                       // نقطة الجزاء
                    // القوس برا المنطقة الكبيرة
                    float arc = abs(length(p - spot) - _Half.w);
                    float outside = s * (p.x - s * (hl - _Box.x)) * -1;
                    d = min(d, outside > 0 ? arc : 1e3);
                }
                float aa = fwidth(d) * 1.2 + 1e-4;
                float lineMask = 1 - smoothstep(lw - aa, lw + aa, d);
                // ملعب النار: ألواح بازلت مكسرة بدل العشب. خطوط القص تبقى خفيفة عشان العين تحس بالحركة
                if (_Rock > 0)
                {
                    float2 q = p * 0.42 + float2(noise(p * 0.35), noise(p * 0.35 + 9.1)) * 0.5;
                    float3 pl = plates(q);
                    float tone = hash(pl.xy);
                    float3 rock = lerp(_RockB.rgb, _RockA.rgb, tone);
                    // بعض الألواح أدفى (صخر محمّر من الحرارة): تنوع يكسر الرتابة
                    float warm = smoothstep(0.82, 0.95, hash(pl.xy + 17.3));
                    rock = lerp(rock, float3(0.36, 0.17, 0.1), warm * 0.55);
                #if defined(_LOW)
                    rock *= 0.88 + 0.22 * (noise(p * 2.3) * 0.6 + 0.2);
                #else
                    rock *= 0.88 + 0.22 * (noise(p * 2.3) * 0.6 + lerp(0.5, noise(p * 9.0), detail) * 0.4);   // خشونة السطح
                #endif
                    rock *= lerp(0.985, 1.015, stripe);                                       // أثر خفيف جداً للخطوط الطويلة
                    // الفواصل: عرضها ما يقل عن بكسل ونص، فما تلمع ولا تتقطع بعيد
                    float fw = fwidth(pl.z) * 1.5;
                    float seam = 1 - smoothstep(0.02, max(0.07, 0.02 + fw), pl.z);
                    rock *= 1 - seam * 0.55;                                                  // فواصل غامقة بين الألواح
                    // حافة اللوح مرفوعة شوي (فاتحة) قبل الفاصل: تحس الألواح بارزة مو مرسومة
                #if !defined(_LOW)
                    float rim = smoothstep(0.065, 0.09, pl.z) * (1 - smoothstep(0.09, 0.17, pl.z));
                    rock *= 1 + rim * 0.22 * detail;
                #endif
                    float coreW = max(0.012, fw);
                    float core = (1 - smoothstep(0.0, coreW, pl.z)) * (0.012 / coreW);       // جمر داخل الفاصل، نفس الطاقة بعيد
                    rock += float3(0.95, 0.32, 0.05) * seam * core * 0.6;
                    grass = rock;
                }
                float3 c = lerp(grass, _LineColor.rgb * _LineGlow, lineMask * 0.92);

                // ظل خفيف قرب الجدران (عمق)
                float edge = min(hl - abs(p.x), hw - abs(p.y));
                c *= lerp(0.78, 1.0, saturate(edge / 2.5));

                // ملعب النار: بقع محروقة، وشقوق جمر قرب الأطراف تنبض. الوسط يبقى نظيف عشان القراءة
                if (_Scorch > 0)
                {
                    float burnt = smoothstep(0.5, 0.85, noise(p * 0.18) * 0.7 + noise(p * 0.9) * 0.3);
                    float nearEdge = 1 - smoothstep(0.3, 4.5, edge);
                    c *= lerp(1, 0.6, burnt * _Scorch * 0.5 + nearEdge * _Scorch * 0.35);
                #if defined(_LOW)
                    // الجوال: الشقوق تنحسب بس قرب الجدار (الوسط ما يبين فيه شي أصلاً)
                    float k = nearEdge > 0.02 ? cracks(p * 0.3 + noise(p * 0.7) * 0.6) : 1.0;
                #else
                    float k = cracks(p * 0.3 + noise(p * 0.7) * 0.6);
                #endif
                    float crackLine = 1 - smoothstep(0.01, 0.035 + nearEdge * 0.05, k);
                    float pulse = 0.65 + 0.35 * sin(_Time.y * 2.1 + noise(p * 0.3) * 6.28);
                    // الشقوق قوية عند الجدار بس، وتختفي تقريباً في نص الملعب (القراءة أولاً)
                    float amount = (nearEdge * 1.1 + burnt * nearEdge * 0.4 + 0.05 * burnt) * (1 - lineMask);
                    c += _EmberColor.rgb * crackLine * saturate(amount) * _Scorch * pulse * 1.5;
                }
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
