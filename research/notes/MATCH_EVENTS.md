# Match events: goals, set pieces, half time, match end — 2026-11-13 (stage B5)

## How the recordings are made

No human input is needed. `research/mesen/b5_scout.lua` (Mesen 2.1.1 / 137ae7ce,
`--testRunner`) loads the cooperative-match savestate `research/traces/a5-match.mss`
and plays it with seeded pseudo-random pads on both ports: every 6 logic steps
each pad gets one of nine directions plus nothing/A/B/A+B (an LCG, seed 12345);
Start and Select are never pressed. It logs `$58/$59/$5C` changes at `07:C478`
(`research/traces/events/events.csv`) and saves a savestate with the generator
state every 600 frames (`scout-<frame>.mss` + `.txt`). With neutral input the
half never ends: the human keeper (object 10) holds the ball, so stoppage time
(`07:D7A4`) is added as fast as it runs down.

`scripts/Invoke-B5EventCapture.ps1 -StartFrame <savestate> -StartAt <frame>
-Frames <n> -Scenario <label>` resumes a savestate with the same generator
state (`research/mesen/b5_capture.lua`) and runs `capture.lua` from the first
`07:C478` at or after `StartAt`. Two scout runs produced identical event logs.
Recordings stay private in `research/traces/events/` (not read by the A5/B4
tests).

## Events in the scout run (40,000 frames, one full match)

| Event | `$59` sequence | `$5C` | Notes |
| --- | --- | --- | --- |
| Goal | 2 → 3 → 4 → 5 → 0 → 1 → 2 | `$42` in 3 | 3 lasts ~74 steps (cut-scene timer `$05E2`); 0 is one step |
| Set piece | 2 → 6 → 2 | `$44` (also `$48` in the neutral run) | 6 runs the play step with `C80B` until `$5C` = 0 |
| Half end | 2 → 3 → 7 → 8 → screen 2 → screen 0, 0 → 1 → 2 | `$40` in 3 | screen `$58` = 2 is the half-time screen |
| Match end | 2 → 3 → 9 → 10 → screen 3 | `$40` in 3 | screen `$58` = 3 results |

Scores `$052E/$052F` are BCD (9 → 16).

## Sub-screen handlers (`07:C51F`, static reading)

`C2xx` are far-call stubs: `LDA #id / JMP C344`.

- 0 `C539`: kickoff setup — NMI flag, `EF5A`, `CF93`, `DE0B`, brightness state
  `$05B2..$05B6`, cut-scene timer and footprints cleared, AI orders `$0678..$067B`,
  `$0684/$0685` = `$FF`, then the object step `BD6A`, markers `BECC`, far $14.
- 3 `C699` (after a goal or the end of a half): far $17, $1E, $00, objects, far
  $15, $1B, `F3A5`, far $14, $11; timer `$05E2` counts to `$40`; from `$20` with
  `$5C` bit 1 the camera follows the ball owner; pad 1 Start/Select skips; then
  `D047`, sound 0, weather effect 0; `D073` fade and `C91A` (next sub-screen) when
  done, `$5C` = 0.
- 4 `C71E`, 7/`$0B` `C743`, 9 `C75D`: screen changes — far $10, `CA1F`, `CA58`,
  far $05 (or far $2D), `ECCB`, `EE65`, music, `D04F`, `$59`++.
- 5/8/`$0C` `C77D`, `$0A` `C777`: camera, `06:BE42`, far $1B, $14, `D073`; timer to
  `$F0` or pad 1 A/B/Start/Select (not on 5), then `D047` and sound 0.
- 6 `C7D0` (set piece): far $17, $1E, $00, clock `D6E7`, objects, far $15, `C80B`
  (ball stop when invisible, camera X nudge), far $1B, `BECC`, far $14; `$5C` = 0
  returns to sub-screen 2.

## Progress (2026-11-13)

- `ClassicMatchStep` schedules sub-screens 0, 3, 4/7/9/`$0B`, 5/8/`$0A`/`$0C`, 6 as read above.
  `MesenMatchStepTests.EventCapturesFollowTheCoreSchedule` replays the event windows:
  goal entry, sub-screens 3 → 4 → 5, and 5 → 0 → 1 → 2 — 64 of 64 steps, all RAM equal.
- Ported: fade `D073`/`D047`/`D04F` (`ClassicFade`; `$05B2` gates kickoff and the
  cut-scenes, so the headless host no longer skips `D073`), next screen `C91A`
  (`ClassicMatchFlow`), set-piece camera `C80B` inline. ROM checks: 21,461 and 24,000 calls.
- Interrupt-domain additions (read only by the NMI or the HUD): footprint count `$05F0`
  (NMI `F3A1`), goal-net flag `$05F5` (NMI `F0BB..F33C`), HUD `$05F7/$05FA`.
- Still recorded effects in these windows: `06:BE42` (score screen: objects 0/1 through
  far $0F/$0E, `AA14/AAC3`, RNG every 8 steps — affects later play), movements `$08`,
  `$41`, `$5C`, two `8C9D` ball handlers, kickoff init `EF5A`/`CF93`, screen drawing
  `CA1F/CA58/ECCB/EE65`, far $05/$10.

## Open

- Port sub-screens 0, 3, 6 into `ClassicMatchStep` first (they run the simulation),
  then the screen changes 4/5/7/8 and the half-time screen `$58` = 2.
- The recorded windows are listed in the research log with their scout frames.
