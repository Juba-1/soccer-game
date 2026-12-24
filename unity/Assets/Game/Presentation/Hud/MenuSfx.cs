using Game.Presentation.Match;
using UnityEngine;

namespace Game.Presentation.Hud
{
    /// <summary>
    /// أصوات القوائم مولدة بالكود (مثل MatchAudio، بدون ملفات): نقرة التنقل، تأكيد، رجوع، تثبيت الشخصية،
    /// وضربة شاشة المواجهة. تحترم مفتاح الصوت في الإعدادات. على الويب الصوت يشتغل بعد أول ضغطة (سياسة المتصفح).
    /// </summary>
    internal static class MenuSfx
    {
        public enum Cue { Move, Confirm, Back, Lock, Slam, Error }

        private const int Rate = 44100;
        private static AudioSource _source;
        private static AudioClip[] _clips;

        public static void Play(Cue cue, float volume = 1f)
        {
            if (!GameSession.Sound) return;
            if (_source == null)
            {
                var go = new GameObject("MenuSfx") { hideFlags = HideFlags.HideAndDontSave };
                Object.DontDestroyOnLoad(go);
                _source = go.AddComponent<AudioSource>();
                _source.playOnAwake = false;
                _source.spatialBlend = 0f;
                _source.ignoreListenerPause = true;
            }
            if (_clips == null)
            {
                _clips = new AudioClip[6];
                for (int i = 0; i < _clips.Length; i++) _clips[i] = Make((Cue)i);
            }
            _source.PlayOneShot(_clips[(int)cue], volume * 0.55f);
        }

        private static AudioClip Make(Cue cue)
        {
            float len = cue switch { Cue.Move => 0.05f, Cue.Confirm => 0.16f, Cue.Back => 0.12f, Cue.Lock => 0.32f, Cue.Slam => 0.9f, _ => 0.18f };
            int n = Mathf.CeilToInt(len * Rate);
            var data = new float[n];
            var rnd = new System.Random(17 + (int)cue);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, u = t / len;
                float s = 0f;
                switch (cue)
                {
                    case Cue.Move:      // نقرة خشبية قصيرة
                        s = Mathf.Sin(2f * Mathf.PI * 1850f * t) * Mathf.Exp(-t * 90f) * 0.6f;
                        break;
                    case Cue.Confirm:   // صعود نغمتين
                        float f = u < 0.4f ? 660f : 990f;
                        s = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.35f * Mathf.Sin(2f * Mathf.PI * f * 2f * t)) * Mathf.Exp(-u * 3.5f) * 0.45f;
                        break;
                    case Cue.Back:      // نزول
                        s = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(620f, 330f, u) * t) * Mathf.Exp(-u * 4f) * 0.45f;
                        break;
                    case Cue.Lock:      // تثبيت: ضربة + رنين معدني
                        float noise = (float)(rnd.NextDouble() * 2 - 1);
                        lp += (noise - lp) * 0.25f;
                        s = lp * Mathf.Exp(-t * 45f) * 0.9f
                          + (Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.3f) * Mathf.Exp(-u * 5f) * 0.4f;
                        break;
                    case Cue.Slam:      // ضربة شاشة المواجهة: طبل منخفض + هسهسة نار/ثلج
                        float n2 = (float)(rnd.NextDouble() * 2 - 1);
                        lp += (n2 - lp) * 0.08f;
                        float boom = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 45f, Mathf.Sqrt(u)) * t) * Mathf.Exp(-u * 5f);
                        s = boom * 0.95f + lp * Mathf.Exp(-u * 3f) * 0.8f + n2 * Mathf.Exp(-t * 60f) * 0.3f;
                        break;
                    case Cue.Error:
                        s = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 180f * t)) * Mathf.Exp(-u * 6f) * 0.25f;
                        break;
                }
                float fade = Mathf.Clamp01((len - t) * 200f) * Mathf.Clamp01(t * 2000f);
                data[i] = Mathf.Clamp(s * fade, -1f, 1f);
            }
            var clip = AudioClip.Create("Menu " + cue, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
