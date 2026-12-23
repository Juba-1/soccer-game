using System;
using Game.Simulation;
using Game.Simulation.AI;
using Game.Simulation.Config;
using Game.Simulation.Core;
using Game.Simulation.Input;
using Game.Simulation.State;

/// <summary>
/// يشغل مباريات كمبيوتر ضد كمبيوتر ويطبع الإحصائيات. كل مباراة حتمية (نفس البذرة = نفس النتيجة).
/// الجهات تتبدل كل مباراة، فالفرق في النتيجة سببه المستوى مو الجهة.
///
///   dotnet run --project tools/botmatch -- [مباريات] [مستوى أ] [مستوى ب] [ثواني الشوط]
///   المستويات: 0 سهل، 1 عادي، 2 صعب، 3 خبير.  مثال: dotnet run --project tools/botmatch -- 40 1 1 90
///   مختبر التسديد (نسبة الأهداف لكل نوع تسديدة ومسافة): dotnet run --project tools/botmatch -- shots
/// </summary>
internal static class BotMatch
{
    private static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == "shots") return ShotLab.Run();
        if (args.Length > 0 && args[0] == "feel") return FeelLab.Run(args);
        if (args.Length > 0 && args[0] == "move") return MoveLab.Run();
        int matches = args.Length > 0 ? int.Parse(args[0]) : 20;
        var levelA = (CpuLevel)(args.Length > 1 ? int.Parse(args[1]) : 1);
        var levelB = (CpuLevel)(args.Length > 2 ? int.Parse(args[2]) : 1);
        int halfSeconds = args.Length > 3 ? int.Parse(args[3]) : 90;

        var a = new Side();
        var b = new Side();
        long playingTicks = 0;
        for (int m = 0; m < matches; m++)
        {
            var config = MatchConfig.CreateDefault();
            config.Rules.HalfDuration = Fixed.FromInt(halfSeconds);
            bool aFirst = m % 2 == 0;
            var sim = new MatchSimulation(config, (ulong)(1000 + m));
            var cpu0 = new CpuController(config, 0, aFirst ? levelA : levelB, (ulong)(2 * m + 1));
            var cpu1 = new CpuController(config, 1, aFirst ? levelB : levelA, (ulong)(2 * m + 2));
            var teamStats = new[] { aFirst ? a : b, aFirst ? b : a };
            var previous = new PlayerAction[sim.State.Players.Length];
            int lastSpecial = BallState.SpecialNone;
            bool lastSpotlight = false;
            bool lastKiller = false;
            var lastPhase = sim.State.Phase;
            int pendingPassTeam = -1; // تمريرة طلعت ولسا ما أحد مسك الكرة

            while (sim.State.Phase != MatchPhase.FullTime)
            {
                var input = new FrameInput();
                input[0] = cpu0.Decide(sim.State);
                input[1] = cpu1.Decide(sim.State);
                sim.Step(input);
                var s = sim.State;
                if (s.Specials.SpotlightActive && !lastSpotlight) teamStats[s.Specials.SpotlightTeam].Spotlights++;
                lastSpotlight = s.Specials.SpotlightActive;
                if (s.Specials.KillerActive && !lastKiller) teamStats[s.Specials.KillerTeam].Killers++;
                lastKiller = s.Specials.KillerActive;
                if (s.Ball.SpecialShot != BallState.SpecialNone && lastSpecial == BallState.SpecialNone && s.Ball.LastKicker >= 0)
                {
                    var t = teamStats[s.Players[s.Ball.LastKicker].Team];
                    if (s.Ball.SpecialShot == BallState.SpecialKiller) t.KillerShots++; else t.SpotlightShots++;
                }
                if (s.Phase == MatchPhase.GoalScored && lastPhase != MatchPhase.GoalScored && s.Ball.SpecialShot != BallState.SpecialNone && s.Ball.LastKicker >= 0)
                {
                    var t = teamStats[s.Players[s.Ball.LastKicker].Team];
                    if (s.Ball.SpecialShot == BallState.SpecialKiller) t.KillerGoals++; else t.SpotlightGoals++;
                }
                lastPhase = s.Phase;
                lastSpecial = s.Ball.SpecialShot;
                if (s.Phase != MatchPhase.Playing) continue;
                playingTicks++;
                if (s.Ball.CarrierIndex >= 0)
                {
                    int owner = s.Players[s.Ball.CarrierIndex].Team;
                    teamStats[owner].PossessionTicks++;
                    if (pendingPassTeam >= 0 && owner == pendingPassTeam) teamStats[owner].PassesCompleted++;
                    pendingPassTeam = -1;
                }
                for (int i = 0; i < s.Players.Length; i++)
                {
                    var act = s.Players[i].Action;
                    if (act == previous[i]) continue;
                    var t = teamStats[s.Players[i].Team];
                    if (act == PlayerAction.Recovery && previous[i] == PlayerAction.ShotWindup) t.Shots++;
                    if (act == PlayerAction.Recovery && previous[i] == PlayerAction.PassWindup) { t.Passes++; pendingPassTeam = s.Players[i].Team; }
                    if (act == PlayerAction.Hit) t.Hits++;
                    previous[i] = act;
                }
            }
            int[] score = sim.State.Score;
            teamStats[0].Goals += score[0];
            teamStats[1].Goals += score[1];
            if (score[0] > score[1]) teamStats[0].Wins++;
            else if (score[1] > score[0]) teamStats[1].Wins++;
        }

        double total = a.PossessionTicks + b.PossessionTicks;
        Console.WriteLine($"{matches} matches, {halfSeconds}s halves, {playingTicks / 3600.0:F0} min of play");
        Console.WriteLine($"{"",-8}{"wins",6}{"goals",7}{"shots",7}{"passes",8}{"hits",6}{"pass%",7}{"poss%",7}{"lights",8}{"l.shot",8}{"l.goal",8}{"killer",8}{"k.shot",8}{"k.goal",8}");
        Print($"A {levelA}", a, total);
        Print($"B {levelB}", b, total);
        return 0;
    }

    private static void Print(string name, Side s, double totalPossession) =>
        Console.WriteLine($"{name,-8}{s.Wins,6}{s.Goals,7}{s.Shots,7}{s.Passes,8}{s.Hits,6}{100.0 * s.PassesCompleted / Math.Max(1, s.Passes),7:F0}{100 * s.PossessionTicks / Math.Max(1, totalPossession),7:F0}{s.Spotlights,8}{s.SpotlightShots,8}{s.SpotlightGoals,8}{s.Killers,8}{s.KillerShots,8}{s.KillerGoals,8}");

    private sealed class Side
    {
        public int Wins, Goals, Shots, Passes, PassesCompleted, Hits, Spotlights, SpotlightShots, SpotlightGoals, Killers, KillerShots, KillerGoals;
        public long PossessionTicks;
    }
}
