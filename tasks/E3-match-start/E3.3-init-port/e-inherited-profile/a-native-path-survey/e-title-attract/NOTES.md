# E3.3.e.1.e notes

## Files
- `src/Game.Core/Start/ClassicTitleAttract.cs` (new): `Setup` (02:ABFE, title sub 4), `Gate` (07:C4DB).
- Outside scope: `ClassicMatchStep` (C506 calls the gate instead of throwing), `ClassicTitleSetup` (sub 4 and its
  EC8F scratch), `ClassicStartScreens.HandlesTitle` (sub 4), `TitleSetupTests` (sub 4 no longer rejected).
- `tests/Game.Core.Tests/Start/TitleAttractTests.cs` (new, 4 tests); `MainLoopOracle.cs` (new shared main-loop
  oracle; `StartScreensTests` now uses it).

## Confirmed (ROM; research/notes/DEMO_MODE.md)
- ABFE: $57 := 1, $58/$59 := 0, $0589 := 0, $058A := 3, $058B/$052C := $80, $052D := (RNG & $0F) | $81 (8 values),
  players 0,0..5,5, far $2B (05:8009 → BB47), far $2C (05:800C → BB84), far $1F (team stats), $4F := $C0.
- C4DB: Start/Select → $2B = 8; else $0589−1, at 0 $058A−1, both 0 → $2B = 5; exit: D047, D062, $59 := $2B,
  $4F := $80, $58 := 1, PLA/PLA/RTS (the match sub-screen does not run). In the match the fade's NMIs are FC3D;
  their EFAD part takes the HUD paths F0B4/D61A/F340 ($58 = 0, $59 = 1..4/6, by $51): presentation, so Core
  models those NMIs like the match step (`ClassicNmi.Frame`).
- The whole demo match (AI vs AI on Core's match simulation) equals the ROM.

## Tests
- `SetupMatchesRom`: 2000 far $18 calls, 8 team values.
- `GateMatchesRom`: 2000 calls (stopped at C505) on demo-step images of the neutral run; paths count, low byte ran
  out, Start → 8, timer → 5 (outside the NMI domain).
- `NeutralDemoMatchesRom`: power-on, neutral pads: 2355 main-loop steps / 4404 frames (title idle → demo match →
  title sub 5), every step equal to the ROM; 4372 presentation leaves run by the ROM on Core's RAM.
- `StartDuringDemoMatchesRom`: Start 200 frames into the demo: 1647 steps / 1874 frames, back to title sub 8.
- Full solution: Core 458/5 skipped (with the sub-4 test update), Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Handoff
- Title sub 7 (after the demo's timeout: subs 5 → 6 → 7) is E3.3.e.1.p.
