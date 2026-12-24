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
        _SeamCalm ("Lava in the middle of the pitch (x of the edge)", Range(0, 1)) = 0.55
        _Frozen ("Ice arena: seams glow ice-blue, frost emblem (D-080)", Range(0, 1)) = 0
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
            #include "ArenaLighting.cginc"

            fixed4 _GrassA, _GrassB, _LineColor, _EmberColor, _RockA, _RockB;
            half _Frozen;
            fixed4 _Home, _Away;
            half _SeamGlow, _SeamCalm;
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

            // ألواح Voronoi مع التدرج التحليلي لمسافة الحافة (اتجاه الشطفة) بدل fwidth
            float3 plates2(float2 p, out float2 grad)
            {
                float2 i = floor(p), f = frac(p);
                float d1 = 8, d2 = 8; float2 v1 = 0, v2 = 0, id = 0;
                for (int y = -1; y <= 1; y++)
                    for (int x = -1; x <= 1; x++)
                    {
                        float2 g = float2(x, y);
                        float2 o = float2(hash(i + g), hash(i + g + 17.3)) * 0.85 + 0.075;
                        float2 r = g + o - f;
                        float d = length(r);
                        if (d < d1) { d2 = d1; v2 = v1; d1 = d; v1 = r; id = i + g; }
                        else if (d < d2) { d2 = d; v2 = r; }
                    }
                grad = v1 / (d1 + 1e-4) - v2 / (d2 + 1e-4);
                return float3(id, d2 - d1);
            }

            // ظل التلامس تحت اللاعبين والكرة (MatchView يرسل المواقع كل إطار): xy مركز، z نصف القطر، w القوة
            float4 _Casters[10];
            float ContactShade(float2 p)
            {
                float occ = 1;
                for (int k = 0; k < 10; k++)
                {
                    float4 c = _Casters[k];
                    float2 d = (p - c.xy) / max(c.z, 0.05);
                    float s = saturate(1 - dot(d, d));
                    occ *= 1 - c.w * s * s;
                }
                return occ;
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

            // ندفة ثلج للشعار (ملعب الثلج): 6 أذرع بفروع، وسداسي في النص. سالب = داخل (نفس اتجاه flame)
            float snowflake(float2 u)
            {
                float r = length(u);
                float a = atan2(u.y, u.x);
                float s = 1.0472;
                float la = abs(frac(a / s + 0.5) - 0.5) * s;
                float2 q = float2(cos(la), sin(la)) * r;
                float arm = max(abs(q.y) - 0.075, q.x - 0.98);
                float2 v = q - float2(0.5, 0);
                float2 d = float2(0.5, 0.866);
                float t = clamp(dot(v, d), 0, 0.34);
                float twig = length(v - d * t) - 0.06;
                float2 v2 = q - float2(0.78, 0);
                float t2 = clamp(dot(v2, d), 0, 0.18);
                float twig2 = length(v2 - d * t2) - 0.05;
                float hex = r - 0.24;
                return min(min(arm, hex), min(twig, twig2));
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
                    // ألواح حجر بركاني بأحجام مختلفة (D-076): ألواح كبيرة ~3م، وبعضها مكسور لقطع أصغر.
                    // كل لوح له حافة مشطوفة (ارتفاع ونورمال من مسافة الحافة وتدرجها التحليلي، بدون fwidth)، وميلان خفيف،
                    // فيلقط ضوء الملعب من جهة ويغمق من جهة، وحافته اللي على الشق تنور من الحمم تحتها.
                    const float S = 0.34;
                    float2 q = p * S + float2(noise(p * 0.35), noise(p * 0.35 + 9.1)) * 0.55;
                    float2 g;
                    float3 pl = plates2(q, g);
                    float2 id = pl.xy;
                    float e = pl.z;
                    float useS = 0;
                #if !defined(_LOW)
                    float2 gs;
                    float3 sp = plates2(q * 1.9 + 5.7, gs);
                    float split = step(hash(id + 3.1), 0.18);
                    useS = split * step(sp.z / 1.9, e);
                    e = lerp(e, sp.z / 1.9, useS);
                    g = lerp(g, gs, useS);
                    id = lerp(id, sp.xy + id * 7.0, split);
                #endif
                    float seamHeat = lerp(1.0, 0.3, useS);
                    float gl = length(g) + 1e-4;
                    float w = fp * S * max(gl, 0.5) * 1.2;                       // عرض البكسل بوحدات الخلية
                    float openv = smoothstep(0.3, 0.8, noise(q * 0.9 + float2(3.7, 1.3)));
                    float seamW = max((0.012 + 0.05 * openv) * lerp(1.0, 0.35, useS), w * 0.75);

                    // الحافة المشطوفة والنورمال
                    const float bevelW = 0.14;
                    float tb = saturate((e - seamW) / bevelW);
                    float h = tb * tb * (3 - 2 * tb);
                    float dh = 6 * tb * (1 - tb) / bevelW;
                    float2 slope = (0.26 * S * 0.8) * dh * (g / gl) * min(gl, 1.5);
                    slope += (float2(hash(id + 1.7), hash(id + 8.3)) - 0.5) * 0.24;
                    float3 n = normalize(float3(-slope.x, 1, -slope.y));
                    float3 L = ArenaLightDir();
                    float shade = 0.3 + 0.7 * saturate(dot(n, L)) / max(L.y, 0.3);

                    // لون الحجر: مناطق كبيرة دافية (بني محمر) وباردة (بازلت رمادي)، وكل لوح بدرجته، وبعضها محمّر من الحرارة
                    float warmMix = smoothstep(0.25, 0.75, noise(p * 0.07 + float2(2.0, 5.0)));
                    float3 rock = lerp(_RockB.rgb, _RockA.rgb, warmMix);
                    rock *= 0.80 + 0.32 * hash(id);
                    float baked = smoothstep(0.80, 0.97, hash(id + 17.3));
                    rock = lerp(rock, float3(0.46, 0.21, 0.13), baked * 0.35);
                    float grain = 0.84 + 0.16 * noise(p * 5.1) + 0.10 * (noise(p * 2.3 + float2(7, 3)) - 0.5);
                #if !defined(_LOW)
                    grain += 0.10 * (noise(p * 17.0) - 0.5) * detail + 0.10 * (noise(p * 1.3) - 0.5);
                #endif
                    rock *= grain;
                    // بقع رماد فاتحة (غبار بركاني) تكسر تكرار الألوان
                    float ash = smoothstep(0.6, 0.85, noise(p * 0.45 + float2(11, 3))) * (0.5 + 0.5 * noise(p * 1.2)) * 0.3;
                    rock = lerp(rock, float3(0.44, 0.40, 0.38), ash);
                    // حواف متآكلة: أعلى الشطفة أفتح ومكسرة بالضجيج
                    float wear = smoothstep(0.45, 0.8, h) * (1 - smoothstep(0.85, 1.0, h)) * smoothstep(0.35, 0.7, noise(p * 7.3));
                    rock *= 1 + wear * 0.30;
                    // Broad pools of stadium light give motion cues without extra texture lookups.
                    float2 uvPitch = p / _Half.xy;
                    rock *= 1.10 - 0.155 * dot(uvPitch, uvPitch);
                    float goalArea = max(hl - _Box.x - abs(p.x), abs(p.y) - _Box.y);
                    float3 team = lerp(_Home.rgb, _Away.rgb, step(0, p.x));
                    rock = lerp(rock, team, 0.135 * (1 - smoothstep(-0.08, 0.08, goalArea)));
                    rock *= shade * (1 - 0.35 * (1 - h));

                    // الحمم: شقوق بعرض مختلف (بعضها مفتوح ونهر حمم، وبعضها شبه مقفول)، "أنهار" حرارة كبيرة تمشي بالملعب كله،
                    // ونبض بطيء. الوسط أهدى شوي (_SeamCalm) عشان الكرة والقمصان تبان.
                    float wallDist = min(_Half.x - abs(p.x), _Half.y - abs(p.y));
                    float calm = lerp(1.0, _SeamCalm, smoothstep(0.35, 6.2, wallDist));
                    float river = smoothstep(0.55, 0.8, 1 - abs(noise(p * 0.09 + float2(1.1, 4.2)) * 2 - 1));
                    float vary = (0.18 + 0.5 * smoothstep(0.25, 0.75, noise(q * 0.8 + float2(3.7, 1.3)))) * (0.4 + 1.3 * river);
                    float pulse = 0.8 + 0.2 * sin(_Time.y * 1.6 + noise(q * 0.6) * 6.28);
                    float heat = vary * pulse * calm * seamHeat * (0.6 + 0.4 * openv) * _SeamGlow;
                    float gap = 1 - smoothstep(seamW - w, seamW + w, e);
                    float core = 1 - smoothstep(0, seamW * 0.85 + w, e);
                    float crust = 0;
                #if !defined(_LOW)
                    crust = smoothstep(0.55, 0.8, noise(p * 2.2 + _Time.y * float2(0.15, 0.1))) * (1 - openv) * 0.7;   // قشرة تمشي على الحمم
                #endif
                    // شق بارد أحمر غامق، دافي برتقالي، والحار قلبه أصفر
                    float hk = saturate(heat * 1.3);
                    float3 hot = lerp(lerp(float3(0.75, 0.10, 0.02), float3(1.0, 0.33, 0.05), hk), float3(1.0, 0.80, 0.32), core * hk);
                    lava = hot * (gap * (0.9 + 1.6 * core * core) * (1 - crust) * heat * 1.1);
                    rock *= 1 - gap * 0.8 * lerp(1.0, 0.45, useS);
                    // ضوء الحمم على الحجر: الشطفة اللي تطالع الشق تنور برتقالي، وهالة خفيفة حوله
                    float halo = 1 - smoothstep(0, 0.28, e);
                    rock += lerp(float3(1.0, 0.38, 0.10), float3(0.25, 0.68, 1.0), _Frozen) * ((1 - h) * (1 - gap) * heat * 0.15 + halo * halo * heat * 0.10);
                    grass = rock;

                    // شعار النار في دائرة النص (لون حمم، يلمع شوي). يتحسب قرب الوسط بس.
                    [branch] if (length(p) < _Circle.x + 0.6)
                    {
                    float uScale = max(_Circle.x * 0.72, 0.01);
                    float2 u = p / uScale;
                    float fl = _Frozen > 0.5 ? snowflake(u) : flame(u);   // ملعب الثلج: ندفة بدل الشعلة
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
                    grass = lerp(grass, lerp(float3(0.74, 0.46, 0.225), float3(0.62, 0.76, 0.9), _Frozen), 0.7 * max(bevel, tab));
                    grass *= 1.0 - 0.56 * darkEdge;
                    float3 bronze = lerp(float3(0.54, 0.185, 0.105), float3(0.94, 0.61, 0.235), saturate(0.42 + u.y * 0.65 - u.x * 0.29));
                    bronze = lerp(bronze, lerp(float3(0.3, 0.45, 0.62), float3(0.85, 0.94, 1.0), saturate(0.42 + u.y * 0.65 - u.x * 0.29)), _Frozen);   // فضة ثلجية
                    grass = lerp(grass, bronze, mark * 0.88);
                    lava = lava * (1 - inset * 0.66) * (1 - mark) + lerp(float3(0.12, 0.049, 0.01), float3(0.02, 0.07, 0.14), _Frozen) * mark * pulse;
                    }
                }
                // A dark inlay separates the paint from any crack running beneath it.
                float groove = 1 - smoothstep(lw + 0.025 - aa, lw + 0.055 + aa, d);
                // ظل التلامس: الحجر يغمق تحت القدم، والحمم تخف (اللاعب واقف عليها)
                float occ = ContactShade(p);
                // ملعب الثلج (D-080): نفس الشقوق، بس تتوهج أزرق جليدي (القلب الحار يصير أبيض مزرق)
                lava = lerp(lava, dot(lava, float3(0.4, 0.42, 0.18)) * float3(0.3, 0.78, 1.5), _Frozen);
                float3 c = (grass * occ + lava * lerp(1.0, occ, 0.6)) * (1 - 0.45 * groove * _Rock);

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
                c = lerp(c, _LineColor.rgb * _LineGlow * lerp(1.0, occ, 0.7), lineMask * 0.94);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
