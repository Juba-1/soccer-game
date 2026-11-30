using Game.Simulation;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Tests.EditMode
{
    /// <summary>أدوات مشتركة لاختبارات المباراة. تبني حالات معروفة بدون تكرار.</summary>
    internal static class MatchTestHelpers
    {
        public const ulong Seed = 777;

        public static MatchSimulation NewSim() => new MatchSimulation(MatchConfig.CreateDefault(), Seed);

        public static FrameInput Controller0(sbyte x, sbyte y, InputButtons buttons = InputButtons.None)
        {
            var input = new FrameInput();
            input[0] = new PlayerInput(x, y, buttons);
            return input;
        }

        /// <summary>
        /// يشيل كل اللاعبين بعيد عن بعض وعن الكرة ويوجههم لـ+Y، ويوقف حركة اللاعبين الآليين،
        /// عشان نختبر نظام واحد بدون تداخل.
        /// </summary>
        public static void SpreadPlayersApart(MatchSimulation sim)
        {
            sim.Config.Ai.OffBallMovement = false;
            var players = sim.State.Players;
            for (int i = 0; i < players.Length; i++)
            {
                players[i].Position = new FixedVector2(Fixed.FromInt(-24 + i * 6), Fixed.FromInt(-12));
                players[i].Velocity = FixedVector2.Zero;
                players[i].Facing = new FixedVector2(Fixed.Zero, Fixed.One); // الكل يطالع +Y: ممرات جري فاضية
            }
            sim.State.Ball = new BallState
            {
                Position = new FixedVector2(Fixed.Zero, Fixed.FromInt(12)),
                CarrierIndex = BallState.NoCarrier,
                IntendedReceiver = BallState.NoCarrier,
                LastKicker = BallState.NoCarrier,
            };
            // الاختبارات اللي تستخدم هذا تختبر اللعب الحر
            sim.State.Phase = MatchPhase.Playing;
            sim.State.PhaseStartTick = sim.State.Tick;
            sim.State.ControlledPlayer[0] = 1;
            sim.State.ControlledPlayer[1] = 5;
        }

        public static int ControlledBy0(MatchSimulation sim) => sim.State.ControlledPlayer[0];

        /// <summary>مدخلات عشوائية بس حتمية (نفس البذرة = نفس المدخلات) لاختبارات الحتمية.</summary>
        public static FrameInput RandomInput(ref DeterministicRandom rng)
        {
            var input = new FrameInput();
            for (int c = 0; c < 2; c++)
            {
                input[c] = new PlayerInput(
                    (sbyte)rng.NextInt(-127, 128),
                    (sbyte)rng.NextInt(-127, 128),
                    (InputButtons)rng.NextInt(0, 64));
            }
            return input;
        }
    }
}
