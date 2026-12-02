# E13.e notes

Files: `src/Game.Core/Flow/Penalties.cs` (new); `ClassicKickoffSetup` (series → `Penalties.Setup` with rules, `Penalties.Spot` after the objects);
`ClassicMatchFlow.NextSubScreen` (kick number with `$05CC++`, reset after 0C); `ClassicStepState.Kick`; `ClassicMatch` (snapshot one byte longer,
`SnapshotSize` = $803, the E13.f size $802 still loads as kick 0; hash); `MatchRules.Mode` / `EndlessShootout`; `MatchStarter` (both PK modes,
`ModeByte`, `TournamentMode` $62, `TrainingMode` $22); tests `tests/Game.Core.Tests/Flow/PenaltiesTests.cs` (new), `MatchStarterTests` (training no
longer rejected).

Rules (only with `MatchRules`; without them the original's 10-kick series is untouched):
- 12 kicks, teams alternate, no early end; then pairs until the scores differ. PK tournament = the same from the first kickoff; PK training never ends.
- Kicker per team: no humans → slots 0-5 (sixth the goalkeeper); one human → human, bot, human, bot…, the bots in slot order without the human's slot
  (developer, 2026-12-02); two or more → humans only, by number, in a circle. Humans = the pads' objects (00:BDB9), so a human goalkeeper kicks in turn.
- The defending goalkeeper is the human of that position (pad keeps it), otherwise AI (`$0650` bit 7). Pads of other objects rest during a kick.
- Clock 10 s a kick; training: T358's bytes 00 FF 00 00 (first tick 9:59).
- `$05CC` = the kicking object (all original readers keep working: AI order $2B, names, objects stepped, goal team). The kick number is
  `ClassicStepState.Kick` (0-131, past 12 it repeats with period 120, which keeps every kicker cycle).

Confirmed:
- T358 puts the kicking team's goalkeeper object on the spot: RAM routine 6E20 (bank 61), called at 00:BD40 instead of `STA $0327,X`: X = $02E8 when
  X = ($05CC & 1) | $0A. Ported as `Penalties.Spot` (positions table 00:BDFA is unchanged in T358).
- The original's series ends a kick on the keeper's catch (`ClassicBallContact`: `$5C` = $40) and on the ball leaving the field (`ClassicFieldEvents`:
  `$59` = 3 instead of a set piece). Seen in our runs: most kicks end with `$5C` = $40, a goal goes 3 → 4 → 5.
- Structure equal to T358 (research/notes/T358-PENALTIES.md, runs e1-e3): alternation every kick, comparison at 12 kicks, no early end, pairs after a
  level 12. No automated oracle test: T358 runs need its private emulator and the hack's kicker order (slots by kick) differs by the developer's rules.

Hypotheses / not done:
- Kicks of a bot team in T358 order were checked against the slot order only; T358's own pad handling (it NOPs 00:BC44..BC66) was not traced.
- With E6 (more than four pads) "humans" must come from the line-up's controllers; now they are the four pads' objects.
- HUD of the shootout (kick count, marks) — E14.f; the training's "optional bot opponent with difficulty" is the line-up (1 vs 0) and `MatchStarter.Mode`
  difficulty 2; a difficulty setting is not wired.

Tests: Core 600 passed / 5 skipped (12 new), Presentation 155/5, Oracle 87/1, Content 39, Audio 51; 0 failed.
