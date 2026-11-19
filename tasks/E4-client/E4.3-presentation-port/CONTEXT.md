# E4.3 shared context: porting the original's frame code

Read this whole file before any E4.3 task. It is the contract all E4.3 leaves follow, so that the
pieces written by different agents fit together.

## What we are building

The NES draws the picture from the PPU state that the game's code sets up:
- once per frame, in the NMI handler;
- in a few presentation routines that run inside the logic step.

`research/notes/PRESENTATION.md` (E4.1) lists them all. We port these routines literally to C#.
Instead of hardware registers they write to `PpuBus` (`src/Game.Presentation/Port/PpuBus.cs`). The
software PPU (`ScanlineRenderer`, already verified pixel-identical with Mesen) then renders the result.

The ported code works on the **match RAM**: the same 2048-byte image that `Game.Core` simulates
(`Span<byte> ram`, addresses `$0000-$07FF`). It reads ROM tables through `ClassicPrgRom`, exactly
like Core does.

## Code conventions (mandatory)

- Namespace `Kunio.Game.Presentation.Port`, folder `src/Game.Presentation/Port/`, one public static
  class per file, the file name equals the class name.
- Entry signature: `public static void Run(Span<byte> ram, ClassicPrgRom rom, PpuBus bus)`. Add
  parameters only when the card says so.
- Start every public method with `ClassicRam.Validate(ram);` and null checks for `rom` and `bus`
  (see `ClassicBanks.cs` for the pattern).
- A `<summary>` names the ROM routine (`07:EFE5`) and says in one sentence what it does.
- Put the original address as a comment on the line that implements it (`// F013`), as Core does
  (look at `src/Game.Core/Screens/ClassicVramFlush.cs` and `src/Game.Core/Sound/ClassicSoundDriver.cs`).
- Keep the original's order of operations. A RAM write that the ROM performs, including writes to
  scratch bytes like `$0C`, `$0D`, `$1C`..`$20`, `$2C`, `$2D`, must happen in the port too, with the
  same value.
