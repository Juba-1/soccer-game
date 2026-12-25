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
        _Garment ("Wind / fire kit (+/-), ice kit +10; shirt 1, keeper 2, socks 3", Float) = 0
        _Jersey ("Squad number", Float) = 0
        _Trim ("Jersey trim", Color) = (1,1,1,1)
        _Flash ("Flash", Range(0, 1)) = 0
        _RimColor ("Rim", Color) = (1, 0.97, 0.9, 1)
        _KeyTarget ("Recolor target", Color) = (1, 1, 1, 1)
        _KeyHue ("Recolor hue center (0..1), half width, min saturation, amount", Vector) = (0.12, 0.06, 0.5, 0)
        _Surface ("Surface: 0 cloth, 1 skin, 2 hair, 3 gloss, 4 eye, 5 glow, 6 painted sheet, -1 from texture", Float) = 0
        _TrimGlow ("Kit trim emission", Range(0, 2)) = 0.18
        _Outline ("Outline width (px at 1080p)", Range(0, 4)) = 2.15
        _OutlinePush ("Outline pushed back (metres)", Float) = 0
        _OutlineColor ("Outline", Color) = (0.07, 0.035, 0.06, 1)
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
            float _Garment, _Jersey, _Surface;
            half _TrimGlow;
            float _FxCelOff, _FxRimOff;   // مفاتيح المؤثرات العامة (D-078): 0 = شغال
            fixed4 _RimColor;
            fixed4 _KeyTarget;
            float4 _KeyHue;
            half _Flash;
            sampler2D _MainTex;
            float4 _MainTex_ST;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; float2 uv : TEXCOORD0; float3 rest : TEXCOORD2; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; float2 uv : TEXCOORD2; float3 rest : TEXCOORD3; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                // المجسمات منخفضة المضلعات: التظليل من النورمال الناعم (من الاستيراد، w = 2) بدل الوجوه المسطحة (D-076)
                float3 nObj = v.tangent.w > 1.5 ? lerp(v.normal, v.tangent.xyz, 0.8) : v.normal;
                o.n = UnityObjectToWorldNormal(nObj);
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

            float3 kitPrint(float3 baseColor, float3 p, inout float trimMask)
            {
                float ax = abs(p.x);
                float aa = max(0.001, 0.55 * max(fwidth(p.x), fwidth(p.y)));
                // طقم الثلج (D-080): _Garment + 10. الباقي نفس الأرقام (1 قميص، 2 حارس، 3 جوارب)
                float iceKit = step(9.5, _Garment);
                float garment = abs(_Garment) - 10 * iceKit;
                if (garment > 2.5)
                {
                    float band = min(abs(p.y - 0.446) - 0.023, abs(p.y - 0.393) - 0.008);
                    trimMask = 1 - smoothstep(-aa, aa, band);
                    return lerp(baseColor, _Trim.rgb, trimMask);
                }
                bool keeper = garment > 1.5;
                float front = smoothstep(0.02, 0.07, p.z);
                float cuff = keeper ? 0.544 : 0.248;
                float3 ink = float3(0.055, 0.085, 0.18);
                float3 cloth = baseColor * lerp(0.70, 1.09, smoothstep(1.04, 1.46, p.y));
                #if defined(_LOW)
                float lowTrim = min(abs(ax - cuff) - 0.018, abs(p.y - 1.051) - 0.012);
                trimMask = 1 - smoothstep(-aa, aa, lowTrim);
                return lerp(cloth, _Trim.rgb, trimMask);
                #endif
                // Wind: swept twin wings. Fire: asymmetric sash and a dark shoulder.
                // Ice: a frosted chest above a jagged ice line (like the concept sheets) and dark navy shoulders.
                bool wind = _Garment > 0 && iceKit < 0.5;
                float motif = wind ? p.y - 1.308 - ax * 0.64 : p.y - 1.343 - p.x * 0.86;
                float field = min(abs(motif) - 0.031, abs(motif + 0.064) - 0.009);
                float shoulder = smoothstep(1.463 - aa, 1.463 + aa, p.y + 0.23 * ax);
                float motifMask;
                if (iceKit > 0.5)
                {
                    float teeth = abs(frac(p.x * 8.5 + 0.25) - 0.5) * 0.085;
                    float frostLine = p.y - 1.255 - teeth - 0.06 * ax;
                    float frosted = front * smoothstep(-aa, aa, frostLine);
                    cloth = lerp(cloth, lerp(cloth, float3(0.95, 0.98, 1.0), 0.62), frosted);
                    cloth = lerp(cloth, float3(0.07, 0.11, 0.22), shoulder * 0.85);
                    motifMask = front * (1 - smoothstep(-aa, aa, abs(frostLine) - 0.011));
                }
                else
                {
                    cloth = lerp(cloth, wind ? baseColor * 0.55 : ink, shoulder * 0.81);
                    motifMask = front * (1 - smoothstep(-aa, aa, field));
                }
                cloth = lerp(cloth, _Trim.rgb, motifMask);
                float collar = abs(p.y - 1.487 - 0.48 * ax) - 0.014;
                float trim = min(min(collar, abs(ax - cuff) - 0.018), abs(p.y - 1.051) - 0.012);
                float edgeMask = 1 - smoothstep(-aa, aa, trim);
                cloth = lerp(cloth, _Trim.rgb, edgeMask);
                trimMask = max(motifMask, edgeMask);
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
                float3 hsv = rgb2hsv(albedo);
                if (_KeyHue.w > 0)
                {
                    float dh = abs(frac(hsv.x - _KeyHue.x + 0.5) - 0.5);
                    float k = (1 - smoothstep(_KeyHue.y * 0.7, _KeyHue.y, dh)) * smoothstep(_KeyHue.z - 0.1, _KeyHue.z, hsv.y);
                    // نحافظ على الإضاءة المرسومة: لون الفريق × سطوع البكسل
                    float3 recolored = _KeyTarget.rgb * (0.16 + 0.94 * hsv.z);
                    albedo = lerp(albedo, recolored, k * _KeyHue.w);
                }
                albedo *= _Color.rgb;
                float trimMask = 0;
                if (abs(_Garment) > 0.5) albedo = kitPrint(albedo, i.rest, trimMask);

                // نوع السطح (D-076): قماش، جلد، شعر، لامع (أحذية وقفازات)، عين. الشخصيات المرسومة (-1): الجلد من لون الخامة
                float skin = step(0.5, _Surface) * step(_Surface, 1.5);
                float hair = step(1.5, _Surface) * step(_Surface, 2.5);
                float gloss = step(2.5, _Surface) * step(_Surface, 3.5);
                float eye = step(3.5, _Surface) * step(_Surface, 4.5);
                float painted = step(5.5, _Surface);   // خامة = رسمة الشخصية نفسها (D-082)، إضاءتها مرسومة فيها
                float glow = step(4.5, _Surface) * (1 - painted);   // لهب وبلور على قطع الشخصيات (D-081): يتوهج ويلقط الـbloom
                if (_Surface < -0.5)
                {
                    float hueSkin = 1 - smoothstep(0.02, 0.06, abs(hsv.x - 0.065));
                    skin = hueSkin * smoothstep(0.18, 0.28, hsv.y) * (1 - smoothstep(0.62, 0.75, hsv.y)) * smoothstep(0.28, 0.4, hsv.z);
                }

                float3 L = ArenaLightDir();
                float3 n = normalize(i.n);
                float3 view = normalize(i.v);
                float ndl = dot(n, L);
                // درجتين مع حافة ناعمة (كرتوني نظيف). الجلد: حد الظل ألين ومزاح (ضوء يلف)، ولونه دافي (تحت الجلد)
                albedo = lerp(dot(albedo, float3(0.333, 0.333, 0.334)).xxx, albedo, 1 + 0.25 * skin) * (1 - 0.06 * skin);   // الجلد ما يطلع باهت
                float wrap = skin * 0.15;
                // ستايل رسومات علي (D-080): درجتين بحافة أنعم (مثل الفرشاة)، الظل يميل للبارد والضوء للدافي،
                // والدرجات الوسطى مشبعة أكثر. الحساب نفسه تقريباً، فما يثقل الجوال.
                float lit = smoothstep(-0.2 - wrap, 0.15 + wrap * 0.6, ndl) * 0.42 + smoothstep(0.46, 0.78, ndl) * 0.17;
                // بدون الكرتوني: إضاءة ناعمة متدرجة (نفس الكمية تقريباً) بدل الدرجتين
                lit = lerp(lit, saturate(ndl * 0.5 + 0.5) * 0.6 * saturate(ndl + 0.35 + wrap), _FxCelOff);
                float3 ambient = 0.24 + ArenaAmbient(n) * 0.46;
                float shade = 1 - saturate(lit / 0.5);
                float3 c = albedo * (ambient + lit * _ArenaLightColor.rgb + ArenaUnderGlow(n) * 0.55);
                c *= lerp(float3(1.035, 1.0, 0.95), float3(0.86, 0.9, 1.07), shade);
                float terminator = 1 - abs(ndl * 2.2 - 0.1);
                c += albedo * float3(0.42, 0.10, 0.05) * skin * saturate(terminator) * 0.35;
                // الدرجات الوسطى (حد الظل) مشبعة أكثر: لون مرسوم بدل رمادي
                float cl = dot(c, float3(0.299, 0.587, 0.114));
                c = max(0, lerp(cl.xxx, c, 1.08 + 0.22 * saturate(terminator)));

                // لمعة: شريط حاد على اللامع، ناعم وخفيف على الجلد، وحلقة على الشعر. القماش بدون لمعة (لمعان قماش خفيف على الحافة)
                float3 hv = normalize(L + view);
                float ndh = saturate(dot(n, hv));
                float specGloss = smoothstep(0.93, 0.95, ndh) * 0.55 + smoothstep(0.80, 0.9, ndh) * 0.10;
                float specSkin = smoothstep(0.90, 0.97, ndh) * 0.05;
                float specHair = smoothstep(0.80, 0.84, ndh) * (1 - smoothstep(0.92, 0.96, ndh)) * 0.22;
                float specEye = smoothstep(0.96, 0.975, ndh) * 0.9;
                float spec = specGloss * gloss + specSkin * skin + specHair * hair + specEye * eye;
                c += _ArenaLightColor.rgb * spec * saturate(ndl * 4);

                // A cool bounce on the shadow side separates dark hair from the stands.
                float glance = 1.0 - saturate(dot(n, view));
                c += float3(0.12, 0.21, 0.32) * glance * glance * saturate(0.45 - ndl);
                float cloth = (1 - skin) * (1 - hair) * (1 - gloss) * (1 - eye);
                c += albedo * glance * glance * cloth * 0.22;   // لمعان القماش على الحافة
                // الحافة: في الكلاسيكي ضوء أبيض خفيف من فوق، وفي ملعب النار حافة برتقالية قوية من الحمم تحت
                float fres = glance * glance * glance;
                float rim = fres * lerp(saturate(ndl + 0.6), 1.0, saturate(_ArenaRim.a - 0.35));
                float fromBelow = 0.65 + 0.7 * saturate(-n.y * 0.8 + 0.25);
                float rimOn = 1 - _FxRimOff;
                c += _RimColor.rgb * _ArenaRim.rgb * rim * _ArenaRim.a * fromBelow * rimOn * 0.8;   // حافة أخف شوي: الشخصية نفسها هي النجمة
                // حافة باردة خفيفة من فوق (السماء) تفصل الرأس والكتوف عن الخلفية
                c += _ArenaSky.rgb * fres * saturate(n.y) * 0.22 * rimOn;
                c *= 1.0 - 0.48 * smoothstep(0.82, 1.0, glance);
                // خطوط الطقم تتوهج شوي (تبان من بعيد، وتلقط التوهج في ملعب النار)
                c += _Trim.rgb * trimMask * _TrimGlow;
                // تدرج مرسوم: الرجول أغمق شوي من الكتوف (مثل الرسومات). بس للمجسمات اللي لها إحداثيات الوقفة
                c *= lerp(1.0, lerp(0.88, 1.04, saturate(i.rest.y / 1.6)), step(0.02, abs(i.rest.y)));
                // الرسمة فيها ظلها ولمعتها: نحافظ على ألوانها ونضيف ظل الاتجاه خفيف + حافة تفصلها عن الأرضية
                float3 rich = max(0, lerp(dot(albedo, float3(0.299, 0.587, 0.114)).xxx, albedo, 1.12));   // أغنى شوي: الأرضية غامقة ودافية
                float3 sheet = rich * (1.0 + 0.2 * smoothstep(-0.25, 0.55, ndl)) * lerp(float3(1, 1, 1), _ArenaLightColor.rgb, 0.25)
                             + _RimColor.rgb * _ArenaRim.rgb * rim * _ArenaRim.a * fromBelow * rimOn * 0.6 + _ArenaSky.rgb * fres * saturate(n.y) * 0.3 * rimOn;
                c = lerp(c, sheet, painted);
                c = lerp(c, albedo * 1.3 + 0.04, glow * 0.7);
                c = lerp(c, float3(1, 1, 1), _Flash);
                return fixed4(c, 1);
            }
            ENDCG
        }
        // خط حول الشخصية (D-076): نسخة مكبرة من المجسم بوجوه خلفية بلون غامق. الاتجاه من النورمال الناعم
        // اللي يحطه CharacterModelImport في الـtangent (ما ينكسر عند الحواف الحادة)، والعرض بالبكسل ثابت على أي مسافة.
        Pass
        {
            Name "OUTLINE"
            Cull Front
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vertOutline
            #pragma fragment fragOutline
            #include "UnityCG.cginc"
            half _Outline;
            float _OutlinePush;
            fixed4 _OutlineColor, _Color;
            half _Flash;
            struct a2v { float4 vertex : POSITION; float3 normal : NORMAL; float4 tangent : TANGENT; };
            struct v2o { float4 pos : SV_POSITION; };
            v2o vertOutline (a2v v)
            {
                v2o o;
                float3 dir = v.tangent.w > 1.5 ? v.tangent.xyz : v.normal;   // w = 2: نورمال ناعم من الاستيراد، غيره tangent عادي
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 nw = UnityObjectToWorldNormal(dir);
                float2 nc = mul((float3x3)UNITY_MATRIX_VP, nw).xy;
                float len = length(nc);
                nc = len > 1e-5 ? nc / len : float2(0, 0);
                float px = _Outline * (_ScreenParams.y / 1080.0);
                o.pos.xy += nc * (2.0 * px / _ScreenParams.xy) * o.pos.w;
                if (_OutlinePush > 0)
                {
                    // المجسم المرسوم قطعة وحدة ملتصقة (شعر، قماش مطوي): نرجع الخط بالعمق شوي عشان ما يطلع نقط سودا داخل الجسم
                    float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                    float4 back = mul(UNITY_MATRIX_VP, float4(world + normalize(world - _WorldSpaceCameraPos) * _OutlinePush, 1));
                    o.pos.z = back.z / back.w * o.pos.w;
                }
                return o;
            }
            fixed4 fragOutline (v2o i) : SV_Target
            {
                return fixed4(lerp(_OutlineColor.rgb, float3(1, 1, 1), _Flash), 1);
            }
            ENDCG
        }
    }
}
