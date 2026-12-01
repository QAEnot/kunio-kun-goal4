# E12.e notes

Files: `research/notes/T358-LINEUP.md` (new), `research/notes/T358.md`, `tests/Nes.Oracle/T358/T358Machine.cs` (`HideSprites`),
`tests/Nes.Oracle.Tests/T358Tests.cs` (`KUNIO_T358_NOSPRITES`), cards E13.g, E14.h, E6.a annotated.

Questions to the developer: surface colours (answered: grass green, ground brown, sand yellow; the menu opens on the earlier choice).
Open questions for them: none needed for E13; the captain's storage in T358 is not needed (our own layer).

Confirmed: position = slot, object = team + 2 x slot, goalkeeper slot 5, formations 0/1/2 = 2-1-2/1-2-2/2-2-1; all four shown values
(84 of 84 players); T358 team ids; surfaces.

Hypotheses: see the note. Not done: whether the values are redrawn at half time, captain mark bytes.

Tests: full run in the board commit's report.

Handoff: `MatchStarter` may now accept any formation and any character order (E13.g with the team table); controllers of other slots need E6.
