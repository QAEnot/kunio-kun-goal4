# E6.c notes

## Files
- `src/Game.Core/Flow/HumanWindow.cs` (new): `Poll` (07:EDCD edge rule per human into the records), `SlotPads`/`Resident`
  (which human each RAM slot holds), `Settle` (after the poll), `Route` (open play and kickoff through the window),
  `ClearGestures` (kickoff setup's clear for every human).
- `src/Game.Core/ClassicMatch.cs`: `Step` takes 12 bytes (by human number) when `Humans` is set, 4 otherwise.
- `src/Game.Core/ClassicMatchStep.cs`: `Settle` after `ClassicPadPoll.Poll`; `ClearGestures` after `ClassicKickoffSetup.Run`.
- `src/Game.Core/ClassicInputDispatcher.cs`: with humans, `HumanWindow.Route` instead of the four-pad loop.
- `src/Game.Core/Flow/T358Passes.cs`: with humans, press counters per human (record byte 9) and the held-pass shot looks up the
  owner's human; the 4 pad counters stay (0) so the classic snapshot is unchanged.
- `tests/Game.Core.Tests/Flow/HumanWindowTests.cs` (new, 3 tests).
- Outside scope, one line: `tests/Game.Core.Tests/Flow/HumanControlTests.cs` (E6.b) now steps its extended match with 12 bytes.

## Confirmed
- Classic line-up as humans 1-4 on objects 0, 1, $0A, $0B, with rules (T358 passes on): 3 seeds × 2000 random-pad steps give the
  same RAM after every step as the four-pad path, and the same snapshot except the 4 T358 pad counters (kept per human).
- In those 6000 steps there were 239 kickoff-input steps; the ball owner was always object 0 or 1 (design §3.2 holds).
- Human 5 on object 4 (its `$0650` bit 7 cleared) holding Right: X $1F4 → $370 within 900 steps (the E6.a probe's numbers).
- Gesture bytes of the slots are also updated outside the router (the score screen's input on sub-screen 5: the first equivalence
  run diverged at step 204 in `$0578`). So the RAM is the authority for the residents' gestures: `Settle` and `Route` first copy
  the residents' gesture bytes from the RAM into their records.

## Decisions
- Resident of slot t (captain): the human driving `$0568+t`; when that names none of the team's humans (before the first kickoff
  setup, `$0568..$056B` are 0), the team's lowest-numbered human with an object. Slot 2+t: the team's lowest-numbered other human
  with an object. Non-captains are routed in slot 2+team.
- Kickoff: only the owner's human is assigned (slot owner & 1), other slots $FF for the call, then restored.

## Hypotheses / open
- If something reassigns `$0568` without clearing the gestures (penalties `Penalties`, E6.f), the next `Settle` copies the old
  slot's gestures into the new resident's record. Harmless for the classic line-up; E6.f should check.
- The pad 3 freeze (no rules only) polls without `Settle`; extended matches are expected to have rules.
- `PauseFlow` reads Start from the four RAM slots: in the extended mode only the residents can pause (E6.g/E6.h).

## Tests
- `HumanWindowTests|ClassicKickoffInputTests|HumanControlTests|T358PassesTests|MatchStarterTests|PauseFlowTests|ClassicPadRouterTests`:
  37 passed, 0 failed. `ControlRoutingTests` (Nes.Oracle.Tests): 1 passed. Smoke `PenaltiesTests|HeldBreakTests|Pad3FreezeTests|
  ClassicMatchTests|KickoffSetup`: 21 passed.

## Handoff
- E6.d: `MatchStarter` fills `HumanControl` from the line-up, sets `$0650` bits and the captain slots (kickoff setup rewrites
  `$0568..$056B` from 00:BDB9 to 0, 1, $0A, $0B; the captains must stay in slots 0/1).
