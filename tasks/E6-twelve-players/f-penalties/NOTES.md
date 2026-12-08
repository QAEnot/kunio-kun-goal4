# E6.f notes

## Files
- `src/Game.Core/Flow/Penalties.cs`: `Setup` with `HumanControl` (new `Extended`): the kicking team's humans are the objects of its
  humans in the order of their numbers (developer's order, 2026-12-01, unchanged `Kicker`); `$0568+team` = the kicker, `$0568+(team^1)`
  = the defending keeper, each only when a human drives it; every other slot `$FF`; `$0650` bit 7 from the slots as before. The classic
  path (pads 0-3) is unchanged.
- `src/Game.Core/Flow/HumanWindow.cs` (outside `scope:`, needed): in a shootout (`$57` bit 5) a slot's resident is the human of the
  slot's object, and `Route` runs the original's routing (kickoff input or the four pad routers) on the slots with the residents'
  records, then takes them back. The other humans are not routed (they rest, as the original's unassigned pads).
- `tests/Game.Core.Tests/Flow/HumanPenaltyTests.cs` (new, 4 tests).

## Confirmed
- Before the change, 6 v 6 shootouts kicked 0, 1, $0A, $0B in a circle (the residents from `$0568`, not the humans by number) and
  every human's pad was routed during the kicks.
- 6 v 6 tournament: kickers 0..11 in the order of the numbers (1, 2, 3, …, 12: team 0 1, 3, …, 11, team 1 2, 4, …, 12), then 0, 1;
  slots `kicker, keeper` in each kick; exactly the kicker and the keeper are not the AI's.
- 6 v 6 first kick, 150 steps from the setup: the ten other humans' pads leave every object where it is without input; the kicker's
  human moves the kicker ($02E8/$C0 → $02E6/$B4), the keeper's moves the keeper ($0368/$C0 → $0358/$28).
- 2 v 1 (team 0 humans 1, 3 on objects 4, 8; team 1 human 2 on object 3): kickers 4, 3, 8, 1, 4, 3, 8, 5, 4, 3, 8, 7; bot kickers
  and both keepers the AI's.
- Human goalkeeper (human 2 on $0B; human 4 on 7; team 0 human 1 on 0): kickers 0, $0B, 2, 7, 0, $0B, 4, 7; slots `000BFFFF`,
  `FF0BFFFF` (the human keeper kicks, from X $02E8, against the AI keeper), `FF0BFFFF` (bot kicker 2 against the human keeper),
  `FF07FFFF`; the keeper's pad moves it.
- The never-ending shootouts of E6.e's random 6 v 6 matches are the random input, not the port: random pads score 4 goals in 212
  kicks in the classic 2 v 2 tournament (3 in 344 with 12 humans), so the series stays level. With the fix the order is right and the
  kicks still time out (267 steps) under random pads, as in the classic game.

## Hypotheses / open
- In a shootout `HumanSetup.AfterSetup` still does nothing (by design: `Penalties` owns the slots). After the series the match ends,
  so no slot restoration is needed; PK training never leaves the series.
- Gesture bytes of the residents in a shootout follow the slots' objects; with a different resident per kick, the records swap per
  kick. Nothing in the kick reads gestures across kicks (not traced further).

## Tests
- `HumanPenaltyTests|Penalt|HumanSetPieceTests|HumanSetupTests|HumanWindowTests|HumanControlTests|MatchStarterTests|PauseFlowTests|
  T358PassesTests|FieldEvents|SetPiece|Snapshot`: 61 passed, 0 failed. Classic `PenaltiesTests` unchanged and passing.

## Handoff
- E6.i soak: random-pad matches can sit in a level shootout forever; use scripted kickers (A presses) or poke the score to finish.
