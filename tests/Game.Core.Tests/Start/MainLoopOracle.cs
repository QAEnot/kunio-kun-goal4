using System.Runtime.CompilerServices;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Core.Tests;

/// <summary>
/// Runs the main loop from power-on in the ROM (oracle: 07:C478 up to C4D8 after the NMI wait, PPU model, pads on
/// $4016/$4017, NMIs at the waits) and in Core (<see cref="ClassicMatchStep.Run"/>) on the same RAM and compares
/// every step. Excluded and then taken from the ROM: the NMI domain of the Mesen step tests (NMI/IRQ-written bytes).
/// Presentation leaves that the headless host skips run in the ROM on Core's RAM at the moment Core reaches them
/// (<see cref="OracleHost"/>), so their RAM effects are the original's; every other unported leaf throws.
/// </summary>
internal static class MainLoopOracle
{
    internal static readonly HashSet<ushort> Waits = new() { 0xC4C5, 0xECBF, 0xD068, 0xAE41, 0xD191, 0xD1A2, 0x930D, 0xACFC };   // 930D/ACFC: menus 4 and D wait for the NMI to take a VRAM queue

    internal static bool IsInterruptDomain(int a) =>
        a is <= 0x03 or 0x0C or 0x0D or 0xF6 or 0x4C or 0x4E or 0x51 or 0x52 or 0x55 or 0x466 or 0x5AB or 0x5F0 or 0x5F5 or 0x5F7 or 0x5F8 or 0x5F9 or 0x5FA ||
        a is >= 0x5E8 and <= 0x5EB || a == 0x5E4 ||
        a is >= 0x100 and < 0x200 and not (>= 0x130 and <= 0x13C) ||
        a is >= 0x200 and < 0x300 || a is >= 0x690 and < 0x6E0 || a >= 0x700;

    internal sealed record Result(int Steps, long Frames, byte[] Ram, SortedSet<string> Screens, int PresentationCalls);

    /// <summary>Power-on from <paramref name="random"/>'s RAM, then steps with <paramref name="pad"/>(frame) until
    /// <paramref name="stop"/>(ROM RAM) or <paramref name="stepLimit"/>.</summary>
    internal static Result Run(ClassicPrgRom prg, Random random, Func<long, byte> pad, Func<byte[], bool> stop, int stepLimit, string name)
    {
        byte[] power = new byte[0x800];
        random.NextBytes(power);
        return Run(prg, power, (_, frame) => (pad(frame), (byte)0), stop, stepLimit, name);
    }

    /// <summary>From the power-on RAM <paramref name="power"/> (before 07:FD8F); <paramref name="pads"/>(RAM at
    /// 07:C478, frame) gives pads 1 and 2 of each step.</summary>
    internal static Result Run(ClassicPrgRom prg, byte[] power, Func<byte[], long, (byte, byte)> pads, Func<byte[], bool> stop, int stepLimit, string name)
        => Run(prg, power, pads, stop, stepLimit, name, null);

