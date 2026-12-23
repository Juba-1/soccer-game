// شعلة نار على مستطيل يلف لوجه الكاميرا (حول المحور الرأسي): ضجيج يطلع لفوق ويتشكل لسان نار.
// تنجمع (Additive) وتطلع فوق 1 عشان التوهج يلقطها. للمشاعل وأعمدة النار.
// المجسم مستطيل من -0.5..0.5 في xy، والمكان والحجم من تحويل الكائن.
Shader "Game/Flame"
{
    Properties
    {
        _Core ("Core", Color) = (1, 0.92, 0.6, 1)
        _Edge ("Edge", Color) = (1, 0.28, 0.02, 1)
        _Intensity ("Intensity", Range(0, 6)) = 2.2
        _Speed ("Speed", Range(0, 4)) = 1.6
        _Seed ("Seed", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Blend One One
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            fixed4 _Core, _Edge;
            half _Intensity, _Speed, _Seed;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { float s = 0, a = 0.5; for (int k = 0; k < 4; k++) { s += noise(p) * a; p *= 2.1; a *= 0.5; } return s; }

            v2f vert (appdata v)
            {
                v2f o;
                // لوحة تلف حول المحور الرأسي لوجه الكاميرا
                float3 center = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float sx = length(unity_ObjectToWorld._m00_m10_m20), sy = length(unity_ObjectToWorld._m01_m11_m21);
                float3 toCam = _WorldSpaceCameraPos - center; toCam.y = 0;
                float3 right = normalize(cross(float3(0, 1, 0), toCam + float3(1e-4, 0, 0)));
                float3 w = center + right * v.vertex.x * sx + float3(0, 1, 0) * (v.vertex.y + 0.5) * sy;
                o.pos = mul(UNITY_MATRIX_VP, float4(w, 1));
                o.uv = float2(v.vertex.x + 0.5, v.vertex.y + 0.5);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * _Speed + _Seed * 13.7;
                float n = fbm(float2(uv.x * 3.0 + _Seed, uv.y * 2.2 - t));
                float n2 = fbm(float2(uv.x * 6.0 - _Seed, uv.y * 4.0 - t * 1.7));
                // شكل اللسان: عريض تحت، يضيق فوق، والضجيج يقطعه
                float x = (uv.x - 0.5) * 2 + (n - 0.5) * 0.9 * uv.y;
                float width = lerp(0.85, 0.05, pow(uv.y, 0.8));
                float shape = saturate(1 - abs(x) / max(width, 1e-3));
                float body = shape * saturate((1 - uv.y) * 1.6 + n2 * 0.6 - 0.35);
                body = smoothstep(0.05, 0.6, body);
                float core = smoothstep(0.45, 0.95, body) * (1 - uv.y);
                float3 c = lerp(_Edge.rgb, _Core.rgb, core) * body * _Intensity;
                c *= saturate(uv.y * 8);   // حافة ناعمة تحت
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
