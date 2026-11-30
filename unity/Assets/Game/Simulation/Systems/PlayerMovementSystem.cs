using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// حركة اللاعبين: لف محدود السرعة، وتسارع وتوقف محدود، وسرعة حسب التيربو ومسك الكرة.
    /// اللاعب اللي ما عليه يد: الحارس يتمركز آلياً، والباقي يتحرك بالذكاء الاصطناعي (OffBallPositioning).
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
                ref PlayerState p = ref state.Players[i];
                // القفزة واللفّة والزحلقة تتحكم في سرعتها بنفسها (زخم): نحرك بس
                if (ContactSystem.KeepsMomentum(state, config, i))
                {
                    p.Position = p.Position + p.Velocity * dt;
                    continue;
                }
                // وهو يجهز أو يرجع من فعل: ما يتحرك ولا يلف، بس يوقف تدريجياً
                // وخارج اللعب الحر (بداية، هدف، نهاية) الكل واقف
                bool free = p.Action == PlayerAction.None && PitchRules.IsLive(state);
                PlayerInput playerInput = free ? InputFor(state, config, i, input) : PlayerInput.Neutral;

                bool carrying = state.Ball.CarrierIndex == i;
                bool turbo = playerInput.IsHeld(InputButtons.Turbo);
                FixedVector2 stick = playerInput.MoveVector;

                // اللاعب يلف باتجاه العصا بسرعة محدودة، ويجري باتجاه وجهه
                // (يعني يرسم قوس لما يغير اتجاهه، ما ينقلب فجأة)
                if (playerInput.HasMove)
                {
                    Fixed turnDegrees = carrying ? move.CarryTurnRateDegrees : move.TurnRateDegrees;
                    if (turbo) turnDegrees = turnDegrees * move.TurboTurnFactor;
                    Fixed maxTurn = config.PerTickRate(FixedMath.DegreesToRadians(turnDegrees));
                    p.Facing = FixedMath.RotateTowards(p.Facing, stick.Normalized, maxTurn);
                }

                // الحارس الماسك يلف يوجه تمريرته بس، ما يمشي بالكرة (D-046)
                if (carrying && p.IsGoalkeeper) stick = FixedVector2.Zero;

                Fixed topSpeed = turbo ? move.TurboSpeed : move.RunSpeed;
                if (carrying) topSpeed = topSpeed * move.CarrySpeedFactor;
                if (p.Powered) topSpeed = topSpeed * config.Scoring.PowerSpeedFactor;

                FixedVector2 targetVelocity = p.Facing * (stick.Magnitude * topSpeed);
                Fixed maxChange = playerInput.HasMove ? accelPerTick : decelPerTick;
                p.Velocity = p.Velocity + (targetVelocity - p.Velocity).ClampMagnitude(maxChange);
                p.Position = p.Position + p.Velocity * dt;
            }
        }

        /// <summary>
        /// مدخلات اللاعب رقم playerIndex: من اليد اللي تتحكم فيه، وإلا الحارس الآلي يتمركز،
        /// وإلا لاعب الميدان يتحرك بالذكاء الاصطناعي. الكل يطلع مدخلات مثل الإنسان (D-010).
        /// </summary>
        public static PlayerInput InputFor(MatchState state, MatchConfig config, int playerIndex, in FrameInput input)
        {
            // أقل رقم يد يفوز لو يدين على نفس اللاعب (ترتيب ثابت = حتمية)
            int c = PitchRules.ControllerOf(state, playerIndex);
            if (c >= 0) return input[c];
            if (state.Players[playerIndex].IsGoalkeeper) return GoalkeeperSystem.PositioningInput(state, config, playerIndex);
            return config.Ai.OffBallMovement ? OffBallPositioning.Input(state, config, playerIndex) : PlayerInput.Neutral;
        }
    }
}