- 8-bit arithmetic: use `int` locals and `& 0xFF` or `(byte)` where the 6502 wraps. Keep the carry
  explicit where `ADC` or `SBC` chains use it (see `ClassicSoundDriver`'s `_c` field).
- Integer only (floating point and `Math` are banned by the build).

## How the original's actions map to the port

| Original | Port |
|---|---|
| `STA $2000`..`$2007` (also mirrors up to `$3FFF`) | `bus.Write(0x2000 + r, value)` |
| `LDA $2002` (latch reset) | `bus.Read(0x2002);` |
| `LDA $2007` | `value = bus.Read(0x2007);` |
| `STA $4014` with A = page | `bus.OamDma(ram.Slice(page << 8, 0x100), page);` |
| `STA $8000` / `$8001` / `$A000` / `$C000` / `$C001` / `$E000` / `$E001` | `bus.Write(address, value)`: **every** mapper write, also PRG bank switches, so the write sequence equals the ROM's |
| `JSR EED3` (PRG bank switch, A = source bank) | `ClassicBanks.SwitchPrg(ram, bus, bank);` |
| `JSR EE7D` (background CHR banks) | `ClassicBanks.BackgroundChr(ram, bus);` |
| `JSR EE9A` (sprite CHR banks) | `ClassicBanks.SpriteChr(ram, bus);` |
| `JSR C2E4` (sound request, A = sound) | `ClassicSoundEffects.Request(ram, sound, rom);` (Core) |
| far call `LDA #id / JMP C344` | `ClassicCpuSpace.FarCallEffects(ram, rom, id)` (Core, internal) plus the target routine's port |
| `LDA table,Y` in ROM | `rom.ReadByte(ClassicRomAddress.Source(bank, (ushort)(table + y)))`. `bank` is the **source** bank of the code (`00`..`06`, or `7` for the fixed bank) |
| `PHA` / `PLA` of the routine itself | a C# local (the stack page is not compared) |
| an infinite loop on bad data | `throw new NotSupportedException("<address>: <why>")` |

`Kunio.Game.Presentation` may use Core's `internal` members (`InternalsVisibleTo`):
- `ClassicRam`;
- `ClassicCpuSpace` (`Read`, `Bank06`, `FarCallEffects`, `Adc`, `Sbc`);
- `ClassicSoundEffects`.

## How a port is tested (ROM differential test)

Every leaf proves its port against the original with the oracle. `tests/Nes.Oracle/SubroutineRunner.cs`
runs a ROM routine on a RAM image with a 6502 emulator. `tests/Game.Presentation.Tests/Port/PortTestKit.cs`
compares the results. Skeleton (copy and adapt; see `Port/ClassicBanksTests.cs` for a working example):

```csharp
using Kunio.Game.Presentation.Port;
using Kunio.Nes.Oracle;
using Xunit.Abstractions;

namespace Kunio.Game.Presentation.Tests.Port;

public sealed class ExampleTests(ITestOutputHelper output)
{
    [SkippableFact]
    public void MatchesRom()
    {
        Skip.If(LocalAssets.Rom is null, LocalAssets.MissingRomReason);
        var prg = PortTestKit.Prg();
        var runner = new SubroutineRunner(LocalAssets.Rom!) { Ppu = true };   // models $2002/$2007
        var random = new Random(0x1234);                                       // fixed seed: reproducible
        int calls = 0;
        for (int i = 0; i < 3000; i++)
        {
            byte[] ram = PortTestKit.RandomRam(random);
            // Constrain the bytes that choose branches or index tables to the values the game uses
            // (document every constraint in a comment and in NOTES.md).
            byte[] rom = (byte[])ram.Clone(), port = (byte[])ram.Clone();
            SubroutineResult result = runner.Call(0xEFE5, rom, new CpuRegisters(0, 0, 0), 0, 12, 13);
            Assert.False(result.UnknownRead, $"#{i}: the ROM read something the oracle does not model");
            var log = new List<string>();
            ExamplePort.Run(port, prg, PortTestKit.RecordingBus(log));
            PortTestKit.AssertWrites(PortTestKit.RomPpuWrites(result), log, $"#{i}");
            PortTestKit.AssertRam(rom, port, $"#{i}");
            calls++;
        }
        output.WriteLine($"07:EFE5: {calls} ROM calls match (writes and RAM).");
    }
}
```

`runner.Call(entry, ram, registers, bankSelect, r6, r7)` takes:
- `entry`: the CPU address of the routine;
- `registers`: A, X, Y on entry;
- `bankSelect`: always `0`;
- `r6`, `r7`: the physical 8 KiB banks mapped at `$8000` and `$A000`. For source bank N use
  `r6 = 2*N, r7 = 2*N + 1`. For fixed-bank routines (`07:xxxx`) use the bank the game has mapped
  when it calls them: `12, 13` (source bank 06) for code called from the match step and the NMI.

Routines that end with **`RTI`** instead of `RTS` (the NMI and IRQ handlers) never return to the
sentinel. Set `runner.StopAt = 0xFCD8` (the address of their shared `RTI`) and compare the state
at that point.

Rules for the tests:
- **Coverage.** Every branch of the routine must be taken at least once. Count the paths you hit
  (for example a `HashSet<string>` of path names) and assert the expected set at the end.
- **No unknown reads.** `result.UnknownRead` must be false. If it is true, your RAM constraints
  are wrong: read the routine and fix the setup, never relax the assertion.
- **Hanging inputs.** States where the ROM loops forever or reads outside RAM/ROM are excluded
  from the random cases. Each excluded condition must also have its own test asserting that the
  port throws `NotSupportedException`.
- **Run count.** At least 2000 calls per entry point unless the card says otherwise. Print the
  count with `output.WriteLine` and quote it in `NOTES.md`.

## Commands

```
MAIN=$(git worktree list --porcelain | head -1 | cut -d" " -f2)
export DOTNET_ROOT=$MAIN/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release --filter "FullyQualifiedName~<YourTests>" --logger "console;verbosity=detailed"
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release
python scripts/tasks.py --check
python research/tools/asm.py list 07 EFAD --max 200      # read the original routine
python research/tools/asm.py bytes 07 EA18 16            # ROM table bytes
```

In a fresh worktree run `python scripts/link_private.py` once, otherwise the ROM tests skip.
A skipped ROM test is **not** a pass: the card's `## Verify` requires them to run.

## Files every E4.3 leaf may read but must not change

- `PpuBus.cs`, `ClassicBanks.cs`, `PortTestKit.cs`;
- the `Ppu/` renderer;
- all of `src/Game.Core`.

If you need a change there, describe it under `## Handoff` in your `NOTES.md` and stop.
