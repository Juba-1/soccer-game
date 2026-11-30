// شيدر النموذج الأولي: لون واحد + إضاءة بسيطة من اتجاه ثابت.
// موجود في مجلد Resources عشان يدخل البناء دائماً (شيدرات Unity الافتراضية تنحذف من نسخة الويب).
// ما يعتمد على أي إضاءة في المشهد، فالشكل نفسه على كل جهاز. يتبدل لما يتقرر الستايل الفني.
Shader "Game/PrototypeLit"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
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

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 worldNormal : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldNormal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                const float3 lightDir = normalize(float3(-0.4, 1.0, -0.6));
                const float ambient = 0.45;
                float diffuse = saturate(dot(normalize(i.worldNormal), lightDir));
                return fixed4(_Color.rgb * (ambient + (1.0 - ambient) * diffuse), 1.0);
            }
            ENDCG
        }
    }
}
