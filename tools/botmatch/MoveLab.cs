using System;
using Game.Simulation;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

/// <summary>
/// مختبر الحركة: كم ياخذ اللاعب يوصل سرعته، يوقف، يلف 90° و180° (جري وتيربو، مع الكرة وبدونها).
///   dotnet run -c Release --project tools/botmatch -- move
/// </summary>
internal static class MoveLab
{
    public static int Run()
    {
        Console.WriteLine($"{"case",-28}{"time (s)",10}{"drift (m)",11}");
        foreach (bool ball in new[] { false, true })
        foreach (bool turbo in new[] { false, true })
        {
            string tag = (turbo ? "turbo" : "run") + (ball ? "+ball" : "");
            Report($"accel 0->top {tag}", Accel(turbo, ball));
            Report($"cut 90 {tag}", Turn(turbo, ball, 90));
            Report($"reverse 180 {tag}", Turn(turbo, ball, 180));
        }
        return 0;
    }

    private static void Report(string name, (double t, double drift) r) => Console.WriteLine($"{name,-28}{r.t,10:F2}{r.drift,11:F2}");

    private static MatchSimulation Setup(bool ball)
    {
        var config = MatchConfig.CreateDefault();
        config.Ai.OffBallMovement = false;
        var sim = new MatchSimulation(config, 1);
        var s = sim.State;
        for (int i = 0; i < s.Players.Length; i++) s.Players[i].Position = new FixedVector2(Fixed.FromInt(-25 + i * 3), Fixed.FromInt(16));
        s.Players[1].Position = new FixedVector2(Fixed.FromInt(-20), Fixed.Zero);
        s.Players[1].Facing = new FixedVector2(Fixed.One, Fixed.Zero);
        s.Phase = MatchPhase.Playing;
        s.ControlledPlayer[0] = 1;
        s.ControlledPlayer[1] = 5;
        s.Ball = new BallState { Position = new FixedVector2(Fixed.FromInt(25), Fixed.FromInt(-16)), CarrierIndex = ball ? 1 : BallState.NoCarrier, IntendedReceiver = BallState.NoCarrier, LastKicker = BallState.NoCarrier };
        return sim;
    }

    private static FrameInput Stick(int x, int y, bool turbo)
    {
        var f = new FrameInput();
        f[0] = new PlayerInput((sbyte)x, (sbyte)y, turbo ? InputButtons.Turbo : InputButtons.None);
        return f;
    }

    private static (double, double) Accel(bool turbo, bool ball)
    {
        var sim = Setup(ball);
        Fixed top = turbo ? sim.Config.Movement.TurboSpeed : sim.Config.Movement.RunSpeed;
        if (ball) top = top * sim.Config.Movement.CarrySpeedFactor;
        for (int t = 1; t < 120; t++)
        {
            sim.Step(Stick(127, 0, turbo));
            if (sim.State.Players[1].Velocity.Magnitude >= top * Fixed.FromRatio(95, 100)) return (t / 60.0, 0);
        }
        return (99, 0);
    }

    /// <summary>يجري بأقصى سرعة +X، ويقلب العصا بزاوية angle، ونقيس الوقت لين السرعة باتجاه العصا تصير 90% من القصوى، والانجراف للأمام.</summary>
    private static (double, double) Turn(bool turbo, bool ball, int angle)
    {
        var sim = Setup(ball);
        for (int t = 0; t < 90; t++) sim.Step(Stick(127, 0, turbo));
        Fixed top = sim.State.Players[1].Velocity.Magnitude;
        Fixed startX = sim.State.Players[1].Position.X;
        var dir = angle == 90 ? new FixedVector2(Fixed.Zero, Fixed.One) : new FixedVector2(-Fixed.One, Fixed.Zero);
        int sx = angle == 90 ? 0 : -127, sy = angle == 90 ? 127 : 0;
        Fixed maxX = startX;
        for (int t = 1; t < 180; t++)
        {
            sim.Step(Stick(sx, sy, turbo));
            var p = sim.State.Players[1];
            if (p.Position.X > maxX) maxX = p.Position.X;
            if (FixedVector2.Dot(p.Velocity, dir) >= top * Fixed.FromRatio(9, 10)) return (t / 60.0, (maxX - startX).ToDouble());
        }
        return (99, (maxX - startX).ToDouble());
    }
}
