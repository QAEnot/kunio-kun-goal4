# E17.a notes: passes by the length of the press (2026-12-02/03)

## The original (confirmed: Core ports, research/notes/BALL_PASS.md, PLAYER_BALL_ACTIONS.md)
- The pass button starts player movement $0A on the press; its animation requests ball movement 4 (06:8E8F), whose setup is
  06:A2FA (`ClassicPassSetup`).
- Direction: a human owner's held direction `$04B0` (8 directions, `& $E0`); none held: the facing, forward (`$04A3 | $40`).
- Target: the nearest teammate inside an angular window of $20 (45°) around that direction (07:F96A, `ClassicTargetGeometry.FindTarget`);
  none: a point at a fixed offset in that direction (06:A41B by direction and facing). The target gets AI order $22 (receive).
- Height: chosen from the distance (06:A47D `SelectPassProfile`): profile $10 is flat (on the ground), the others lofted with a vertical
  speed from the distance (A4D8). So the original already passes "to the teammate in the held direction, else in that direction"; its
  height follows the distance, not the press.
- Curl (06:96DA, `ClassicShot.Steer`): during an ordinary shot (no super) of a human, every step the owner's held direction adds the
  06:971F vector to the ball's sideways speed, until it is 4 or more that way. Passes have no curl in the original.

## Proposed rule (new modes only; the classic game keeps the original)
Frames are console frames, 60 = 1 s.
| Press of the pass button | Pass |
|---|---|
| released before 60 frames | short: flat (profile $10) to the teammate in the held direction (45° window), else a short pass in that direction |
| released at 60-119 frames | medium: lofted, to the teammate in the direction, else a medium distance |
| released at 120 frames or more | strong: high, as far as the teammate or the strong shot's reach, not farther |
- While the button is held, the player keeps the ball and moves (the kick waits for the release).
- The direction is the one held at the release (8 directions); none: forward.
- Curl: after any pass by a human, the held direction bends it as 96DA bends a shot.
- Computer players pass as in the original.

## Decisions (developer, 2026-12-02)
1. The pass is always kicked on the release of the button, the short one too.
2. A press of more than 2 s (120 frames or more) is strong; the kick still waits for the release.
3. A strong pass without a teammate in the direction flies as far as an ordinary (non-super) shot.

## Implementation
- `src/Game.Core/Flow/HeldPasses.cs`: the rule. The pad router (04:B4C9, `ClassicPadRouter.Route`) asks it after choosing a rule: action
  $0A (pass) of the player with the ball ($04D6) is held back and a count starts for the pad; while A ($0004+pad bit 7) is down the
  count runs and the router goes on (the player moves); on the release the router stores $0A and the angle of the held direction
  (04:B727 by $1D). The count is dropped when the pad's player changes or loses the ball (checked in the router and every step
  before the ball handler, since the router does not run for a player who is down).
- 06:A2FA (`ClassicPassSetup`) takes the class once for that passer: the fallback point without a teammate is the original's offset
  (06:A41B) times 1, 2 or `StrongReach` = 3; after 06:A47D the profile is replaced (`HeldPasses.Profile`): short $10 (flat, multiplier
  $A00), medium the distance's index but at least 4 (lofted), strong the distance's index minus 4 (`HighSteps` = 2): slower, so the
  flight is longer and the arc higher (vertical speed from 06:A4D8, capped by 06:A5A6 as in the original).
- Curl: before the ball handler (06:8C9D) of every step, while the ball is in $04/$06/$07 and $04D6 is still the passer,
  `ClassicShot.SteerBy` (06:96DA's bend) adds the vector of the passer's held direction to the ball's Y speed until it is 4 that way.
- State: `ClassicStepState.Passes` (not RAM): 11 bytes appended to the snapshot (`ClassicMatch.SnapshotSize` = RAM + 14); older
  snapshots (RAM, + 2, + 3) load with nothing held; the hash covers the bytes while something is held, pending or curling.
- Only with rules (new menus). The original's game and the computer's passes are unchanged. The kickoff pass uses the kickoff's
  own input (`ClassicKickoffInput`), so it is still kicked on the press.

## Hypotheses / open
- `StrongReach` = 3 (about 200-290 px) stands for "as far as an ordinary kick"; the ordinary shot's actual reach was not measured.
- The strong pass to a teammate is "high" by a slower profile; whether it should also be faster or reach farther was not specified.
- The kickoff pass is not held (kickoff input path); ask the developer whether it should be.

## Tests
- `HeldPassesTests` (6): the pass waits for the release (the original kicks while A is down); short flat, medium and strong lofted;
  profiles by class; losing the ball drops the press and the release passes nothing; the held direction curls the pass (up/straight/
  down give different Y); a press in progress survives a snapshot (equal hashes for 120 steps), old snapshots load, bad bytes refused.
- Filtered Core tests (HeldPasses, PadRouter, Pass, Shot, Flow, Snapshot, Pad3, ClassicMatch): 135 passed. `PenaltiesTests` now name
  the kick byte by its offset (`StateSize + 2`) instead of "the last byte".
