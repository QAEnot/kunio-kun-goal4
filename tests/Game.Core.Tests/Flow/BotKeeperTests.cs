using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E28.c: the keepers of the bot levels (<see cref="BotKeepers"/>).</summary>
public sealed class BotKeeperTests(ITestOutputHelper output)
{
    private static byte[] Ram(int x, bool bot)
    {
        var ram = new byte[0x800];
        ram[0x650 + x] = bot ? (byte)0x80 : (byte)0x00;
        return ram;
    }

    [Fact]
    public void LevelsApplyToKeepersTheAiPlays()
    {
        try
        {
            BotKeepers.t_sides = new[] { BotSpeed.Hard, BotSpeed.Medium };
            Assert.Equal(BotSpeed.Hard, BotKeepers.Level(Ram(0x0A, true), 0x0A));
            Assert.Equal(BotSpeed.Medium, BotKeepers.Level(Ram(0x0B, true), 0x0B));
            Assert.Equal(BotSpeed.Normal, BotKeepers.Level(Ram(0x0A, false), 0x0A));  // a human keeper
            Assert.Equal(BotSpeed.Normal, BotKeepers.Level(Ram(4, true), 4));          // a field player
        }
        finally { BotKeepers.t_sides = null; }
        Assert.Equal(BotSpeed.Normal, BotKeepers.Level(Ram(0x0A, true), 0x0A));      // no match with rules on this thread
    }

    [Fact]
    public void AShotIsReadAtTheKeepersLine()
    {
        byte[] ram = Ram(0x0A, true);
        ram[0x459 + 0x0C] = 5; ram[0x4F0] = 0x40;
        ram[0x314 + 0x0A] = 0x90; ram[0x34D + 0x0A] = 0xC4;                            // keeper at X $90, Y $C4
        ram[0x314 + 0x0C] = 0x90; ram[0x327 + 0x0C] = 1; ram[0x34D + 0x0C] = 0xA0;     // ball at X $190, Y $A0
        ram[0x3E8 + 0x0C] = 0x00; ram[0x3F6 + 0x0C] = 0xF8;                            // vx = -8 px
        ram[0x404 + 0x0C] = 0x80; ram[0x412 + 0x0C] = 0x00;                            // vy = +0.5 px
        Assert.Equal((32, 0xB0, true), BotKeepers.Incoming(ram, 0x0A));
        ram[0x3F6 + 0x0C] = 0x08;                                                       // going away
        Assert.Null(BotKeepers.Incoming(ram, 0x0A));
        ram[0x3F6 + 0x0C] = 0xF8; ram[0x4F0] = 0;                                       // no power: a catch costs nothing
        Assert.Null(BotKeepers.Incoming(ram, 0x0A));
    }

    private static byte[] ShotAtKeeper(byte power)
    {
        byte[] ram = Ram(0x0A, true);
        ram[0x59] = 2;
        ram[0x459 + 0x0A] = 0x81; ram[0x479 + 0x0A] = 0xFF; ram[0x4E4 + 0x0A] = 0x46;  // standing keeper, HP $46, skill 0 (06:B03C: $14)
        ram[0x314 + 0x0A] = 0x90; ram[0x34D + 0x0A] = 0xC4;
        ram[0x459 + 0x0C] = 5; ram[0x4F0] = power;
        ram[0x314 + 0x0C] = 0xA8; ram[0x34D + 0x0C] = 0xC4; ram[0x3F6 + 0x0C] = 0xF8;     // 24 px away at -8 px: 3 steps
        return ram;
    }

