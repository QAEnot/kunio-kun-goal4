# E1.2.i notes (with E1.3.g)

Files: `src/Game.Core/Movements/ClassicInvalidMovements.cs` (player $5D/$5E/$5F, ball $19),
`tests/Game.Core.Tests/Movements/InvalidMovementEntryTests.cs`.

Confirmed:
- 06:803F holds handler words for $00..$5C. The words read for $5D..$5F are the bytes that follow the
  table: `60 BD 59 04 30 06` (RTS; LDA $0459,X; BMI …) → "BD60", "0459", "0630".
- 06:8CAF (ball) holds $00..$18; the word for $19 is `60 BD` from the same kind of code → "BD60".
- Next-movement table 06:8BD5 (8B6C) yields only $00..$54 and the codes $80..$83 for $00..$5C.
- ROM-wide byte search: no `LDA/LDX/LDY #imm` with value & $7F in $5D..$5F (player) or $19 (ball) followed
  within 7 bytes by a store to `$0459,X/Y` or `$0465`. Zero hits.

Limits (hypothesis): indexed loads from other tables (AI orders, action tables) were not traced
exhaustively; the conclusion "never produced" rests on the search above. The registry reports these
entries with "invalid table entry" instead of "not ported" (gated to the exact movement number).

Tests: `InvalidMovementEntryTests` 4/4; match replay and handler-selection test green.
