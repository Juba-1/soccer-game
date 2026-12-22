// أرضية الملعب: عشب بخطوط قص، وكل علامات الملعب مرسومة رياضياً (حادة على أي دقة، بدون صور).
// الأبعاد تجي من الكود (MatchConfig للملعب والمرمى، والمناطق مقاسة من الأصلية: research/notes/04).
Shader "Game/Pitch"
{
    Properties
    {
        _GrassA ("Grass A", Color) = (0.16, 0.47, 0.2, 1)
        _GrassB ("Grass B", Color) = (0.13, 0.41, 0.17, 1)
        _LineColor ("Lines", Color) = (0.95, 0.97, 0.95, 1)
        _Home ("Home goal", Color) = (0.09, 0.46, 1, 1)
        _Away ("Away goal", Color) = (1, 0.18, 0.2, 1)
        _Half ("Half length, half width, penalty spot distance, arc radius", Vector) = (30, 18, 5.5, 4.6)
        _Box ("Big box depth, half width; small box depth, half width", Vector) = (8.3, 8.2, 2.9, 4.6)
        _Circle ("Center circle radius, unused, line width, stripe width", Vector) = (4.9, 0, 0.14, 4)
        _Scorch ("Scorch (fire arena): burnt patches + ember cracks near the edges", Range(0, 1)) = 0
        _EmberColor ("Ember cracks", Color) = (1, 0.35, 0.05, 1)
        _LineGlow ("Line emission", Range(1, 4)) = 1
        _Rock ("Volcanic rock ground instead of grass (fire arena)", Range(0, 1)) = 0
        _RockA ("Rock A", Color) = (0.16, 0.13, 0.13, 1)
        _RockB ("Rock B", Color) = (0.11, 0.09, 0.1, 1)
        _SeamGlow ("Lava seams glow", Range(0, 3)) = 1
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
            fixed4 _Home, _Away;
            half _SeamGlow;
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

            // قطرة نار: نص دائرة تحت (نصف قطر r) وتستدق لفوق لين ارتفاع h. سالب = داخل
            float tear(float2 u, float r, float h)
            {
                if (u.y < 0) return length(u) - r;
                float w = r * pow(saturate(1 - u.y / h), 1.4);
                return max(abs(u.x) - w, u.y - h);
            }
            float2 rot(float2 u, float a) { float c = cos(a), s = sin(a); return float2(c * u.x - s * u.y, s * u.x + c * u.y); }
            // شعار النار (لهب كبير ولهبين صغار على الجنب، وفراغ داخلي): إحداثيات بنصف قطر ~1
            float flame(float2 u)
            {
                float d = tear(u - float2(0, -0.15), 0.4, 1.15);
                d = min(d, tear(rot(u - float2(-0.44, -0.3), -0.4), 0.21, 0.75));   // لهب يسار مايل لبرا
                d = min(d, tear(rot(u - float2(0.44, -0.3), 0.4), 0.21, 0.75));     // لهب يمين
                d = max(d, -tear(u - float2(0, -0.30), 0.16, 0.5));                  // فراغ داخلي
                return d;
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
                float aa = max(0.001, min(fwidth(d), fp * 1.45) * 0.62);
                float lineMask = 1 - smoothstep(lw - aa, lw + aa, d);
                // ملعب النار: ألواح بازلت مكسرة بدل العشب. خطوط القص تبقى خفيفة عشان العين تحس بالحركة
                float3 lava = 0;   // توهج الحمم (يضاف بعد الخطوط عشان الخطوط تبقى فوقه)
                if (_Rock > 0)
                {
                    // ألواح حجر بركاني بحجم ~2م (مثل صورة علي): حجر بني دافي، بين الألواح شقوق حمم مضيئة على الملعب كله
                    float2 q = p * 0.5 + float2(noise(p * 0.45), noise(p * 0.45 + 9.1)) * 0.45;
                    float3 pl = plates(q);
                    float tone = hash(pl.xy);
                    float3 rock = lerp(_RockB.rgb, _RockA.rgb, tone);
                    float warm = smoothstep(0.78, 0.95, hash(pl.xy + 17.3));      // ألواح محمّرة من الحرارة
                    rock = lerp(rock, float3(0.44, 0.215, 0.14), warm * 0.34);
                    // Broad pools of stadium light give motion cues without extra texture lookups.
                    float2 uvPitch = p / _Half.xy;
                    rock *= 1.10 - 0.155 * dot(uvPitch, uvPitch);
                    float goalArea = max(hl - _Box.x - abs(p.x), abs(p.y) - _Box.y);
                    float3 team = lerp(_Home.rgb, _Away.rgb, step(0, p.x));
                    rock = lerp(rock, team, 0.135 * (1 - smoothstep(-0.08, 0.08, goalArea)));
                #if defined(_LOW)
                    rock *= 0.86 + 0.24 * noise(p * 2.3);
                #else
                    rock *= 0.84 + 0.2 * noise(p * 2.3) + 0.1 * lerp(0.5, noise(p * 9.0), detail);   // خشونة السطح
                    // تشققات رفيعة داخل اللوح (حجر مكسور، مو بلاط)
                    [branch] if (detail > 0.01)   // بعيد ما تبين أصلاً: نوفر حسابها
                    {
                        float fine = cracks(p * 1.7 + pl.xy * 3.1);
                        rock *= 1 - (1 - smoothstep(0.0, 0.05 + fwidth(fine), fine)) * 0.35 * detail;
                    }
                    // حافة اللوح مرفوعة شوي (فاتحة) قبل الشق
                    float rim = smoothstep(0.09, 0.12, pl.z) * (1 - smoothstep(0.12, 0.22, pl.z));
                    rock *= 1 + rim * 0.18 * detail;
                #endif
                    // الشق: حافة غامقة، وفي وسطه حمم (أصفر في القلب، برتقالي، أحمر للأطراف). عرضه ما يقل عن بكسل ونص
                    float fw = fwidth(pl.z) * 1.5;
                    float gap = 1 - smoothstep(0.03, max(0.09, 0.03 + fw), pl.z);
                    rock *= 1 - gap * 0.65;
                    float coreW = max(0.045, fw);
                    float core = (1 - smoothstep(0.0, coreW, pl.z)) * (0.045 / coreW);
                    float halo = 1 - smoothstep(0.0, 0.16, pl.z);
                    // كل شق يلمع بقوة مختلفة (مو شبكة متساوية)، ونبض بطيء
                    float vary = 0.4 + 0.6 * smoothstep(0.25, 0.75, noise(q * 0.8 + float2(3.7, 1.3)));
                    float pulse = 0.75 + 0.25 * sin(_Time.y * 1.6 + noise(q * 0.6) * 6.28);
                    float3 hot = lerp(float3(1.0, 0.3, 0.05), float3(1.0, 0.72, 0.22), core * core);
                    // وسط الملعب الحمم أهدى شوي (الكرة والقمصان البرتقالية تبان)، وتقوى قرب الجدار
                    float wallDist = min(_Half.x - abs(p.x), _Half.y - abs(p.y));
                    float calm = lerp(1.0, 0.31, smoothstep(0.35, 6.2, wallDist));
                    lava = hot * (core * 1.1 + halo * halo * 0.35) * vary * pulse * calm * _SeamGlow;
                    grass = rock;

                    // شعار النار في دائرة النص (لون حمم، يلمع شوي). يتحسب قرب الوسط بس.
                    [branch] if (length(p) < _Circle.x + 0.6)
                    {
                    float uScale = max(_Circle.x * 0.72, 0.01);
                    float2 u = p / uScale;
                    float fl = flame(u);
                    float fa = aa / uScale + 1e-4;   // عرض البكسل بوحدات الشعار (بدون fwidth داخل الفرع)
                    float mark = 1 - smoothstep(-fa, fa, fl);
                    // Inlaid bronze medallion. Stepped concentric cuts keep the centre
                    // circle readable when the camera is pulled back.
                    float radius = length(p);
                    float ring = radius - _Circle.x + 0.36;
                    float bevel = 1 - smoothstep(0.025, 0.05 + aa, abs(ring));
                    float inset = 1 - smoothstep(-0.08, 0.09, ring);
                    float darkEdge = 1 - smoothstep(0.008, 0.045 + fa, abs(fl));
                    float2 octant = abs(p);
                    float tickDist = min(min(octant.x, octant.y), abs(octant.x - octant.y) * 0.7071);
                    float tab = 1 - smoothstep(0.06, 0.085 + aa, max(tickDist * 0.4, abs(ring)));
                    grass = lerp(grass, float3(0.115, 0.098, 0.145), 0.47 * inset);
                    grass = lerp(grass, float3(0.74, 0.46, 0.225), 0.7 * max(bevel, tab));
                    grass *= 1.0 - 0.56 * darkEdge;
                    float3 bronze = lerp(float3(0.54, 0.185, 0.105), float3(0.94, 0.61, 0.235), saturate(0.42 + u.y * 0.65 - u.x * 0.29));
                    grass = lerp(grass, bronze, mark * 0.88);
                    lava = lava * (1 - inset * 0.66) * (1 - mark) + float3(0.12, 0.049, 0.01) * mark * pulse;
                    }
                }
                // A dark inlay separates the paint from any crack running beneath it.
                float groove = 1 - smoothstep(lw + 0.025 - aa, lw + 0.055 + aa, d);
                float3 c = (grass + lava) * (1 - 0.45 * groove * _Rock);

                // ظل خفيف قرب الجدران (عمق)
                float edge = min(hl - abs(p.x), hw - abs(p.y));
                c *= lerp(0.78, 1.0, saturate(edge / 2.5));

                // ملعب النار: بقع محروقة، وشقوق جمر قرب الأطراف تنبض. الوسط يبقى نظيف عشان القراءة
                [branch] if (_Scorch > 0)
                {
                    float burnt = smoothstep(0.5, 0.85, noise(p * 0.18) * 0.7 + noise(p * 0.9) * 0.3);
                    float nearEdge = 1 - smoothstep(0.3, 4.5, edge);
                    c *= lerp(1, 0.6, burnt * _Scorch * 0.5 + nearEdge * _Scorch * 0.35);
                    float k = 1.0;
                    [branch] if (nearEdge > 0.02)
                        k = cracks(p * 0.3 + noise(p * 0.7) * 0.6);
                    float crackLine = 1 - smoothstep(0.01, 0.035 + nearEdge * 0.05, k);
                    float pulse = 0.65 + 0.35 * sin(_Time.y * 2.1 + noise(p * 0.3) * 6.28);
                    // الشقوق قوية عند الجدار بس، وتختفي تقريباً في نص الملعب (القراءة أولاً)
                    float amount = (nearEdge * 1.1 + burnt * nearEdge * 0.4 + 0.05 * burnt) * (1 - lineMask);
                    c += _EmberColor.rgb * crackLine * saturate(amount) * _Scorch * pulse * 1.5;
                }
                c = lerp(c, _LineColor.rgb * _LineGlow, lineMask * 0.94);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
