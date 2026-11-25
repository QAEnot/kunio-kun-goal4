# E3.3.e.1.o notes

## Files
- `src/Game.Core/Start/ClassicStartScreens.cs` (new): `HandlesTitle`, `Title` (07:C25D → far $18 → 02:AA6B),
  `HandlesMenu`, `Menu` (05:8055 subs 0, 1, 2, 3, 5, 6, C, E).
- `src/Game.Core/ClassicMatchStep.cs`: screen 1 runs the ported title (sub-screens 4 and 7 still go to the host).
- `src/Game.Core/ClassicHalfTimeMenu.cs`: `Handles` and `Step` cover the start sub-screens.
- `tests/Nes.Oracle/SubroutineRunner.cs` (outside scope): `InputPort` passes $4016/$4017 reads to the bus.
- `tests/Game.Core.Tests/Start/StartScreensTests.cs` (new, 3 tests).

## Confirmed (ROM)
- 05:8083 (sub 0): `$59 := 1`. Sub C is 80CD → A778 like sub D (`ClassicMenuScreen0D`); its own ROM test passes.
- From power-on with the probe's default input (A+Start for 8 of every 120 frames) the first step with $58 = 0,
  $59 = 0 comes after 638 main-loop steps and 851 frames — the frame of the change in the Mesen probe `cov-default`
  (E3.3.e.1 NOTES). Screens on the way: 01/00, 01, 02, 0B, 03, 08, 09, 0A, 02/00, 01, 0E, 02, 03, 04.

## Tests
- `DefaultRouteMatchesRom`: 638 steps (851 frames) from power-on, every main-loop step (07:C478..C4D8 in the oracle
  with pads and NMIs at the waits) equal to `ClassicMatchStep.Run` outside the NMI domain of the Mesen step tests,
  and outside the bytes far $01 alone writes on the step's input (presentation leaf skipped by the headless host)
  when Core's step does not write them.
- `RandomRoutesMatchRom`: 12 seeded random-input runs (the probe's random pattern), 5475 steps, all reach the match;
  screens also 02/05, 02/06, 02/08, 02/0A, 02/0B.
- `MenuCMatchesRom`: far $12 sub C, 2703 calls match (MenuScreenRomCheck, as menu D).
- Full solution: Core 454/5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.

## Hypotheses / limits
- The comparison takes the NMI-domain bytes from the ROM after every step (as the Mesen step tests do): the NMI
  count per step in Core comes from `IClassicStepHost.Frames`, not from the in-step waits.
- Title sub-screens 4/7 (attract demo) are E3.3.e.1.e/p.

## Handoff
- E3.3.e.2 / E3.3.f can now build the first-kickoff state natively from power-on plus an input script.
