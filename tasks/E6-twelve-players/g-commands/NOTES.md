# E6.g notes

## Files
- `src/Game.Core/Flow/HumanCommands.cs` (new): `SetController(side, position, human | 0 = AI)`, `Swap(side, a, b)`, `Object`,
  `Changeable` (a pause or a half break).
- `src/Game.Core/ClassicMatch.cs`: `SetController`, `SwapControllers` (applied before a step, like `EndBreak`/`ReleasePause`).
- `src/Game.Core/Flow/HumanWindow.cs` (outside `scope:`, visibility only): `Sync` and `Put` internal, for the re-seating.
- `tests/Game.Core.Tests/Flow/HumanCommandsTests.cs` (new, 6 tests).

## Decisions
- Positions are engine side + position (object = side + 2·position), as `HumanControl`.
- AI hand-over any time; a human taking a position and swaps only when `Pause != 0` or `HalfBreak` (else `InvalidOperationException`).
  A human who takes a new position leaves the old one to the AI; a displaced human has no object. A human who leaves gets a fresh pad
  record (hold, press, gestures, T358 press counter cleared).
- Re-seating: the residents' gesture bytes go from the RAM into their records first, the new residents' records into the slots last,
  so records stay with their humans when the residents change.
- RAM outside a shootout: `HumanSetup.Apply`, then during a set piece (`$59` = 6) the forced AI of the taker (`$04D6`) and the
  keepers is kept and `$068C/$068D` follow the controllers (the ROM restores the keepers from them, E6.e gives the taker back).
  In a shootout: the kick's slots as `Penalties` sets them (kicker `$05CC`, defending keeper).
- A captain whose human left the side (or became AI) is replaced by the side's lowest-numbered human, 0 without one.

## Confirmed
- 6 v 6 in open play, side 0's positions 0-2 (humans 1, 3, 5, the captain) to the AI: `$0650` bits `101010000000`, captain 7,
  `$0568` = 6; random pads afterwards: the match ends (7673 steps, 18:0) with objects 0, 2, 4 the AI's in every play step.
- In play `SetController(human)` and `SwapControllers` throw; after a pause by the captain (slot 0 Start): human 1 → position 3
  (human 7 leaves), side 1 positions 0/1 swapped: objects 1→6, 2→3, 4→1, only object 0 the AI's, slots `06 03 02 01`; the captain
  resumes from the new position and runs object 6 (150 px in 60 steps of Right).
- A copy loaded after commands has the same hash and the same hash after 1500 random steps; the hash differs from the same match
  without the commands.
- Set piece (taker 2): handing object 4 and keeper $0A to the AI keeps the taker the AI's; `$068C` = $80, `$068D` = 0; after the set
  piece the taker is its human's, object 4 and keeper $0A the AI's, keeper $0B its human's.
- Shootout: the first kicker (object 0) to the AI empties slot 0 (`FF 0B FF FF`), every object but $0B the AI's.

## Hypotheses / open
- `PauseFlow` reads Start from the four slots only: in a 12-human match only the residents (captains and the lowest other human of
  each side) can pause and resume. Who may pause in the 12 mode and how the pause owner is stored (1-4 = pad) is for E6.h/E5.
- Detecting SELECT held 10 s in a pause is the host's (E6.h/E5); the core only takes the command.

## Tests
- `HumanCommandsTests`: 6 passed. Wider filter (`HumanCommandsTests|HumanPenaltyTests|Penalt|HumanSetPieceTests|HumanSetupTests|
  HumanWindowTests|HumanControlTests|MatchStarterTests|PauseFlowTests|T358PassesTests|FieldEvents|SetPiece|Snapshot|HalfBreak|
  MatchRules`): 67 passed, 0 failed.

## Handoff
- E6.h / E5: send `SetController`/`SwapControllers` as step commands; the pause owner for non-resident humans (above).
