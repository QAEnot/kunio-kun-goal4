# E3.3.e.1.c notes

## Files
- `src/Game.Core/Start/ClassicTitleExit.cs` (new): `Setup` = 02:AC43 (sub-screens 5 and 8), `Run` = 02:ACA9 (6 and 9),
  `PlaceObject` = 02:ADA5, `Kick` = far $1C (06:BDDF), far $14 as in the title setup.
- `src/Game.Core/Start/ClassicTitleSetup.cs` (scope extended): `Step` also dispatches 5, 6, 8, 9 (one title
  dispatcher, with EC8F's $0C/$0D for them too); `TitleSetupTests.OtherSubScreensAreRejected` adjusted to 4, 7, A, C.
- `tests/Game.Core.Tests/Start/TitleExitTests.cs` (new, 2 tests).

## Confirmed (ROM)
- AC43: AE3D, AE49, $0300 := 0, $058A := 2, $058B := $40 for sub 5 (demo return) / $80 for sub 8, screen 1 (E828),
  sprite banks $05B8..$05BB = 08, 1F, 20, 09, EE9A, $05AE/$05AF := 1, $05E6 := 3 (three frames per step from now on),
  $0569/$056A/$056B/$067A decremented, ADA5 for X = 0 and $0C, EF54, far $14, D04F, $59++.
- ADA5: shared resets ($04B0,X/$0479,X/$0327,X/$0485/$050E := $FF; $0486,X/$04D6/$04A3,X/$61,X := 0), position
  ($C0, $A4); player 0's movement 02:ADFD[i] = 21 21 21 2A with i = RNG & 3 (07:EE35, kept in $9E) below sub 8,
  i = 0 for sub 8; the ball: $6D++, movement 1, $0327 incremented (one screen right), X low $80.
- ACA9: AD91 masks the system pad to Start/Select ($08 &= $30, $04 = $08), far $1C, far $14, D073; $59++ when the
  fade is done.
- Far $1C = bank 06 offset $12 → 06:8012 → BDDF: player 0 AA19, 802D (+ handler), EB8C, AAC8; ball AB0B, 8C9D
  (+ handler), AB52, EB8C — the same Core ports as the match step (no far $02, no B2A4 here).

## Tests
- `SetupMatchesRom`: 2000 ROM calls (1000 sub 5, 1000 sub 8), 18 000 NMIs, both movements ($21, $2A) seen.
- `RunMatchesRom`: 2000 ROM calls (1000 sub 6, 1000 sub 9) on states made by Core's setup plus 0..60 Core frames with
  random pads; both outcomes (still fading, done → $59++) seen.
- Full solution: Core 425/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses / not verified
- The 6/9 inputs come from Core's own frames (each of which is the same code compared here); the RNG path of sub 5
  is compared from random $45/$46.
- Movement handlers $21/$2A and ball movement 1 run through the registries; a different movement would throw.

## Handoff
- Sub-screen 7 / A (ACBD, E3.3.e.1.d) follows sub 9 / 6.
