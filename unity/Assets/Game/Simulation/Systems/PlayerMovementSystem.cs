using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// حركة اللاعبين: تسارع وتوقف محدود، وسرعة حسب التيربو ومسك الكرة.
    /// اللاعب اللي ما عليه يد يوقف مكانه (الذكاء الاصطناعي يجي في خطوة لاحقة
    /// ويعطيه مدخلات بنفس الطريقة، فما يتغير شي هنا).
    /// المسؤولية: سرعة ووجه وموقع اللاعب فقط. التصادم والحدود في أنظمة ثانية.
    /// </summary>
    public static class PlayerMovementSystem
    {
        public static void Step(MatchState state, MatchConfig config, in FrameInput input)
        {
            var move = config.Movement;
            Fixed dt = config.DeltaTime;
            Fixed accelPerTick = config.PerTick(move.RunSpeed, move.AccelTime);
            Fixed decelPerTick = config.PerTick(move.RunSpeed, move.StopTime);

            for (int i = 0; i < state.Players.Length; i++)
            {
                PlayerInput playerInput = InputFor(state, i, input);
                ref PlayerState p = ref state.Players[i];

                FixedVector2 direction = playerInput.MoveVector;
                Fixed topSpeed = playerInput.IsHeld(InputButtons.Turbo) ? move.TurboSpeed : move.RunSpeed;
                if (state.Ball.CarrierIndex == i) topSpeed = topSpeed * move.CarrySpeedFactor;

                FixedVector2 targetVelocity = direction * topSpeed;
                Fixed maxChange = playerInput.HasMove ? accelPerTick : decelPerTick;
                p.Velocity = p.Velocity + (targetVelocity - p.Velocity).ClampMagnitude(maxChange);
                p.Position = p.Position + p.Velocity * dt;

                if (playerInput.HasMove) p.Facing = direction.Normalized;
            }
        }

        /// <summary>مدخلات اللاعب رقم playerIndex: من اليد اللي تتحكم فيه، أو محايدة.</summary>
        public static PlayerInput InputFor(MatchState state, int playerIndex, in FrameInput input)
        {
            // أقل رقم يد يفوز لو يدين على نفس اللاعب (ترتيب ثابت = حتمية)
            for (int c = 0; c < state.ControlledPlayer.Length; c++)
            {
                if (state.ControlledPlayer[c] == playerIndex) return input[c];
            }
            return PlayerInput.Neutral;
        }
    }
}
