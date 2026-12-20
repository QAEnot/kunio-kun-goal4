# E32.m Timed jumping knee

## Implementation

- `ClassicPadRouter` and `Flow/T358Skills` accept a new A edge during the initialized $22 elbow or $23 slide ($A2/$A3 in RAM), in open play for a human with roster bit $40 and Hack skills. No successful first hit is required. The window ends with the movement, including an interruption.
- The router consumes the gesture immediately. An A held from starting a slide cannot chain itself. B held from an elbow permits a new A press, but pressing both buttons together is not the follow-up. The existing angle table and $58 handler supply the aimed or neutral launch. There is no new animation, velocity or input buffer.
- A normal queued $58 has lower action priority than either attack (5 vs 7 in the ROM), and a normal A gesture would wait for its partner. Entering the existing $58 movement directly from the router lets even the last poll start the knee. The previous B on landing still requests $19 in Hack, which remains a regular attack for humans. AI $19 still upgrades to $58, and Original is unchanged.
- `SimulationVersion` 8, `SimulationVersionTests` and `T358SkillsTests` updated. No snapshot or protocol changes. Documented the controls in `docs/SKILLS.ru.md` and `docs/DECISIONS.md`.

## Timing and verification

- `KneeTests` uses pad 0 defending against a nearby stationary pad 1 carrier, an isolated setup based on the E32.h match. Before the change a standing A+B jump on step 0 landed on step 16. Single-poll B presses on steps 17, 19 and 20 gave $58. Step 18 did not, and 21 was too late. This is a timing comparison for the fixture only.
- With a tap of B or A and Right, the resulting elbow or slide accepted A on all 6 or 7 consecutive polls respectively. All eight directions and neutral launched immediately, including the final poll. The following poll was too late. Actual duration depends on movement, friction and interruptions. A longer contiguous window suggests easier execution. Feel under real network conditions remains untested.
- Nine knee tests cover timing, aim, held buttons, a fresh chord, missing skill, old controls, twelve-player routing and snapshot replay.

- Card filters passed 121/121 Game.Core.Tests and 81/81 Game.Net.Tests. Board check and git diff --check passed. Client build and smoke via the project task runner.

## Done when
- [x] New timing and negative cases verified.
- [x] Documentation and test results recorded.
