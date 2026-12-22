using System;
using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

/// <summary>
/// مختبر الإحساس: مباريات كمبيوتر ضد كمبيوتر، ونقيس اللي يبين مشاكل الإحساس بالأرقام بدل العين:
/// الطيحات المتكررة (قفل)، طريقة ضياع الكرة، نهاية كل تسديدة، التقاط الكرات الصاروخية، وقت الكرة الحرة،
/// الارتداد من الجدران، والفارق في النتيجة (الحماس).
///   dotnet run -c Release --project tools/botmatch -- feel [مباريات] [مستوى أ] [مستوى ب] [ثواني الشوط]
/// </summary>
internal static class FeelLab
{
    public static int Run(string[] args)
    {
        int matches = args.Length > 1 ? int.Parse(args[1]) : 30;
        var levelA = (CpuLevel)(args.Length > 2 ? int.Parse(args[2]) : 1);
        int rawB = args.Length > 3 ? int.Parse(args[3]) : 1;
        bool idleB = rawB < 0; // -1 = الفريق الثاني بدون يد (يتمركز بس)
        var levelB = (CpuLevel)(idleB ? 0 : rawB);
        int halfSeconds = args.Length > 4 ? int.Parse(args[4]) : 90;

        long liveTicks = 0, looseTicks = 0;
        int knockdowns = 0, reKnock = 0, hitsStarted = 0, slides = 0, slideSteals = 0;
        int turnoverHit = 0, turnoverSlide = 0, interceptPass = 0, interceptShot = 0, loosePickupOpp = 0;
        int shots = 0, shotGoal = 0, shotCatch = 0, shotParry = 0, shotBlockedField = 0, shotWide = 0, shotOther = 0;
        int rocketTraps = 0, wallBounces = 0, goals = 0, closeGames = 0, blowouts = 0, comebacks = 0;
        long carryTicksTotal = 0; int carrySpells = 0;
        long kickoffToShotTicks = 0; int kickoffShotSamples = 0;
        int passes = 0, lobs = 0, targeted = 0; double passSpeedSum = 0, passDistSum = 0; int goalsA = 0, goalsB = 0, dodgedHits = 0, instantSteal = 0, shotDeflect = 0, protects = 0, dekes = 0;

        for (int m = 0; m < matches; m++)
        {
            var config = MatchConfig.CreateDefault();
            config.Rules.HalfDuration = Fixed.FromInt(halfSeconds);
            bool aFirst = idleB || m % 2 == 0;
            var sim = new MatchSimulation(config, (ulong)(1000 + m));
            var cpu0 = new CpuController(config, 0, aFirst ? levelA : levelB, (ulong)(2 * m + 1));
            var cpu1 = new CpuController(config, 1, aFirst ? levelB : levelA, (ulong)(2 * m + 2));
            int n = sim.State.Players.Length;
            var prevAction = new PlayerAction[n];
            var gotUpTick = new int[n];
            for (int i = 0; i < n; i++) gotUpTick[i] = -100000;
            int prevCarrier = sim.State.Ball.CarrierIndex;
            int carrierSince = sim.State.Tick;
            int lastKicker = -1, lastKickKind = BallState.KickNone;
            int openShotTeam = -1; // تسديدة في الطريق لم تنتهِ
            var prevVel = sim.State.Ball.Velocity;
            var lastPhase = sim.State.Phase;
            int kickoffTick = sim.State.Tick; bool awaitingFirstShot = true;
            int maxLead0 = 0, maxLead1 = 0;

            while (sim.State.Phase != MatchPhase.FullTime)
            {
                var input = new FrameInput();
                input[0] = cpu0.Decide(sim.State);
                if (!idleB) input[1] = cpu1.Decide(sim.State);
                var before = sim.State.Ball;
                sim.Step(input);
                var s = sim.State;
                var ball = s.Ball;

                if (s.Phase == MatchPhase.GoalScored && lastPhase != MatchPhase.GoalScored)
                {
                    goals++;
                    if (openShotTeam >= 0) { shotGoal++; openShotTeam = -1; }
                    int lead = s.Score[0] - s.Score[1];
                    if (lead > maxLead0) maxLead0 = lead;
                    if (-lead > maxLead1) maxLead1 = -lead;
                }
                if (s.Phase == MatchPhase.Kickoff && lastPhase != MatchPhase.Kickoff) { kickoffTick = s.Tick; awaitingFirstShot = true; openShotTeam = -1; }
                lastPhase = s.Phase;

                for (int i = 0; i < n; i++)
                {
                    var a = s.Players[i].Action;
                    if (a != prevAction[i])
                    {
                        if (a == PlayerAction.KnockedDown)
                        {
                            knockdowns++;
                            if (s.Tick - gotUpTick[i] <= 30) reKnock++;
                        }
                        if (prevAction[i] == PlayerAction.KnockedDown) gotUpTick[i] = s.Tick;
                        if (a == PlayerAction.Hit) hitsStarted++;
                        if (a == PlayerAction.Slide) slides++;
                        if (a == PlayerAction.Dodge) dodgedHits++;
                        if (a == PlayerAction.Protect) protects++;
                        if (a == PlayerAction.Deke) dekes++;
                        if (a == PlayerAction.Recovery && prevAction[i] == PlayerAction.PassWindup)
                        {
                            passes++;
                            passSpeedSum += ball.Velocity.Magnitude.ToDouble();
                            if (ball.VerticalVelocity > Fixed.Zero) lobs++;
                            if (ball.IntendedReceiver >= 0) { targeted++; passDistSum += (s.Players[ball.IntendedReceiver].Position - ball.Position).Magnitude.ToDouble(); }
                        }
                        if (a == PlayerAction.Recovery && prevAction[i] == PlayerAction.ShotWindup && !s.Players[i].IsGoalkeeper)
                        {
                            shots++;
                            if (openShotTeam >= 0) shotOther++;
                            openShotTeam = s.Players[i].Team;
                            if (awaitingFirstShot) { kickoffToShotTicks += s.Tick - kickoffTick; kickoffShotSamples++; awaitingFirstShot = false; }
                        }
                        prevAction[i] = a;
                    }
                }

                if (s.Phase != MatchPhase.Playing) { prevCarrier = ball.CarrierIndex; prevVel = ball.Velocity; continue; }
                liveTicks++;
                if (!ball.IsCarried) looseTicks++;

                // ارتداد من الجدار: انقلاب إشارة السرعة على محور
                if (!ball.IsCarried && !before.IsCarried &&
                    ((prevVel.X.Raw > 0) != (ball.Velocity.X.Raw > 0) && prevVel.X != Fixed.Zero && ball.Velocity.X != Fixed.Zero && Fixed.Abs(ball.Position.X) > config.Pitch.HalfLength - Fixed.One
                     || (prevVel.Y.Raw > 0) != (ball.Velocity.Y.Raw > 0) && prevVel.Y != Fixed.Zero && ball.Velocity.Y != Fixed.Zero && Fixed.Abs(ball.Position.Y) > config.Pitch.HalfWidth - Fixed.One))
                {
                    wallBounces++;
                    if (openShotTeam >= 0 && Fixed.Abs(ball.Position.X) > config.Pitch.HalfLength - Fixed.One) { shotWide++; openShotTeam = -1; }
                }

                if (before.LastKicker >= 0) { lastKicker = before.LastKicker; lastKickKind = before.LastKickKind; }

                if (ball.CarrierIndex != prevCarrier)
                {
                    if (prevCarrier >= 0) { carryTicksTotal += s.Tick - carrierSince; carrySpells++; }
                    if (ball.CarrierIndex >= 0)
                    {
                        carrierSince = s.Tick;
                        var taker = s.Players[ball.CarrierIndex];
                        Fixed speedBefore = before.Velocity.Magnitude;
                        if (prevCarrier >= 0 && s.Players[prevCarrier].Team != taker.Team && taker.Action == PlayerAction.Slide)
                        {
                            turnoverSlide++; slideSteals++;
                        }
                        else if (prevCarrier >= 0 && s.Players[prevCarrier].Team != taker.Team) instantSteal++;
                        else if (prevCarrier < 0)
                        {
                            bool opp = lastKicker >= 0 && s.Players[lastKicker].Team != taker.Team;
                            if (!taker.IsGoalkeeper && speedBefore > Fixed.FromInt(18)) rocketTraps++;
                            if (openShotTeam >= 0)
                            {
                                if (taker.IsGoalkeeper && taker.Team != openShotTeam) shotCatch++;
                                else if (taker.Team != openShotTeam) { shotBlockedField++; interceptShot++; }
                                else shotOther++;
                                openShotTeam = -1;
                            }
                            else if (opp && lastKickKind == BallState.KickPass && !taker.IsGoalkeeper) interceptPass++;
                            else if (opp) loosePickupOpp++;
                        }
                    }
                    prevCarrier = ball.CarrierIndex;
                }
                // صدة الحارس: الكرة انقلبت للخلف قرب المرمى وما أحد مسكها
                if (openShotTeam >= 0 && !ball.IsCarried && before.LastKickKind == BallState.KickShot && ball.LastKickKind == BallState.KickNone && ball.LastKicker < 0)
                {
                    bool gkNear = false;
                    for (int i = 0; i < n; i++)
                        if (s.Players[i].IsGoalkeeper && (s.Players[i].Position - ball.Position).SqrMagnitude < Fixed.FromInt(4)) gkNear = true;
                    if (gkNear) shotParry++; else shotDeflect++;
                    openShotTeam = -1;
                }

                // الكرة طارت من حامل بضربة
                if (before.IsCarried && !ball.IsCarried && ball.LastKicker == before.LastKicker && before.CarrierIndex >= 0 &&
                    s.Players[before.CarrierIndex].Action == PlayerAction.KnockedDown) turnoverHit++;

                prevVel = ball.Velocity;
            }
            goalsA += sim.State.Score[0]; goalsB += sim.State.Score[1];
            int margin = Math.Abs(sim.State.Score[0] - sim.State.Score[1]);
            if (margin <= 1) closeGames++;
            if (margin >= 3) blowouts++;
            int winner = sim.State.Score[0] > sim.State.Score[1] ? 0 : sim.State.Score[1] > sim.State.Score[0] ? 1 : -1;
            if (winner == 0 && maxLead1 >= 1 || winner == 1 && maxLead0 >= 1) comebacks++;
        }

        double min = liveTicks / 3600.0;
        Console.WriteLine($"{matches} matches {levelA} v {levelB}, {halfSeconds}s halves, {min:F0} min live play");
        Console.WriteLine($"goals/min {goals / min:F2}   shots/min {shots / min:F2}   loose-ball {100.0 * looseTicks / liveTicks:F0}%   wall bounces/min {wallBounces / min:F1}");
        Console.WriteLine($"avg carry {carryTicksTotal / 60.0 / Math.Max(1, carrySpells):F2}s   kickoff->first shot {kickoffToShotTicks / 60.0 / Math.Max(1, kickoffShotSamples):F1}s");
        Console.WriteLine($"hits started/min {hitsStarted / min:F1}   knockdowns/min {knockdowns / min:F1}   hit success {100.0 * knockdowns / Math.Max(1, hitsStarted):F0}%   re-knock <=0.5s after getting up {reKnock} ({100.0 * reKnock / Math.Max(1, knockdowns):F1}%)");
        Console.WriteLine($"slides/min {slides / min:F1}   slide steals {slideSteals} ({100.0 * slideSteals / Math.Max(1, slides):F0}%)   protects/min {protects / min:F1}   dekes/min {dekes / min:F1}   dodges/min {dodgedHits / min:F1}   same-tick steals/min {instantSteal / min:F1}");
        Console.WriteLine($"turnovers/min: hit-pop {turnoverHit / min:F1}  slide {turnoverSlide / min:F1}  pass-intercept {interceptPass / min:F1}  loose-won {loosePickupOpp / min:F1}");
        Console.WriteLine($"shots {shots}: goal {Pct(shotGoal, shots)}  gk-catch {Pct(shotCatch, shots)}  gk-parry {Pct(shotParry, shots)}  field-trap {Pct(shotBlockedField, shots)}  body-block {Pct(shotDeflect, shots)}  wide/wall {Pct(shotWide, shots)}  other {Pct(shots - shotGoal - shotCatch - shotParry - shotBlockedField - shotWide - shotDeflect, shots)}");
        Console.WriteLine($"passes/min {passes / min:F1} (lobs {Pct(lobs, passes)}, to a mate {Pct(targeted, passes)})   avg pass speed {passSpeedSum / Math.Max(1, passes):F1} m/s   avg distance to mate {passDistSum / Math.Max(1, targeted):F1} m");
        Console.WriteLine($"field players trapping balls >18 m/s: {rocketTraps} ({rocketTraps / min:F1}/min)");
        if (idleB) Console.WriteLine($"vs idle: A goals {goalsA}, B goals {goalsB}");
        Console.WriteLine($"final margin <=1: {Pct(closeGames, matches)}  >=3: {Pct(blowouts, matches)}  comeback wins: {Pct(comebacks, matches)}");
        return 0;
    }

    private static string Pct(int a, int b) => $"{100.0 * a / Math.Max(1, b):F0}%";
}
