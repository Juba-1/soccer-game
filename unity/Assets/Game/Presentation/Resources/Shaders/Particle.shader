// جزيئات المؤثرات (ParticleSystem وTrailRenderer): لون الجزيء من الرؤوس، والشكل يترسم رياضياً بدون خامات.
// _Shape: 0 = نقطة ناعمة (توهج، شرار، غبار)، 1 = حلقة (موجة صدمة)، 2 = نجمة ضربة، 3 = خط (أثر وسرعة، التلاشي من ألوان الأثر)، 4 = شق أرض.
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
