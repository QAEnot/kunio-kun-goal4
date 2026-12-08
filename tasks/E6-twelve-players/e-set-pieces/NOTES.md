# E6.e notes

## Files
- `src/Game.Core/Flow/HumanSetPiece.cs` (new): `Take` (after 01:BE88: a human outfield taker gets `$0650` bit 7) and `GiveBack`
  (when sub-screen 6 ends: every outfield object a human drives gets bit 7 cleared, from `HumanControl`).
- `src/Game.Core/ClassicFieldEvents.cs`: `Take` after `SetPieceSetup` (humans only).
- `src/Game.Core/ClassicMatchStep.cs`: `MatchScreen` calls the sub-screen (now `SubScreen`) and gives the taker back when a step that
  started in sub-screen 6 ends in another one (07:C7D0 back to play, or anything else).
- `tests/Game.Core.Tests/Flow/HumanSetPieceTests.cs` (new, 3 tests); `HumanSetupTests`: the E6.d workaround removed (outside scope).

## Decisions
- No extra state (the card proposed remembering the taker in `HumanControl`): the RAM bit plus the humans' objects are enough, so
  the snapshot holds it already. The give-back covers objects 0-9; the keepers stay the ROM's (01:BE88 forces them, animation $F2
  restores from `$068C/$068D`, which `HumanSetup` keeps).

## Confirmed
- 12 random 6 v 6 matches (every position human): 32 set pieces, all ended (longest 251 steps); natural takers 2, 3, 6, 7, $0A,
  $0B (the table's other entries need other ball positions). Every outfield taker was the AI's during the set piece and every
  human object 0-9 was the human's afterwards.
- Generated takers (the natural taker swapped at the first step for each object 2-9 of the same side): all 8 finish, 109-316 steps.
- After a set piece the taker's human moves it (taker 2, human 3: 76 px in 60 steps).
- `HumanSetupTests` passes without the workaround (6 v 6 reaches the second half).

## Hypotheses / open
- 3 of the 12 matches did not end in 30000 steps: all in a penalty shootout (`$57` = $62, kick number $88): penalties with humans on
  every position are E6.f.

## Tests
- `HumanSetPieceTests|HumanSetupTests|HumanWindowTests|HumanControlTests|MatchStarterTests|FieldEvents|SetPiece|PenaltiesTests|
  PauseFlowTests|T358PassesTests`: 51 passed, 0 failed.

## Handoff
- E6.f: the shootout with humans (see above).
