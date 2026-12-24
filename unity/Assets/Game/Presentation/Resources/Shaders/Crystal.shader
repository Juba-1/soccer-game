// بلورات الجليد اللي تطلع من الأرض ورا التسديدة الخارقة لفريق الثلج (D-080). عرض فقط.
// المجسم يبنيه CrystalField: أوجه مسطحة (نورمال لكل وجه)، وuv: x = الارتفاع في البلورة (0 تحت، 1 الرأس)، y = رقم عشوائي للوجه.
// uv2 = إحداثيات مثلث (barycentric) للحواف البيضا، والقطر بين مثلثي الوجه الواحد مخفي.
// لون الرأس: r = وميض أبيض (لحظة الطلوع والتكسر)، a = الظهور (يختفي وقت التكسر).
Shader "Game/Crystal"
{
    Properties
    {
        _Deep ("Deep ice", Color) = (0.08, 0.36, 0.82, 1)
        _Pale ("Pale ice", Color) = (0.72, 0.94, 1, 1)
        _Edge ("Edge glow", Color) = (0.9, 0.98, 1, 1)
        _Glow ("Cold glow (bloom)", Range(0, 3)) = 1.35
        _Opacity ("Body opacity", Range(0, 1)) = 0.72
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "ArenaLighting.cginc"
            fixed4 _Deep, _Pale, _Edge;
            half _Glow, _Opacity;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float3 bary : TEXCOORD1; };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; float2 uv : TEXCOORD2; float3 bary : TEXCOORD3; float4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                o.bary = v.bary;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.n);
                float3 view = normalize(_WorldSpaceCameraPos - i.wp);
                float3 L = ArenaLightDir();
                float h = i.uv.x;
                // جسم البلورة: أزرق عميق تحت ويفتح للرأس، وكل وجه بدرجة مختلفة شوي (يبان مقصوص)
                float facet = 0.78 + 0.4 * i.uv.y;
                float3 body = lerp(_Deep.rgb, _Pale.rgb, smoothstep(0.0, 0.95, h)) * facet;
                float ndl = dot(n, L);
                body *= 0.62 + 0.48 * saturate(ndl * 0.5 + 0.5);
                // لمعة حادة على الوجه اللي يعكس الضوء، وحافة باردة (فرينل)
                float3 r = reflect(-L, n);
                float spec = smoothstep(0.82, 0.96, saturate(dot(r, view)));
                float fres = pow(1 - saturate(dot(n, view)), 2.0);
                // حواف الأوجه: خط أبيض رفيع (القطر بين مثلثي الوجه مخفي من البناء)
                float e = min(i.bary.x, min(i.bary.y, i.bary.z));
                float w = fwidth(e) * 1.2 + 1e-4;
                float edge = 1 - smoothstep(0.0, w * 1.6 + 0.02, e);
                float3 c = body + _Pale.rgb * fres * 0.65 + _ArenaLightColor.rgb * spec * 0.9;
                c = lerp(c, _Edge.rgb * (1.0 + _Glow * 0.6), edge * 0.85);
                // وهج بارد من القاعدة (يلقطه التوهج بعد الرسم)
                c += _Pale.rgb * _Glow * 0.35 * (1 - smoothstep(0.0, 0.35, h));
                c = lerp(c, _Edge.rgb * (1.2 + _Glow * 0.5), i.color.r * 0.7);
                float alpha = saturate(_Opacity + fres * 0.25 + edge * 0.5 + spec * 0.4);
                return fixed4(c, alpha * i.color.a);
            }
            ENDCG
        }
    }
}
