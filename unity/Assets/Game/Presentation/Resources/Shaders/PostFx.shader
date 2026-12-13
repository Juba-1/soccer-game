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
            half4 frag (v2f i) : SV_Target
            {
                half3 c = tex2D(_MainTex, i.uv).rgb;
                half3 bloom = tex2D(_BloomTex, i.uv).rgb;
                c += bloom * _Grade.w;
                c *= _Grade.z;
                // تعريض ناعم (يمنع الاحتراق الأبيض ويحافظ على الألوان المشبعة)
                c = c / (1 + max(c - 1, 0) * 0.35);
                half luma = dot(c, half3(0.2126, 0.7152, 0.0722));
                c = lerp(luma.xxx, c, _Grade.x);
                c = (c - 0.5) * _Grade.y + 0.5;
                // صبغة الظلال (جو الملعب: أحمر للنار، أزرق للثلج)
                c = lerp(c, c * _Tint.rgb * 1.6, _Tint.a * saturate(1 - luma * 1.5));
                float2 d = i.uv - 0.5;
                half vig = 1 - _Vignette.x * smoothstep(0.2, 0.2 + _Vignette.y, dot(d, d) * 2.2);
                c *= vig;
                c = lerp(c, _Flash.rgb, _Flash.a);
                return half4(saturate(c), 1);
            }
            ENDCG
        }
    }
}
