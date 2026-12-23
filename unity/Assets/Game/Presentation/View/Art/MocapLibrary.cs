using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Presentation.View.Art
{
    /// <summary>
    /// حركات موشن كابتشر حقيقية للاعبنا (Anderson Rohr, Free mocap pack 05: Soccer، ASSETS.md، D-077).
    /// الحزمة ما تنحفظ في المستودع (رخصتها تمنع نشرها لحالها): CI ينزلها وينقلها لهيكل Footballer وقت البناء
    /// (tools/thirdparty/bake_mocap.sh) في Resources/Characters/FootballerMocap.fbx + FootballerMocapTimings.json.
    /// لو الملفين مو موجودين (نسخة محلية، فرع بدون السر) يرجع null، واللاعب يكمل بحركاته القديمة.
    /// عرض فقط: المحاكاة ما تعرف عنها شي.
    /// </summary>
    public static class MocapLibrary
    {
        private const string ModelPath = "Characters/FootballerMocap";
        private const string TimingsPath = "Characters/FootballerMocapTimings";

        [Serializable]
        private sealed class Entry
        {
            public string name;
            public float length, top, contact, takeoff, land, speed;
        }

        [Serializable]
        private sealed class Timings
        {
            public int fps;
            public Entry[] clips;
        }

        private static bool _loaded;
        private static MoveSet _moves;
        private static readonly Dictionary<string, AnimationClip> Clips = new Dictionary<string, AnimationClip>();

        /// <summary>حركات Footballer مع الموشن كابتشر، أو null لو ما انبنت.</summary>
        public static MoveSet Moves
        {
            get { Load(); return _moves; }
        }

        /// <summary>يضيف المقاطع لمكون Animation حق لاعب (نفس أسماء العظام، فتشتغل عليه مباشرة).</summary>
        public static void AddTo(Animation animation, Dictionary<string, AnimationState> states)
        {
            Load();
            if (_moves == null || animation == null) return;
            foreach (var pair in Clips)
            {
                animation.AddClip(pair.Value, pair.Key);
                var state = animation[pair.Key];
                if (state == null) continue;
                state.wrapMode = WrapMode.ClampForever;
                state.enabled = false;
                states[pair.Key] = state;
            }
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            var json = Resources.Load<TextAsset>(TimingsPath);
            var clips = Resources.LoadAll<AnimationClip>(ModelPath);
            if (json == null || clips == null || clips.Length == 0) return;
            Timings timings;
            try { timings = JsonUtility.FromJson<Timings>(json.text); }
            catch (Exception e) { Debug.LogWarning($"MocapLibrary: bad timings ({e.Message}); stock clips."); return; }
            if (timings?.clips == null) return;

            foreach (var clip in clips)
            {
                if (clip == null || clip.name.StartsWith("__preview__", StringComparison.Ordinal)) continue;
                string name = clip.name;
                int bar = name.LastIndexOf('|');
                if (bar >= 0) name = name.Substring(bar + 1);
                if (!clip.legacy) { Debug.LogWarning($"MocapLibrary: clip {name} is not legacy; skipped."); continue; }
                Clips[name] = clip;
            }
            var byName = new Dictionary<string, Entry>();
            foreach (var e in timings.clips)
                if (e != null && !string.IsNullOrEmpty(e.name) && Clips.ContainsKey(e.name) && e.length > 0f) byName[e.name] = e;

            var m = MoveSet.Footballer.Clone();
            int used = 0;
            if (byName.TryGetValue("Mocap_Shot", out var shot) && shot.contact > shot.top && shot.length > shot.contact)
            {
                m.Kick = shot.name; m.KickTop = Mathf.Max(0.001f, shot.top); m.KickContact = shot.contact; m.KickLength = shot.length;
                used++;
            }
            if (byName.TryGetValue("Mocap_Pass", out var pass) && pass.contact > pass.top && pass.length > pass.contact)
            {
                m.Pass = pass.name; m.PassTop = Mathf.Max(0.001f, pass.top); m.PassContact = pass.contact; m.PassLength = pass.length;
                used++;
            }
            if (byName.TryGetValue("Mocap_Tackle", out var tackle) && tackle.contact > 0f && tackle.length > tackle.contact)
            {
                // التدخل: اندفاعة القدم من مقطع الدفاع بدل لكمة Quaternius، واللمسة على إطار الإصابة في المحاكاة
                m.Punch = tackle.name; m.PunchImpact = tackle.contact; m.PunchLength = tackle.length; m.RealHit = true;
                used++;
            }
            var celebrations = new List<string>();
            var lengths = new List<float>();
            for (int i = 1; i <= 3; i++)
                if (byName.TryGetValue("Mocap_Celebrate" + i, out var c)) { celebrations.Add(c.name); lengths.Add(c.length); }
            if (celebrations.Count > 0) { m.Celebrations = celebrations.ToArray(); m.CelebrationLengths = lengths.ToArray(); used++; }
            if (byName.TryGetValue("Mocap_SaveL", out var left) && byName.TryGetValue("Mocap_SaveR", out var right)
                && left.land > left.takeoff && left.length > left.land)
            {
                m.SaveLeft = left.name; m.SaveRight = right.name;
                m.SaveTakeoff = left.takeoff; m.SaveLand = left.land; m.SaveLength = left.length;
                used++;
            }
            if (byName.TryGetValue("Mocap_Dribble", out var carry) && carry.speed > 0.5f)
            {
                m.Carry = carry.name; m.CarryCycle = carry.length; m.CarrySpeed = carry.speed;
                used++;
            }
            if (used == 0) { Clips.Clear(); return; }
            _moves = m;
            Debug.Log($"MocapLibrary: {Clips.Count} mocap clips ({used} move groups) at {timings.fps} fps.");
        }
    }
}
