---
id: E1.2
title: Remaining player movement handlers (06:803F table)
depends: E1.1
---

# E1.2 Remaining player movement handlers

Each leaf ports a few handlers of the player movement table 06:803F as literal Core code in **new
files only**: `src/Game.Core/Movements/Player/Movement<ADDR>.cs` (registers itself in
`ClassicPlayerMovementTable`) and `tests/Game.Core.Tests/Movements/Player/Cases<ADDR>.cs` (ROM
differential cases for the generic handler test). Shared helpers are reused through the map in
`../CONTEXT.md`; a helper that only your handlers need stays private in your file.

Common acceptance for every leaf:
- the generic handler test passes for each movement number of the leaf (12,000 cases, < 5 %
  rejected), with the generator bounded only to states the game produces (document the bound);
- `MesenMatchStepTests` stays green;
- `NOTES.md` lists what each movement does (working names are hypotheses) and the evidence.
