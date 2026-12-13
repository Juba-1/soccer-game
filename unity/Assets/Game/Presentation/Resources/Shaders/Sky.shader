// سماء متدرجة حول الملعب (على كرة كبيرة من الداخل). الكلاسيكي: ليل مع وهج الأضواء قرب الأفق.
// ملعب النار: سماء حمرا غامقة، دخان يمشي (_Clouds)، ووهج برتقالي من الحمم تحت (_GlowColor).
Shader "Game/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.03, 0.04, 0.09, 1)
        _Horizon ("Horizon", Color) = (0.16, 0.2, 0.33, 1)
        _GlowColor ("Horizon glow", Color) = (0, 0, 0, 1)
        _Clouds ("Smoke amount", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Background" "Queue" = "Background" }
        Cull Front
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Top, _Horizon, _GlowColor;
            half _Clouds;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 d : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.d = v.vertex.xyz; return o; }

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += noise(p) * a; p *= 2.03; a *= 0.5; } return s; }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.d);
                float y = d.y;
                float3 c = lerp(_Horizon.rgb, _Top.rgb, saturate(y * 2.2));
                c += _Horizon.rgb * 0.6 * pow(saturate(1 - abs(y) * 4), 3);
                c += _GlowColor.rgb * pow(saturate(1 - abs(y - 0.02) * 3.5), 2.5);
                if (_Clouds > 0)
                {
                    // دخان: ضجيج على اتجاه السماء (زاوية حول المحور + الارتفاع)، يمشي ببطء
                    float2 uv = float2(atan2(d.z, d.x) * 3.0, y * 9.0) + float2(_Time.y * 0.03, -_Time.y * 0.05);
                    float smoke = smoothstep(0.35, 0.85, fbm(uv));
                    float band = saturate(1 - abs(y - 0.18) * 3.0);
                    float3 lit = lerp(float3(0.05, 0.02, 0.02), _GlowColor.rgb * 0.8, saturate(1 - y * 3));
                    c = lerp(c, lit, smoke * band * _Clouds);
                }
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
