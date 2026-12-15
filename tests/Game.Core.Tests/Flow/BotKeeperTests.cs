using System;
using System.Threading.Tasks;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E28.c/d: the keepers of the bot levels (<see cref="BotKeepers"/>).</summary>
public sealed class BotKeeperTests(ITestOutputHelper output)
{
    private static byte[] Ram(int x, bool bot, byte classBits = 0)
    {
        var ram = new byte[0x800];
        ram[0x650 + x] = bot ? (byte)0x80 : (byte)0x00;
        ram[0x4FD + x] = classBits;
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
            Assert.Equal(3, BotKeepers.Class(Ram(0x0A, true), 0x0A, 0));
            Assert.Equal(1, BotKeepers.Class(Ram(0x0B, true), 0x0B, 1));             // Medium keeps the class
            Assert.Equal(2, BotKeepers.ReactionRow(Ram(0x0A, true), 0x0A, 1));
            byte[] ram = Ram(0x0A, true);
            ram[0x650 + 0x0B] = 0x80;
            ram[0x672] = 0x22; ram[0x673] = 0x3F;
            BotKeepers.Decisions(ram);
            Assert.Equal((0x21, 0x31), (ram[0x672], ram[0x673]));
        }
        finally { BotKeepers.t_sides = null; }
        Assert.Equal(BotSpeed.Normal, BotKeepers.Level(Ram(0x0A, true), 0x0A));      // no match with rules on this thread
    }

    /// <summary>
    /// The measurement of E28.c/d: CPU-vs-CPU matches with the field at Normal and the keepers of both sides at one level; goals and the
    /// keepers' catches (the keeper becomes the ball's owner). Set KUNIO_KEEPER_STATS to a match count to run it.
    /// </summary>
    [SkippableFact]
    public void KeeperStats()
    {
        string? count = Environment.GetEnvironmentVariable("KUNIO_KEEPER_STATS");
        Skip.If(count is null, "KUNIO_KEEPER_STATS not set (a measurement, not a check)");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int matches = int.Parse(count!);
        int mode = int.Parse(Environment.GetEnvironmentVariable("KUNIO_KEEPER_MODE") ?? "0");
        foreach (BotSpeed level in new[] { BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard })
        {
            var results = new (int Goals, int Catches, int Steps, string? Error)[matches];
            Parallel.For(0, matches, m =>
            {
                BotKeepers.t_sides = new[] { level, level };
                BotKeepers.t_mode = mode;
                try { results[m] = Play(rom, (ushort)(0x1000 + 0x111 * m), m % 14, (m * 5 + 3) % 14); }
                finally { BotKeepers.t_sides = null; }
            });
            int g = 0, c = 0, steps = 0, errors = 0;
            foreach (var r in results)
            {
                g += r.Goals; c += r.Catches; steps += r.Steps;
                if (r.Error != null) { errors++; output.WriteLine($"  {level}: {r.Error}"); }
            }
            output.WriteLine($"keepers {level}: {matches} matches ({errors} stopped), play steps {steps}, goals {g} " +
                $"({g * 10000.0 / steps:0.00} per 10k steps), catches {c} ({c * 10000.0 / steps:0.0} per 10k)");
        }
    }

    /// <summary>One shot (ball movement 5 with its super id set) toward a goal and how it ended: G goal, K the defending keeper owns the
    /// ball, O anything else (another owner, a new shot, the screen changes, 240 steps).</summary>
    internal readonly record struct Shot(int Id, int Dist, int Y, int KeeperDx, int KeeperDy, int KeeperMovement, char End);

    private static (int Goals, int Catches, int Steps, string? Error) Play(ClassicPrgRom rom, ushort seed, int team0, int team1,
        System.Collections.Generic.List<Shot>? shots = null)
    {
        if (team1 == team0) team1 = (team1 + 1) % 14;
        var config = new MatchConfig(1, 0, team0: team0 % MatchConfig.TeamCount, team1: team1 % MatchConfig.TeamCount);
        ClassicMatch match = MatchStarter.Start(config, rom, seed).Match(rom, new MatchRules(config));
        var pads = new byte[4];
        int catches = 0, steps = 0, score = 0, age = 0, keeper = 0;
        bool held = false, shooting = false;
        Shot? open = null;
        string? error = null;
        void Close(char end) { if (open is { } o) shots?.Add(o with { End = end }); open = null; }
        for (int s = 0; s < 30000 && !match.Over; s++)
        {
            pads[0] = (byte)(s % 16 == 0 ? 0x80 : 0);                           // A: kickoffs and screens
            try { match.Step(pads); }
            catch (NotSupportedException e) { error = $"seed {seed:X4} step {s}: {e.Message}"; break; }
            var r = match.Ram;
            if (r[0x58] == 0 && r[0x59] == 2) steps++;
            int owner = r[0x4D6];
            bool owned = (r[0x492] & 0x40) != 0;
            bool now = owned && owner >= 0x0A && owner <= 0x0B && r[0x59] == 2;
            if (now && !held) catches++;
            held = now;
            int total = Bcd(r[0x52E]) + Bcd(r[0x52F]);
            if (total > score) Close('G');
            score = total;
            if (open != null)
            {
                age++;
                if (owned && owner == keeper) Close('K');
                else if (owned || age > 240 || r[0x59] != 2) Close('O');
            }
            bool shot = (r[0x459 + 0x0C] & 0x7F) == 5 && r[0x50F] >= 0x80;
            if (shot && !shooting && r[0x59] == 2)
            {
                Close('O');
                int bx = r[0x320] | r[0x333] << 8, by = r[0x359] | r[0x36C] << 8;
                bool left = r[0x402] >= 0x80;                                   // moving left: the left goal, keeper $0A
                keeper = left ? 0x0A : 0x0B;
                int kx = r[0x314 + keeper] | r[0x327 + keeper] << 8, ky = r[0x34D + keeper] | r[0x360 + keeper] << 8;
                open = new Shot(r[0x50F] & 0x7F, left ? bx - 0x90 : 0x370 - bx, by - 0xC4, left ? kx - 0x90 : 0x370 - kx, ky - by,
                    r[0x459 + keeper] & 0x7F, ' ');
                age = 0;
            }
            shooting = shot;
        }
        return (Bcd(match.Ram[0x52E]) + Bcd(match.Ram[0x52F]), catches, steps, error);
    }

    /// <summary>The shots of KUNIO_KEEPER_GOALS matches at each keeper level, by kind and distance: goals G, keeper's ball K, other O.</summary>
    [SkippableFact]
    public void KeeperShots()
    {
        string? count = Environment.GetEnvironmentVariable("KUNIO_KEEPER_GOALS");
        Skip.If(count is null, "KUNIO_KEEPER_GOALS not set (a measurement, not a check)");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int matches = int.Parse(count!);
        int mode = int.Parse(Environment.GetEnvironmentVariable("KUNIO_KEEPER_MODE") ?? "0");
        foreach (BotSpeed level in new[] { BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard })
        {
            var logs = new System.Collections.Generic.List<Shot>[matches];
            Parallel.For(0, matches, m =>
            {
                logs[m] = new System.Collections.Generic.List<Shot>();
                BotKeepers.t_sides = new[] { level, level };
                BotKeepers.t_mode = mode;
                try { Play(rom, (ushort)(0x1000 + 0x111 * m), m % 14, (m * 5 + 3) % 14, logs[m]); }
                finally { BotKeepers.t_sides = null; }
            });
            var all = new System.Collections.Generic.List<Shot>();
            foreach (var l in logs) all.AddRange(l);
            string Line(string name, Func<Shot, bool> pick)
            {
                int g = 0, k = 0, o = 0;
                foreach (Shot x in all) if (pick(x)) { if (x.End == 'G') g++; else if (x.End == 'K') k++; else o++; }
                return $"{name} G{g} K{k} O{o} save {(g + k == 0 ? 0 : 100 * k / (g + k))}%";
            }
            output.WriteLine($"keepers {level}: {all.Count} shots | " + Line("ordinary <48", x => x.Id == 0 && x.Dist < 48) + " | " +
                Line("ordinary 48-200", x => x.Id == 0 && x.Dist >= 48 && x.Dist < 200) + " | " + Line("super <48", x => x.Id != 0 && x.Dist < 48) +
                " | " + Line("super 48-200", x => x.Id != 0 && x.Dist >= 48 && x.Dist < 200) + " | " +
                Line("sharp angle |y|>=32 <200", x => x.Id == 0 && x.Dist < 200 && Math.Abs(x.Y) >= 32));
            if (Environment.GetEnvironmentVariable("KUNIO_KEEPER_DUMP") is { } dump)
                System.IO.File.WriteAllLines(System.IO.Path.Combine(dump, $"shots-{level}-{mode}.txt"),
                    all.ConvertAll(x => $"{x.End} {x.Id:X2} {x.Dist} {x.Y} {x.KeeperDx} {x.KeeperDy} {x.KeeperMovement:X2}"));
        }
    }

    private static int Bcd(byte v) => (v >> 4) * 10 + (v & 0x0F);
}
