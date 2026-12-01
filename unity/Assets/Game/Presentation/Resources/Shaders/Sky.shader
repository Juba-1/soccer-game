// سماء ليلية متدرجة مع وهج الأضواء قرب الأفق. ترتسم على كرة كبيرة حول الملعب (من الداخل).
Shader "Game/Sky"
{
    Properties
    {
        _Top ("Top", Color) = (0.03, 0.04, 0.09, 1)
        _Horizon ("Horizon", Color) = (0.16, 0.2, 0.33, 1)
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
            fixed4 _Top, _Horizon;
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 d : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.d = v.vertex.xyz; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float y = normalize(i.d).y;
                float3 c = lerp(_Horizon.rgb, _Top.rgb, saturate(y * 2.2));
                c += _Horizon.rgb * 0.6 * pow(saturate(1 - abs(y) * 4), 3);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
