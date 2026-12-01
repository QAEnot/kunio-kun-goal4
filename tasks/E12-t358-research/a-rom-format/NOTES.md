# E12.a notes (in progress: the extended CPU)

Files: `research/notes/T358.md`, `research/mesen/t358_probe.lua`. Findings, hypotheses and questions: `T358.md`.
No tools and no tests were added (one Mesen probe, ad hoc byte comparisons).

Handoff: after the answers, either add the CPU extension and mapper to `Nes.Oracle`, or trace in the hack's own emulator.

2026-12-01, after the developer's answer (emulator: Mednafen 0.9.48.C0_doom; no source): the extended CPU and the header
were read statically from the executable (T358.md). The temporary scripts and the `capstone` module were kept outside the
repository. Next: CPU extension and mapper 12 in `Nes.Oracle`, boot to the first menu, then close this card.
