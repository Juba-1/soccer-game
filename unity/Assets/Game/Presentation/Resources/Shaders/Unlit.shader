// لون بدون إضاءة، مع شفافية اختيارية وتدرج دائري (للظلال تحت اللاعبين، والأضواء، والهالات).
// _Radial = 1: الشفافية تخف من النص للحافة (ظل ناعم أو بقعة ضوء).
Shader "Game/Unlit"
{
    Properties
    {
        _Color ("Color", Color) = (1, 1, 1, 1)
        _Radial ("Radial falloff", Range(0, 1)) = 0
        _Ring ("Ring (0 = filled disc)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Color; half _Radial, _Ring;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert (appdata v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; return o; }
            fixed4 frag (v2f i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2;
                float a = _Color.a;
                float soft = 1 - smoothstep(0.0, 1.0, r);
                a *= lerp(1, soft * soft, _Radial);
                // حلقة: شفاف في النص، وحافة واضحة قرب الطرف
                float ring = smoothstep(_Ring - 0.12, _Ring, r) * (1 - smoothstep(0.92, 1.0, r));
                a *= lerp(1, ring, step(0.001, _Ring));
                a *= 1 - step(1.0, r) * step(0.001, _Radial + _Ring);
                return fixed4(_Color.rgb, a);
            }
            ENDCG
        }
    }
}