    /// <summary>With <paramref name="apuWrites"/>: also the APU writes of every step's main code ($4000..$4017 without
    /// OAM DMA and the pad strobe; not the NMI sound driver) must equal the ROM's in order; it receives the number of
    /// writes compared (E4.11).</summary>
    internal static Result Run(ClassicPrgRom prg, byte[] power, Func<byte[], long, (byte, byte)> pads, Func<byte[], bool> stop, int stepLimit, string name, StrongBox<long>? apuWrites)
    {
        byte[] rom = (byte[])power.Clone();
        ClassicPowerOn.Run(rom, prg);
        var apu = new ClassicApu();
        var coreWrites = new List<string>();
        // Main code only (sound requests, 07:ECA9, power-on). The NMI sound driver is not compared here: Core places a
        // step's NMIs after its main code and this oracle copies the driver RAM ($07xx) from the ROM every step, so
        // a frame that falls into the neighbouring step would be replayed (the driver itself: ClassicSoundDriverTests).
        apu.Write = (a, v) => { if (!Environment.StackTrace.Contains("Update8183")) coreWrites.Add($"{a:X4}={v:X2}"); };
        byte[] core = (byte[])rom.Clone();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, NmiAtCode = SubroutineRunner.BankedWaits(LocalAssets.Rom!), StopAt = 0xC4D8, InstructionLimit = 5_000_000 };
        var screens = new SortedSet<string>();
        long frame = 0;
        int step = 0, presentation = 0;
        for (; step < stepLimit && !stop(rom); step++)
        {
            screens.Add($"{rom[0x58]:X2}/{rom[0x59] & 0x7F:X2}");
            (byte p, byte p2) = pads(rom, frame);
            int reads = 0;
            runner.InputPort = port =>
            {
                int bit = 7 - (reads++ / 2 % 8);                                // EE12..EE25: $4016 then $4017, 8 times
                return (byte)(((port == 0x4016 ? p : p2) >> bit) & 1);
            };
            runner.InitialPpuControl = rom[0x4C];
            string context = $"{name} step {step} frame {frame} screen {rom[0x58]:X2}/{rom[0x59]:X2} state {rom[0x5C9]} pad {p:X2}";
            SubroutineResult result;
            try { result = runner.Call(0xC478, rom, new CpuRegisters(0, 0, 0), 0, 12, 13); }
            catch (InvalidOperationException e) { throw new InvalidOperationException($"{context}: {e.Message}", e); }
            Assert.True(runner.LastStopped, $"{context}: did not reach C4D8");
            Assert.False(result.UnknownRead, $"{context}: unknown read {runner.LastUnknownSources} (PPU ${runner.LastUnknownPpuAddress:X4})");
            frame += runner.LastNmiCount;
            var host = new OracleHost(p, p2);
            coreWrites.Clear();
            try { ClassicMatchStep.Run(core, prg, host, apuWrites != null ? apu : null); }
            catch (NotSupportedException e) { Assert.Fail($"{context}: Core: {e.Message}"); }
            presentation += host.Calls;
            if (apuWrites != null)
            {
                string[] expected = result.Writes.Where((w, i) => !runner.LastWriteInNmi[i])
                    .Where(w => w.Address >= 0x4000 && w.Address <= 0x4017 && w.Address != 0x4014 && w.Address != 0x4016)
                    .Select(w => $"{w.Address:X4}={w.Value:X2}").ToArray();
                if (!expected.SequenceEqual(coreWrites))
                    Assert.Fail($"{context}: main-code APU writes ROM [{string.Join(" ", expected)}] Core [{string.Join(" ", coreWrites)}]");
                apuWrites.Value += expected.Length;
            }
            for (int a = 0; a < 0x800; a++)
            {
                if (IsInterruptDomain(a)) { core[a] = rom[a]; continue; }
                if (core[a] != rom[a]) Assert.Fail($"{context}: RAM ${a:X4} ROM={rom[a]:X2} Core={core[a]:X2}");
            }
        }
        return new Result(step, frame, rom, screens, presentation);
    }

    /// <summary>Headless host whose presentation leaves run in the ROM on Core's RAM (RAM effects only; their PPU
    /// reads are unknown to the oracle and ignored).</summary>
    internal sealed class OracleHost(byte pad, byte pad2) : IClassicStepHost
    {
        public int Calls { get; private set; }

        /// <summary>RAM addresses the presentation leaves wrote (all calls of this host).</summary>
        public HashSet<int> Written { get; } = new();

        public byte Pad1 { get; set; } = pad;
        public byte Pad2 { get; set; } = pad2;
        public byte Pad3 { get; set; }

        public void Leaf(ushort routine, int x, bool ported) { }

        public void Execute(ushort routine, Span<byte> ram, int x, byte a)
        {
            if (!ClassicHeadlessHost.IsPresentation(routine))
                throw new NotSupportedException(routine >= 0xFF00 ? $"Far call ${routine & 0xFF:X2} is not ported." : $"Routine ${routine:X4} is not ported.");
            byte[] image = ram.ToArray();
            var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, InstructionLimit = 2_000_000 };
            if (routine >= 0xFF00) runner.Call(0xC344, image, new CpuRegisters((byte)(routine & 0xFF), (byte)x, 0), 0, 12, 13);
            else runner.Call(routine, image, new CpuRegisters(a, (byte)x, 0), 0, 12, 13);
            for (int i = 0; i < 0x800; i++) if (i is < 0x100 or >= 0x200) { if (ram[i] != image[i]) Written.Add(i); ram[i] = image[i]; }
            Calls++;
        }

        public void ReadPads(Span<byte> pads) { pads.Clear(); pads[0] = Pad1; pads[1] = Pad2; pads[2] = Pad3; }
    }
}
