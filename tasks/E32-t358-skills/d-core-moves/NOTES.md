# E32.d notes (2026-12-18)

Files: `src/Game.Core/ClassicPadRouter.cs` (rule 8 hook, landing rule $0B, `$BD2B`), `ClassicAirMovement.cs` ($5B), `ClassicBallCollision.cs`
(contact hook, RAM hitbox), `Flow/T358Skills.cs` (`LooseBallRules`, `LandingRule`, `Contact`, `HitboxByte`); tests
`tests/Game.Core.Tests/Flow/T358SkillsTests.cs` (+6), `ClassicPadInputTests.cs` (`T358SkillsRouterHookAgainstRom` extended).

Ported under `SkillRule.Hack` (T358 disassembly 08:8820, 09:BD2B, B640..B693, 3D:7400, 0C:8A40, 3D:7390..73FC, 0C:B3A0..B3B6):
- Drill route: rule 8 = $07 with up/down -> $31 on screen / $11 off (08:$8820); every rule $31 off screen -> $11 ($BD2B). T358's
  `$7A40+X` is its sprite uploader's on-screen flag (09:$B2DC, same test as the original's 04:B204), so Core uses `$D9+X` (view rules
  included). Loose-ball table 04:B77D entry $0B (landing) $31 -> $07. Drill movements: $31 -> $4A and $42 -> $4E (E32.c), tested via handlers.
- Keeper landing rule ($7400): $41 needs left/right alone, none -> $22, up/down -> $28 (spinner route).
- $5B: 9EBF (Core's original port) every frame, then the fresh check on the re-read movement; no A00C team facing.
- Spinner: contact hook `$7390` in B3A0 (all its callers): keeper in $5C with `$0785` -> no contact; facing `$73F4[side]` -> the
  first of `$30`, `$2E` with low byte $AB points to `$73F8` (0C 0C 0A 20 00), read by `Indirect` only in Hack matches.
- High jump (developer): holder A+B with up/down (diagonal) -> $30 (rule 1 of 04:B7AD) -> $57; left/right alone -> $10. Unchanged by T358.

Left out (not skills or not decoded): T358's own 9EBF (uses WRAM `$7980`, RAM code `$7070/$7080/$7700`); keeper router changes
`$6A70` ($52 with `$0746`), `$7110` ($54 with movement $43/$47); context selection 08:`$8870`; T358's `$7900` coordinate copy in B3A0.
Open: `$0785` probe 4 frames vs Core 1 (E32.c); the effect of `$73F8` not seen on the machine; chains beyond the first movement
($4A -> $4B -> $45, $5B ~83 frames) are not replayed in Core (needs a scripted match). Shot from the ball: unchanged rules
(holder A+B $0E, then B/A $07/$0D; airborne pickup $37/$39), not played in the client here; the developer should check it in a match.

Tests: `T358Skills` 16/16 (incl. router hook 8000 random states); regression `ClassicReplayTests|MesenMatchStepTests|T358PassesTests|
T358SupersTests|PauseFlowTests|ServerPlayTests|ClassicPadInputRomTests` 41/41.
