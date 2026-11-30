using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.State;

namespace Game.Simulation.Systems
{
    /// <summary>
    /// يفصل اللاعبين المتداخلين ويبقيهم داخل الملعب.
    /// الترتيب ثابت (i ثم j>i) عشان النتيجة نفسها في كل جهاز.
    /// الاصطدام كـ"ضربة" (Hit) نظام ثاني لاحقاً، هذا فقط يمنع التداخل.
    /// </summary>
    public static class PlayerCollisionSystem
    {
        public static void Step(MatchState state, MatchConfig config)
        {
            SeparatePlayers(state, config);
            ClampToPitch(state, config);
        }

        private static void SeparatePlayers(MatchState state, MatchConfig config)
        {
            Fixed minDistance = config.Movement.Radius * 2;
            Fixed minDistanceSq = minDistance * minDistance;
            var players = state.Players;

            for (int i = 0; i < players.Length; i++)
            {
                for (int j = i + 1; j < players.Length; j++)
                {
                    FixedVector2 delta = players[j].Position - players[i].Position;
                    Fixed distSq = delta.SqrMagnitude;
                    if (distSq >= minDistanceSq) continue;

                    Fixed dist = Fixed.Sqrt(distSq);
                    // نفس النقطة بالضبط: نفصلهم على محور X باتجاه ثابت
                    FixedVector2 normal = dist == Fixed.Zero
                        ? new FixedVector2(Fixed.One, Fixed.Zero)
                        : delta / dist;
                    FixedVector2 push = normal * ((minDistance - dist) / 2);
                    players[i].Position = players[i].Position - push;
                    players[j].Position = players[j].Position + push;
                }
            }
        }

        private static void ClampToPitch(MatchState state, MatchConfig config)
        {
            Fixed maxX = config.Pitch.HalfLength - config.Movement.Radius;
            Fixed maxY = config.Pitch.HalfWidth - config.Movement.Radius;

            for (int i = 0; i < state.Players.Length; i++)
            {
                ref PlayerState p = ref state.Players[i];
                Fixed x = Fixed.Clamp(p.Position.X, -maxX, maxX);
                Fixed y = Fixed.Clamp(p.Position.Y, -maxY, maxY);
                // اللي يصدم الجدار يخسر سرعته باتجاه الجدار
                Fixed vx = x != p.Position.X ? Fixed.Zero : p.Velocity.X;
                Fixed vy = y != p.Position.Y ? Fixed.Zero : p.Velocity.Y;
                p.Position = new FixedVector2(x, y);
                p.Velocity = new FixedVector2(vx, vy);
            }
        }
    }
}
