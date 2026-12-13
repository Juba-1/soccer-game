// إضاءة الملعب المشتركة: كل شيدر يقرأها من هنا، والقيم تجي من ArenaTheme (Presentation/View/Art).
// كذا كل ملعب (كلاسيكي، نار، ثلج...) يغير جو الإضاءة كله من مكان واحد بدون ما نلمس الشيدرات.
#ifndef GAME_ARENA_LIGHTING
#define GAME_ARENA_LIGHTING

float4 _ArenaLightDir;    // xyz: اتجاه الضوء الرئيسي (للضوء)
float4 _ArenaLightColor;  // rgb: لون الضوء الرئيسي وقوته
float4 _ArenaSky;         // rgb: الإضاءة المحيطة من فوق
float4 _ArenaGround;      // rgb: الإضاءة المحيطة من تحت (انعكاس الأرض)
float4 _ArenaRim;         // rgb: لون إضاءة الحافة، a: قوتها
float4 _ArenaFog;         // rgb: لون الضباب، a: قوته
float4 _ArenaGlow;        // rgb: وهج من تحت (الحمم مثلاً)، a: قوته

float3 ArenaLightDir() { return normalize(_ArenaLightDir.xyz + float3(0, 1e-4, 0)); }

float3 ArenaAmbient(float3 n) { return lerp(_ArenaGround.rgb, _ArenaSky.rgb, n.y * 0.5 + 0.5); }

// وهج من تحت: يضرب الأسطح اللي وجهها للأسفل أو للجنب (مثل ضوء الحمم على الشخصيات)
float3 ArenaUnderGlow(float3 n) { return _ArenaGlow.rgb * _ArenaGlow.a * saturate(0.6 - n.y * 0.8); }

float ArenaFogAmount(float3 worldPos)
{
    return saturate((length(worldPos - _WorldSpaceCameraPos) - 35) / 90) * _ArenaFog.a;
}

#endif
