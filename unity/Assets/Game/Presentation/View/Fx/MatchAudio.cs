using System;
using Game.Simulation.State;
using Game.Presentation.Match;
using UnityEngine;

namespace Game.Presentation.View.Fx
{
    /// <summary>Original, locally synthesized cues. Reads completed ticks only and never owns match timing.</summary>
    internal sealed class MatchAudio
    {
        private enum Cue { Pass, Drive, Super, Glove, Check, Sweep, Turn, Start, Finish, Goal, Ready, Roar }
        private const int Rate = 24000;
        private const double Tau = Math.PI * 2;
        private static AudioClip[] bank;
        private static int users;
        private readonly AudioSource[] voices = new AudioSource[10];
        private readonly AudioSource crowd;
        private readonly int[] actionTicks;
        private readonly float halfLength;
        private int voice, lastTick, kicker = -1, lastKind, lastCarrier = -1;
        private int whistlePeriod = -1, lastImpact = -100, lastMove = -100;
        private MatchPhase phase = MatchPhase.Playing;
        private bool special, suspended;
        private float swell;

        public MatchAudio(Camera camera, Transform parent, int players, float fieldLength)
        {
            if (!camera.TryGetComponent<AudioListener>(out _)) camera.gameObject.AddComponent<AudioListener>();
            halfLength = fieldLength;
            actionTicks = new int[players];
            if (bank == null)
            {
                bank = new AudioClip[(int)Cue.Roar + 1];
                for (int i = 0; i < bank.Length; i++) bank[i] = Synthesize((Cue)i);
            }
            users++;
            var bus = new GameObject("Match audio");
            bus.transform.SetParent(parent, false);
            for (int i = 0; i < voices.Length; i++) voices[i] = Source(bus);
            crowd = Source(bus);
            crowd.loop = true;
            crowd.clip = bank[(int)Cue.Roar];
            crowd.volume = 0f;
            crowd.Play();
        }

        public void Dispose()
        {
            // الأصوات تنصنع مرة وحدة وتبقى طول تشغيل اللعبة: صنعها من جديد مع كل مباراة يعلّق الجوال
            users = System.Math.Max(0, users - 1);
        }

        private static AudioSource Source(GameObject bus)
        {
            var source = bus.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            return source;
        }

        public void Update(MatchState state, bool pause, float dt)
        {
            bool quiet = pause || !GameSession.Sound;
            if (suspended != quiet)
            {
                suspended = quiet;
                foreach (var v in voices) if (quiet) v.Stop();
                if (quiet) crowd.Pause(); else crowd.UnPause();
            }
            var b = state.Ball;
            float x = b.Position.X.ToFloat();
            float threat = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(halfLength * .48f, halfLength, Mathf.Abs(x)));
            if (!quiet)
            {
                swell = Mathf.MoveTowards(swell, 0f, dt * .35f);
                float volume = state.Phase == MatchPhase.FullTime ? .12f : .085f + threat * .11f + swell * .43f;
                crowd.volume = Mathf.Lerp(crowd.volume, volume, 1f - Mathf.Exp(-dt * 5f));
            }
            int t = state.Tick;
            if (t == lastTick && t != 0) return;
            bool reset = t < lastTick;
            lastTick = t;
            if (reset)
            {
                Array.Clear(actionTicks, 0, actionTicks.Length);
                lastImpact = lastMove = t - 100;
                phase = state.Phase;
                kicker = b.LastKicker;
                whistlePeriod = state.Period;
            }

            if (state.Phase == MatchPhase.Kickoff && whistlePeriod != state.Period)
            {
                whistlePeriod = state.Period;
                Play(Cue.Start, .34f);
            }
            if (state.Phase == MatchPhase.GoalScored && phase != state.Phase)
            {
                swell = 1f;
                Play(Cue.Goal, .76f);
            }
            if (state.Phase == MatchPhase.FullTime && phase != state.Phase) Play(Cue.Finish, .43f);
            phase = state.Phase;

