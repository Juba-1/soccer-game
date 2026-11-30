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

            ball.Position = ball.Position + ball.Velocity * dt;
            BounceOffWalls(ref ball, config);
        }

        /// <summary>تحط الكرة قدام اللاعب الماسكها وتمشي بسرعته.</summary>
        public static void FollowCarrier(MatchState state, MatchConfig config)
        {
            ref BallState ball = ref state.Ball;
            PlayerState carrier = state.Players[ball.CarrierIndex];
            ball.Position = carrier.Position + carrier.Facing * config.Ball.CarryOffset;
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

        private static void BounceOffWalls(ref BallState ball, MatchConfig config)
        {
            Fixed r = config.Ball.Radius;
            Fixed e = config.Pitch.WallRestitution;
            Fixed maxX = config.Pitch.HalfLength - r;
            Fixed maxY = config.Pitch.HalfWidth - r;
            Fixed x = ball.Position.X, y = ball.Position.Y;
            Fixed vx = ball.Velocity.X, vy = ball.Velocity.Y;

            // انعكاس حول الجدار: الجزء اللي تعدى يرجع لداخل الملعب
            if (x > maxX) { x = maxX - (x - maxX); vx = -Fixed.Abs(vx) * e; }
            else if (x < -maxX) { x = -maxX + (-maxX - x); vx = Fixed.Abs(vx) * e; }
            if (y > maxY) { y = maxY - (y - maxY); vy = -Fixed.Abs(vy) * e; }
            else if (y < -maxY) { y = -maxY + (-maxY - y); vy = Fixed.Abs(vy) * e; }

            // حماية: لو تعدت أكثر من عرض الملعب في خطوة وحدة (مستحيل بالسرعات الطبيعية)
            x = Fixed.Clamp(x, -maxX, maxX);
            y = Fixed.Clamp(y, -maxY, maxY);

            ball.Position = new FixedVector2(x, y);
            ball.Velocity = new FixedVector2(vx, vy);
        }
    }
}
