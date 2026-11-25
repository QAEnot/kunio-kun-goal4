using Kunio.Game.Core;
using Kunio.Game.Presentation.Port;
using Kunio.Game.Presentation.Ppu;
using Kunio.Nes.Oracle;

namespace Kunio.Game.Presentation.Tests;

/// <summary>
/// Runs the main loop step by step in the ROM (oracle: 07:C478 up to C4D8, NMIs at the waits, pads on $4016/$4017)
/// and through <see cref="ClassicPresentation"/> (Core plus the presentation ports) from the same RAM. The ROM's PPU
/// and mapper writes are replayed into a second <see cref="PpuBus"/>; after every step the name tables, the palette and
/// the CHR registers, PPUCTRL, PPUMASK, CHR mode and mirroring the ROM has written (each once it has been written) and the
/// OAM buffer $0200-$02FF must equal the presentation's, and the RAM outside the interrupt domain and
/// the presentation-owned bytes must be equal (both runs are at the same point of the game).
/// <para>Both PPUs start empty, so a capture that starts mid-game compares only what the two sides draw from then on.
/// The oracle runs no IRQs: after a step whose frames took the HUD split IRQ (07:FCD9 writes R0 := X and R1 := $10 at
/// FD3A..FD46, restored by the next full NMI) R0/R1 are not compared.</para>
/// </summary>
internal sealed class PpuOracle
{
    private static readonly HashSet<ushort> Waits = new() { 0xC4C5, 0xECBF, 0xD068, 0xAE41, 0xD191, 0xD1A2, 0x930D, 0xACFC };

    private readonly ClassicPrgRom _prg;
    private readonly SubroutineRunner _runner;
    private readonly PpuBus _reference;
    private readonly bool[] _known = new bool[6];
    private bool _controlKnown, _maskKnown, _modeKnown, _mirroringKnown;