            if (state.Phase == MatchPhase.Playing || state.Phase == MatchPhase.Kickoff)
            {
                if (!b.IsCarried && b.LastKicker >= 0 && b.LastKickKind != BallState.KickNone &&
                    (kicker != b.LastKicker || lastCarrier >= 0 || lastKind != b.LastKickKind))
                {
                    bool shot = b.LastKickKind == BallState.KickShot;
                    bool big = b.SpecialShot != BallState.SpecialNone;
                    Play(big ? Cue.Super : shot ? Cue.Drive : Cue.Pass, big ? .8f : shot ? .77f : .55f, x, .96f + t % 7 * .013f);
                    if (shot) swell = Mathf.Max(swell, .27f);
                }
                if (lastKind == BallState.KickShot && kicker >= 0 && b.LastKicker < 0 &&
                    ((b.IsCarried && state.Players[b.CarrierIndex].IsGoalkeeper) ||
                     (!b.IsCarried && Mathf.Abs(x) > halfLength - 6f)))
                {
                    Play(Cue.Glove, .63f, x);
                    swell = .58f;
                }
                if (state.Specials.KillerActive && !special) Play(Cue.Ready, .46f);
                for (int i = 0; i < state.Players.Length; i++)
                {
                    var p = state.Players[i];
                    if (p.ActionStartTick <= actionTicks[i]) continue;
                    actionTicks[i] = p.ActionStartTick;
                    float px = p.Position.X.ToFloat();
                    if (p.Action == PlayerAction.KnockedDown && t - lastImpact >= 4)
                    {
                        lastImpact = t;
                        Play(Cue.Check, .62f, px, .93f + (t % 5) * .034f);
                    }
                    if (p.Action == PlayerAction.SpotlightWindup) Play(Cue.Ready, .53f, px);
                    if (t - lastMove < 6) continue;
                    switch (p.Action)
                    {
                        case PlayerAction.Hit: case PlayerAction.Slide: case PlayerAction.GkDive:
                            Play(Cue.Sweep, .39f, px, p.Action == PlayerAction.Hit ? 1.3f : .9f); break;
                        case PlayerAction.Deke: case PlayerAction.Protect: case PlayerAction.Dodge:
                            Play(Cue.Turn, .34f, px, 1.02f + i * .015f); break;
                        default: continue;
                    }
                    lastMove = t;
                }
            }
            lastCarrier = b.CarrierIndex;
            lastKind = b.LastKickKind;
            kicker = b.LastKicker;
            special = state.Specials.KillerActive;
        }

        private void Play(Cue cue, float gain, float x = 0f, float pitch = 1f)
        {
            if (suspended) return;
            var v = voices[voice++ % voices.Length];
            v.clip = bank[(int)cue];
            v.volume = gain;
            v.panStereo = Mathf.Clamp(x / halfLength, -1f, 1f) * .28f;
            v.pitch = pitch;
            v.Play();
        }

