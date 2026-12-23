// ما بعد المعالجة (Built-in، OnRenderImage): توهج (Bloom) + تدريج ألوان (تشبع، تباين، صبغة) + تعتيم الأطراف.
// التمريرات: 0 استخلاص الساطع، 1 تصغير، 2 تكبير وجمع، 3 التركيب النهائي.
// القيم من ArenaTheme (لكل ملعب جو) ومن ArenaPostFx (وميض الضربات).
Shader "Hidden/Game/PostFx"
{
    Properties { _MainTex ("", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex, _BloomTex;
    float4 _MainTex_TexelSize;
    float4 _Threshold;      // x: العتبة، y: نعومة الركبة
    float4 _Grade;          // x: التشبع، y: التباين، z: التعريض، w: قوة التوهج
    float4 _Tint;           // rgb: صبغة الظلال، a: قوتها
    float4 _Vignette;       // x: القوة، y: النعومة
    float4 _Flash;          // rgb: لون الوميض، a: قوته (ضربة قوية / هدف)
    float4 _Split;          // rgb: لون الإضاءات العالية (تدريج منقسم: ظلال باردة وإضاءات دافية)، a: قوته
    float4 _Haze;           // x: قوة تموج الحرارة (بوحدات الشاشة)، y: السرعة، z: لحظة الصدمة (0..1 صورة معكوسة)

    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }

    half3 Box4(float2 uv, float d)
    {
        float4 o = _MainTex_TexelSize.xyxy * float4(-d, -d, d, d);
        return (tex2D(_MainTex, uv + o.xy).rgb + tex2D(_MainTex, uv + o.zy).rgb + tex2D(_MainTex, uv + o.xw).rgb + tex2D(_MainTex, uv + o.zw).rgb) * 0.25;
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass // 0: الساطع فقط (ركبة ناعمة)
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target
            {
                half3 c = Box4(i.uv, 1);
                half br = max(c.r, max(c.g, c.b));
                half knee = _Threshold.x * _Threshold.y;
                half soft = clamp(br - _Threshold.x + knee, 0, 2 * knee);
                soft = soft * soft / (4 * knee + 1e-4);
                half w = max(soft, br - _Threshold.x) / max(br, 1e-4);
                return half4(min(c * w, 12), 1);
            }
            ENDCG
        }
        Pass // 1: تصغير
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Box4(i.uv, 1), 1); }
            ENDCG
        }
        Pass // 2: تكبير وجمع على المستوى الأكبر
        {
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag (v2f i) : SV_Target { return half4(Box4(i.uv, 0.5), 1); }
            ENDCG
        }
        Pass // 3: التركيب
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half hazeNoise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                float a = frac(sin(dot(i, float2(127.1, 311.7))) * 43758.55);
                float b = frac(sin(dot(i + float2(1, 0), float2(127.1, 311.7))) * 43758.55);
                float c = frac(sin(dot(i + float2(0, 1), float2(127.1, 311.7))) * 43758.55);
                float d = frac(sin(dot(i + 1, float2(127.1, 311.7))) * 43758.55);
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            half4 frag (v2f i) : SV_Target
            {
                half3 bloom = tex2D(_BloomTex, i.uv).rgb;
                // تموج الحرارة (D-076): الصورة تتموج شوي فوق الأشياء الحارة بس (الحمم والنار)، والتوهج نفسه خريطة الحرارة
                float2 uv = i.uv;
                half heat = saturate(dot(bloom, half3(0.5, 0.35, 0.15)) * 1.6);
                float2 hp = i.uv * float2(38, 22) + float2(0, _Time.y * _Haze.y);
                uv += (float2(hazeNoise(hp), hazeNoise(hp + 17.3)) - 0.5) * _Haze.x * heat;
                half3 c = tex2D(_MainTex, uv).rgb;
                c += bloom * _Grade.w;
                c *= _Grade.z;
                // منحنى فيلمي ناعم: يحافظ على الألوان المشبعة ويخلي الساطع يلين بدل ما يحترق أبيض
                c = c / (1 + max(c - 0.85, 0) * 0.42);
                half luma = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(luma.xxx, c, _Grade.x);
                c = (c - 0.5) * _Grade.y + 0.5;
                // صبغة الظلال (جو الملعب: أحمر للنار، أزرق للثلج)، وإضاءات دافية (تدريج منقسم)
                c = lerp(c, c * _Tint.rgb * 1.6, _Tint.a * saturate(1 - luma * 1.5));
                c = lerp(c, c * _Split.rgb * 1.25, _Split.a * smoothstep(0.35, 0.95, luma));
                float2 d = i.uv - 0.5;
                half vig = 1 - _Vignette.x * smoothstep(0.2, 0.2 + _Vignette.y, dot(d, d) * 2.2);
                c *= vig;
                c = lerp(c, _Flash.rgb, _Flash.a);
                // لحظة الصدمة: إطار معكوس عالي التباين (ضربة خارقة، هدف). يحترم إيقاف الاهتزاز
                c = saturate(c);
                half inv = saturate((1 - dot(c, half3(0.3, 0.55, 0.15))) * 1.6 - 0.25);
                c = lerp(c, half3(inv, inv * 0.93, inv * 0.86), _Haze.z);
                return half4(c, 1);
            }
            ENDCG
        }
    }
}
