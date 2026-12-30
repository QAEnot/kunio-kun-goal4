using Kunio.Game.Core.Flow;
using Kunio.Nes.Oracle;
using Kunio.Nes.Oracle.T358;
using Xunit;

namespace Kunio.Game.Core.Tests.Flow;

public sealed class R5BotTests(Xunit.Abstractions.ITestOutputHelper log)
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
    private static T358Machine LoadR5()
    {
        string? path = Environment.GetEnvironmentVariable("KUNIO_T358_R5");
        Skip.If(string.IsNullOrEmpty(path), "Set KUNIO_T358_R5 for the R5 comparison.");
        return T358Machine.LoadR5(File.ReadAllBytes(path!));
    }

    private static T358Machine Turbo()
    {
        var m = LoadR5();
        for (int i = 0; i < 50000 && m.Cpu.PC != 0xAE4D; i++) m.Cpu.Step();
        Assert.Equal(0xAE4D, m.Cpu.PC);
        m.Poke(0x70B, 2);
        m.Poke(0x57, 0x42);
        return m;
    }

    private static void Call(T358Machine m, int bank, ushort pc, byte x, byte a = 0, byte y = 0, byte z = 0,
        int? upperBank = null)
    {
        for (int i = 0; i < 2; i++)
        {
            m.Write(0x8000, (byte)(6 + i));
            byte page = (byte)(i == 0 ? bank : upperBank ?? (bank + 1));
            m.Write(0x8001, page);
            m.Poke(0x708 + i, page);
        }
        var cpu = m.Cpu;
        cpu.PC = pc;
        cpu.S = 0xFD;
        cpu.P = Cpu6502.FlagI | Cpu6502.FlagU;
        cpu.X = x;
        cpu.A = a;
        cpu.Y = y;
        cpu.Z = z;
        m.Poke(0x1FE, 0xFE);
        m.Poke(0x1FF, 0x5F);
        int limit = pc == 0x8015 ? 100000 : 20000;
        for (int i = 0; i < limit && cpu.PC != 0x5FFF; i++) cpu.Step();
        Assert.Equal(0x5FFF, cpu.PC);
    }

    [SkippableFact]
    public void R5KeeperPassTargetChecksTheTeamsDirectionOnBothSides()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        Set(0x492, 0x40);
        Set(0x72C, 0);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte direction in new byte[] { 0, 0x40, 0x80, 0xFF })
        foreach (byte zone in new byte[] { 0, 0x80 })
        {
            byte keeper = (byte)(10 + side);
            m.Write((ushort)(0x7BDA + side), side);
            m.Write((ushort)(0x7BDA + (side ^ 1)), 0xFF);
            m.Write((ushort)(0x7800 + side), ram[0x568 + side] = side);
            m.Write((ushort)(0x7820 + side), 0);
            Set(0x650 + side, 0);
            Set(0x650 + keeper, 0xB0);
            Set(0x300, side);
            Set(0x4D6, keeper);
            Set(0x67C + side, direction);
            Set(0x686 + side, zone);
            Set(0x67A + side, (byte)(4 + side));
            Call(m, 6, 0xBC70, 0);
            ClassicAiTeam.TeamPassTarget(ram, side, rom);
            Assert.Equal(m.Ram[0x67A + side], ram[0x67A + side]);
            Assert.Equal(direction >= 0x80 ? keeper : 15, ram[0x67A + side] & 15);
        }
    }

    [SkippableFact]
    public void R5BothRestartControllersConsumeTheSameIncomingSide()
    {
        var m = Turbo();
        m.Poke(0x59, 2);
        m.Write(0x7BDA, 0);
        m.Write(0x7BDB, 1);
        foreach (byte timer in new byte[] { 3, 2, 1 })
        foreach (byte side in new byte[] { 0, 1 })
        {
            m.Poke(0x72C, timer);
            m.Poke(0x67A, 0x64);
            m.Poke(0x67B, 0x93);
            Call(m, 6, 0xBC70, 0, z: side);
            Assert.Equal(0xFF, m.Ram[0x67A + side]);
            Assert.Equal(side == 0 ? 0x93 : 0x64, m.Ram[0x67A + (side ^ 1)]);
        }
    }

    [SkippableFact]
    public void R5PossessionsCompareWholeTeamCallsFromTheSameLivePositions()
    {
        var m = LoadR5();
        m.SkipPixels = true;
        var rom = Rom();
        using var scope = Enter();
        long frame = -1;
        m.OnStep = live =>
        {
            if (frame == live.Frames) return;
            frame = live.Frames;
            if (frame is >= 1200 and < 1320 && frame % 60 < 6) live.Pads[0] = 0x80;
        };
        T358Menus.ToMatch(m);
        Assert.Equal(2, m.Ram[0x70B]);
        var port = new byte[ClassicMatch.StateSize];
        int tick = 0, owner = -1, start = 0, bad = 0, mismatches = 0, exit = -1, compared = 0;
        int[] complete = new int[2], matched = new int[2];
        int nativeKeeperOverrides = 0, overrideSide = -1;
        string first = "", holderDiff = "";
        int[] fields = { 0x65C, 0x479, 0x4B0, 0x668 };
        int[] teamFields = { 0x674, 0x676, 0x678, 0x67C, 0x67E, 0x530, 0x686 };
        Assert.Equal(0, m.Ram[0x52C]);
        Assert.Equal(2, m.Ram[0x52D]);
        int expectedSide = -1, restartCalls = 0, changedKeeper = -1;
        var timers = new byte[T358Passes.Size];
        timers[10] = 0xFF;
        var isolated = Turbo();
        long keeperFrame = -1;
        int uninterrupted = 0;
        m.OnStep = live =>
        {
            var cpu = live.Cpu;
            if (cpu.PC == 0xB4B2 && live.PrgBank(0) == 8 && live.Ram[0x59] == 2 && live.Ram[0x72C] != 0)
            {
                // Capture before the pad loop overwrites the pending actions.
                live.Ram[..0x800].CopyTo(port);
                for (int side = 0; side < 2; side++)
                    port[0x568 + side] = live.Wram[0x1800 + live.Wram[0x1BDA + side]];
                timers[5] = live.Ram[0x72C];
                ClassicStepState.CurrentPasses!.Load(timers);
                expectedSide = ClassicAiTeam.R5RestartSide(port);
            }
            if (exit >= 0 && live.PrgBank(0) == 6)
            {
                if (cpu.PC == 0x9C45 && live.Ram[0x72C] != 0)
                {
                    Assert.Equal(expectedSide, cpu.Z);
                    restartCalls++;
                }
                if (cpu.PC == 0x8858) keeperFrame = live.Frames;
                if (cpu.PC == 0x88B0 && cpu.Z == 0xFF && keeperFrame >= 0 && live.Frames > keeperFrame)
                    changedKeeper = cpu.X;
            }
            if (cpu.PC == 0xBF0B && live.PrgBank(1) == 7 && exit >= 0)
                overrideSide = cpu.X;
            if (cpu.PC == exit)
            {
                exit = -1;
                compared++;
                Assert.Equal(live.Ram[0x678], port[0x678]);
                Assert.Equal(live.Ram[0x679], port[0x679]);
                Assert.Equal(live.Ram[0x67A], port[0x67A]);
                Assert.Equal(live.Ram[0x67B], port[0x67B]);
                Assert.Equal(live.Ram[0x45], port[0x45]);
                Assert.Equal(live.Ram[0x46], port[0x46]);
                if (overrideSide >= 0)
                {
                    Assert.Equal(live.Ram[0x666 + overrideSide], port[0x666 + overrideSide]);
                    nativeKeeperOverrides++;
                    overrideSide = -1;
                }
                bool difference = false;
                for (int p = 0; p < 12; p++)
                {
                    if (port[0x650 + p] < 128) continue;
                    foreach (int address in fields)
                    {
                        if (port[address + p] == live.Ram[address + p]) continue;
                        // The live frame interrupt changed the slot index. The
                        // independent call above must agree with the port exactly.
                        bool interrupted = tick == 468 && p == 10 && changedKeeper == p && address is 0x479 or 0x4B0;
                        Assert.True(interrupted,
                            $"tick {tick} p{p} {address:X} R5 {live.Ram[address + p]:X2} port {port[address + p]:X2}");
                        difference = true;
                        if (first != "" && (p != owner || holderDiff != "")) continue;
                        string detail = $"{tick} p{p} {address:X} R5 {live.Ram[address + p]:X2} port {port[address + p]:X2}";
                        if (first == "") first = detail;
                        if (p == owner && holderDiff == "") holderDiff = detail;
                    }
                }
                if (difference) { bad++; mismatches++; }
            }
            if (cpu.PC != 0x8015 || live.PrgBank(0) != 6 || live.Ram[0x59] != 2) return;
            Assert.Equal(-1, exit);
            int now = (live.Ram[0x492] & 64) != 0 ? live.Ram[0x4D6] : -1;
            if (now >= 10 || now >= 0 && live.Ram[0x650 + now] < 128) now = -1;
            if (now != owner)
            {
                if (owner >= 0)
                {
                    complete[owner & 1]++;
                    if (holderDiff == "") matched[owner & 1]++;
                    Assert.Equal("", holderDiff);
                    log.WriteLine($"owner {owner} ticks {start+1}-{tick} differences {bad} first {first}, holder {holderDiff}");
                }
                owner = now;
                start = tick;
                bad = 0;
                first = holderDiff = "";
            }
            tick++;
            changedKeeper = -1;
            keeperFrame = -1;
            if (live.Ram[0x72C] == 0)
            {
                expectedSide = -1;
                ClassicStepState.CurrentPasses!.Clear();
            }
            else Assert.Equal(cpu.Z, expectedSide);
            // PrimeR5 mapping. Classic $74 packs pose and facing. R5 keeps
            // visibility, animation, facing and the A147 pose id separately.
            live.Ram[..0x800].CopyTo(port);
            live.Wram.Slice(0x1A40, 13).CopyTo(port.AsSpan(0xD9));
            for (int p = 0; p < 13; p++)
                port[0x74 + p] = (byte)((live.Wram[0x1B60 + p] & 127) | (live.Wram[0x1B70 + p] & 128));
            if (owner >= 0) Assert.True(live.Wram[0x1A20 + owner] < 128);
            for (int side = 0; side < 2; side++)
            {
                port[0x52C + side] = Teams.EngineTeam(live.Ram[0x52C + side]);
                byte controller = live.Wram[0x1BDA + side];
                Assert.InRange(controller, (byte)0, (byte)11);
                port[0x568 + side] = live.Wram[0x1800 + controller];
                port[0x570 + side] = live.Wram[0x1820 + controller];
            }
            for (int axis = 0; axis < 3; axis++)
            for (int part = 0; part < 3; part++)
                live.Wram.Slice(0x1880 + 0x60 * axis + 32 * part, 13).CopyTo(port.AsSpan(0x301 + 0x39 * axis + 19 * part));
            ClassicAiTeam.TeamStep(port, rom, expectedSide);

            // Replay every whole team call without an intervening frame interrupt.
            // Core must agree even on the call where the live machine clobbers Z.
            for (int i = 0; i < 0x800; i++) isolated.Poke(i, live.Ram[i]);
            for (int i = 0; i < 0x2000; i++) isolated.Write((ushort)(0x6000 + i), live.Wram[i]);
            Call(isolated, 6, 0x8015, cpu.X, cpu.A, cpu.Y, cpu.Z);
            for (int p = 0; p < 12; p++)
            {
                if (port[0x650 + p] < 128) continue;
                foreach (int address in fields)
                    if (isolated.Ram[address + p] != port[address + p])
                        Assert.Fail($"tick {tick} p{p} {address:X} isolated {isolated.Ram[address+p]:X2} port {port[address+p]:X2}");
            }
            Assert.Equal(isolated.Ram[0x67A], port[0x67A]);
            Assert.Equal(isolated.Ram[0x67B], port[0x67B]);
            Assert.Equal(isolated.Ram[0x45], port[0x45]);
            Assert.Equal(isolated.Ram[0x46], port[0x46]);
            // Closest players and distances, requests, pass direction and mark,
            // formation and keeper zones must also survive the call.
            for (int side = 0; side < 2; side++)
            {
                foreach (int row in teamFields)
                    Assert.Equal(isolated.Ram[row + side], port[row + side]);
            }
            uninterrupted++;
            exit = 1 + live.Ram[0x101 + cpu.S] + 256 * live.Ram[0x102 + cpu.S];
        };
        for (int i = 0; i < 20000 && tick < 2400; i++)
        {
            m.Pads[0] = m.Pads[1] = (byte)(i % 90 < 6 ? 1 : 0);
            m.RunFrame();
        }
        log.WriteLine($"ticks {tick}, mismatches {mismatches}, overrides {nativeKeeperOverrides}, pending {exit}");
        Assert.Equal(2400, tick);
        Assert.Equal(tick, compared);
        Assert.Equal(6, restartCalls);
        Assert.Equal(1109, nativeKeeperOverrides);
        Assert.Equal(tick, uninterrupted);
        log.WriteLine($"holders {matched[0]}/{complete[0]} and {matched[1]}/{complete[1]}");

        Assert.Equal(new[] { 15, 26 }, complete);
        Assert.Equal(complete, matched);
        Assert.InRange(mismatches, 0, 1);
    }

    private static void SetPoint(T358Machine m, byte[] ram, int obj, int x, int y)
    {
        m.Write((ushort)(0x78A0 + obj), ram[0x314 + obj] = (byte)x);
        m.Write((ushort)(0x78C0 + obj), ram[0x327 + obj] = (byte)(x >> 8));
        m.Write((ushort)(0x7900 + obj), ram[0x34D + obj] = (byte)y);
        m.Write((ushort)(0x7920 + obj), ram[0x360 + obj] = (byte)(y >> 8));
    }

    [SkippableFact]
    public void R5HighBallSteeringUsesThePlayersClassOnBothRoutes()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        Set(0x524, 0);
        Set(0x3F4, 0);
        Set(0x410, 0);
        m.Write(0x796C, ram[0x392] = 40);
        m.Write(0x798C, ram[0x3A5] = 0);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte kind in new byte[] { 0, 1, 2, 3 })
        foreach (int offset in new[] { 7, 8, 11, 12, 15, 16 })
        foreach (bool vertical in new[] { false, true })
        foreach (bool shooting in new[] { false, true })
        {
            byte x = (byte)(2 + side);
            int sign = side == 0 ? 1 : -1;
            SetPoint(m, ram, x, 512, 192);
            SetPoint(m, ram, x ^ 1, 512, 192);
            SetPoint(m, ram, 12, 512 + (vertical ? 0 : sign * offset), 192 + (vertical ? sign * offset : 0));
            Set(0x4FD + x, (byte)(kind << 6));
            Set(0x650 + x, 0x80);
            Set(0x486 + x, 0);
            Set(0x496 + x, 0xFF);
            Set(0x4B0 + x, 0xFF);
            Set(0x479 + x, 0xFF);
            Set(0x45, 2);
            Set(0x46, 0);
            Call(m, 6, shooting ? (ushort)0x9376 : (ushort)0x85F7, x);
            ClassicAiOrders.Handler(ram, x, shooting ? 0x25 : 6, rom);
            foreach (int address in new[] { 0x479 + x, 0x4B0 + x, 0x650 + x, 0x45, 0x46 })
                Assert.True(m.Ram[address] == ram[address],
                    $"p{x} class {kind} offset {offset} vertical {vertical} shooting {shooting} {address:X} R5 {m.Ram[address]} port {ram[address]}");
        }
    }

    [SkippableFact]
    public void R5KeeperPositionMatchesBothSidesAndHighBallClassOverrides()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        Set(0x5C, 0);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte kind in new byte[] { 0, 1, 2, 3 })
        foreach (byte height in new byte[] { 0, 23, 24 })
        foreach (int radius in new[] { 64, 144 })
        foreach (int keeperZ in new[] { 0, -11, -12 })
        foreach (int sector in Enumerable.Range(0, 8))
        {
            byte keeper = (byte)(10 + side);
            int sign = side == 0 ? 1 : -1;
            double angle = (sector + 0.5) * Math.PI / 8;
            SetPoint(m, ram, keeper, 512 - sign * 352, 192);
            SetPoint(m, ram, 12, 512 - sign * 376 + sign * (int)Math.Round(radius * Math.Sin(angle)),
                192 - (int)Math.Round(radius * Math.Cos(angle)));
            m.Write(0x796C, ram[0x392] = height);
            m.Write((ushort)(0x7960 + keeper), ram[0x386 + keeper] = (byte)keeperZ);
            m.Write((ushort)(0x7980 + keeper), ram[0x399 + keeper] = (byte)(keeperZ >> 8));
            Set(0x4D6, (byte)(3 - side));
            Set(0x52A + (1 - side), 0x80);
            Set(0x4FD + keeper, (byte)(kind << 6));
            Set(0x650 + keeper, 0xB0);
            Set(0x668 + keeper, 0xF1);
            Set(0x459 + keeper, 1);
            Set(0x479 + keeper, 0xFF);
            Set(0x4B0 + keeper, 0xFF);
            Call(m, 6, 0x8858, keeper);
            ClassicAiOrders.Handler(ram, keeper, 0x0D, rom);
            foreach (int start in new[] { 0x620, 0x62C, 0x638, 0x644, 0x479, 0x4B0 })
                Assert.True(m.Ram[start + keeper] == ram[start + keeper],
                    $"p{keeper} class {kind} z {height}/{keeperZ} radius {radius} sector {sector} {start:X} R5 {m.Ram[start+keeper]} port {ram[start+keeper]}");
        }
    }

    [SkippableFact]
    public void R5RestartUsesTheQueueBeforeInputAndSurvivesRollback()
    {
        var rom = Rom();
        var config = new MatchConfig(botSpeed: BotSpeed.R5);
        var match = MatchStarter.Start(config, rom, 0x2468).Match(rom, new MatchRules(config));
        var pads = new byte[match.Humans == null ? 4 : 12];
        for (int step = 0; step < 190; step++)
        {
            pads[0] = (byte)(step >= 120 && step < 125 ? 0x80 : 0);
            match.Step(pads);
        }
        Assert.Equal(2, match.Ram[0x59]);
        var snapshot = match.SaveState();
        snapshot[0x5C] = 0;
        snapshot[0x4D6] = 4;
        snapshot[0x492] = 0x80;
        snapshot[0x678] = snapshot[0x679] = 0xFF;
        snapshot[0x67A] = 0x66;
        snapshot[0x67B] = 0x99;
        snapshot[0x486] = snapshot[0x487] = 0;
        snapshot[ClassicMatch.StateSize + 3 + 5] = 2; // T358Passes, low nibble
        foreach (byte queued in new byte[] { 0xFF, 1 })
        {
            snapshot[0x479] = snapshot[0x47A] = queued;
            match.LoadState(snapshot);
            match.Step(pads);
            Assert.Equal(queued == 1 ? 0xFF : 0x66, match.Ram[0x67A]);
            Assert.Equal(queued == 1 ? 0x99 : 0xFF, match.Ram[0x67B]);
            var after = match.SaveState();
            match.Step(pads);
            match.LoadState(snapshot);
            match.Step(pads);
            Assert.Equal(after, match.SaveState());
        }
    }

    [SkippableFact]
    public void R5RestartDoesNotClearAnotherProfileOrIndexByPlayerNumber()
    {
        var rom = Rom();
        foreach (int side in new[] { 0, 1 })
        foreach (var other in new[] { BotSpeed.Prime, BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard })
        {
            var config = new MatchConfig(0, 0, hostTeam: side, botSpeed: BotSpeed.R5, botSpeed1: other);
            var state = new ClassicStepState { Rules = new MatchRules(config) };
            using var scope = ClassicStepState.Enter(state);
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x59] = 2;
            ram[0x57] = 0x42;
            ram[0x568] = 4;
            ram[0x569] = 7;
            ram[0x678] = ram[0x679] = 0xFF;
            ram[0x67A] = 0x66;
            ram[0x67B] = 0x99;
            ram[0x300] = (byte)side;
            ram[0x47D] = ram[0x480] = 0xFF;
            ram[0x67E] = 0x43;
            Assert.Equal(-1, ClassicAiTeam.R5RestartSide(ram));
            ram[0x5C] = 0x44;
            state.Passes.Tick(ram);
            ram[0x5C] = 0;
            int selected = ClassicAiTeam.R5RestartSide(ram);
            Assert.Equal(1, selected);
            ClassicAiTeam.TeamStep(ram, rom, selected);
            Assert.Equal(0x66, ram[0x67A]);
            Assert.Equal(side == 1 ? 0x9F : 0x99, ram[0x67B]);
            Assert.Equal(0x43, ram[0x67E]);
        }
    }

    [SkippableFact]
    public void R5GoalKickWaitsForTheReceiverAndConsumesOnlyThePassingSidesRequest()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (int movement in Enumerable.Range(0, 256))
        foreach (bool arrived in new[] { false, true })
        {
            byte keeper = (byte)(10 + side);
            int spot = side == 0 ? 194 : 839;
            SetPoint(m, ram, keeper, arrived ? spot : 512, 192);
            Set(0x459 + side, (byte)movement);
            Set(0x486 + keeper, 0);
            Set(0x479 + keeper, 0xFF);
            Set(0x4B0 + keeper, 0xFF);
            Set(0x67E + side, 0x80);
            Set(0x678 + side, 0);
            Set(0x678 + (1 - side), 1);
            Call(m, 6, 0x94A5, keeper);
            ClassicAiOrders.Handler(ram, keeper, 0x27, rom);
            Assert.Equal(m.Ram[0x479 + keeper], ram[0x479 + keeper]);
            Assert.Equal(m.Ram[0x4B0 + keeper], ram[0x4B0 + keeper]);
            Assert.Equal(m.Ram[0x67E + side], ram[0x67E + side]);
            Assert.Equal(m.Ram[0x678 + side], ram[0x678 + side]);
            Assert.Equal(1, ram[0x678 + (1 - side)]);
            bool passed = ram[0x479 + keeper] == 0x0A;
            Assert.Equal(passed ? 0xFF : 0, ram[0x678 + side]);
            if (!arrived) Assert.False(passed);
        }
    }

    [SkippableFact]
    public void R5GoalKickRulesAreLocalToTheSelectedTeamAndOpenPlay()
    {
        var rom = Rom();
        foreach (int side in new[] { 0, 1 })
        foreach (var other in new[] { BotSpeed.Prime, BotSpeed.Normal, BotSpeed.Medium, BotSpeed.Hard })
        {
            var config = new MatchConfig(0, 0, hostTeam: side, botSpeed: BotSpeed.R5, botSpeed1: other);
            using var scope = ClassicStepState.Enter(new ClassicStepState { Rules = new MatchRules(config) });
            foreach (int team in new[] { 0, 1 })
            foreach (byte phase in new byte[] { 2, 6 })
            foreach (byte move in new byte[] { 0, 6, 0x55 })
            {
                var ram = new byte[ClassicMatch.StateSize];
                int x = 10 + team;
                int spot = team == 0 ? 194 : 839;
                ram[0x59] = phase;
                ram[0x57] = 0x42;
                ram[0x459 + team] = move;
                ram[0x314 + x] = (byte)spot;
                ram[0x327 + x] = (byte)(spot >> 8);
                ram[0x34D + x] = 192;
                ClassicAiOrders.Handler(ram, x, 0x27, rom);
                bool r5 = team == side && phase == 2;
                Assert.Equal(r5 && move != 0 ? 1 : 0x0A, ram[0x479 + x]);
                Assert.Equal(r5 && move == 0 ? 0xFF : 0, ram[0x678 + team]);
                Assert.Equal(0, ram[0x678 + (1 - team)]);
            }
        }
    }

    [SkippableFact]
    public void R5KickExitsConsumeRequestsForBothSides()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x40);
        Set(0x524, 0);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte request in new byte[] { 0, 1, 2, 0xFF })
        foreach (var (pc, order, action) in new[] { (0x8734, 4, 9), (0x8AC8, 15, 10), (0x9376, 0x25, 0x31), (0x9376, 0x25, 0x34) })
        {
            byte x = (byte)(2 + side);
            bool high = action == 0x34;
            SetPoint(m, ram, x, 512, 192);
            SetPoint(m, ram, 12, 512 + (side == 0 ? 40 : -40), 192);
            m.Write(0x796C, ram[0x392] = high ? (byte)40 : (byte)0);
            m.Write(0x798C, ram[0x3A5] = 0);
            Set(0x459 + x, side == 0 ? (byte)0x81 : (byte)0x93);
            m.Write((ushort)(0x7A20 + x), side == 0 ? (byte)0 : (byte)0x88);
            m.Write((ushort)(0x7B70 + x), ram[0x74 + x] = (byte)((side ^ 1) << 7));
            Set(0x486 + x, high ? (byte)128 : (byte)0);
            Set(0x479 + x, 0xFF);
            Set(0x4B0 + x, 0xFF);
            Set(0x45, high ? (byte)0xC0 : (byte)1);
            Set(0x46, 0);
            Set(0x678 + side, request);
            Set(0x678 + (1 - side), 1);
            Call(m, 6, (ushort)pc, x);
            ClassicAiOrders.Handler(ram, x, order, rom);
            Assert.Equal(action, m.Ram[0x479 + x]);
            Assert.Equal(m.Ram[0x479 + x], ram[0x479 + x]);
            Assert.Equal(m.Ram[0x4B0 + x], ram[0x4B0 + x]);
            Assert.Equal(m.Ram[0x678 + side], ram[0x678 + side]);
            Assert.Equal(0xFF, ram[0x678 + side]);
            Assert.Equal(1, ram[0x678 + (1 - side)]);
            Assert.Equal(m.Ram[0x45], ram[0x45]);
            Assert.Equal(m.Ram[0x46], ram[0x46]);
        }
    }

    [SkippableFact]
    public void R5VolleyUsesThePoseFromTheMovementScriptIndependentlyOfFacing()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte facing in new byte[] { 0, 128 })
        for (int index = 0; index <= 0x5C; index++)
        {
            // The $51 entry starts with an immediate end command (no pose).
            if (index == 0x51) continue;
            byte move = (byte)(index | 0x80);
            byte x = (byte)(2 + side);
            SetPoint(m, ram, x, 512, 192);
            SetPoint(m, ram, 12, 512 + (side == 0 ? 40 : -40), 192);
            Set(0x459 + x, move);
            Set(0x46C + x, 0);
            Set(0x94 + x, 0);
            Set(0x87 + x, 0);
            Set(0x479 + x, 0xFF);
            Set(0x4B0 + x, 0xFF);
            Set(0x678 + side, 1);
            // 1C:8000 selects the frame at $7A20 using the player script table.
            Set(0x30, 0);
            Set(0x31, 0x82);
            Set(0x79B, x);
            Set(0x79E, move);
            m.Write((ushort)(0x7B70 + x), ram[0x74 + x] = facing);
            Call(m, 0x1C, 0x8000, x, upperBank: index >= 0x46 ? 0x1E : 0x1D);
            Call(m, 6, 0x9376, x);
            ClassicAiOrders.Handler(ram, x, 0x25, rom);
            Assert.True(m.Ram[0x479 + x] == ram[0x479 + x],
                $"side {side}, move {move:X2}, pose {m.Wram[0x1A20+x]:X2}, facing {facing:X2}, R5 {m.Ram[0x479+x]:X2}, Core {ram[0x479+x]:X2}");
            Assert.Equal(m.Ram[0x4B0 + x], ram[0x4B0 + x]);
            Assert.Equal(m.Ram[0x678 + side], ram[0x678 + side]);
        }
    }

    [SkippableFact]
    public void R5PassExecutionConsumesTheRequestAndUsesTheCurrentCaptain()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        ram[0x59] = 2;
        ram[0x57] = 0x42;
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte direction in new byte[] { 0xFF, 0x80, 0x40 })
        foreach (byte state in new byte[] { 0, 128 })
        {
            byte x = (byte)(2 + side);
            m.Write((ushort)(0x7BDA + side), side);
            m.Write((ushort)(0x7800 + side), ram[0x568 + side] = (byte)(6 + side));
            m.Poke(0x486 + x, ram[0x486 + x] = state);
            m.Poke(0x678 + side, ram[0x678 + side] = 0);
            m.Poke(0x67C + side, ram[0x67C + side] = direction);
            Call(m, 6, 0x873F, x);
            ClassicAiOrders.Handler(ram, x, 2, rom);
            Assert.Equal(m.Ram[0x479 + x], ram[0x479 + x]);
            Assert.Equal(m.Ram[0x67E + side], ram[0x67E + side]);
            Assert.Equal(m.Ram[0x678 + side], ram[0x678 + side]);
            Assert.Equal(0xFF, ram[0x678 + side]);
        }
    }

    [SkippableFact]
    public void R5RepeatedCallsDuringARequestOrKickOnlyUpdateTheTarget()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        Set(0x492, 0x40);
        Set(0x72C, 0);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte move in new byte[] { 1, 9, 10, 0x38, 0x39, 0x3A, 0x46 })
        {
            byte x = (byte)(2 + side);
            m.Write((ushort)(0x7BDA + side), side);
            m.Write((ushort)(0x7BDA + (side ^ 1)), 0xFF);
            m.Write((ushort)(0x7800 + side), ram[0x568 + side] = side);
            m.Write((ushort)(0x7820 + side), ram[0x570 + side] = 0x40);
            Set(0x650 + side, 0);
            Set(0x650 + x, 0x88);
            Set(0x4D6, x);
            Set(0x459 + x, (byte)(move | 0x80));
            Set(0x52A + side, 0x80);
            Set(0x67A + side, 0xFF);
            Set(0x678 + side, move == 1 ? (byte)1 : (byte)0xFF);
            Call(m, 6, 0xBC70, 0);
            ClassicAiTeam.TeamPassTarget(ram, side, rom);
            Assert.Equal(m.Ram[0x67A + side], ram[0x67A + side]);
            Assert.Equal(x, ram[0x67A + side] & 15);
            Assert.Equal(m.Ram[0x678 + side], ram[0x678 + side]);
            Assert.Equal(m.Ram[0x650 + x], ram[0x650 + x]);
        }
    }

    [SkippableFact]
    public void R5KeeperJumpsOnTheApproachingHighBallOnlyInItsZone()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        Set(0x524, 0);
        Set(0x465, 0x86);
        m.Write(0x796C, ram[0x392] = 40);
        m.Write(0x798C, ram[0x3A5] = 0);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte zone in new byte[] { 0, 0x80 })
        foreach (int vx in Enumerable.Range(0, 256))
        {
            byte keeper = (byte)(10 + side);
            int x = side == 0 ? 160 : 864;
            SetPoint(m, ram, keeper, x, 192);
            SetPoint(m, ram, 12, x, 193);
            Set(0x686 + side, zone);
            Set(0x402, (byte)vx);
            Set(0x4FD + keeper, 0x40);
            Set(0x650 + keeper, 0xB0);
            Set(0x486 + keeper, 0);
            Set(0x496 + keeper, 0);
            Set(0x4B0 + keeper, 0);
            Set(0x479 + keeper, 0xFF);
            Set(0x45, 2);
            Set(0x46, 0);
            Call(m, 6, 0x92EC, keeper);
            ClassicAiOrders.Handler(ram, keeper, 0x24, rom);
            Assert.Equal(m.Ram[0x479 + keeper], ram[0x479 + keeper]);
            Assert.Equal(m.Ram[0x4B0 + keeper], ram[0x4B0 + keeper]);
            Assert.Equal(m.Ram[0x45], ram[0x45]);
        }
    }

    [SkippableFact]
    public void R5KeeperTakesPositionOnlyOnTheConfiguredSideWithActualPossession()
    {
        var rom = Rom();
        foreach (int host in new[] { 0, 1 })
        foreach (int side in new[] { 0, 1 })
        foreach (byte possession in new byte[] { 0, 0x80 })
        foreach (var other in new[] { BotSpeed.Normal, BotSpeed.Prime, BotSpeed.Hard })
        {
            var config = new MatchConfig(0, 0, hostTeam: host, botSpeed: BotSpeed.R5, botSpeed1: other);
            using var scope = ClassicStepState.Enter(new ClassicStepState { Rules = new MatchRules(config) });
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x57] = 0x42;
            ram[0x59] = 2;
            ram[0x492] = 0x40;
            ram[0x4D6] = (byte)(2 + side);
            ram[0x52A + side] = possession;
            ram[0x5D3 + side] = 8;
            ram[0x650 + 10 + side] = 0xB0;
            ClassicAiTeam.TeamOrders(ram, rom);
            Assert.Equal(side == host && possession != 0 ? 0x0D : 0x0A, ram[0x666 + side]);
            ram[0x4D6] = (byte)(10 + (side ^ 1));
            ram[0x666 + side] = 0;
            ClassicAiTeam.DefenceOrders(ram, side, rom);
            Assert.Equal(side == host ? 0x0D : 0, ram[0x666 + side]);
        }
    }

    [SkippableFact]
    public void R5KeeperRunOutsCompareSelectionAndTheSubsequentActionSeparately()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        void Point(int obj, int x, int y, int z)
        {
            m.Write((ushort)(0x78A0 + obj), ram[0x314 + obj] = (byte)x);
            m.Write((ushort)(0x78C0 + obj), ram[0x327 + obj] = (byte)(x >> 8));
            m.Write((ushort)(0x7900 + obj), ram[0x34D + obj] = (byte)y);
            m.Write((ushort)(0x7920 + obj), ram[0x360 + obj] = (byte)(y >> 8));
            m.Write((ushort)(0x7960 + obj), ram[0x386 + obj] = (byte)z);
            m.Write((ushort)(0x7980 + obj), ram[0x399 + obj] = 0);
        }
        var initial = m.Ram[..0x800].ToArray();
        for (byte side = 0; side < 2; side++)
        {
            byte keeper = (byte)(10 + side), opponent = (byte)(3 - side);
            int anchor = side == 0 ? 160 : 864;
            int decisions = 0, actions = 0;
            foreach (int kind in Enumerable.Range(0, 4))
            foreach (int height in new[] { 0, 31, 32 })
            foreach (int dy in new[] { 0, 12 })
            foreach (byte zone in new byte[] { 0, 0x80 })
            foreach (int dx in new[] { 80, 65, 64, 57, 56, 49, 48, 41, 40, 39, 24, 16 })
            {
                // Independent samples on the approach. No pending action, target
                // or possession flag may leak from the previous point.
                for (int i = 0; i < initial.Length; i++) Set(i, initial[i]);
                Set(0x57, 0x42);
                Set(0x59, 2);
                byte possession = (byte)(height == 0 ? 0x40 : 0xC0);
                Set(0x492, possession);
                Set(0x4D6, opponent);
                Set(0x674 + (side ^ 1), opponent);
                Set(0x650 + keeper, 0xB0);
                Point(keeper, anchor, 192, 0);
                int px = side == 0 ? anchor + dx : anchor - dx;
                Point(opponent, px, 192 + dy, height);
                Point(12, px, 192 + dy, height);
                Set(0x486 + opponent, possession);
                Set(0x686 + side, zone);
                Set(0x4FD + side, (byte)((3 - kind) << 6));
                Set(0x4FD + keeper, (byte)(kind << 6));
                Set(0x52A + (side ^ 1), 0x80);
                Set(0x52A + side, 0);
                Set(0x666 + side, 0);
                Set(0x479 + keeper, 0xFF);
                Set(0x4B0 + keeper, 0xFF);
                Call(m, 6, 0xA39C, side);
                ClassicAiTeam.DefenceOrders(ram, side, rom);
                decisions++;
                string point = $"side {side} class {kind} z{height} y{dy} x{dx} zone {zone}";
                Assert.True(m.Ram[0x666 + side] == ram[0x666 + side],
                    $"{point} order R5 {m.Ram[0x666 + side]:X} port {ram[0x666 + side]:X}");
                if (ram[0x666 + side] != 0x28) continue;
                Call(m, 6, 0x9533, keeper);
                ClassicAiOrders.Run(ram, keeper, rom);
                actions++;
                Assert.True(m.Ram[0x479 + keeper] == ram[0x479 + keeper] && m.Ram[0x4B0 + keeper] == ram[0x4B0 + keeper],
                    $"{point} action R5 {m.Ram[0x479 + keeper]:X}/{m.Ram[0x4B0 + keeper]:X} port {ram[0x479 + keeper]:X}/{ram[0x4B0 + keeper]:X}");
            }
            log.WriteLine($"side {side} matched orders {decisions}, actions {actions}");
            Assert.Equal(576, decisions);
            Assert.Equal(116, actions);
        }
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
    public void R5ImplicitFlightRequestRespectsTheReceivingProfile()
    {
        var rom = Rom();
        foreach (var other in new[] { BotSpeed.Normal, BotSpeed.Prime, BotSpeed.Hard, BotSpeed.R5 })
        {
            var config = new MatchConfig(0, 0, hostTeam: 0, botSpeed: BotSpeed.R5, botSpeed1: other);
            using var scope = ClassicStepState.Enter(new ClassicStepState { Rules = new MatchRules(config) });
            var ram = new byte[ClassicMatch.StateSize];
            ram[0x59] = 2;
            ram[0x524] = 4;
            ram[0x678] = 0xFF;
            ram[0x67A] = 0x0F;
            ram[0x66B] = 0xF9;
            ClassicAiTeam.ExecuteRequest(ram, 0, rom);
            Assert.Equal(other == BotSpeed.R5 ? 6 : 0xF9, ram[0x66B]);
            ram[0x67A] = 4;
            ClassicAiTeam.ExecuteRequest(ram, 0, rom);
            Assert.Equal(6, ram[0x660]);
            Assert.Equal(0xFF, ram[0x678]);
            ram[0x492] = 0x40;
            ram[0x4D6] = 4;
            ram[0x660] = 0x0F;
            ClassicAiTeam.ExecuteRequest(ram, 0, rom);
            Assert.Equal(0x0F, ram[0x660]);
        }
    }

    [SkippableFact]
    public void R5ShotExecutionMatchesActionRequestAndRandomConsumption()
    {
        var m = Turbo();
        var rom = Rom();
        using var scope = Enter();
        var ram = new byte[ClassicMatch.StateSize];
        void Set(int address, byte value) => m.Poke(address, ram[address] = value);
        Set(0x59, 2);
        Set(0x57, 0x42);
        foreach (byte side in new byte[] { 0, 1 })
        foreach (byte kind in new byte[] { 0, 0xC0 })
        foreach (byte height in new byte[] { 0, 17, 18 })
        foreach (byte request in new byte[] { 0xFF, 1 })
        foreach (int depth in new[] { 512, 848 })
        foreach (byte roll in new byte[] { 0x5E, 0x60, 0x80 })
        {
            byte x = (byte)(2 + side);
            int px = side == 0 ? depth : 1024 - depth;
            m.Write((ushort)(0x78A0 + x), ram[0x314 + x] = (byte)px);
            m.Write((ushort)(0x78C0 + x), ram[0x327 + x] = (byte)(px >> 8));
            m.Write((ushort)(0x7900 + x), ram[0x34D + x] = 48);
            m.Write((ushort)(0x7920 + x), ram[0x360 + x] = 0);
            m.Write((ushort)(0x7960 + x), ram[0x386 + x] = height);
            Set(0x4D6, x);
            Set(0x4F1 + x, 0);
            Set(0x486 + x, height == 0 ? (byte)0 : (byte)0x80);
            Set(0x4FD + x, kind);
            Set(0x650 + x, 0x80);
            Set(0x678 + side, request);
            Set(0x479 + x, 0xFF);
            Set(0x4B0 + x, 0);
            Set(0x45, roll);
            Set(0x46, (byte)(0x80 | (roll & 2)));
            Call(m, 6, 0x920B, x);
            ClassicAiOrders.Handler(ram, x, 0x23, rom);
            foreach (int address in new[] { 0x479 + x, 0x4B0 + x, 0x678 + side, 0x45, 0x46 })
                Assert.True(m.Ram[address] == ram[address],
                    $"p{x} class {kind} z {height} request {request} X {px} roll {roll} {address:X} R5 {m.Ram[address]:X2} port {ram[address]:X2}");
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
