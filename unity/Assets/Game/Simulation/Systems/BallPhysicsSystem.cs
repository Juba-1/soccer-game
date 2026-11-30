using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// فيزياء الكرة الحرة: جاذبية وارتداد من الأرض، احتكاك، وارتداد من الجدران.
    /// لو الكرة مع لاعب، تمشي قدامه وما تنطبق عليها الفيزياء.
    /// المسؤولية: حالة الكرة فقط. من يلتقطها في PossessionSystem.
    /// </summary>
    public static class BallPhysicsSystem
    {
        public static void Step(MatchState state, MatchConfig config)
        {
            if (state.Ball.IsCarried)
            {
                FollowCarrier(state, config);
                return;
            }

            ref BallState ball = ref state.Ball;
            var cfg = config.Ball;
            Fixed dt = config.DeltaTime;

            ApplyVertical(ref ball, cfg, dt);

            if (ball.Height == Fixed.Zero)
            {
                // احتكاك نسبي: تخسر نسبة ثابتة من سرعتها كل ثانية
                ball.Velocity = ball.Velocity - ball.Velocity * (cfg.GroundFriction * dt);
                if (ball.Velocity.SqrMagnitude < cfg.StopSpeed * cfg.StopSpeed) ball.Velocity = FixedVector2.Zero;
            }

            Fixed previousX = ball.Position.X;
            ball.Position = ball.Position + ball.Velocity * dt;
            BounceOffWalls(ref ball, config, previousX);
        }

        /// <summary>
        /// تحط الكرة قدام اللاعب الماسكها وتمشي بسرعته. لو اللاعب لاصق بالجدار ووجهه له، الكرة توقف عند الجدار
        /// (ما تدخل فيه، وإلا لو انركلت من هناك تطلع من الملعب).
        /// </summary>
        public static void FollowCarrier(MatchState state, MatchConfig config)
        {
            ref BallState ball = ref state.Ball;
            PlayerState carrier = state.Players[ball.CarrierIndex];
            FixedVector2 p = carrier.Position + carrier.Facing * config.Ball.CarryOffset;
            Fixed maxX = config.Pitch.HalfLength - config.Ball.Radius, maxY = config.Pitch.HalfWidth - config.Ball.Radius;
            ball.Position = new FixedVector2(Fixed.Clamp(p.X, -maxX, maxX), Fixed.Clamp(p.Y, -maxY, maxY));
            ball.Velocity = carrier.Velocity;
            ball.Height = Fixed.Zero;
            ball.VerticalVelocity = Fixed.Zero;
        }

        private static void ApplyVertical(ref BallState ball, BallConfig cfg, Fixed dt)
        {
            if (ball.Height == Fixed.Zero && ball.VerticalVelocity <= Fixed.Zero)
            {
                ball.VerticalVelocity = Fixed.Zero;
                return;
            }

            ball.VerticalVelocity = ball.VerticalVelocity - cfg.Gravity * dt;
            ball.Height = ball.Height + ball.VerticalVelocity * dt;

            if (ball.Height <= Fixed.Zero)
            {
                ball.Height = Fixed.Zero;
                Fixed bounce = -ball.VerticalVelocity * cfg.GroundRestitution;
                ball.VerticalVelocity = bounce < cfg.BounceStopSpeed ? Fixed.Zero : bounce;
            }
        }

        /// <summary>
        /// الجدران ترد الكرة، إلا فتحة المرمى: الكرة تدخل لين الشبكة الخلفية، والشبكة تمسكها
        /// (ارتداد ضعيف من الخلف والجوانب). مين يسجل يقرره GoalSystem.
        /// </summary>
        private static void BounceOffWalls(ref BallState ball, MatchConfig config, Fixed previousX)
        {
            var pitch = config.Pitch;
            Fixed r = config.Ball.Radius;
            Fixed e = pitch.WallRestitution;
            Fixed net = pitch.NetRestitution;
            Fixed lineX = pitch.HalfLength - r;
            Fixed backX = pitch.HalfLength + pitch.GoalDepth - r;
            Fixed mouthY = pitch.GoalHalfWidth - r;
            Fixed maxY = pitch.HalfWidth - r;
            Fixed x = ball.Position.X, y = ball.Position.Y;
            Fixed vx = ball.Velocity.X, vy = ball.Velocity.Y;

            bool inMouth = Fixed.Abs(y) <= mouthY && ball.Height <= pitch.GoalHeight - r;
            // "داخل المرمى" حسب مكانها قبل الخطوة: الكرة اللي تضرب الجدار جنب المرمى
            // ما تنحسب داخله حتى لو تعدت الخط في هذي الخطوة
            bool insideGoal = Fixed.Abs(previousX) > lineX;

            if (Fixed.Abs(x) > lineX && (inMouth || insideGoal))
            {
                // داخل المرمى: الشبكة الخلفية والجانبية
                if (x > backX) { x = backX - (x - backX); vx = -Fixed.Abs(vx) * net; }
                else if (x < -backX) { x = -backX + (-backX - x); vx = Fixed.Abs(vx) * net; }
                if (y > mouthY) { y = mouthY; vy = -Fixed.Abs(vy) * net; }
                else if (y < -mouthY) { y = -mouthY; vy = Fixed.Abs(vy) * net; }
                x = Fixed.Clamp(x, -backX, backX);
            }
            else
            {
                // انعكاس حول الجدار: الجزء اللي تعدى يرجع لداخل الملعب
                if (x > lineX) { x = lineX - (x - lineX); vx = -Fixed.Abs(vx) * e; }
                else if (x < -lineX) { x = -lineX + (-lineX - x); vx = Fixed.Abs(vx) * e; }
                if (y > maxY) { y = maxY - (y - maxY); vy = -Fixed.Abs(vy) * e; }
                else if (y < -maxY) { y = -maxY + (-maxY - y); vy = Fixed.Abs(vy) * e; }
                // حماية: لو تعدت أكثر من عرض الملعب في خطوة وحدة (مستحيل بالسرعات الطبيعية)
                x = Fixed.Clamp(x, -lineX, lineX);
                y = Fixed.Clamp(y, -maxY, maxY);
            }

            ball.Position = new FixedVector2(x, y);
            ball.Velocity = new FixedVector2(vx, vy);
        }
    }
}
