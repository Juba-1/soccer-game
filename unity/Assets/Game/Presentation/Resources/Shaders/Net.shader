// شبكة المرمى: خيوط مربعات مرسومة من الإحداثيات، والفراغات شفافة (alpha test). وجهين.
Shader "Game/Net"
{
    Properties
    {
        _Color ("Color", Color) = (0.95, 0.95, 0.95, 1)
        _Cell ("Cell size (m)", Float) = 0.18
        _Thick ("Thread width (0..0.5)", Float) = 0.07
    }
    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; float _Cell, _Thick;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                // uv بالأمتار (الشبكة يبنيها الكود كذا)، فالمربعات نفس الحجم على كل الأوجه
                float2 g = abs(frac(i.uv / _Cell) - 0.5);
                float d = 0.5 - max(g.x, g.y);
                float w = fwidth(i.uv.x / _Cell) + fwidth(i.uv.y / _Cell);
                float threadMask = 1 - smoothstep(_Thick - w * 0.5, _Thick + w * 0.5, d);
                clip(threadMask - 0.5);
                return fixed4(_Color.rgb * 0.92, 1);
            }
            ENDCG
        }
    }
}