    [SkippableFact]
    public void TheKeeperJumpsAtAShotItWouldNotCatch()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        try
        {
            BotKeepers.t_sides = new[] { BotSpeed.Hard, BotSpeed.Hard };
            byte[] ram = ShotAtKeeper(0x40);
            BotKeepers.ReadShots(ram, rom);
            Assert.Equal((0x54, 0x40), (ram[0x479 + 0x0A], ram[0x4B0 + 0x0A]));          // Hard: jump, facing right toward the ball
            ram = ShotAtKeeper(0x40);
            ram[0x34D + 0x0C] = 0xE4;                                                       // 32 px below: dive down
            BotKeepers.ReadShots(ram, rom);
            Assert.Equal((0x3E, 0x80), (ram[0x479 + 0x0A], ram[0x4B0 + 0x0A]));

            BotKeepers.t_sides = new[] { BotSpeed.Medium, BotSpeed.Medium };
            ram = ShotAtKeeper(0x40);                                                       // duel $14 + $46 - $40 = +26: the catch stays
            BotKeepers.ReadShots(ram, rom);
            Assert.Equal(0xFF, ram[0x479 + 0x0A]);
            ram = ShotAtKeeper(0xA0);                                                       // -70: lost by more than 24
            BotKeepers.ReadShots(ram, rom);
            Assert.Equal(0x54, ram[0x479 + 0x0A]);

            BotKeepers.t_sides = new[] { BotSpeed.Normal, BotSpeed.Normal };
            ram = ShotAtKeeper(0xA0);
            BotKeepers.ReadShots(ram, rom);
            Assert.Equal(0xFF, ram[0x479 + 0x0A]);                                          // Normal: the original keeper
        }
        finally { BotKeepers.t_sides = null; }
    }

    /// <summary>How a shot ended: G goal, K the keeper holds it, D the defenders own it or play stops, A the attackers own it, T 200 steps.
    /// Touch: C caught/duel, P knocked away (ball movement $10), - none. Hp: the keeper's HP lost.</summary>
    internal readonly record struct Outcome(char End, char Touch, int Hp);

    internal sealed record Shot(int Id, int Launch, int Dist, Outcome Base, Outcome[] Leads);

    private static List<string>? Trace;

    /// <summary>The rules replayed on each shot: name, lead, action (0 = the rule's), catch margin (0x7FFF never catch), near |dy|.</summary>
    private static readonly (string Name, int Lead, int Action, int Margin, int Near)[] Leads =
    {
        ("54 L3 never", 3, 0x54, 0x7FFF, 0), ("54 L2 never", 2, 0x54, 0x7FFF, 0), ("41 L4 never", 4, 0x41, 0x7FFF, 0),
        ("rule L2 n12 never", 2, 0, 0x7FFF, 12), ("rule L3 n12 never", 3, 0, 0x7FFF, 12), ("rule L3 n20 never", 3, 0, 0x7FFF, 20),
        ("rule L3 n8 never", 3, 0, 0x7FFF, 8),
        ("rule L3 m-1 (catch if duel won)", 3, 0, -1, 12), ("rule L3 m8", 3, 0, 8, 12), ("rule L3 m16", 3, 0, 16, 12),
        ("rule L3 m24", 3, 0, 24, 12), ("rule L3 m40", 3, 0, 40, 12),
    };

    private static MatchConfig Config(int team0, int team1)
    {
        if (team1 == team0) team1 = (team1 + 1) % 14;
        return new MatchConfig(1, 0, team0: team0 % MatchConfig.TeamCount, team1: team1 % MatchConfig.TeamCount);
    }

    private static Outcome Follow(ClassicMatch match, int keeper, int step0, List<string>? trace = null)
    {
        var pads = new byte[4];
        var r0 = match.Ram;
        int score = Bcd(r0[0x52E]) + Bcd(r0[0x52F]), hp = r0[0x4E4 + keeper];
        char touch = '-';
        int lost = 0;
        for (int s = 0; s < 200; s++)
        {
            pads[0] = (byte)((step0 + s) % 16 == 0 ? 0x80 : 0);
            match.Step(pads);
            var r = match.Ram;
            trace?.Add($"{s,3} k mv{r[0x459 + keeper] & 0x7F:X2} act{r[0x479 + keeper]:X2} x{r[0x314 + keeper] | r[0x327 + keeper] << 8:X3} " +
                $"y{r[0x34D + keeper] | r[0x360 + keeper] << 8:X3} z{r[0x386 + keeper]:X2} f{r[0x4A3 + keeper]:X2} st{r[0x486 + keeper]:X2} hp{r[0x4E4 + keeper]:X2} | " +
                $"b mv{r[0x465] & 0x7F:X2} x{r[0x320] | r[0x333] << 8:X3} y{r[0x359] | r[0x36C] << 8:X3} z{r[0x392]:X2} vx{r[0x402]:X2}{r[0x3F4]:X2} " +
                $"vy{r[0x41E]:X2}{r[0x410]:X2} own{r[0x4D6]:X2} pw{r[0x4F0]:X2}");
            if (r[0x4E4 + keeper] < hp) lost += hp - r[0x4E4 + keeper];
            hp = r[0x4E4 + keeper];
            if (Bcd(r[0x52E]) + Bcd(r[0x52F]) > score) return new Outcome('G', touch, lost);
            int ball = r[0x459 + 0x0C] & 0x7F;
            if (touch == '-' && r[0x4D6] == keeper && ball == 0x10) touch = 'P';
            if (touch == '-' && r[0x4D6] == keeper && ball != 5 && ball != 0x10) touch = 'C';
            bool owned = (r[0x492] & 0x40) != 0;
            if (owned && r[0x4D6] == keeper) return new Outcome('K', touch, lost);
            if (r[0x59] != 2) return new Outcome('D', touch, lost);
            if (owned) return new Outcome(((r[0x4D6] ^ keeper) & 1) == 0 ? 'D' : 'A', touch, lost);
        }
        return new Outcome('T', touch, lost);
    }

    private static (List<Shot> Shots, string? Error) Branches(ClassicPrgRom rom, ushort seed, int team0, int team1, int steps)
    {
        var config = Config(team0, team1);
        var rules = new MatchRules(config);
        ClassicMatch match = MatchStarter.Start(config, rom, seed).Match(rom, rules);
        var branch = new ClassicMatch(rom, match.SaveState()) { Rules = match.Rules, Teams = match.Teams };
        var pads = new byte[4];
        var shots = new List<Shot>();
        bool shooting = false;
        try
        {
            for (int s = 0; s < steps && !match.Over; s++)
            {
                pads[0] = (byte)(s % 16 == 0 ? 0x80 : 0);
                match.Step(pads);
                var r = match.Ram;
                bool shot = (r[0x459 + 0x0C] & 0x7F) == 5 && r[0x50F] >= 0x80 && r[0x59] == 2 && (r[0x4F0] | r[0x4C9]) != 0;
                if (shot && !shooting)
                {
                    bool left = r[0x402] >= 0x80;
                    int keeper = Math.Abs((r[0x314 + 0x0A] | r[0x327 + 0x0A] << 8) - (r[0x320] | r[0x333] << 8))
                        < Math.Abs((r[0x314 + 0x0B] | r[0x327 + 0x0B] << 8) - (r[0x320] | r[0x333] << 8)) ? 0x0A : 0x0B;
                    int bx = r[0x320] | r[0x333] << 8, kx = r[0x314 + keeper] | r[0x327 + keeper] << 8;
                    int owner = r[0x4D6];
                    int launch = owner < 0x0C ? r[0x459 + owner] & 0x7F : 0xFF;
                    byte[] snap = match.SaveState();
                    var leads = new Outcome[Leads.Length];
                    branch.LoadState(snap);
                    BotKeepers.t_sides = null;
                    Outcome b = Follow(branch, keeper, s + 1);
                    for (int i = 0; i < Leads.Length; i++)
                    {
                        branch.LoadState(snap);
                        BotKeepers.t_sides = new[] { BotSpeed.Hard, BotSpeed.Hard };
                        BotKeepers.t_lead = Leads[i].Lead; BotKeepers.t_action = Leads[i].Action; BotKeepers.t_margin = Leads[i].Margin; BotKeepers.t_near = Leads[i].Near;
                        try { leads[i] = Follow(branch, keeper, s + 1); }
                        catch (NotSupportedException) { leads[i] = new Outcome('X', '-', 0); }
                        finally { BotKeepers.t_sides = null; BotKeepers.t_lead = BotKeepers.t_action = BotKeepers.t_margin = BotKeepers.t_near = 0; }
                    }
                    if (Trace != null && Trace.Count < 12 && b.End != 'G' && false)
                    {
                        var t1 = new List<string> { $"=== seed {seed:X4} step {s} id {r[0x50F] & 0x7F:X2} launch {launch:X2} keeper {keeper:X2} base" };
                        branch.LoadState(snap); Follow(branch, keeper, s + 1, t1);
                        t1.Add("--- lead 4");
                        branch.LoadState(snap);
                        BotKeepers.t_sides = new[] { BotSpeed.Hard, BotSpeed.Hard }; BotKeepers.t_lead = 4;
                        try { Follow(branch, keeper, s + 1, t1); } catch (NotSupportedException) { }
                        finally { BotKeepers.t_sides = null; BotKeepers.t_lead = 0; }
                        lock (Trace) Trace.Add(string.Join("\n", t1));
                    }
                    shots.Add(new Shot(r[0x50F] & 0x7F, launch, Math.Abs(kx - bx), b, leads));
                }
                shooting = shot;
            }
        }
        catch (NotSupportedException e) { return (shots, $"seed {seed:X4}: {e.Message}"); }
        return (shots, null);
    }

    /// <summary>
    /// The measurement of E28.c: each shot of CPU-vs-CPU matches (keepers original) is replayed from its first step with the shot reading
    /// at each lead. Set KUNIO_KEEPER_BRANCH to a match count; KUNIO_KEEPER_DUMP to a folder for the per-shot lines.
    /// </summary>
    [SkippableFact]
    public void KeeperBranches()
    {
        string? count = Environment.GetEnvironmentVariable("KUNIO_KEEPER_BRANCH");
        Skip.If(count is null, "KUNIO_KEEPER_BRANCH not set (a measurement, not a check)");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int matches = int.Parse(count!);
        int steps = int.Parse(Environment.GetEnvironmentVariable("KUNIO_KEEPER_STEPS") ?? "30000");
        Trace = Environment.GetEnvironmentVariable("KUNIO_KEEPER_DUMP") != null ? new List<string>() : null;
        var logs = new List<Shot>[matches];
        Parallel.For(0, matches, m =>
        {
            var (shots, error) = Branches(rom, (ushort)(0x1000 + 0x111 * m), m % 14, (m * 5 + 3) % 14, steps);
            logs[m] = shots;
            if (error != null) lock (logs) output.WriteLine("  stopped: " + error);
        });
        var all = logs.SelectMany(l => l).ToList();
        string Kind(Shot s) => s.Id == 0 ? "ordinary" : s.Launch >= 0x32 && s.Launch <= 0x36 ? "super air" : "super ground";
        foreach (var group in all.GroupBy(Kind).OrderBy(g => g.Key))
        {
            string Rate(IEnumerable<Outcome> o)
            {
                var list = o.ToList();
                int g = list.Count(x => x.End == 'G'), p = list.Count(x => x.Touch == 'P'), c = list.Count(x => x.Touch == 'C');
                int d = list.Count(x => x.End == 'D' || x.End == 'K'), at = list.Count(x => x.End == 'A');
                return $"G{g,3} P{p,3} C{c,3} hp{list.Sum(x => x.Hp),4} | ours {d,3} theirs {at,3}";
            }
            output.WriteLine($"{group.Key}: {group.Count()} shots; original {Rate(group.Select(s => s.Base))}");
            for (int i = 0; i < Leads.Length; i++)
                output.WriteLine($"   {Leads[i].Name,-34} {Rate(group.Select(s => s.Leads[i]))}");
        }
        foreach (var launch in all.Where(s => s.Id != 0).GroupBy(s => s.Launch).OrderBy(g => g.Key))
            output.WriteLine($"  super launched by movement {launch.Key:X2}: {launch.Count()} shots, goals original {launch.Count(s => s.Base.End == 'G')}, " +
                "by rule " + string.Join(" ", Enumerable.Range(0, Leads.Length).Select(i => launch.Count(s => s.Leads[i].End == 'G'))));
        if (Environment.GetEnvironmentVariable("KUNIO_KEEPER_DUMP") is { } dump && Trace != null)
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dump, "trace.txt"), Trace);
        if (Environment.GetEnvironmentVariable("KUNIO_KEEPER_DUMP") is { } dump2)
            System.IO.File.WriteAllLines(System.IO.Path.Combine(dump2, "branches.txt"), all.Select(s =>
                $"{s.Id:X2} {s.Launch:X2} {s.Dist} base {s.Base.End}{s.Base.Touch}{s.Base.Hp} " +
                string.Join(" ", s.Leads.Select(o => $"{o.End}{o.Touch}{o.Hp}"))));
    }

    /// <summary>
    /// Whole CPU-vs-CPU matches with the field at Normal and the keepers of both sides at one level: goals and the keepers' catches per
    /// 10k play steps, the keepers' HP at the end. Set KUNIO_KEEPER_STATS to a match count.
    /// </summary>
    [SkippableFact]
    public void KeeperStats()
    {
        string? count = Environment.GetEnvironmentVariable("KUNIO_KEEPER_STATS");
        Skip.If(count is null, "KUNIO_KEEPER_STATS not set (a measurement, not a check)");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int matches = int.Parse(count!);
        var runs = new List<(BotSpeed Level, int Margin, int Lead)> { (BotSpeed.Normal, 0, 0), (BotSpeed.Medium, 0, 0), (BotSpeed.Hard, 0, 0) };
        if (Environment.GetEnvironmentVariable("KUNIO_KEEPER_RUNS") is { } extra)          // "margin:lead,..." at Hard
            runs = extra.Split(',').Select(p => p.Split(':')).Select(p => (BotSpeed.Hard, int.Parse(p[0]), int.Parse(p[1]))).ToList();
        foreach (var (level, margin, lead) in runs)
        {
            var results = new (int Goals, int Catches, int Steps, int Hp, string? Error)[matches];
            Parallel.For(0, matches, m =>
            {
                BotKeepers.t_sides = new[] { level, level };
                BotKeepers.t_margin = margin; BotKeepers.t_lead = lead;
                try { results[m] = Play(rom, (ushort)(0x1000 + 0x111 * m), m % 14, (m * 5 + 3) % 14); }
                finally { BotKeepers.t_sides = null; BotKeepers.t_margin = BotKeepers.t_lead = 0; }
            });
            int g = 0, c = 0, steps = 0, hp = 0, errors = 0;
            foreach (var r in results)
            {
                g += r.Goals; c += r.Catches; steps += r.Steps; hp += r.Hp;
                if (r.Error != null) { errors++; output.WriteLine($"  {level}: {r.Error}"); }
            }
            output.WriteLine($"keepers {level} margin {margin} lead {lead}: {matches} matches ({errors} stopped), play steps {steps}, goals {g} " +
                $"({g * 10000.0 / steps:0.00} per 10k steps), catches {c} ({c * 10000.0 / steps:0.0} per 10k), keeper HP at the end {hp / (2 * matches)}");
        }
    }

    private static (int Goals, int Catches, int Steps, int Hp, string? Error) Play(ClassicPrgRom rom, ushort seed, int team0, int team1)
    {
        var config = Config(team0, team1);
        ClassicMatch match = MatchStarter.Start(config, rom, seed).Match(rom, new MatchRules(config));
        var pads = new byte[4];
        int catches = 0, steps = 0;
        bool held = false;
        string? error = null;
        for (int s = 0; s < 30000 && !match.Over; s++)
        {
            pads[0] = (byte)(s % 16 == 0 ? 0x80 : 0);
            try { match.Step(pads); }
            catch (NotSupportedException ex) { error = $"seed {seed:X4} step {s}: {ex.Message}"; break; }
            var r = match.Ram;
            if (r[0x58] == 0 && r[0x59] == 2) steps++;
            int owner = r[0x4D6];
            bool now = (r[0x492] & 0x40) != 0 && owner >= 0x0A && owner <= 0x0B && r[0x59] == 2;
            if (now && !held) catches++;
            held = now;
        }
        var e = match.Ram;
        return (Bcd(e[0x52E]) + Bcd(e[0x52F]), catches, steps, e[0x4E4 + 0x0A] + e[0x4E4 + 0x0B], error);
    }

    private static int Bcd(byte v) => (v >> 4) * 10 + (v & 0x0F);
}
