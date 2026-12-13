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
            var m = new Material(Find(shader)) { color = color };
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
