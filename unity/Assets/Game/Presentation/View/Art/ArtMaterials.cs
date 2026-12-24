using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// مواد الفن من شيدراتنا (Resources/Shaders). كل شيدر يتحمل مرة، وكل لون له مادة وحدة مشتركة.
    /// شيدرات Unity الافتراضية تنحذف من نسخة الويب، فما نستخدمها.
    /// </summary>
    public static class ArtMaterials
    {
        public const string Toon = "Game/CharacterToon";
        public const string Pitch = "Game/Pitch";
        public const string Ball = "Game/Ball";
        public const string Net = "Game/Net";
        public const string VertexColor = "Game/VertexColorLit";
        public const string Unlit = "Game/Unlit";
        public const string Sky = "Game/Sky";
        public const string Lit = "Game/PrototypeLit";
        public const string Rock = "Game/Rock";
        public const string Lava = "Game/Lava";
        public const string Flame = "Game/Flame";

        private static readonly Dictionary<string, Shader> Shaders = new Dictionary<string, Shader>();
        private static readonly Dictionary<(string, Color), Material> Shared = new Dictionary<(string, Color), Material>();
        private static readonly Dictionary<(TeamKit, int, Color), Material> Uniforms = new Dictionary<(TeamKit, int, Color), Material>();
        private static readonly Dictionary<(int, Color), Material> Surfaces = new Dictionary<(int, Color), Material>();

        /// <summary>نوع السطح في CharacterToon (_Surface): يفرق الإضاءة واللمعة بين القماش والجلد والشعر والأحذية والعين.</summary>
        public static int SurfaceFor(string part)
        {
            if (part.StartsWith("Fx", System.StringComparison.Ordinal)) return KitPalette.SurfaceFor(part);   // قطع الشخصيات (D-081)
            if (part.StartsWith("Skin", System.StringComparison.Ordinal)) return 1;
            if (part.StartsWith("Hair", System.StringComparison.Ordinal) || part.StartsWith("Eyebrows", System.StringComparison.Ordinal)) return 2;
            if (part.StartsWith("Boots", System.StringComparison.Ordinal)) return 3;
            if (part.StartsWith("Eye", System.StringComparison.Ordinal)) return 4;
            return 0;
        }

        // القميص والجوارب يقرآن إحداثيات ثابتة من استيراد المجسم. الأرقام فقط تختلف بين لاعبي الفريق.
        public static Material Athlete(TeamKit kit, bool keeper, string part, Color color)
        {
            int garment = part.StartsWith("Shirt", System.StringComparison.Ordinal) ? (keeper ? 2 : 1)
                        : part.StartsWith("Socks", System.StringComparison.Ordinal) ? 3 : 0;
            if (garment == 0)
            {
                int surface = SurfaceFor(part);
                if (Surfaces.TryGetValue((surface, color), out var plain)) return plain;
                plain = Create(Toon, color);
                plain.SetFloat("_Surface", surface);
                Surfaces[(surface, color)] = plain;
                return plain;
            }
            var key = (kit, garment, color);
            if (Uniforms.TryGetValue(key, out var material)) return material;
            material = Create(Toon, color);
            material.SetFloat("_Garment", kit.Element == TeamElement.Wind ? garment : kit.Element == TeamElement.Ice ? garment + 10 : -garment);   // الثلج: +10 (D-080)
            material.SetColor("_Trim", keeper ? kit.KeeperShorts : kit.Trim);
            Uniforms[key] = material;
            return material;
        }

        public static Shader Find(string name)
        {
            if (Shaders.TryGetValue(name, out var s)) return s;
            s = Shader.Find(name);
            if (s == null) Debug.LogError($"ArtMaterials: shader '{name}' not found in build.");
            Shaders[name] = s;
            return s;
        }

        /// <summary>مادة جديدة خاصة (لما تتغير قيمها وقت التشغيل).</summary>
        public static Material Create(string shader, Color color)
        {
            var m = new Material(Find(shader));
            if (m.HasProperty("_Color")) m.color = color;
            // الجوال: نسخة الشيدر الأخف (Pitch و CharacterToon فيهم _LOW)
            if (Game.Presentation.Match.DeviceTier.Low)
            {
                m.EnableKeyword("_LOW");
                if (shader == Toon) m.SetFloat("_Outline", 1.65f);   // شاشة الجوال أصغر: خط أنحف
            }
            return m;
        }

        /// <summary>مادة مشتركة لنفس الشيدر واللون (ثابتة).</summary>
        public static Material Get(string shader, Color color)
        {
            if (Shared.TryGetValue((shader, color), out var m)) return m;
            m = Create(shader, color);
            Shared[(shader, color)] = m;
            return m;
        }
    }
}
