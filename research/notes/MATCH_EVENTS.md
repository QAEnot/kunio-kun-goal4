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
  `MesenMatchStepTests.EventCapturesFollowTheCoreSchedule` replays all ten windows
  (goal ×3, set piece ×2, half end ×3 incl. the half-time screen `$58` = 2, match end ×2
  up to the results screen `$58` = 3): 275 of 275 steps, all RAM equal at every boundary.

| Window | Scout savestate | Start | Frames | Steps | Screens |
| --- | --- | --- | --- | --- | --- |
| goal-enter | 4089 | 4180 | 60 | 17 | 0/2 0/3 |
| goal-leave | 4089 | 4400 | 50 | 12 | 0/3 0/4 0/5 |
| goal-kickoff | 4089 | 4660 | 120 | 35 | 0/5 0/0 0/1 0/2 |
| setpiece-enter | 17925 | 18240 | 60 | 16 | 0/2 0/6 |
| setpiece-leave | 17925 | 18570 | 50 | 13 | 0/6 0/2 |
| half-enter | 17323 | 17540 | 60 | 17 | 0/2 0/3 |
| half-leave | 17323 | 17770 | 70 | 19 | 0/3 0/7 0/8 |
| half-break | 17323 | 17810 | 230 | 80 | 0/8 2/4 2/84 0/0 0/1 0/2 |
| end-enter | 31164 | 31670 | 60 | 17 | 0/2 0/3 |
| end-leave | 31164 | 31900 | 160 | 49 | 0/3 0/9 0/A 3/0 3/1 |

- Ported: fade `D073`/`D047`/`D04F` (`ClassicFade`; `$05B2` gates kickoff and the
  cut-scenes, so the headless host no longer skips `D073`), next screen `C91A`
  (`ClassicMatchFlow`), set-piece camera `C80B` inline. ROM checks: 21,461 and 24,000 calls.
- Interrupt-domain additions (written in the NMI, read only by the NMI/renderer): footprint
  count `$05F0` (NMI `F3A1`), goal-net flag `$05F5` (NMI `F0BB..F33C`), HUD `$05F7/$05FA`,
  far-call target `$F6` (the NMI also calls `C344` on screens 2/3), footprint/crowd scratch
  `$05E8..$05EB` (`D86B..D880`, `01:B458..B4CE`, `01:B8A9..B8B6`).
- **NMI → simulation dependency found:** `$05E4` is incremented by the rain-particle drawing
  `07:D922` in the NMI and read as the lightning position index by `01:BA8B` (Core,
  `ClassicStorm`). With rain and lightning together the lightning position depends on the
  NMI's particle count. Adopted in the replay; the headless host does not model it yet.
- Ported 2026-11-13 in small steps (each against 12,000 generated ROM calls): player
  movements `$04/$05` `8200`, `$08` `827C`, `$02` `81A7`, `$16` `838D` (shared tail `810F`),
  `$54` `8AC9`, `$5C` `8ADF`, `$41` `8AE6`, `$31` `88E1` (tail `8A1F`), `$3C` `87FC`, `$5A`
  `8835` (flight tail `8750`); ball `$02` `8D43`, `$08` `905F`; sound silence path `00:8046`
  (ID 0 and `$80..$FA`, 12,400 calls; the `$16` animation requests `$B7`). Movement `$16`
  has two animation subtypes; the generator uses only those.
- Score screen ported (each 24,000 generated ROM calls): far $0F = `04:B8AB` (pad router
  with its own rule tables `04:B9F5`), far $0E = `02:B08B` (15 movement handlers built from
  bank-06 routines via far stubs `02:AA34..AA5C`; parameter in `$0493`), and `06:BE42`
  (objects 1/0 of the scoring team: camera, far $0F, `AA14`, far $0E, `AAC3`, `EB8C`;
  fade-out when an object leaves the screen; RNG every 8 steps after the fade-in).
- Kickoff line-up `07:C326` → `00:BB13` ported (`ClassicKickoffSetup`, 24,000 ROM calls) with far
  $1A/$19 (`05:BDB0` sprite palettes, `05:BD38` sprite banks and faces `$055C..$0567`); the
  `$57` bit-5 series path (early result `$59` = 9, controlled objects from `$05CC`) is covered
  by the generator but not by a recording.
- far $05 `01:B8A1` ported with the screen loader `07:E828` (`ClassicCrowdSetup`,
  `ClassicScreenLoad`; 1,500 ROM calls with the oracle PPU model). The loader writes the
  stream page into `$0415` (object 3 Y speed high byte) at `07:E9DF`.
- End-of-match scene ported (`ClassicVictoryMotion`, each 24,000 ROM calls): far $2D = `02:B53D`
  (objects 1/3 of the winning team, banks, palettes, faces) and far $2E = `02:B6CE` (movement
  handlers through `02:B6EF`, scripts `02:B904`, end handler `02:B86B`).
- Half-time menu ported (screen 2, `07:C2DA` = far $12 = `05:8055`, sub-screen 4/$84 handler
  `05:8FF9`; `ClassicHalfTimeMenu`): entry `80DF`/`901C`/`9102`, input `817E`, cursor `81DD`/`822A`/
  `828D`, figures `9194` (scripts `05:91F4`), selection `924D` with 05:92BF. The return to the match
  runs `07:C335` = `00:BF06` (player conditions `$05D5`, `ClassicHalfTimeCondition`), `05:BB84`
  (second-half field/control setup, `ClassicSecondHalfSetup`) and far $1F = `01:BC12` (base player
  parameters, `ClassicTeamStats`). ROM checks: 24,000 calls each; the menu 2,998 calls without
  selection (selecting fades out over NMI frames in `07:D062`; covered by the half-break window).
  The other menu screens (options → `$59` = 7/8/9/$0A/$0B/$0D/$0F) and the `$57` bit-6 variant
  (`92CD`, waits for the NMI to take the attribute buffer) still go to the host.
- Still recorded effects in these windows: screen drawing `ECCB/EE65`, half-time and results screens far $2F (`C26C`) and the presentation leaves.

## Open

- Port the leaves above, simulation first: the `802D`/`8C9D` handlers, `BE42` with far
  $0E/$0F, `EF5A`/`CF93`; then check that the screen-drawing leaves write only renderer state.
- Model `$05E4` (rain-particle count) in Core or confirm the NMI rain drawing is deterministic
  per step.
