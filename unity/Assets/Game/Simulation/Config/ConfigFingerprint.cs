using System;
using System.Reflection;
using Game.Simulation.Core;

namespace Game.Simulation.Config
{
    /// <summary>
    /// بصمة كل أرقام المباراة. الجهازين في الأونلاين (والخادم) يتبادلونها قبل البداية:
    /// أي فرق في رقم واحد = المباراة بتفترق، فنرفض الاتصال بدل ما نكتشفه بعد دقيقة (D-052).
    /// تمشي على كل الحقول بالانعكاس مرتبة بالاسم، فأي حقل جديد في MatchConfig يدخل تلقائياً.
    /// </summary>
    public static class ConfigFingerprint
    {
        public static ulong Compute(MatchConfig config)
        {
            var h = new StateHasher();
            Add(ref h, config, 0);
            return h.Value;
        }

        private static void Add(ref StateHasher h, object value, int depth)
        {
            if (depth > 8) throw new InvalidOperationException("Config nesting too deep.");
            switch (value)
            {
                case null: h.Add(-1); return;
                case Fixed f: h.Add(f); return;
                case FixedVector2 v: h.Add(v); return;
                case int i: h.Add(i); return;
                case bool b: h.Add(b); return;
                case Array a:
                    h.Add(a.Length);
                    foreach (object item in a) Add(ref h, item, depth + 1);
                    return;
            }
            var type = value.GetType();
            if (!type.IsClass) throw new InvalidOperationException($"Unsupported config field type {type.Name}.");
            var fields = type.GetFields(BindingFlags.Public | BindingFlags.Instance);
            Array.Sort(fields, (x, y) => string.CompareOrdinal(x.Name, y.Name));
            h.Add(fields.Length);
            foreach (var field in fields)
            {
                AddName(ref h, field.Name);
                Add(ref h, field.GetValue(value), depth + 1);
            }
        }

        /// <summary>اسم الحقل يدخل البصمة (حرف حرف، مستقل عن GetHashCode اللي يختلف بين الأجهزة).</summary>
        private static void AddName(ref StateHasher h, string name)
        {
            h.Add(name.Length);
            for (int i = 0; i < name.Length; i++) h.Add(name[i]);
        }
    }
}
