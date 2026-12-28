using Kunio.Nes.Oracle.T358;
using Xunit.Abstractions;

namespace Kunio.Nes.Oracle.Tests;

public sealed class T358R5BotTests(ITestOutputHelper log)
{
    private static T358Machine Load()
    {
        string? path = Environment.GetEnvironmentVariable("KUNIO_T358_R5");
        Skip.If(string.IsNullOrEmpty(path), "Set KUNIO_T358_R5 to the private R5 ROM.");
        return T358Machine.LoadR5(File.ReadAllBytes(path!));
    }

    [SkippableTheory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void MatchTracesAllReadersAndMovementChanges(int level)
    {
        var m = Load();
        // On row 3, replace two of ToMatch's A pulses with Right or rest. Confirm at the same time.
        long frame = -1;
        m.OnStep = machine =>
        {
            if (frame == machine.Frames) return;
            frame = machine.Frames;
            if (frame >= 1200 && frame < 1320 && frame % 60 < 6)
                machine.Pads[0] = (byte)(frame < 1200 + level * 60 ? 0x80 : 0);
        };
        long start = T358Menus.ToMatch(m);
        log.WriteLine($"start={start} teams={m.Ram[0x52C]}/{m.Ram[0x52D]} mode={m.Ram[0x57]:X2} level={m.Ram[0x70B]}");
        Assert.Equal(level, m.Ram[0x70B]);
        Assert.Equal(0x42, m.Ram[0x57]);
        var reads = new Dictionary<(int, ushort), int>();
        m.WatchAddress = 0x70B;
        m.OnWatchRead = pc =>
        {
            var key = (pc < 0x8000 ? -1 : m.PrgBank((pc - 0x8000) >> 13), pc);
            reads[key] = reads.GetValueOrDefault(key) + 1;
        };
        var replay = level == 2 ? new TeamReplay() : null;
        int ticks = 0, field = 0, keeper = 0, converted = 0, other = 0;
        int runs = 0, moves = 0, orders = 0, shots = 0, first = -1, firstRun = -1;
        m.OnStep = machine =>
        {
            var c = machine.Cpu;
            if (machine.Ram[0x59] != 2) return;
            switch (c.PC)
            {
                case 0x8015 when machine.PrgBank(0) == 6:
                    ticks++;
                    replay?.Compare(machine);
                    if (ticks == 1) log.WriteLine($"live={machine.Frames}");
                    break;
                case 0x8347 when machine.PrgBank(0) == 6:
                    orders++;
                    if (machine.Ram[0x65C + c.X] == 0x23) shots++;
                    break;
                case 0xA985 when machine.PrgBank(1) == 7 && c.A == 0x21:
                    if (c.X < 10) field++;
                    else if (machine.Ram[0x67C + c.X] == 0) keeper++;
                    else other++;
                    if (first < 0) first = ticks;
                    break;
                case 0xA9A4 when machine.PrgBank(1) == 7:
                    converted++;
                    break;
                case 0x9C20 when machine.PrgBank(0) == 0x16 && c.Z < 10 && machine.Ram[0x650 + c.Z] >= 0x80:
                    moves++;
                    if ((machine.Ram[0x459 + c.Z] & 0x7F) == 0x1D)
                    {
                        runs++;
                        if (firstRun < 0) firstRun = ticks;
                    }
                    break;
            }
        };
        for (int i = 0; i < 5000 && ticks < 600; i++)
        {
            m.Pads[0] = m.Pads[1] = (byte)(i % 90 < 6 ? 1 : 0);
            m.RunFrame();
        }
        log.WriteLine($"ticks={ticks} orders={orders} shotOrders={shots} field={field} keeper={keeper} outside={other}");
        log.WriteLine($"converted={converted} vectors={moves} runs={runs} first={first} firstRun={firstRun}");
        foreach (var ((bank, pc), count) in reads) log.WriteLine($"read {bank:X2}:{pc:X4} = {count}");
        if (replay != null)
        {
            log.WriteLine($"Changed actions in 600 paired team steps: {replay.ChangedActions}");
            Assert.Equal(converted, replay.ChangedActions);
        }
        Assert.Equal(600, ticks);
        Assert.True(field > 0);
        Assert.Equal(level == 2 ? field + other : 0, converted);
        Assert.Equal(level == 2, runs > 0);
        Assert.Empty(m.WatchLog);
        Assert.Equal(2, reads.Count);
        Assert.True(reads.ContainsKey((7, 0xA98E)));
        Assert.True(reads.ContainsKey((0x16, 0x9C47)));
    }

    // Replay the same team step under all settings before movement can change the situation.
    private sealed class TeamReplay
    {
        private readonly T358Machine _copy = Load();
        public int ChangedActions { get; private set; }

        public void Compare(T358Machine live)
        {
            Span<byte> orders = stackalloc byte[28]; // $065C..$0677 orders, timers, nearest players and distances
            Span<byte> actions = stackalloc byte[12];
            Span<byte> angles = stackalloc byte[12];
            for (byte level = 0; level < 3; level++)
            {
                for (int i = 0; i < live.Ram.Length; i++)
                {
                    _copy.Poke(i, live.Ram[i]);
                    _copy.Write((ushort)(0x6000 + i), live.Wram[i]);
                }
                _copy.Poke(0x70B, level);
                Call(_copy, 6, 0x8015, live.Cpu.X, live.Cpu.A, live.Cpu.Y, live.Cpu.Z, live.Cpu.P);
                var ram = _copy.Ram;
                if (level == 0)
                {
                    ram.Slice(0x65C, 28).CopyTo(orders);
                    ram.Slice(0x479, 12).CopyTo(actions);
                    ram.Slice(0x4B0, 12).CopyTo(angles);
                    continue;
                }
                Assert.True(orders.SequenceEqual(ram.Slice(0x65C, 28)));
                Assert.True(angles.SequenceEqual(ram.Slice(0x4B0, 12)));
                for (int x = 0; x < 12; x++)
                {
                    if (ram[0x479 + x] == actions[x]) continue;
                    Assert.Equal(2, level);
                    Assert.Equal(0x21, actions[x]);
                    Assert.Equal(0x1D, ram[0x479 + x]);
                    ChangedActions++;
                }
            }
        }
    }

    // Use R5's reset routine to install the WRAM helpers, then select the PRG pair under test.
    private static T358Machine Prepare()
    {
        var m = Load();
        for (int i = 0; i < 50_000 && m.Cpu.PC != 0xAE4D; i++) m.Cpu.Step();
        Assert.Equal(0xAE4D, m.Cpu.PC);
        return m;
    }

    private static void Call(T358Machine m, byte bank, ushort pc, byte x, byte a = 0, byte y = 0,
        byte z = 0, byte p = Cpu6502.FlagI | Cpu6502.FlagU)
    {
        for (byte i = 0; i < 2; i++)
        {
            m.Write(0x8000, (byte)(6 + i));
            m.Write(0x8001, (byte)(bank + i));
            m.Poke(0x708 + i, (byte)(bank + i)); // saved banks for the $6170 far call
        }
        var c = m.Cpu;
        c.PC = pc;
        c.S = 0xFD;
        c.P = p;
        c.Z = z;
        c.A = a;
        c.X = x;
        c.Y = y;
        m.Poke(0x1FE, 0xFE);
        m.Poke(0x1FF, 0x5F);
        for (int i = 0; i < 20_000 && c.PC != 0x5FFF; i++) c.Step();
        Assert.Equal(0x5FFF, c.PC);
    }

    [SkippableFact]
    public void OnlyEligibleRequestsChangeAtBothActionStores()
    {
        var m = Prepare();
        foreach (byte level in new byte[] { 0, 1, 2 })
        foreach (byte x in Enumerable.Range(0, 12))
        foreach (byte zone in new byte[] { 0, 0x80 })
        foreach (byte screen in new byte[] { 2, 6 })
        foreach (byte taker in new byte[] { x, (byte)(x ^ 1) })
        {
            m.Poke(0x70B, level);
            m.Poke(0x67C + x, zone);
            m.Poke(0x59, screen);
            m.Poke(0x4D6, taker);
            bool swap = level == 2 && (x < 10 || zone != 0) && (screen != 6 || x != taker);
            foreach (ushort pc in new ushort[] { 0x8D9E, 0x98CC })
            foreach (byte action in new byte[] { 1, 0x0F, 0x20, 0x21, 0x30 })
            {
                m.Poke(0x479 + x, 0xFF);
                Call(m, 6, pc, x, action);
                Assert.Equal(swap && action == 0x21 ? 0x1D : action, m.Ram[0x479 + x]);
            }
        }
    }

    [SkippableFact]
    public void AxisSpeedDependsOnActionAndControl()
    {
        var m = Prepare();
        foreach (byte level in new byte[] { 0, 1, 2 })
        foreach (byte control in new byte[] { 0, 0x80 })
        foreach (byte screen in new byte[] { 2, 6 })
        foreach (byte x in new byte[] { 2, 10 })
        {
            m.Poke(0x70B, level);
            m.Poke(0x59, screen);
            m.Poke(0x4D6, x);
            m.Poke(0x650 + x, control);
            m.Poke(0x496 + x, 0x40);
            // Rightward, surface and character indices both zero. Only AI requests use the $98CC hook.
            foreach (byte request in new byte[] { 0x20, 0x21 })
            {
                if (control != 0) Call(m, 6, 0x98CC, x, request);
                byte move = control == 0 ? request : m.Ram[0x479 + x];
                m.Poke(0x459 + x, move);
                if (move == 0x1D) Call(m, 12, 0x99EB, x, 5);
                else Call(m, 12, 0x994C, x);
                int speed = m.Ram[0x3E8 + x] | m.Ram[0x3F6 + x] << 8;
                int axis = control == 0 ? 8 : level == 1 && screen != 6 ? 11 : 9;
                int profile = move == 0x1D ? 80 : move == 0x20 ? 37 : screen == 6 ? 64 : 55;
                Assert.Equal(profile * axis * 2, speed);
            }
        }
    }

    [SkippableFact]
    public void KeeperDistanceGateUsesVelocityAndShotSubtype()
    {
        var m = Prepare();
        m.Poke(0x57, 0x42);
        m.Poke(0x402, 8);
        m.Poke(0x41E, 0);
        foreach (byte level in new byte[] { 0, 1, 2 })
        foreach (byte state in new byte[] { 0, 1 })
        foreach (byte outside in new byte[] { 0, 0x80 })
        foreach (byte dx in new byte[] { 43, 44, 55, 56 })
        foreach (byte dy in new byte[] { 11, 12, 19, 20 })
        {
            m.Poke(0x70B, level);
            m.Poke(0x510, state);
            m.Poke(0x687, outside);
            m.Poke(0x1C, dx);
            m.Poke(0x1E, dy);
            Call(m, 6, 0xAC50, 1);
            bool near = state == 0 ? dx < 44 && dy < 12 : dx < 56 && dy < 20;
            Assert.Equal(near ? (outside == 0 ? 0x0E : 0x26) : 5, m.Ram[0x667]);
        }
    }

    [SkippableFact]
    public void KeeperChecksPowerBeforeChoosingCatchOrDeflection()
    {
        var m = Prepare();
        // Order $0E. Right keeper 32 px ahead of the ball. Its line crosses 16 px below the keeper.
        const byte x = 11;
        m.Poke(0x57, 0x42);
        m.Poke(0x402, 8);
        m.Poke(0x4E4 + x, 40);
        m.Write(0x78AB, 0x60);
        m.Write(0x78CB, 3);
        m.Write(0x78AC, 0x40);
        m.Write(0x78CC, 3);
        m.Write(0x790B, 0xC0);
        m.Write(0x790C, 0xD0);
        m.Write(0x796C, 40);
        int[] bonus = { 20, 15, 12, 8 };
        foreach (byte level in new byte[] { 0, 1, 2 })
        foreach (byte kind in new byte[] { 0, 1, 2, 3 })
        foreach (int margin in new[] { -1, 0, 1 })
        {
            m.Poke(0x70B, level);
            m.Poke(0x4FD + x, kind);
            m.Poke(0x4F0, (byte)(40 + bonus[kind] + margin));
            m.Poke(0x479 + x, 0xFF);
            Call(m, 6, 0x89DD, x);
            Assert.Equal(margin <= 0 ? 0x3F : 0x3E, m.Ram[0x479 + x]);
        }
    }

    [SkippableFact]
    public void ShotGateDependsOnClassAndRoll()
    {
        var m = Prepare();
        // Grounded, 192 px from the reference X, in line with the target. Enumerate RNG states.
        const byte x = 2;
        m.Poke(0x4D6, x);
        m.Write(0x78A2, 0xC8);
        m.Write(0x78C2, 2);
        m.Write(0x7902, 0xC0);
        foreach (byte level in new byte[] { 0, 1, 2 })
        foreach (byte kind in new byte[] { 0, 1, 2, 3 })
        {
            m.Poke(0x70B, level);
            m.Poke(0x4FD + x, (byte)(kind << 6));
            int accepted = 0;
            for (int roll = 0; roll < 256; roll++)
            {
                m.Poke(0x45, (byte)roll);
                Call(m, 6, 0xA301, 0, y: x);
                accepted += m.Cpu.P & Cpu6502.FlagC;
            }
            Assert.Equal(new[] { 128, 128, 192, 224 }[kind], accepted);
        }
    }
}
