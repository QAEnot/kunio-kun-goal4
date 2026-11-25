# E3.3.e.1.p notes

## Files
- `src/Game.Core/Start/ClassicTitleMenuEntry.cs`: sub-screen 7 (ACF8 with $59 < 8: `$08 &= $30`, AEF7) — `DemoKick`
  with the three scripts and `Press` (AD9A).
- Outside scope: `ClassicStartScreens.HandlesTitle` (sub 7), `TitleSetupTests` (sub 7 no longer rejected).
- `tests/Game.Core.Tests/Start/TitleMenuEntryTests.cs`: `SubScreen7MatchesRom`, `NeutralLoopToTheSecondDemoMatchesRom`,
  `UnreachableScriptStatesThrow` (replaces the "not ported" test).

## Confirmed (ROM)
- Sub 7 (ACBD after the demo): the A-branch's demo-timer hold ($0589 := $80) is skipped, so AE7C's timer runs and
  sends the title back to the demo (sub 4).
- AEF7: EC8F over 02:AEFC by $9E: 0/1 AF04, 2 AF96, 3 AFF4; each EC8F over its own table by $95
  (02:AF09 seven entries, 02:AF9B five, 02:AFF9 three; $95 past them, or $9E > 3, throws).
  - AF04: 0 AF17 (player 0 at X ≥ $82 → movement 1), 1 AF2B (movement $0E), 2 AF32 (RNG twice; ball height $0392
    ≥ $40: target $96 / ball speed $04A3 from 02:AF60[2 (RNG & 3) (+2 on the first kick)], kicks $97 + 1, $95 + 1,
    + 1 more once $97 ≥ 8), 3 AF6A (ball below $96 → A press, back to 2), 4 AF7B (→ B press), 5 AF8A (ball on screen
    1 → movement $21), 6 RTS.
  - AF96: 0 AFA5 (X ≥ $50 → A+B), 1 AFB9 (movement $81 → $21), 2 AFC7 (two runs: at X ≥ $E0 speed $80; after two
    → 4), 3 AFE2 (X < $20 → speed 0, back to 2), 4 RTS.
  - AFF4: 0 AFFF (hold right; ball X ≥ $F0 → $043A = 2, $0402 = $FE), 1 B017 (hold right; player on screen 1 and
    X ≥ $60 → speed $80), 2 B02E (hold left).
  - AD9A: $1C = A, $08 |= A, $04 = $08 (a scripted press).

## Tests
- `SubScreen7MatchesRom`: 2000 far $18 calls; images from Core's sub 5 (AC43) and sub 6 frames, then sub-7 frames
  to a chosen script state; every state of all four scripts, Start → menus, timer → demo. States 4..6 of scripts
  0/1 need eight kicks, which the demo timer does not allow in these runs: in a third of the script-0/1 cases $97
  starts at 6..9 (perturbation).
- `NeutralLoopToTheSecondDemoMatchesRom`: power-on, neutral pads: 2879 main-loop steps / 6101 frames (title, demo,
  subs 5/6/7, second demo), every step equal to the ROM.
- Full solution: Core 460/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.
