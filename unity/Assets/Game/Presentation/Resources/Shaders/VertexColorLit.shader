// للمجسمات المدمجة الكبيرة (المدرجات، الجمهور، الأعمدة): اللون في الرؤوس، ومسودة واحدة لآلاف القطع.
// الجمهور يهتز: uv.x = مرحلة عشوائية لكل مشجع، uv.y = 1 للمشجع و0 للثابت. _Cheer يرفع الحماس (بعد الهدف).
Shader "Game/VertexColorLit"
{
    Properties
    {
        _Cheer ("Cheer", Range(0, 1)) = 0
        _Emission ("Emission", Range(0, 2)) = 0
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
            #include "ArenaLighting.cginc"
            half _Cheer, _Emission;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; fixed4 color : COLOR; float fog : TEXCOORD1; };
            v2f vert (appdata v)
            {
                v2f o;
                float t = _Time.y * lerp(2.2, 9.0, _Cheer) + v.uv.x * 6.2831;
                float bob = (sin(t) * 0.5 + 0.5) * lerp(0.05, 0.35, _Cheer) * v.uv.y;
                v.vertex.y += bob;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.color = v.color;
                float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.fog = ArenaFogAmount(wp);
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 L = ArenaLightDir();
                float3 n = normalize(i.n);
                float lit = saturate(dot(n, L));
                float3 c = i.color.rgb * (ArenaAmbient(n) * 0.9 + lit * 0.5 * _ArenaLightColor.rgb + ArenaUnderGlow(n)) + i.color.rgb * _Emission;
                c = lerp(c, _ArenaFog.rgb, i.fog);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
