// صخر بركاني (للمجسمات المبنية في Blender وللمدرجات الصخرية): لون الصخر من الرؤوس (rgb)،
// والشقوق اللي فيها حمم من ألفا الرؤوس (a): تلمع وتنبض. تفاصيل الصخر من ضجيج بإحداثيات العالم (بدون خامات).
Shader "Game/Rock"
{
    Properties
    {
        _CrackColor ("Crack glow", Color) = (1.0, 0.38, 0.06, 1)
        _CrackIntensity ("Crack intensity", Range(0, 6)) = 2.4
        _Detail ("Surface detail", Range(0, 1)) = 0.35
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
            fixed4 _CrackColor;
            half _CrackIntensity, _Detail;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 w : TEXCOORD1; float4 color : COLOR; float fog : TEXCOORD2; };

            float hash(float3 p) { return frac(sin(dot(p, float3(127.1, 311.7, 74.7))) * 43758.5453); }
            float noise(float3 p)
            {
                float3 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1, 0, 0)), f.x), lerp(hash(i + float3(0, 1, 0)), hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0, 0, 1)), hash(i + float3(1, 0, 1)), f.x), lerp(hash(i + float3(0, 1, 1)), hash(i + 1), f.x), f.y), f.z);
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                o.fog = ArenaFogAmount(o.w);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 L = ArenaLightDir();
                float d = noise(i.w * 1.3) * 0.6 + noise(i.w * 4.7) * 0.4;
                float3 albedo = i.color.rgb * (1 - _Detail * 0.5 + d * _Detail);
                // تظليل بدرجتين (نفس ستايل الشخصيات)
                float ndl = dot(n, L);
                float lit = smoothstep(-0.1, 0.25, ndl) * 0.7;
                float3 c = albedo * (ArenaAmbient(n) * 0.75 + lit * _ArenaLightColor.rgb + ArenaUnderGlow(n) * 1.3);
                // الشقوق: ألفا الرؤوس × تفاصيل، وتنبض ببطء وكأن الحمم تمشي فيها
                float pulse = 0.75 + 0.25 * sin(_Time.y * 1.3 + i.w.x * 0.3 + i.w.z * 0.2);
                float crack = saturate(i.color.a * 1.4 - 0.2) * smoothstep(0.35, 0.65, d + i.color.a * 0.4);
                c += _CrackColor.rgb * crack * _CrackIntensity * pulse;
                c = lerp(c, _ArenaFog.rgb, i.fog);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
