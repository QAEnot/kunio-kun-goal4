using System;
using System.Linq;
using System.Threading.Tasks;
using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Xunit;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests.Flow;

/// <summary>E28.e: tactics by level (<see cref="BotTactics"/>).</summary>
public sealed class BotTacticsTests(ITestOutputHelper output)
{
    /// <summary>Play state: field players 0..9 the AI plays at X $200, Y $A0, all in formation ($0A).</summary>
    private static byte[] Field()
    {
        var ram = new byte[0x800];
        ram[0x59] = 2;
        for (int x = 0; x < 0x0A; x++)
        {
            ram[0x650 + x] = 0x80;
            ram[0x65C + x] = 0x0A;
            Place(ram, x, 0x200, 0xA0);
        }
        return ram;
    }

    private static void Place(byte[] ram, int o, int x, int y)
    {
        ram[0x314 + o] = (byte)x; ram[0x327 + o] = (byte)(x >> 8);
        ram[0x34D + o] = (byte)y; ram[0x360 + o] = (byte)(y >> 8);
    }

    private static void Own(byte[] ram, int owner) { ram[0x492] = 0x40; ram[0x4D6] = (byte)owner; }

    private static void Run(byte[] ram, BotSpeed team0)
    {
        try { BotTactics.t_sides = new[] { team0, BotSpeed.Normal }; BotTactics.Apply(ram); }
        finally { BotTactics.t_sides = null; }
    }

    private static int[] Orders(byte[] ram, int team, byte order) =>
        Enumerable.Range(0, 5).Select(i => team + 2 * i).Where(x => ram[0x65C + x] == order).ToArray();

    [Fact]
    public void ADangerousCarrierDrawsTheNearestTacklers()
    {
        byte[] ram = Field();
        Own(ram, 3);                                  // side 1's player near side 0's goal (X $70)
        Place(ram, 3, 0x100, 0xA0);
        Place(ram, 4, 0x120, 0xA0);
        Place(ram, 6, 0x140, 0xA0);
        Place(ram, 8, 0x300, 0xA0);
        ram[0x65C + 2] = 8;                           // the original's presser
        Run(ram, BotSpeed.Hard);
        Assert.Equal(new[] { 4, 6 }, Orders(ram, 0, 0x09));
        Assert.Equal(8, ram[0x65C + 2]);
        Assert.All(Orders(ram, 1, 0x09), _ => Assert.Fail("side 1 is Normal"));

        ram = Field();
        Own(ram, 3);
        Place(ram, 3, 0x1C0, 0xA0);                   // in side 0's half, beyond its third
        Run(ram, BotSpeed.Medium);
        Assert.Empty(Orders(ram, 0, 0x09));
        Run(ram, BotSpeed.Hard);
        Assert.Equal(3, Orders(ram, 0, 0x09).Length);

        ram = Field();
        Own(ram, 3);
        Place(ram, 3, 0x100, 0xA0);
        Run(ram, BotSpeed.Normal);
        Assert.Empty(Orders(ram, 0, 0x09));
    }

    [Fact]
    public void TheScoreTurnsTheTeamBackOrForward()
    {
        byte[] ram = Field();
        ram[0x559] = 1;                               // second half: Hard reads the score
        ram[0x52E] = 0x01;                            // side 0 ahead
        ram[0x650 + 2] = 0x90;                        // role $10
        Own(ram, 3);
        Place(ram, 3, 0x380, 0xA0);                   // far from side 0's goal: no tacklers
        Run(ram, BotSpeed.Hard);
        Assert.Equal(new[] { 0, 2, 4, 6, 8 }, Orders(ram, 0, 0x20));

        ram = Field();
        ram[0x559] = 1;
        ram[0x52F] = 0x01;                            // side 0 behind, with the ball
        ram[0x650 + 4] = 0xA0;                        // role $20
        Own(ram, 2);
        ram[0x65C + 2] = 0x0F;
        Run(ram, BotSpeed.Hard);
        Assert.Equal(new[] { 0, 4, 6, 8 }, Orders(ram, 0, 0x0C));
        Assert.Equal(0x0F, ram[0x65C + 2]);

        ram[0x559] = 0;                               // first half: the score is not read
        for (int x = 0; x < 0x0A; x += 2) if (x != 2) ram[0x65C + x] = 0x0A;
        Run(ram, BotSpeed.Hard);
        Assert.Empty(Orders(ram, 0, 0x0C));
    }

