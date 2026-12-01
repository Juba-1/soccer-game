// شيدر الشخصيات: تظليل كرتوني بدرجتين + إضاءة حافة + ضوء سماء/أرض، بنفس اتجاه ضوء الملعب.
// ما يعتمد على أضواء المشهد (الشكل نفسه على كل جهاز). في Resources عشان يدخل نسخة الويب دائماً.
// _Flash: وميض أبيض عند الضربة (0..1)، تحكمه طبقة العرض.
Shader "Game/CharacterToon"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Flash ("Flash", Range(0, 1)) = 0
        _RimColor ("Rim", Color) = (1, 0.97, 0.9, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _RimColor;
            half _Flash;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 v : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.v = normalize(WorldSpaceViewDir(v.vertex));
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                const float3 L = normalize(float3(-0.4, 1.0, -0.6));
                float3 n = normalize(i.n);
                float ndl = dot(n, L);
                // درجتين مع حافة ناعمة بينهم (ستايل كرتوني نظيف)
                float lit = smoothstep(-0.05, 0.12, ndl) * 0.55 + smoothstep(0.55, 0.7, ndl) * 0.15;
                float3 sky = float3(0.55, 0.6, 0.72), ground = float3(0.3, 0.32, 0.26);
                float3 ambient = lerp(ground, sky, n.y * 0.5 + 0.5) * 0.55;
                float3 c = _Color.rgb * (ambient + lit);
                float rim = pow(1.0 - saturate(dot(n, normalize(i.v))), 3.0) * saturate(ndl + 0.6);
                c += _RimColor.rgb * rim * 0.35;
                c = lerp(c, float3(1, 1, 1), _Flash);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
