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
        _Ridge ("Distant volcanic ridges (fire arena)", Range(0, 1)) = 0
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
            half _Clouds, _Ridge;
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
                if (_Ridge > 0)
                {
                    // أفق بركاني (D-076): سلسلة جبال بعيدة سودا، حافتها تلمع من وهج الحمم، وعروق حمم نازلة منها.
                    // بدل سواد فاضي فوق المدرجات. الضباب الأحمر بين الجبال يبين العمق.
                    float az = atan2(d.z, d.x);
                    float ridge = 0.03 + 0.07 * fbm(float2(az * 2.4, 3.1)) + 0.06 * pow(noise(float2(az * 0.95, 7.7)), 3);
                    float far = 0.02 + 0.05 * fbm(float2(az * 4.1 + 9.0, 1.3));
                    float3 haze = lerp(_GlowColor.rgb * 0.55, _Horizon.rgb, 0.4);
                    float back = 1 - smoothstep(far - 0.003, far + 0.003, y);
                    c = lerp(c, haze * 0.55 + float3(0.04, 0.015, 0.02), back * _Ridge);
                    float front = 1 - smoothstep(ridge - 0.003, ridge + 0.003, y);
                    float rimGlow = saturate(1 - (ridge - y) * 28);
                    float3 rock = float3(0.035, 0.018, 0.024) + _GlowColor.rgb * (0.35 * rimGlow * rimGlow + 0.06);
                    float vein = smoothstep(0.93, 1.0, 1 - abs(noise(float2(az * 38.0, y * 55.0)) * 2 - 1)) * smoothstep(0.0, 0.04, ridge - y);
                    rock += _GlowColor.rgb * vein * 1.6 * (0.7 + 0.3 * sin(_Time.y * 1.2 + az * 9.0));
                    c = lerp(c, rock, front * _Ridge);
                }
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