    /// <summary>
    /// Measurement, not a check (KUNIO_TACTICS_STATS = matches per run): CPU against CPU with the tactics at a level on one side and off
    /// on the other, sides swapped in half the matches; keepers and T358's speed stay Normal so only the tactics differ.
    /// </summary>
    [SkippableFact]
    public void TacticsStats()
    {
        string? count = Environment.GetEnvironmentVariable("KUNIO_TACTICS_STATS");
        Skip.If(count is null, "KUNIO_TACTICS_STATS not set (a measurement, not a check)");
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var rom = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        int matches = int.Parse(count!);
        var runs = new[] { (BotSpeed.Normal, 0), (BotSpeed.Medium, 0), (BotSpeed.Hard, 0) }.ToList();
        if (Environment.GetEnvironmentVariable("KUNIO_TACTICS_OFF") is { } offs)            // "mask,..." at Hard
            runs = offs.Split(',').Select(o => (BotSpeed.Hard, int.Parse(o))).ToList();
        foreach (var (level, off) in runs)
        {
            var results = new (int For, int Against, int Steps, bool Over, string? Error)[matches];
            Parallel.For(0, matches, m =>
            {
                int side = m & 1;
                BotTactics.t_sides = side == 0 ? new[] { level, BotSpeed.Normal } : new[] { BotSpeed.Normal, level };
                BotTactics.t_off = off;
                try { results[m] = Play(rom, (ushort)(0x2000 + 0x135 * m), (m >> 1) % 14, ((m >> 1) * 5 + 3) % 14, side); }
                finally { BotTactics.t_sides = null; BotTactics.t_off = 0; }
            });
            int f = 0, a = 0, won = 0, drawn = 0, lost = 0, errors = 0, steps = 0, over = 0;
            foreach (var r in results)
            {
                if (r.Error != null) { errors++; output.WriteLine($"  {level}: {r.Error}"); continue; }
                f += r.For; a += r.Against; steps += r.Steps; if (r.Over) over++;
                if (r.For > r.Against) won++; else if (r.For == r.Against) drawn++; else lost++;
            }
            output.WriteLine($"tactics {level} (off {off}) vs none: {matches} matches ({errors} stopped), goals {f}:{a}, won {won} drawn {drawn} lost {lost}, play steps {steps}, ended {over}");
        }
    }

    private static (int For, int Against, int Steps, bool Over, string? Error) Play(ClassicPrgRom rom, ushort seed, int team0, int team1, int side)
    {
        if (team1 == team0) team1 = (team1 + 1) % 14;
        var config = new MatchConfig(0, 0, team0: team0, team1: team1, penalties: false);
        ClassicMatch match = MatchStarter.Start(config, rom, seed).Match(rom, new MatchRules(config));
        var pads = new byte[HumanControl.Humans];
        int steps = 0;
        for (int s = 0; s < 40000 && !match.Over; s++)
        {
            try { match.Step(pads); }
            catch (NotSupportedException ex) { return (0, 0, 0, false, $"seed {seed:X4} step {s}: {ex.Message}"); }
            if (match.Ram[0x58] == 0 && match.Ram[0x59] == 2) steps++;
        }
        var e = match.Ram;
        int g0 = Bcd(e[0x52E]), g1 = Bcd(e[0x52F]);
        return side == 0 ? (g0, g1, steps, match.Over, null) : (g1, g0, steps, match.Over, null);
    }

    private static int Bcd(byte v) => (v >> 4) * 10 + (v & 0x0F);
}
