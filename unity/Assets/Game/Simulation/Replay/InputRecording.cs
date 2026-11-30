using System;
using System.Collections.Generic;
using Game.Simulation.Config;
using Game.Simulation.Input;

namespace Game.Simulation.Replay
{
    /// <summary>
    /// تسجيل مباراة = البذرة + مدخلات كل خطوة. ما نحفظ أي حالة، لأن المحاكاة حتمية:
    /// نفس البذرة ونفس المدخلات تعيد نفس المباراة بالضبط. (حجمها صغير جداً: ~5 بايت لكل يد لكل خطوة)
    /// </summary>
    public sealed class InputRecording
    {
        private readonly List<FrameInput> _frames = new List<FrameInput>();

        public ulong Seed { get; }
        public int FrameCount => _frames.Count;

        public InputRecording(ulong seed) { Seed = seed; }

        public void Add(in FrameInput input) => _frames.Add(input);

        public FrameInput this[int tick] => _frames[tick];

        /// <summary>يعيد المباراة من البداية حتى آخر خطوة مسجلة، ويرجع المحاكاة في نهايتها.</summary>
        public MatchSimulation Replay(MatchConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            var sim = new MatchSimulation(config, Seed);
            for (int i = 0; i < _frames.Count; i++) sim.Step(_frames[i]);
            return sim;
        }
    }
}
