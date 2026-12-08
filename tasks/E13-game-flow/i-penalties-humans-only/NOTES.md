# E13.i notes

## Files
- `src/Game.Core/Flow/Penalties.cs`:
  - `Kicker`: a team with humans kicks with its humans only, in the order of their numbers, in a circle (one human: every kick);
    a team without humans: the bots in slot order (T358, the goalkeeper sixth).
  - Classic pads: the defending keeper is the pad of the keeper's position, else the defending team's lowest pad (its object is
    replaced by the keeper for the kick).
  - New `KeeperHuman(control, side)` for matches with `HumanControl`: the goalkeeper's human, else the side's captain (with none, the
    lowest-numbered human); 0 = the AI keeps.
- `src/Game.Core/Flow/HumanWindow.cs`: in a shootout a goalkeeper slot without its own human has `KeeperHuman` as its resident;
  `Captain` is `internal` (no RAM argument, it never read it).
- Tests: `PenaltiesTests` (one human kicks every kick; human vs CPU; 2 v 1 with a human goalkeeper; 1 v 1), `HumanPenaltyTests`
  (2 v 1, human goalkeeper, the human's pad moves the keeper on the CPU side's kick).
- Rules: `docs/EXECUTION_PLAN.md` (2026-12-08 entry), `research/notes/T358-PENALTIES.md`, `research/notes/TWELVE_PLAYERS.md` §3.6.

## Confirmed (tests)
- Human (object 0) vs CPU, PK tournament: kickers 0, 1, 0, 3, 0, 5, 0, 7, 0, 9, 0, 11; on the human's kicks pads `00FFFFFF` (AI keeps),
  on the CPU's `0AFFFFFF` (the human's pad drives goalkeeper $0A, `$0650` bit 7 clear); the CPU's goalkeeper kicks sixth from the spot.
- 1 v 1: 0, 1, 0, 1, …; each human keeps goal against the other (`000BFFFF`, `0A01FFFF`).
- Extended, 2 v 1 (team 0 humans 1, 3 on objects 4, 8; team 1 human 2 on object 3): kickers 4, 3, 8, 3, …; slots `040BFFFF`,
  `0A03FFFF`; no AI kicker or keeper.
- Extended, human 1 on object 0 against humans 2 ($0B) and 4 (7): kickers 0, $0B, 0, 7; on kick 1 human 1's pad moves goalkeeper $0A.
- T358 (E12.c): the defending human has the goalkeeper; that is the keeper rule now.

## My choice, to confirm
- Several humans in the defending team, none on the goalkeeper's position: the captain keeps goal (4-pad matches: the lowest pad).
  The developer's message covers one human against the CPU; T358 was only seen with one human a team.

## Hypotheses
- None new. The classic series (without `MatchRules`) is untouched.

## Tests
- `Game.Core.Tests ~Penalt|HumanWindow|HumanSetup|HumanControl`: 28 of 28.
- `Game.Core.Tests ~Flow|Snapshot|FieldEvents|SetPiece`: 124 of 124.

## Handoff
- None.