        // Pitch-swept drum body + suede-like transients, filtered air, whistle beats and a three-note goal sting.
        private static AudioClip Synthesize(Cue cue)
        {
            double duration = cue switch
            {
                Cue.Roar => 4.0, Cue.Goal => 2.1, Cue.Finish => 1.05,
                Cue.Start => .56, Cue.Super => .78, Cue.Ready => .58, _ => .34
            };
            int count = (int)(Rate * duration);
            var pcm = new float[count];
            var rng = new System.Random(4081 + (int)cue);
            double slow = 0, fast = 0, low = 0, peak = .001;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / Rate;
                double white = rng.NextDouble() * 2 - 1;
                slow += .068 * (white - slow);
                low += .022 * (white - low);
                fast += .41 * (white - fast);
                double air = fast - slow;
                double y;
                switch (cue)
                {
                    case Cue.Roar:
                        // Four-second seamless loop, bands centered on voice and distant applause.
                        y = ((slow-low)*2.5 + air*.24) * (.82 + .10*Math.Sin(Tau*.75*t) + .08*Math.Sin(Tau*1.25*t))
                          + .029 * Math.Sin(Tau*278*t + 5*Math.Sin(Tau*2*t)) + .033*Math.Sin(Tau*364*t + 7*Math.Sin(Tau*1.75*t));
                        break;
                    case Cue.Start: case Cue.Finish:
                        double pt = cue == Cue.Finish && t > .26 ? t-.26 : t;
                        double span = cue == Cue.Start ? .39 : (t < .26 ? .17 : .66);
                        double phase = Tau*(1790*pt - 32*pt*pt) + 1.9*Math.Sin(86*pt);
                        y = (Math.Sin(phase) + .43*Math.Sin(phase*1.042) + .24*air) *
                            Math.Max(0, Math.Min(1, (span - pt)*24)) * Math.Min(1, pt*110);
                        break;
                    case Cue.Goal:
                        y = Hit(t, 57, .18, air) + Note(t, 293.66) + Note(t-.125, 440)
                            + Note(t-.25, 587.33) + .52*Note(t-.38, 739.99) + .38*Note(t-.50, 880)
                            + .55*Note(t-.25, 146.83) + 1.35*(slow-low)*Math.Sin(Math.PI*t/duration);
                        break;
                    case Cue.Ready:
                        y = .5*Note(t, 587.33) + .52*Note(t-.1, 880) + .35*Note(t-.2, 1174.66);
                        break;
                    case Cue.Turn: case Cue.Sweep:
                        y = (air*.38 + slow) * Math.Pow(Math.Sin(Math.PI*t/duration), 2) * Math.Exp(-t*4)
                            + (cue == Cue.Turn ? .08*Math.Sin(Tau*(275*t + 590*t*t))*Math.Exp(-t*10) : .1*Hit(t, 84, .045, air));
                        break;
                    default:
                        bool heavy = cue == Cue.Drive || cue == Cue.Super || cue == Cue.Check;
                        y = Hit(t, heavy ? 62 : 115, heavy ? .082 : .044, air)
                           + .7*Hit(t-.017, cue == Cue.Glove ? 176 : 132, .028, white);
                        if (cue == Cue.Super) y += (1.2*slow + .35*Math.Sin(Tau*(182*t-95*t*t)))*Math.Exp(-t*4);
                        if (cue == Cue.Check) y += 1.45*air*Math.Exp(-t*21);
                        break;
                }
                if (cue != Cue.Roar) y *= Math.Min(1, i/22.0) * Math.Min(1, (count-1-i)/350.0);
                pcm[i] = (float)y;
                peak = Math.Max(peak, Math.Abs(y));
            }
            float gain = (float)(.87 / peak);
            for (int i=0; i<count; i++) pcm[i] *= gain;
            if (cue == Cue.Roar)
            {
                // صوت الجمهور يدور بلا انقطاع: آخر 80ms تندمج في البداية، فما فيه سكتة ولا طقة كل دورة
                int fade = Rate * 8 / 100, loop = count - fade;
                for (int k = 0; k < fade; k++)
                {
                    float a = (float)k / fade;
                    pcm[k] = pcm[k] * a + pcm[loop + k] * (1f - a);
                }
                System.Array.Resize(ref pcm, loop);
                count = loop;
            }
            var clip = AudioClip.Create("Volcano " + cue, count, 1, Rate, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        private static double Hit(double t, double hz, double decay, double noise) => t < 0 ? 0 :
            Math.Sin(Tau*(hz*t + 2.1*(1-Math.Exp(-85*t))))*Math.Exp(-t/decay) + noise*1.8*Math.Exp(-t*105);

        private static double Note(double t, double hz) => t < 0 ? 0 :
            (Math.Sin(Tau*hz*t) + .29*Math.Sin(Tau*hz*2.004*t) + .16*Math.Sin(Tau*hz*3*t))
            * Math.Min(1, t*66) * Math.Exp(-t*3.5);
    }
}
