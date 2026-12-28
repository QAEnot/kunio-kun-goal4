using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class R5BotTests
{
    private static ClassicPrgRom Rom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        return new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom.Chr);
    }

    private static ClassicStepState.Scope Enter(BotSpeed level = BotSpeed.R5) =>
        ClassicStepState.Enter(new ClassicStepState { Rules = new MatchRules(new MatchConfig(botSpeed: level)) });

    [Fact]
    public void R5SeparatesTurboMovementFromTheCustomTacticsAndKeeperOverrides()
    {
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x652] = ram[0x65A] = 0x80;
        using var hard = Enter(BotSpeed.Hard);
        using (Enter())
        {
            Assert.Equal(BotSpeed.Normal, BotTactics.Level(0));
            Assert.Equal(BotSpeed.Normal, BotKeepers.Level(ram, 10));
            Assert.Equal(0x1D, T358Bots.Action(ram, 2, 0x21, T358Bots.ForSide(0)));
            Assert.Equal(0x21, T358Bots.Action(ram, 10, 0x21, T358Bots.ForSide(0)));
            Assert.Equal(0, T358Bots.VectorBoost(ram, 1, T358Bots.ForSide(1)));
            ram[0x686] = 0x80;
            Assert.Equal(0x1D, T358Bots.Action(ram, 10, 0x21, T358Bots.ForSide(0)));
            ram[0x59] = 6;
            ram[0x4D6] = 2;
            Assert.Equal(0x21, T358Bots.Action(ram, 2, 0x21, T358Bots.ForSide(0)));
        }
        Assert.Equal(BotSpeed.Hard, BotKeepers.Level(ram, 10));
        Assert.Equal(BotSpeed.Hard, BotTactics.Level(0));
        using var prime = Enter(BotSpeed.Prime);
        Assert.Equal(BotSpeed.Normal, T358Bots.ForSide(0));
    }

    [SkippableFact]
    public void OnlyTheComputerGetsR5RunProfiles()
    {
        var rom = Rom();
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x498] = 0x40;
        ram[0x45B] = 0x21;
        int Speed(BotSpeed level)
        {
            using var scope = Enter(level);
            ClassicPlanarMotion.SetVelocity(ram, 2, rom);
            return ram[0x3EA] | ram[0x3F8] << 8;
        }
        ram[0x59] = 2;
        Assert.Equal(Speed(BotSpeed.Normal), Speed(BotSpeed.R5));
        ram[0x652] = 0x80;
        Assert.Equal(990, Speed(BotSpeed.R5)); // 55 * 9 * 2
        ram[0x59] = 6;
        ram[0x4D6] = 2;
        Assert.Equal(1152, Speed(BotSpeed.R5)); // 64 * 9 * 2
        ram[0x652] = 0;
        Assert.Equal(Speed(BotSpeed.Normal), Speed(BotSpeed.R5));
    }

    [SkippableFact]
    public void MixedTeamsRunWithTheirOwnProfilesOnBothSides()
    {
        var rom = Rom();
        int Speed(MatchConfig config, int side)
        {
            using var scope = ClassicStepState.Enter(new ClassicStepState { Rules = new MatchRules(config) });
            var ram = new byte[ClassicMatch.StateSize];
            int x = 2 + side;
            ram[0x59] = 2;
            ram[0x496 + x] = 0x40;
            ram[0x459 + x] = 0x21;
            ram[0x650 + x] = 0x80;
            ClassicPlanarMotion.SetVelocity(ram, x, rom);
            return ram[0x3E8 + x] | ram[0x3F6 + x] << 8;
        }

        foreach (var first in Enum.GetValues<BotSpeed>())
        foreach (var second in Enum.GetValues<BotSpeed>())
        for (int host = 0; host < 2; host++)
        {
            var duel = new MatchConfig(0, 0, hostTeam: host, botSpeed: first, botSpeed1: second);
            Assert.Equal(Speed(new MatchConfig(0, 0, botSpeed: first), host), Speed(duel, host));
            Assert.Equal(Speed(new MatchConfig(0, 0, botSpeed: second), host ^ 1), Speed(duel, host ^ 1));
        }
    }

    [SkippableFact]
    public void CpuTeamsFinishBothHalvesWithDeterministicR5Inputs()
    {
        var rom = Rom();
        (ulong Hash, int Runs) Play(BotSpeed level)
        {
            var c = new MatchConfig(0, 0, botSpeed: level, halfSeconds: 60, overtime: false, penalties: false, goalReplays: false);
            var match = MatchStarter.Start(c, rom, 0x2468).Match(rom, new MatchRules(c));
            var pads = new byte[match.Humans == null ? 4 : 12];
            int runs = 0;
            while (!match.Over && match.Steps < 14000)
            {
                match.Step(pads);
                for (int p = 0; p < 10; p++)
                    if ((match.Ram[0x459 + p] & 127) == 0x1D) runs++;
            }
            Assert.True(match.Over);
            return (match.Hash(), runs);
        }
        var result = Play(BotSpeed.R5);
        Assert.True(result.Runs > 0);
        Assert.Equal(result, Play(BotSpeed.R5));
        Assert.NotEqual(result.Hash, Play(BotSpeed.Hard).Hash);
        Assert.NotEqual(result.Hash, Play(BotSpeed.Normal).Hash);
    }

    // Exercise the private R5 image from E28.f. The game itself never loads it.
    private static T358Machine Turbo()
    {
        string? path = Environment.GetEnvironmentVariable("KUNIO_T358_R5");
        Skip.If(string.IsNullOrEmpty(path), "Set KUNIO_T358_R5 for the R5 comparison.");
        var m = T358Machine.LoadR5(File.ReadAllBytes(path!));
        for (int i = 0; i < 50000 && m.Cpu.PC != 0xAE4D; i++) m.Cpu.Step();
        Assert.Equal(0xAE4D, m.Cpu.PC);
        m.Poke(0x70B, 2);
        m.Poke(0x57, 0x42);
        return m;
    }

    private static void Call(T358Machine m, int bank, ushort pc, byte x, byte a = 0, byte y = 0)
    {
        for (int i = 0; i < 2; i++)
        {
            m.Write(0x8000, (byte)(6 + i));
            m.Write(0x8001, (byte)(bank + i));
            m.Poke(0x708 + i, (byte)(bank + i));
        }
        var cpu = m.Cpu;
        cpu.PC = pc;
        cpu.S = 0xFD;
        cpu.P = Cpu6502.FlagI | Cpu6502.FlagU;
        cpu.X = x;
        cpu.A = a;
        cpu.Y = y;
        cpu.Z = 0;
        m.Poke(0x1FE, 0xFE);
        m.Poke(0x1FF, 0x5F);
        for (int i = 0; i < 20000 && cpu.PC != 0x5FFF; i++) cpu.Step();
        Assert.Equal(0x5FFF, cpu.PC);
    }

    [SkippableFact]
    public void R5MovementMatchesTurboForAllDirectionsAndSetPieceRoles()
    {
        var rom = Rom();
        using var scope = Enter();
        var m = Turbo();
        var ram = new byte[ClassicMatch.StateSize];
        const byte x = 2;
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x650 + x, 0x80);
        foreach (byte angle in Enumerable.Range(0, 8).Select(d => d << 5))
        foreach (byte kind in Enumerable.Range(0, 4))
        foreach (byte surface in Enumerable.Range(0, 4))
        foreach (byte flags in new byte[] { 0, 1, 16 })
        foreach (byte taker in new byte[] { 0xFF, 1, 2, 3 })
        foreach (byte request in new byte[] { 0x20, 0x21 })
        {
            Set(0x59, taker == 0xFF ? (byte)2 : (byte)6);
            Set(0x4D6, taker);
            Set(0x4D7 + x, kind);
            Set(0x130 + x, surface);
            Set(0x486 + x, flags);
            Set(0x496 + x, angle);
            Call(m, 6, 0x98CC, x, request);
            byte action = T358Bots.Action(ram, x, request, T358Bots.ForSide(x & 1));
            Assert.Equal(m.Ram[0x479 + x], action);
            Set(0x459 + x, action);
            if (action == 0x1D)
            {
                Call(m, 12, 0x99EB, x, 5);
                ClassicPlanarMotion.SetProfileVelocity(ram, x, 5, rom);
            }
            else
            {
                Call(m, 12, 0x994C, x);
                ClassicPlanarMotion.SetVelocity(ram, x, rom);
            }
            foreach (int address in new[] { 0x3E8, 0x3F6, 0x404, 0x412 })
                Assert.Equal(m.Ram[address + x], ram[address + x]);
        }
    }

    [SkippableFact]
    public void R5KeeperOrderMatchesTurboForSignedVelocitiesAndBothAxes()
    {
        var m = Turbo();
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x57] = 0x42;
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte subtype in new byte[] { 0, 1 })
        foreach (byte outside in new byte[] { 0, 0x80 })
        foreach (int speed in Enumerable.Range(0, 32))
        foreach (int axis in new[] { 0, 1 })
        {
            Set(0x510, subtype);
            Set(0x686 + side, outside);
            Set(0x402, (byte)(axis == 0 ? (side == 1 ? speed : -speed) : 0));
            Set(0x41E, (byte)(axis == 1 ? (side == 1 ? speed : -speed) : 0));
            for (int d = 0; d < 256; d++)
            {
                Set(0x1C, (byte)(axis == 0 ? d : 0));
                Set(0x1E, (byte)(axis == 1 ? d : 0));
                Call(m, 6, 0xAC50, side);
                Assert.Equal(m.Ram[0x666 + side], R5Keepers.Order(ram, side));
            }
        }
    }

    [SkippableFact]
    public void R5KeeperReactsOnTheCorrectSideOfTheBall()
    {
        var m = Turbo();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        void Point(int obj, int px, int py)
        {
            m.Write((ushort)(0x78A0 + obj), ram[0x314 + obj] = (byte)px);
            m.Write((ushort)(0x78C0 + obj), ram[0x327 + obj] = (byte)(px >> 8));
            m.Write((ushort)(0x7900 + obj), ram[0x34D + obj] = (byte)py);
            m.Write((ushort)(0x7920 + obj), ram[0x360 + obj] = (byte)(py >> 8));
        }
        Set(0x57, 0x42);
        Set(0x465, 5);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (int vx in new[] { -8, 0, 8 })
        foreach (int dx in new[] { -256, -25, -24, -1, 0, 1, 24, 43, 44, 55, 56, 256 })
        foreach (int dy in new[] { -20, -12, -11, 0, 11, 12, 19, 20 })
        foreach (byte subtype in new byte[] { 0, 1 })
        {
            Set(0x402, (byte)vx);
            Set(0x41E, 0);
            Set(0x510, subtype);
            Set(0x666 + side, 0x0A);
            Point(10 + side, 512, 192);
            Point(12, 512 + dx, 192 + dy);
            Call(m, 6, 0xA669, side);
            R5Keepers.React(ram, side);
            Assert.True(m.Ram[0x666 + side] == ram[0x666 + side],
                $"Keeper {side} vx {vx} dx {dx} dy {dy} subtype {subtype}");
        }
    }

    [SkippableFact]
    public void R5ShotChoiceMatchesTheExistingFieldDecision()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        foreach (byte side in new byte[] { 0, 1 })
        foreach (int kind in Enumerable.Range(0, 4))
        foreach (byte airborne in new byte[] { 0, 0x80 })
        {
            byte x = (byte)(2 + side);
            int px = side == 0 ? 712 : 312;
            m.Write((ushort)(0x78A0 + x), ram[0x314 + x] = (byte)px);
            m.Write((ushort)(0x78C0 + x), ram[0x327 + x] = (byte)(px >> 8));
            m.Write((ushort)(0x7900 + x), ram[0x34D + x] = 192);
            m.Poke(0x4D6, ram[0x4D6] = x);
            m.Poke(0x486 + x, ram[0x486 + x] = airborne);
            m.Poke(0x4FD + x, ram[0x4FD + x] = (byte)(kind << 6));
            for (int roll = 0; roll < 256; roll++)
            {
                m.Poke(0x45, ram[0x45] = (byte)roll);
                Call(m, 6, 0xA301, side, y: x);
                Assert.Equal((m.Cpu.P & Cpu6502.FlagC) != 0, ClassicAiTeam.ShotChance(ram, side, x, rom));
            }
        }
    }

    [SkippableFact]
    public void R5KeeperChoiceMatchesTurboAtThePowerAndHeightBoundaries()
    {
        var rom = Rom();
        using var scope = Enter();
        var m = Turbo();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        void Point(int obj, int px, int py, int pz)
        {
            m.Write((ushort)(0x78A0 + obj), ram[0x314 + obj] = (byte)px);
            m.Write((ushort)(0x78C0 + obj), ram[0x327 + obj] = (byte)(px >> 8));
            m.Write((ushort)(0x7900 + obj), ram[0x34D + obj] = (byte)py);
            m.Write((ushort)(0x7920 + obj), ram[0x360 + obj] = (byte)(py >> 8));
            m.Write((ushort)(0x7960 + obj), ram[0x386 + obj] = (byte)pz);
            m.Write((ushort)(0x7980 + obj), ram[0x399 + obj] = (byte)(pz >> 8));
        }
        Set(0x57, 0x42);
        Set(0x45, 0);
        Set(0x59, 2);
        foreach (byte x in new byte[] { 10, 11 })
        foreach (int kind in Enumerable.Range(0, 4))
        foreach (int margin in new[] { -1, 0, 1 })
        foreach (int offset in new[] { -24, -16, -8, 0, 8, 16, 24 })
        foreach (int z in new[] { 16, 28, 31, 32, 40 })
        foreach (int rise in new[] { 0, 2, -5 })
        foreach (byte subtype in new byte[] { 0, 1 })
        {
            int kx = x == 11 ? 864 : 160;
            Point(x, kx, 192, 0);
            Point(12, kx + (x == 11 ? -16 : 16), 192 + offset, z);
            Set(0x402, (byte)(x == 11 ? 8 : -8));
            Set(0x650 + x, 0x80);
            Set(0x65C + x, 0x0E);
            Set(0x4FD + x, (byte)((kind << 6) | kind));
            Set(0x4E4 + x, 40);
            Set(0x4F0, (byte)(40 + new[] { 20, 15, 12, 8 }[kind] + margin));
            Set(0x510, subtype);
            Set(0x43A, (byte)rise);
            Set(0x479 + x, 0xFF);
            Set(0x4B0 + x, 0xFF);
            Call(m, 6, 0x89DD, x);
            ClassicAiOrders.Run(ram, x, rom);
            Assert.True(m.Ram[0x479 + x] == ram[0x479 + x] && m.Ram[0x4B0 + x] == ram[0x4B0 + x],
                $"Keeper {x} kind {kind} power margin {margin} offset {offset} height {z} rise {rise} subtype {subtype}. " +
                $"R5 {m.Ram[0x479+x]:X2}/{m.Ram[0x4B0+x]:X2}, Core {ram[0x479+x]:X2}/{ram[0x4B0+x]:X2}.");
        }
    }
}
