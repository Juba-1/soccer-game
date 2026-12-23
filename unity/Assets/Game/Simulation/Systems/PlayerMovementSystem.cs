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
            Fixed gripPerTick = config.PerTick(move.RunSpeed, move.TurnGripTime);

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
                p.Velocity = p.Velocity + VelocityChange(p.Velocity, targetVelocity, playerInput.HasMove, accelPerTick, decelPerTick, gripPerTick);
                p.Position = p.Position + p.Velocity * dt;
            }
        }

        /// <summary>
        /// تغيير السرعة في خطوة (D-074). بدون عصا: يوقف بقوة الفرملة. مع العصا: الجزء باتجاه الجري يتسارع
        /// (أو يفرمل لو المطلوب أبطأ أو عكسه)، والجزء العرضي يتبنى بقوة التماسك. فالقطع يحس حاد
        /// بدل ما يتزحلق، والتيربو يبقى له ثمن (لفه أبطأ وفرملته من سرعة أعلى).
        /// </summary>
        public static FixedVector2 VelocityChange(FixedVector2 velocity, FixedVector2 target, bool hasMove, Fixed accel, Fixed brake, Fixed grip)
        {
            FixedVector2 delta = target - velocity;
            Fixed speed = velocity.Magnitude;
            if (!hasMove) return delta.ClampMagnitude(brake);
            if (speed < Fixed.FromRatio(1, 2)) return delta.ClampMagnitude(accel);
            FixedVector2 along = velocity / speed;
            Fixed parallel = FixedVector2.Dot(delta, along);
            FixedVector2 lateral = delta - along * parallel;
            // ماشي على نفس الخط تقريباً (العرضي داخل التماسك): تسارع أو فرملة مباشرة، توصل الهدف بالضبط بدون كسور المحورين
            if (lateral.SqrMagnitude <= grip * grip) return delta.ClampMagnitude(parallel > Fixed.Zero ? accel : brake);
            Fixed limited = parallel > Fixed.Zero ? Fixed.Min(parallel, accel) : Fixed.Max(parallel, -brake);
            return along * limited + lateral.ClampMagnitude(grip);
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
