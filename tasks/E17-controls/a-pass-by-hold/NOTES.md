# E17.a survey: the original's pass and curl (2026-12-02)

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