    public PpuOracle(ReadOnlySpan<byte> ram)
    {
        _prg = new ClassicPrgRom(LocalAssets.Rom!.Prg, LocalAssets.Rom!.Chr);
        RomRam = ram[..0x800].ToArray();
        Ram = new byte[ClassicMatch.StateSize];
        RomRam.CopyTo(Ram, 0);
        Presentation = new ClassicPresentation(LocalAssets.Rom!.Chr);
        Presentation.InterruptsFromState(Ram);
        _reference = new PpuBus(new PpuState(LocalAssets.Rom!.Chr));
        _runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true, NmiAt = Waits, NmiAtCode = SubroutineRunner.BankedWaits(LocalAssets.Rom!), StopAt = 0xC4D8, InstructionLimit = 5_000_000 };
    }

    /// <summary>The ROM side's RAM (the oracle's).</summary>
    public byte[] RomRam { get; }

    /// <summary>The presentation side's state (Core RAM).</summary>
    public byte[] Ram { get; }

    public ClassicPresentation Presentation { get; }
    public PpuState Reference => _reference.State;
    public int Steps { get; private set; }
    public int SplitSteps { get; private set; }

    /// <summary>One step on both sides; fails with <paramref name="context"/> on the first difference.</summary>
    public void Step(byte p1, byte p2, string context)
    {
        int reads = 0;
        _runner.InputPort = port =>
        {
            int bit = 7 - (reads++ / 2 % 8);                                    // EE12..EE25: $4016 then $4017, 8 times
            return (byte)(((port == 0x4016 ? p1 : p2) >> bit) & 1);
        };
        _runner.InitialPpuControl = RomRam[0x4C];
        SubroutineResult result = _runner.Call(0xC478, RomRam, new CpuRegisters(0, 0, 0), 0, 12, 13);
        Assert.True(_runner.LastStopped, $"{context}: did not reach C4D8");
        int select = -1;
        foreach (BusWrite w in result.Writes)
        {
            if (w.Address is >= 0x2000 and < 0x4000)
            {
                _reference.Write(0x2000 | (w.Address & 7), w.Value);
                if ((w.Address & 7) == 0) _controlKnown = true;
                else if ((w.Address & 7) == 1) _maskKnown = true;
            }
            else if (w.Address >= 0x8000)
            {
                int register = w.Address & 0xE001;
                _reference.Write(register, w.Value);
                if (register == 0x8000) { select = w.Value & 7; _modeKnown = true; }
                else if (register == 0xA000) _mirroringKnown = true;
                else if (register == 0x8001 && select is >= 0 and < 6) _known[select] = true;
            }
        }

        int irqs = Presentation.SplitIrqs;
        try { Presentation.Step(Ram, _prg, new byte[] { p1, p2, 0, 0 }, null); }
        catch (NotSupportedException e) { Assert.Fail($"{context}: Core: {e.Message}"); }
        bool split = Presentation.SplitIrqs != irqs;
        if (split) SplitSteps++;
        Steps++;

        for (int a = 0; a < 0x800; a++)
        {
            if (IsInterruptDomain(a) || ClassicPresentation.PresentationOwned(a)) continue;
            if (Ram[a] != RomRam[a]) Assert.Fail($"{context}: RAM ${a:X4} ROM={RomRam[a]:X2} presentation run={Ram[a]:X2}");
        }
        PpuState r = _reference.State, p = Presentation.State;
        if (_controlKnown && !split && r.Control != p.Control) Assert.Fail($"{context}: PPUCTRL ROM={r.Control:X2} presentation={p.Control:X2}");
        for (int i = 0x200; i < 0x300; i++)
            if (Ram[i] != RomRam[i]) Assert.Fail($"{context}: OAM buffer ${i:X4} ROM={RomRam[i]:X2} presentation run={Ram[i]:X2}");
        if (_modeKnown && (r.BankSelect & 0x80) != (p.BankSelect & 0x80)) Assert.Fail($"{context}: CHR mode ROM={r.BankSelect:X2} presentation={p.BankSelect:X2}");
        if (_mirroringKnown && r.Mirroring != p.Mirroring) Assert.Fail($"{context}: mirroring ROM={r.Mirroring} presentation={p.Mirroring}");
        if (_maskKnown && r.Mask != p.Mask) Assert.Fail($"{context}: PPUMASK ROM={r.Mask:X2} presentation={p.Mask:X2}");
        for (int i = split ? 2 : 0; i < 6; i++)
            if (_known[i] && r.ChrBanks[i] != p.ChrBanks[i])
                Assert.Fail($"{context}: CHR R{i} ROM={r.ChrBanks[i]:X2} presentation={p.ChrBanks[i]:X2}");
        for (int i = 0; i < PpuState.VramSize; i++)
            if (r.Vram[i] != p.Vram[i]) Assert.Fail($"{context}: VRAM ${i:X3} ROM={r.Vram[i]:X2} presentation={p.Vram[i]:X2}");
        for (int i = 0; i < 0x20; i++)
            if (r.Palette[i] != p.Palette[i]) Assert.Fail($"{context}: palette {i:X2} ROM={r.Palette[i]:X2} presentation={p.Palette[i]:X2}");
    }

    // The NMI/IRQ domain of tests/Game.Core.Tests/Start/MainLoopOracle.cs (NMI-written bytes, stack page, OAM buffer,
    // VRAM queues, sound driver).
    private static bool IsInterruptDomain(int a) =>
        a is <= 0x03 or 0x0C or 0x0D or 0xF6 or 0x4C or 0x4E or 0x51 or 0x52 or 0x55 or 0x466 or 0x5AB or 0x5F0 or 0x5F5 or 0x5F7 or 0x5F8 or 0x5F9 or 0x5FA ||
        a is >= 0x5E8 and <= 0x5EB || a == 0x5E4 ||
        a is >= 0x100 and < 0x200 and not (>= 0x130 and <= 0x13C) ||
        a is >= 0x200 and < 0x300 || a is >= 0x690 and < 0x6E0 || a >= 0x700;
}
