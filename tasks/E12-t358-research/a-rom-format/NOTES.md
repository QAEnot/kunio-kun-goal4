# E12.a notes

Files: `research/notes/T358.md`, `research/mesen/t358_probe.lua`. Findings, hypotheses and questions: `T358.md`.
No tools and no tests were added (one Mesen probe, ad hoc byte comparisons).

Handoff: after the answers, either add the CPU extension and mapper to `Nes.Oracle`, or trace in the hack's own emulator.

2026-12-01, after the developer's answer (emulator: Mednafen 0.9.48.C0_doom; no source): the extended CPU and the header
were read statically from the executable (T358.md). The temporary scripts and the `capstone` module were kept outside the
repository. Next: CPU extension and mapper 12 in `Nes.Oracle`, boot to the first menu, then close this card.

## Final (2026-12-01)
Files: `tests/Nes.Oracle/Cpu6502.cs` (`Extended`, `Z`), `tests/Nes.Oracle/T358/T358Machine.cs`, `tests/Nes.Oracle.Tests/T358Tests.cs`,
`research/notes/T358.md`, `research/mesen/t358_probe.lua`. Environment for the boot test: `KUNIO_T358_OUT` (folder, private), `KUNIO_T358_FRAMES`,
`KUNIO_T358_WATCH` (hex RAM address).
Tests: 4 CPU tests on synthetic code, 1 boot test (skipped without the ROM). The CPU table comes from static reading of the emulator; it was
checked by the hack running to readable screens, not against the emulator instruction by instruction.
Handoff (E12.b): press pads through `Pads`, find the menus, model the PPU space $A000+ if screens must be read.
