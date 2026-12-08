# E6.b notes

## Files
- `src/Game.Core/Flow/HumanControl.cs` (new): per human 1-12 the driven object (`$FF` none) and a 10-byte record (hold, press,
  `$056C,$0570,$0574,$0578,$057C,$0580,$0584`, T358 press counter); `Save`/`Load`/`Clear`/`Active`, `HumanOf(obj)`.
- `src/Game.Core/ClassicPadPoll.cs`: `ClassicStepState.Humans` (null = classic).
- `src/Game.Core/ClassicMatch.cs`: `Humans` property, `ExtendedSnapshotSize` = `SnapshotSize` + 132; `SaveState` appends the humans
  while set; `LoadState` takes the extended size (validates before changing anything) and clears `Humans` for every other size;
  `Hash` covers the whole extended snapshot while `Humans` is set.
- `tests/Game.Core.Tests/Flow/HumanControlTests.cs` (new, 4 tests).

## Confirmed
- Classic snapshot (2062 bytes) and hash unchanged: hash `6FA0254A48AB34B7` after 4000 random-pad steps of a 2v2 match from seed
  $6B, taken on 610dcb7 before the change and asserted after it.

## Decisions (deviation from the card)
- `Size` is `12 × (1 + RecordSize)` = 132, not `12 × 10`: the card's record has no room for the object byte, which must be saved.
- `SetObject`/`Load` also reject an object on the other team (object & 1 ≠ (human − 1) & 1, NETPLAY.md: odd humans = team 0) and an
  object driven by two humans; both are bytes the class cannot produce.
- The hash takes the humans whenever `Humans` is set (not only when `HumanControl.Active`): an extended match is always hashed as
  one, so a peer that forgot to set `Humans` desyncs at once.

## Hypotheses / open
- None new. Routing (E6.c) decides whether the RAM pad slots or the records hold the live bytes between steps; the record layout
  follows the design.

## Tests
- `HumanControlTests|MatchStarterTests|PauseFlowTests|T358PassesTests|HeldBreakTests|PenaltiesTests`: 44 passed, 0 failed.

## Handoff
- E6.c: route a 12-byte step through the records (design §3.2).
