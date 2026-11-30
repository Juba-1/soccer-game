using System;
using Game.Simulation;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

/// <summary>
/// مختبر التسديد: كل نوع تسديدة من كل مسافة، ضد حارس واقف في مكانه بدرع كامل، ونطبع نسبة الأهداف.
/// نستخدمه لوزن سرعات التسديد وأرقام الحارس (D-049). الأرقام تجي من MatchConfig نفسه، فأي تعديل ينقاس فوراً.
/// </summary>
internal static class ShotLab
{
    private static readonly int[] Distances = { 6, 10, 14, 18, 22, 26 };
    private const int Trials = 60;

    public static int Run()
    {
        var config = MatchConfig.CreateDefault();
        var k = config.Kick;
        var sp = config.Specials;
        var kinds = new (string Name, Fixed Speed, Fixed Lift, int Special)[]
        {
            ("normal", k.ShotSpeed, k.ShotLift, BallState.SpecialNone),
            ("charged", k.MaxChargedShotSpeed, k.ShotLift, BallState.SpecialNone),
            ("perfect", k.MaxChargedShotSpeed * k.PerfectReleaseBonus, k.ShotLift, BallState.SpecialNone),
            ("spotlight", sp.SpotlightShotSpeed, sp.SpotlightShotLift, BallState.SpecialSpotlight),
            ("killer", sp.KillerShotSpeed, sp.KillerShotLift, BallState.SpecialKiller),
        };

        Console.Write($"{"goal %",-10}{"aim",-8}");
        foreach (int d in Distances) Console.Write($"{d + "m",6}");
        Console.WriteLine();
        foreach (var kind in kinds)
        {
            foreach (bool corner in new[] { true, false })
            {
                Console.Write($"{kind.Name,-10}{(corner ? "corner" : "center"),-8}");
                foreach (int d in Distances) Console.Write($"{GoalRate(kind.Speed, kind.Lift, kind.Special, d, corner),6:F0}");
                Console.WriteLine();
            }
        }
        return 0;
    }

    /// <summary>نسبة الأهداف من مسافة d (على الطول) وزوايا عرضية مختلفة، والتصويب للزاوية أو للنص.</summary>
    private static double GoalRate(Fixed speed, Fixed lift, int special, int distance, bool corner)
    {
        int goals = 0;
        var rng = new DeterministicRandom((ulong)(distance * 1000 + (corner ? 1 : 2)));
        for (int t = 0; t < Trials; t++)
        {
            var config = MatchConfig.CreateDefault();
            config.Ai.OffBallMovement = false;
            var sim = new MatchSimulation(config, (ulong)(t + 1));
            var s = sim.State;
            for (int i = 0; i < s.Players.Length; i++) s.Players[i].Position = new FixedVector2(Fixed.FromInt(-28), Fixed.FromInt(-16 + i * 4));
            int keeper = MatchState.PlayerIndex(config, 1, 0);
            s.Players[keeper].Position = new FixedVector2(config.Pitch.HalfLength - config.Goalkeeper.PositionDepth, Fixed.Zero);
            s.Phase = MatchPhase.Playing;

            Fixed lateral = Fixed.FromInt(rng.NextInt(-8, 9));
            var from = new FixedVector2(config.Pitch.HalfLength - Fixed.FromInt(distance), lateral);
            s.Ball = new BallState { Position = from, CarrierIndex = BallState.NoCarrier, IntendedReceiver = BallState.NoCarrier, LastKicker = BallState.NoCarrier };
            for (int w = 0; w < 90; w++) sim.Step(new FrameInput()); // الحارس يتمركز

            // الزاوية البعيدة عن الحارس بأقصى العصا (مثل اللاعب)، أو النص
            Fixed side = s.Players[keeper].Position.Y > Fixed.Zero ? -Fixed.One : Fixed.One;
            Fixed aimY = corner ? side * config.Pitch.GoalHalfWidth * config.Kick.ShotAimSpread : Fixed.Zero;
            var dir = (new FixedVector2(config.Pitch.HalfLength, aimY) - from).Normalized;
            s.Ball.Position = from;
            s.Ball.Velocity = dir * speed;
            s.Ball.VerticalVelocity = lift;
            s.Ball.LastKicker = 1;
            s.Ball.LastKickKind = BallState.KickShot;
            s.Ball.SpecialShot = special;

            for (int w = 0; w < 150 && s.Phase == MatchPhase.Playing && !s.Ball.IsCarried; w++) sim.Step(new FrameInput());
            if (s.Score[0] > 0) goals++;
        }
        return 100.0 * goals / Trials;
    }
}
