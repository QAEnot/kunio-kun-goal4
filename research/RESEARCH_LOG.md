# Research log

## 2026-11-19 - E3 transition, menu tail, API and inherited-state blocker

Completed E3.3.d/g: ClassicStartTransition.Run (05:929B..92AD) and
ClassicStartMenuTail.Run (05:90A9..90C6). Each matched 12,000 complete ROM
calls on generated valid RAM, zero rejected. Full non-stack RAM and scratch
are compared. The transition preserves initial condition updates and wrapper
writes; the tail preserves cursor, figure animation, order and visibility.
Kickoff setup is deliberately left to the next screen0/sub0 step.

Completed the staged E3.2 API: immutable validated ClassicMatchOptions and
ClassicMatchEnvironment, with bounds checked against eight actual ROM cursor
graphs. NewMatch explicitly rejects initialization until E3.3.e/f is verified,
as allowed by the E3.2 card. This is not a working match factory.

E3.3.e expanded into native-path survey and profile-acceptance children.
Pinned, read-only Mesen probes observed every inherited byte's last writer,
616 RNG calls from the confirmed reset seed, and 607 menu steps. Full $0300
write history confirms three title clears via 02:AE49 (frames16/214/277),
another at 02:AC4B, and the main-loop INC; naive step-count initialization
would be wrong. Two new runner-verified probes matched the same full endpoint
and reconstructed 3,802 writes at 17 boundaries. There is no RAM intervention.

Blocker: native title/boot and pre-confirmation menu paths are not ported.
Their animation, pad, counter, music and RNG scheduling cannot be replaced
with snapshot constants or unexplained zeros. E3.3.e remains blocked; E3.3.f,
E3.4 factory comparison and E3.5 play acceptance remain open. E3 is not complete.

Validation before staged API addition: Release full solution 539 passed /
4 skipped (Core401/3, Oracle82/1, Content23, Presentation33; Net has no tests).
Current focused startup/API 17/17 passed; Python51 passed. Task graph and
whitespace checks passed; original ROM SHA-256 is unchanged. Private traces
are retained in main and .worktrees/E3-completion/research/traces/start-survey/.
See E3.3.e/NOTES.md for reproduction and precise remaining work.

## 2026-11-18 - E3.3.b/c: initial environment and match reset

- Added `ClassicStartEnvironment.Initialize` (05:B9C4..BA8D) and
  `ClassicStartReset.Initialize` (05:BB47..BB79), with runtime-only ROM tables.
  Field/background, ground, weather, wetness, scores, half/side counters,
  puddle selector and initial rain parameter follow original operation order.
- Confirmed BA60 reads the fixed ROM byte at $C005 without calling RNG.
  Ground 2 clears rain and skips wetness randomization. Reset regenerates
  environment only when the mode high nibble is zero or has bit 7 set;
  other modes preserve it. Every reset advances RNG to select $0603.
- Focused Release tests: 5/5 passed. New differential tests matched 24,000
  environment calls and 25,856 reset calls (including 1,280 repeated calls),
  zero rejected, comparing all non-stack RAM and scratch. Reset covers all
  256 mode bytes with bounded rain inputs 0..4; arbitrary rain nibbles are
  not claimed as legal menu options. Existing defaults contribute another
  24,512 comparisons. No full-match startup schedule is fabricated.
- Task cards and NOTES are complete; TASKS.md regenerated. E3 remains in
  progress: final transition (d), inherited-state profile (e), terminal menu
  tail (g), options API and state builder remain before menu-to-kickoff
  acceptance and server entry. Recommended next task: E3.3.d.
- Integration checks observed before the session interruption: Content 23 passed,
  Oracle 82 passed / 1 skipped, Python 51 passed, task graph and whitespace
  checks passed, ROM SHA-256 unchanged. The full Core regression process
  result was not recovered after interruption; only the focused 5/5 startup
  result is claimed here.

## 2026-11-18 - E2 complete: deterministic full matches and allocation-free steps

- Completed E2.3.1: the animation end-handler API takes object index and ROM
  explicitly; player, shot, score, victory and half-time callers cache static
  delegates. Reviewed/reused the unfinished older worktree implementation
  against current base `bbaac40`, leaving that worktree unchanged.
- Release baseline: 920.7301 bytes per Step (256,655,360 bytes / 278,752 calls).
  After the change: zero bytes in the same measured calls. Prefix allocation
  checking now asserts zero rather than merely reporting the unmet target.
- Completed E2.3.2: added opt-in `HeadlessFullMatchPerformanceTests`, requiring
  results, identical per-step RAM hashes across independent runs and a fresh
  midpoint SaveState/LoadState continuation, and identical complete final RAM.
  Missing routines and step limits fail acceptance rather than accepting prefixes.
- Accepted seeds 100..119 x three capture files: 60/60 complete cases. All
  three captures reconstruct one distinct initial RAM state; no all-mode or
  additional ROM-fidelity claim follows from these determinism checks.
- Measured only warmed Step calls, excluding construction, inputs, snapshots,
  hashing and test assertions: 471,018 steps, zero bytes, 75,400 steps/s in the
  isolated worktree; integrated checkout: 68,557 steps/s under concurrent load.
  Both exceed the 1,200 steps/s requirement for every case. Windows 10.0.19045,
  x64, .NET 8.0.34, 20 logical processors; timing is hardware/load dependent.
- Validation: 121 targeted ROM/animation/shot/menu/Mesen/prefix regressions
  passed; integrated strict full-match and prefix allocation acceptance: two
  passed. Full integrated solution regression: Core 397 passed / 3 opt-in tests
  skipped, Oracle 82 passed / 1 empty capture skipped, Content 23 passed.
  The full-match/performance opt-in checks were run separately as stated above.
  Python: 51 passed; task-graph validation passed. Expensive acceptance
  remains opt-in with `KUNIO_RUN_FULL=1`, Release; prefix cost uses `KUNIO_RUN_PERF=1`.
- Integrated only E2 hunks, preserving unrelated results-screen/NMI working
  changes. Updated task reports and generated `TASKS.md`: E2 is complete under
  its current task criteria. Original ROM hash unchanged. Further mode coverage,
  match initialization, results/presentation and netplay retain their own scopes.
- Parallel coordinator integration subsequently included E2 source/tasks in
  shared main commit `3e784b9`. Rebuilt and rechecked that head: full-match,
  strict prefix cost and regular match/results-screen acceptance all passed
  (three tests). Final full-matrix sample: 471,018 steps, 5.832 s, 80,764 steps/s,
  zero bytes. Timing differences reflect load variation, not further optimization.

## 2026-11-14 — End-of-match scene and the half-time menu

- far $2D `02:B53D` / far $2E `02:B6CE` (end-of-match scene, `ClassicVictoryMotion`): 24,000 ROM
  calls each.
- Half-time: `07:C335` → `00:BF06` player conditions (`$05D5` low nibble ±1 by role table
  `00:BF1F`: line-up row `00:BF98`, score, RNG; the row index can run past `$BFFF`), `05:BB84`
  second-half field (wetness growth by the rain/wind option and frame parity, field record,
  clock 2:00, CPU control bits, CPU formations), far $1F `01:BC12` base player parameters
  (roster `01:BD18`, condition modifiers in the `$57` bit-7 mode, team-1 HP +$10 while `$054A` ≥ 0):
  24,000 ROM calls each.
- Half-time menu far $12 handler 4 (`ClassicHalfTimeMenu`): 2,998 ROM calls without selection
  (oracle PPU model + NMI at `ECBF`), and the recorded half-break window (80 steps incl. selection,
  fade-out loop `D062` and the return to the match). Quirk: `05:81FF` loops forever when the
  cursor table gives a negative target (none in the table).
- Event replay 275/275; full suite: Core 288, Oracle 82 (+1 skipped), Content 23.
- Open: the other half-time sub-menus and the `$57` bit-6 variant; the results screen far $2F.

## 2026-11-14 — Kickoff line-up C326, crowd setup far $05, screen loader E828

- Ported `07:C326` → `00:BB13` (`ClassicKickoffSetup`, with far $1A `05:BDB0` palettes and far
  $19 `05:BD38` sprite banks/faces): 24,000 generated ROM calls, incl. the `$57` bit-5 series
  path (early result `$59` = 9). Wired into the field setup `CF93`.
- Ported far $05 = `01:B8A1` (`ClassicCrowdSetup`) and the RAM effects of the screen loader
  `07:E828` (`ClassicScreenLoad`): record table `07:EA1A`, stream decoder `E941/E9D2` (PRG
  path `E8BA`, CHR path `E8E6` reading compressed name tables back through `$2007` from CHR
  banks `$1F`/`$1F+2`), jump-table dispatch `EC8F` leaving the handler in `$0C/$0D`.
- **Confirmed quirk:** every PPU read of the stream stores the pointer high byte in `$0415`
  (`07:E9DF STA $0415`), i.e. object 3's Y speed high byte. After the score-screen background
  (`$10 + ($0630 & 3)`) `$0415` holds the last stream page (9 for screen `$12`, seen in three
  recordings: 1,109 reads). Core reproduces it, which needs CHR ROM: `ClassicPrgRom` now takes
  optional CHR (`ClassicRomImage` passes it).
- Oracle: `MiniPpu` (PPUCTRL, `$2006` latch, buffered `$2007` reads from CHR via the MMC3 CHR
  registers) and `SubroutineRunner.NmiOnWaitLoop` (NMI on a branch-to-self with NMI enabled,
  the `ECA9` wait). far $05 through `C344`: 1,500 ROM calls, all four screens, 2 NMIs per call.
- Event replay: 275/275 steps with C326 and far $05 ported. Full suite: Core 282, Oracle 82
  (+1 skipped), Content 23.
- Open: whether `$0415` is read before being reset on the score screen (object 3 belongs to
  team 1); far $2D/$2E, half-time far $12 and results far $2F still recorded.

## 2026-11-13 — Match events recorded headless; event sub-screens scheduled

- Scout (`b5_scout.lua`, seeded pads) played a full match from `a5-match.mss`:
  goals, set pieces, half end, match end; two runs gave identical event logs.
  With neutral pads the half never ends (human keeper holds the ball; stoppage time
  grows as fast as it runs down).
- Sub-screens 0/3..`$0C` scheduled in Core; fade `D073/D047/D04F` and `C91A` ported
  (ROM: 21,461 / 24,000 calls). Goal windows: 64/64 steps match. Correction: the fade
  flag `$05B2` gates kickoff, so `D073` is simulation schedule, not presentation.
- Details and remaining leaves: [MATCH_EVENTS.md](notes/MATCH_EVENTS.md).

## 2026-11-13 — Headless runner and replays

- `ClassicMatch`/`ClassicReplay` (format `KNRP` v1) and `Kunio.Game.Server replay`.
  32 capture-based replays (230 steps) verify against their checkpoints; a state saved
  half-way and loaded into a new match reaches the same final hash.
- An A+B change on pad 1 in the first step changes a checkpoint in 8 of 32 replays: in
  the others the press has no lasting effect within the replay (hold/press bytes are
  overwritten by the next poll). Not a determinism issue; noted for desync tests.
- Limit: matches start from a snapshot; menus, team select and kickoff setup are unported.

## 2026-11-13 — Pad poll, sprite visibility, markers; headless step

- `ClassicPadPoll`: `07:EDCD` (four pads, hold `$04..$07`, press `$08..$0B`, raw 3/4 in
  `$0C/$0D`) and `07:CEA0` (pad 3 Select debug freeze); input enters through
  `IClassicStepHost.ReadPads`. Verified by all 230 recorded polls.
- Correction: far $14 = `04:B204` sets visibility flags `$D9+X` that simulation reads
  (contact `06:B3AA`, surface `06:977B/A02A`, AI `03:B043`, markers, footprints).
  Ported (`ClassicSpriteVisibility`, 24,000 ROM calls) with `06:BECC`/`07:CBD6` markers
  (`ClassicMarkers`, 21,728 ROM calls; `JMP ($2C)` leaves the handler in `$2C/$2D`).
- `ClassicHeadlessHost`: 230 recorded steps run with pad bytes only, no recorded
  effects, no NMI; all non-presentation, non-interrupt RAM matches at 23,376 boundaries.
  Hybrid replay: 22,068 of 23,146 leaves in Core.
- Replaced by the headless run: the scratch-withholding and one-leaf-dropped surveys.
- Open: NMI/sound, unrecorded sub-screens and handlers.

## 2026-11-13 — Clock, weather choice, camera and field events in Core

- Dependency survey over the remaining host leaves (one dropped at a time): only
  `D6E7` (match clock, RNG consumer) and `D01F` mattered within the captures.
- `ClassicMatchClock`: `D6E7` (clock digits $05BE..$05C1, RNG once per second,
  weather re-choice on (A & $A0) = $A0), stoppage time `D7A4`/`D74A` (cap 1:59),
  half end `D77E`; `D01F`; far $13 = `03:BAF9` (rain, wind strength/side, tornado
  and lightning starts, drift `$0140/$0141`). `ClassicCamera`: far $1B = `03:BCF1`
  and `CAEE`. `ClassicFieldEvents`: `C89C` and far $29 = `01:BE88` (set-piece
  taker and position) with far $2A = `06:9FDA`.
- Confirmed by ROM execution: 24,000 generated calls each for D6E7, D01F, BAF9,
  BCF1, C89C, BE88 (all weather outcomes, half end, stoppage, sub-screens 3/6,
  status bar), including stack-page bytes $013F..$0141.
- Hybrid replay: **21,148 of 23,146 leaves in Core**; the host now supplies only
  presentation, the debug freeze and the pad read. Goal/half-end/set-piece paths
  are verified on generated states only.

## 2026-11-13 — Air/skill handlers, player contact and landing on a teammate

- `ClassicAirMovement`: handlers `837D` ($11, → `810F` tail), `84F5` ($22), `8721`
  ($30), `87C2` ($52), `8A05` ($3B) with `A03F` (skill bits $04F1, wind-level case
  for bit 2, seven checks `A083..A109` via `EC8F`, PLA PLA abort), `8C8B` (state
  bit 0 → $43, abort), `A133` (angle velocity boost), shared ends `8750/8768`.
- `ClassicPlayerContact`: `9D65` (B151 opponent contact; HP duel with `9E9D..9EA0`
  and keeper bonus `B03C`; loser → $2D/$3C; field event $055B/$5C|=$60 near the
  defender's goal; `9E8B`, `A2D7`), `9EBF` (B19A teammate contact while falling:
  copy velocity, link via $14/$04CA). `ClassicBallCollision.FindOpponentContact`
  / `FindTeammateContact` port `B151`/`B19A` (secondary hitbox: entry * 2 + 1;
  success leaves Y = $44).
- Corrected hypothesis during the work: the bank-00 sound driver saves and
  restores X/Y (`00:8009..800C`), so callers keep their Y across `C2E4`.
- Unreachable in the ROM: `9EBF`'s ball-owner branch `9F48` needs state bit 6,
  which the routine's entry test excludes.
- Confirmed: 12,000 generated calls per handler (21 of 12,000 rejected for
  84F5/8A05: stack-page pointers); crowded states 24,000 each for `9D65` (20,529
  HP changes, 12 field events) and `9EBF` (15,089 landings).
- Hybrid replay: **20,370 of 23,146 leaves in Core; all recorded `802D` calls run
  in Core**; scratch check for far $01/$11/$14 still passes.

## 2026-11-13 — Movement handlers $21 (844D) and $0F (867F)

- Hybrid-replay breakdown of unported `802D` by movement: $21 ×785, $0F ×84,
  $3B ×13, $30 ×11, $22 ×6, $11 ×5, $52 ×5.
- `ClassicGroundMovement` now has the shared tail `8409` as its own step and
  handlers `844D` ($21: current angle from the new angle via `8498`; switches to
  $0F and returns when it points against the facing) and `867F` ($0F: brake with
  `9A7A` A=2; `9B49` calls `8B6C` and pops the return address when X/Y velocity
  is zero, skipping the tail). `8B6C` reuses `ClassicPlayerAnimation.EndMovement`.
  `A5A7` now accepts movement streams 01/0F/20/21.
- Confirmed: 12,000 generated ROM calls each for 844D and 867F; hybrid replay
  **20,330 of 23,146 leaves executed by Core**, all boundaries equal.
- Remaining `802D` in captures (40 calls): `837D`, `84F5`, `8721`, `87C2`, `8A05`
  (jump/air actions) need unported helpers `A03F`, `8C8B`, `8C3C`, `A133`,
  `9D65`, `9EBF` and tail `810F`.

## 2026-11-13 — Presentation leaves far $01/$11/$14: no scratch dependency in captures

- far $01 (`04:8031`, OAM build from the `$A1` list) and far $11 (`03:BF23`,
  sprite-list rotation/flicker) are presentation; static readers of `$A1` and
  `$05E3` are only sprite code.
- New check withholds their 6,953 recorded scratch writes (`$1C..$3B`) over 230
  steps without resync: all non-scratch RAM still matches. They need not be
  ported into the simulation; dependencies inside still-unported leaves remain
  untested.

## 2026-11-13 — B4: weather (wind far $15, lightning/tornado far $1E) in Core

- `ClassicWind` ports far $15 = `04:B316`: wind level $05FC from thresholds
  `04:B48E`, wind velocity $05FF..$0602 from strength $05FD and side $05FE
  (vector `04:B492`, summed per strength bit while halving), and with $0466 = 3
  exactly, a pull toward object 13 on objects 0..12 closer than $80 (`07:FA6D`,
  table `04:B44E`). Applying the wind velocity happens elsewhere.
- `ClassicStorm` ports far $1E = `01:B9C0` (dispatch `01:B9E8`/`B9F6` by $0466):
  lightning start `BA05` and flash `BA8B` (20 steps, palettes `BB2D/BB35`, far
  $1A = `05:BDB0` team palettes, `D0D5` every step), tornado start `BA2E` (two
  RNG calls choose speed signs) and movement `BB3E` (far $06 integrator on object
  13, Y bounce at $0030/$0165, ends after 255 steps or X high byte ≥ 4),
  visibility `BBCB` with screen offsets in $013D/$013E (stack page, as in ROM).
  `ClassicSpritePalette.BuildBuffer` takes the mapped bank (01 inside far $1E).
- Correction (from the earlier B4 entry): far $16 is the ball sprite bank; the
  wind is far $15, called only in sub-screen 2.
- Confirmed by ROM execution: far $15 24,000 calls (11,992 with tornado pull),
  far $1E 24,000 calls over effects $00..$06/$80..$86 incl. stack bytes
  $013D..$013F, none rejected.
- Hybrid replay: **19,461 of 23,146 leaves executed by Core**; captures contain no
  active lightning/tornado, so those paths are verified on generated states only.

## 2026-11-13 — B4: ball at the goal, the goal and weather contact in Core

- `ClassicBallBounds` ports `06:B8C5` with `BAB6` (goal-box classification, tables
  `BB89..BB98`), `BB99` (clamp), `BC64/BC7E/BC9C/BCB2` (reflection), `BBCA`
  (shot deflection, `BC3C/BC4C/BC5C`), `BCF6/BCC8/BCD9/BD2B` (goal flag $05F5 from
  the camera object and position), `BD55` (field state), `BA31` (goal: BCD score
  $052E+team capped at $99, $052A+team, +$14 HP for the conceding keeper slot via
  `9EB5`, sound $2E). `ClassicBallCollision.TouchWeather` ports `06:B2A4`.
- Confirmed by ROM execution (literal quirks kept): after `B93B` execution falls
  into `B94A`; Y after `A187` is 0..6, so `B93B` halves X velocity once; `BAB6`
  never writes $2F; `BA31` writes $013F in the stack page; the scoring team is
  chosen by the ball's X high byte (or $05CC in $57 bit-5 mode); `B2A4` uses
  table index ($0466 & $7F) * 2 + 1 for the weather hitbox and accepts X = 16/32
  left by `D0D5`.
- Generated evidence: B8C5 24,000 and BA31 24,000 complete calls (672 + 16,802
  goals, 512 bounces/deflections, 22 goal-flag writes), B2A4 23,847 calls
  (1,876 contacts) with carry and X; 153 B2A4 states rejected (unmodelled reads).
- Hybrid replay: **19,073 of 23,146 leaves executed by Core**; 23,376 full-RAM
  boundaries equal. The object step `BD6A` now runs in Core except unported
  handlers (`802D`). No goal occurs in the captures: the goal path is verified on
  generated states only.

## 2026-11-13 — B4: object-step leaves and far $16 in Core

- Ported literally: `ClassicLinkedPlayers` (`06:ABB3`, `06:ABDE`: players with
  movement $14 linked to `$04CA+X`; meaning of $14 not established),
  `ClassicBallMotion.UpdateElectricTimer` (`06:9609`), `ClassicSpriteOrder`
  (`07:EB8C` + `EBED`), `ClassicSpritePalette` (`07:D5EF`, `D0D5`, `D15F`),
  `ClassicSpriteBanks` (far $16 = `03:BED4`). Wired into `ClassicMatchStep`.
- Confirmed by ROM execution: 12,000 generated calls each for 9609, ABB3, ABDE,
  EB8C, D5EF, D0D5 and BED4 (84,000), all non-stack RAM equal, none rejected;
  `D5EF`/`D0D5` also return the ROM's X register (16/32 after a rebuild), which
  the object step passes on to `B2A4`.
- Correction: far $16 is not wind. Table `07:C370` entry $16 → `03:800F` →
  `03:BED4` (ball sprite bank `$05BB`); wind/tornado displacement is far $15.
  STEP_SCHEDULE.md fixed.
- Hybrid replay: 230 steps, 23,146 leaves, **15,853 executed by Core** (was
  11,711), 23,376 full-RAM boundaries equal.
- Remaining host leaves in the captures: `802D` (other handlers), `B2A4`,
  `B8C5`, `BECC`, `C89C`, `CAEE`, `CEA0`, `D01F`, `D073`, `D6E7`, `DE0B`,
  `DE47`, `EDCD`, `F3A5`, far $01/$11/$14/$15/$1B/$1E.

## 2026-11-12 — AI: far $00 (team step) and far $02 (player cue) in Core

- Ported bank 03 by hand, bottom-up: `ClassicAiMath` (`07:F469/F564/F59B/FA6D/F9DE`),
  `ClassicAiTeam` (team step `8015`, team orders `81A9`, attack/defence/loose-ball
  orders, requests, pass targets, status text, ~60 helpers), `ClassicAiOrders`
  (`8339` and all 44 order handlers, split into `.Carrier` and `.Shots`),
  `ClassicAi.PlayerCue` (`B999`).
- `ClassicMatchStep` now runs far $00 in Core on a RAM copy; a rejected state goes
  to the host as a whole.
- Hang/hardware cases are rejected, not guessed (`8D01`, `8D47`, `8B48`, route
  pointers into I/O/PRG-RAM, order $22 outside players 6..9). Details: [AI.md](notes/AI.md).
- Validation: 12,000 ROM calls per routine; team step 11,871/12,000 complete matches
  (129 invalid generated states rejected). Hybrid replay: 230 steps, 23,146 leaves,
  11,711 run by Core (all far $00 calls), 23,376 full-RAM boundaries match.
  Core tests **223 passed**.
- Open: handlers other than orders $00/$02/$06/$08/$09/$0A..$0D/$0F/$22 are checked
  only on generated states; set-piece and goal sub-screens need captures.

## 2026-11-12 — B4: Core owns the logic-step schedule

- Main loop `07:C478` = one logic step: `$51=0`, wind far $16, `CEA0`,
  `$5A=$59`, `INC $0300` (step counter, not frames), far $01, one RNG call,
  pad read `EDCD`, screen/sub-screen indirect jumps, wait for `$51 >= $05E6`.
  Captures: 1 pad poll per step, 3–4 NMIs per step; buttons are routed to
  actions (far $17 = `04:B4B2`) at the end of a step and applied next step.
- Added `ClassicMatchStep` (main loop, `C506`, sub-screens 1 `C57D` and 2
  `C615`, object step `06:BD6A`) and `IClassicStepHost` for unported leaves.
  Added research tools `step_schedule.py`, `nmi_writes.py` (+2 Python tests).
- NMI writes are sound/PPU/OAM/timing except `D891`, which turns weather
  `$0466` from $82 to $02 and fills particle data in the stack page. RNG sites:
  `C48C` once per step, bank-03 AI, `07:D71A`, `06:AED8`, `06:BEC1`; 714 calls
  in 44 traces, none inside interrupts.
- `MesenMatchStepTests` hybrid replay: 230 complete steps from 32 captures,
  23,146 leaves in Core order with matching object index (8,721 run by Core),
  23,376 full-RAM boundaries equal to Mesen, Core state carried across steps;
  only sound/PPU/OAM/timing/stack interrupt bytes adopted.
- Validation: Release build zero warnings; Core **133 passed** (without ROM
  40 / 93 skipped), Content 23, oracle 82 / 1 skipped, Python **51 passed**.
- B4 partial: other sub-screens (goal, half-time, set pieces) lack captures;
  unported leaves (AI far $00/$02, wind, `B2A4`, `EB8C`, HUD/camera, other
  handlers) still use recorded effects. Details: [STEP_SCHEDULE.md](notes/STEP_SCHEDULE.md).

## 2026-11-12 — B3 complete: possession, contact, rolling and the ordinary shot

- Added `ClassicBallCarry` (ball 03 `8D6A`, `04:AF94` via far call $0C,
  release `9FE0`), `ClassicBallCollision` (`B1D3`, `B217`, `B4E9/B508`,
  hitboxes `B301..B4E8`), `ClassicBallContact` (`AD41` and helpers: owner
  acquisition/transfer), `ClassicBallRoll` (01/06/07 handlers, friction
  `94D9`), `ClassicShot` (ball 05 `8EE9`; bank-04 super/aim/physics/next/script
  `BA1B/BB1E/BBEC/BCE3/BDE3`; `96DA`, `A187`) and a complete shared `07:CEBD`
  animation interpreter; player animation now uses it.
- Confirmed by ROM execution (retained literally): mixed carry/sign branches
  in hitbox overlap; `EC8F` target left in `$0C/$0D` then overwritten by the
  RNG; `AFD2` compares `$067C+Y` as HP for a keeper slot; `AD41`'s returned Y
  feeds `B217`'s owner comparison; `ASL; ADC` without `CLC` in `AF94`; far
  calls leave `$F6` = target low byte; ordinary shot = super number 0.
- Corrected the earlier sound port (verified previously only for $20..$22):
  priority-loop index test after two `INY`, pointer re-read per access,
  channel stores wrap through the RAM mirror. Support is now the 80 table IDs
  $01..$50; higher IDs read unrelated bytes (some point into the stack page).
- Generated evidence: 232,000 complete ROM calls (18 entries × 12,000 plus
  16,000 sound calls); all eight `AD41` categories exercised. Core rejects
  states where the ROM reads hardware or indexes tables into stack bytes;
  at most 19 per 12,000 per entry.
- Recorded isolated returns: 52,286 verified, 1,013 interrupted excluded, none
  truncated. Persistent B3 captures now keep P1, owner, ball and shot globals in
  Core from the first step: A = 5 carried steps, pass, 2 rolling steps (65
  calls); B = 7 carried steps, shot request, 2 shot steps (71 calls). Bank-03
  temporary ball X/owner replacement is accepted only when restored exactly.
- Validation: Release build zero warnings/errors; Core **132 passed**
  (without ROM 40 passed / 92 skipped), Content **23**, oracle **82 passed /
  1 skipped**, Python **49 passed**. ROM SHA-256 unchanged.
- B3 is complete within the stated evidence. Open: weather contact `B2A4`,
  goals/keepers/tackles in real captures, other objects' handlers and the
  full step schedule (B4). Details: [BALL_CONTACT_AND_SHOT.md](notes/BALL_CONTACT_AND_SHOT.md).

## 2026-11-12 — B3 complete ball-04 pass setup and first launch

- Added complete `ClassicBallPass` movement-04 handler 06:8E8F and dispatcher
  pointer selection 8C9D; `ClassicPassSetup` A2FA target/launch chain;
  `ClassicTargetGeometry` fixed F67D/F691 direction/vector and F96A target search;
  `ClassicUnsignedMath` F4C1/F5E4 scratch-aware division/multiplication;
  `ClassicBallMotion` launch profiles, scaling, power decay, timer prediction,
  rolling animation and the needed ball surface/wet landing helpers.
- Confirmed literal quirks by ROM execution: F741 reads RAM $69 on one equal-
  component diagonal; A47D wraps its low-byte distance sum before clamping;
  F4C1's final leading-bit shift exits with 1/1 -> zero; 9475 raises eligible
  small remaining positive power to ten. Preserve these rather than substituting
  conventional trigonometry, arithmetic or a continuous projectile formula.
- New generated differential checks: 156,000 arithmetic/geometry/launch helper
  calls, 12,000 complete A2FA calls and 48,000 full 8E8F/surface/landing calls
  (216,000 total), plus 3,328 ball dispatcher selections. Non-stack RAM and
  surface bytes match; no unknown reads. Complete-handler/setup domains use
  bounded positions/heights, valid owners, no wind and synthetic terrain.
  Three no-ROM tests cover signed fractional scaling, profile overflow and
  division corner/scratch behavior. Invalid nonterminating search/lookup/timer
  states are rejected by explicit guards, not treated as verified match states.
- Expanded recorded comparison: 51,460 accepted helper/handler returns;
  834 interrupt-overlapped calls excluded, no truncations. Added per-entry
  interruption counts to the private report. A2FA/8E8F/F96A each have one
  interrupted call and no accepted isolated return; generated full-RAM proof
  and the retained-state check below are separate evidence sets.
- Extended B3 A retained-state test through full 8E8F: Core owns player/request
  state, then ball launch fields from request acceptance through the handler.
  The call enters at frame 3420 and returns at 3421 across NMI. Core velocity,
  fractional coordinates/displacement and next movement $07 match Mesen.
  A now verifies 36 calls; B remains 47 calls, ending before movement 05.
  Previous attached-ball state, other objects, audio context and call schedule
  remain recorded inputs; this is one launch, not a multi-step trajectory.
- Validation: Release build zero warnings/errors; Core **109 passed**,
  Content **23 passed**, oracle **82 passed / 1 skipped**, Python **49 passed**.
  Core without private ROM: **36 passed / 73 skipped**. Original ROM unchanged;
  no tables/assets were embedded or redistributed.
- B3 remains partial. Next: movement 07 friction/collisions (B1D3 and helpers)
  for flat-pass continuation, movement 05's ordinary-shot/super path, then
  persistent ball trajectories and actual ownership transfer. Full scheduler,
  screen logic and NMI/RNG timing remain B4. Details:
  [BALL_PASS.md](notes/BALL_PASS.md).

## 2026-11-12 — B3 player 09/0A handlers, animation and possession flags

- Added `ClassicPlayerBallAction`: complete 06:8296/82B0 player handlers,
  A00C team/mode facing and 8C47 command-target facing. The original shared
  friction/terrain/height/integration/landing/boundary/animation order is retained.
- Extended `ClassicPlayerAnimation` with a separate 09/0A entry and required
  F0/F1 effects. F0 gates ball request $0485 on player state bit $40; script
  commands advance without resetting the animation timer. Other movements and
  commands remain outside the public supported subset.
- Added `ClassicSoundEffects`: RAM effects of fixed C2E4 and bank-00 sound
  initialization for IDs $20..$22, including demo/priority gates, scratch,
  channel state and mapper shadow. This is not APU rendering, periodic sound
  driver or general music/sound control. No original assets/table bytes embedded.
- Added full `ClassicActionTransition.ApplyBallRequestWithWeather` (AB0B,
  including 9856 power/super reset and electric timer) and `UpdateBallState`
  (AB52). Confirmed that AAC8 alone clears possession bits and the later AB52
  pass restores owner/team flags; this dependency is needed by next-step F0.
  AB52 propagates an existing owner; owner acquisition remains unported.
- New generated evidence: 60,000 ROM calls for five setup/sound/ball-state
  entries and 48,000 bounded complete handler/animation calls (108,000 total),
  no unknown reads and all non-stack RAM/surface bytes equal. Two synthetic
  no-ROM tests cover command gating, timer equality and end behavior.
- Reused accepted B3 A/B captures for persistent state: A has 35 matched
  calls / five action-handler steps through request $04 at frame 3420; B has
  47 / seven through request $05 at frame 3426. P1 state and $0485 are never
  replaced from the trace. External objects, ball physics/state, sound-driver
  RAM and call schedule remain recorded context. Tests end after full AB0B
  accepts the Core-produced request, before the ball handler runs.
- Expanded isolated Mesen/Core/standalone-ROM comparison: 49,700 verified
  returns, 740 interrupt-overlapped calls excluded, none truncated. Includes
  eight complete 09 handlers, 115 0A handlers, 280 AB52, 285 AB0B and two
  sound calls. Reports: `b3-player-action-references.json` and
  `b3-persistent-player-a.json` / `-b.json` in ignored `research/traces/`.
- Validation: Release build zero warnings/errors; Core **87 passed**,
  Content **23 passed**, oracle **82 passed / 1 skipped**, Python **49 passed**.
  Core without private ROM: **33 passed / 54 skipped**. ROM SHA-256 unchanged.
- B3 remains partial: next ball dispatcher 8C9D, 04/05 handlers and their
  targeting/velocity dependencies, then persistent ball trajectory and actual
  possession transfer/ordinary-shot checks. Scheduling/NMI/RNG remain B4.
  Details: [PLAYER_BALL_ACTIONS.md](notes/PLAYER_BALL_ACTIONS.md).

## 2026-11-12 — Initial B3: kickoff input and ball-request priority

- Added `ClassicKickoffInput` (complete 04:B850..B8A7) and
  `ClassicInputDispatcher` (complete 04:B4B2..B4C8, kickoff or four-pad loop).
  Added `ClassicActionTransition.ApplyBallRequest` (06:AB2A..AB51); this is
  distinct from AA14 and excludes AB0B's weather/surface prefix.
- Confirmed by original-ROM execution: the kickoff human A/B path writes
  actions by pad index, direction by owner index; Start/Select are read from
  P1; simultaneous Up/Down reads the adjacent byte beyond the three declared
  table entries. Preserve these asymmetries, not inferred fixes.
- Differential checks: 100,000 kickoff-router calls, 24,000 dispatcher calls
  in normal/kickoff modes, all 65,536 request/state byte pairs for AB2A.
  All RAM outside stack writes, plus surface data in the stack page, matches;
  no unknown reads. Two synthetic tests run without private inputs.
- Added opt-in `waitForKickoff` preparation and `-AllowKickoff` capture gate.
  Four 32-frame real-Mesen recordings start at frame 3400, mode $81,
  cooperative P1=object 0 (owner), P2=keeper 10: idle, A, B and Up. The normal
  A5 gate/default matrix remains unchanged. Full CPU replay: 1,162,026 rows,
  zero mismatches, no RAM/PRG/controller adoption, only PPU adoption.
- Recorded B3 references: 38 B4B2, 34 B850 and 39 AB2A returns match Core and
  standalone ROM (111 total); four interrupt-overlapped calls excluded, none
  truncated. Private report: `research/traces/b3-kickoff-references.json`.
  Re-running B1/B2 comparisons on A5+B2+B3 verifies 48,882 calls, excludes
  733 interrupted calls and no truncations. The B2 persistent test still passes.
- Trace-backed next chain: A -> player action $0A -> animation ball request
  $04; B -> $09 -> ball request $05. Owner writes at A5F6/A610 are mapped to
  bank 03 temporary replacement/restoration, not proof of a transfer. Animation
  effects, ball handlers, actual ownership and ordinary shots remain unported.
- Validation: Release build zero warnings/errors; Core **74 passed**,
  Content **23 passed**, oracle **82 passed / 1 skipped**, Python **49 passed**.
  Core without ROM: **31 passed / 43 skipped**. Private ROM remains unchanged.
- B3 remains partial. Next: required animation effects, player/ball action
  consumers and persistent pass/ordinary-shot/ownership checks. Full match
  schedule and NMI/RNG remain B4. Evidence, boundaries and reproduction:
  [KICKOFF_INPUT.md](notes/KICKOFF_INPUT.md).

## 2026-11-12 — B2 complete normal idle/move handlers and persistent P1 replay

- Added `ClassicFieldMotion`, `ClassicTerrain`, `ClassicPlayerAnimation` and
  `ClassicGroundMovement`: full normal `06:80FA/83F3` handler call order,
  boundaries, surface lookup/footprints, height preparation/attachment,
  landing and the idle/move animation subset. Tables are read from the user's
  ROM; no extracted bytes or Unity dependencies added.
- Prepared a later neutral cooperative state at frame 3522, movement `$81`,
  with zero planar velocity. `a5_prepare.lua` now has opt-in `waitForIdle`;
  the capture runner supports longer windows, `CapturePrefix` and two
  direction/release gestures without changing the default A5 matrix.
- Captured right/release and up-right/release for 72 frames each in pinned
  real Mesen. Full CPU replay: 646,856 + 647,776 instruction rows, zero
  mismatches, no RAM/PRG/controller adoption, only PPU reads adopted.
- Persistent P1 regression retains coordinates (including fractions),
  velocity/gravity, action/state, animation, surface and pad gestures across
  routing, transition, selected handler and state-update calls. Right:
  75 calls / 19 movement steps; up-right: 71 / 18. Both reproduce idle,
  movement, release and at least three stationary idle steps. External match
  RAM and scheduling remain recorded inputs, not a whole autonomous match.
- Diagonal capture boundary: at frame 3591, external `06:9E7C` writes `$3C`
  to P1 movement after it has stopped. Persistent B2 verification ends before
  that write, never adopts it; full instruction replay includes the tail.
  Its gameplay interpretation and continuation remain open.
- Combined B1/B2 differential tests: 288,000 generated ROM calls (17 helpers,
  four synthetic-terrain entries, three bounded full-handler/animation
  entries) plus 3,328 dispatcher selections. Recorded comparison verifies
  41,694 helper/handler calls, including 1,525 idle and 124 move handlers;
  600 interrupt-overlapped calls excluded, none truncated. Explicitly compare
  surface data `$0130..$013C` despite the general CPU stack-page exclusion.
- Validation: Release build zero warnings/errors; Core **67 passed**;
  Content **23 passed**; oracle **78 passed / 1 skipped** (existing empty
  trace); Python **49 passed**. Core without ROM: **29 passed / 38 skipped**.
  Original ROM SHA-256 unchanged (`39dac1bf…34275661`).
- B2 complete within documented normal `$01/$20` scope. General animation
  commands, movement `$21`, external interactions and all-object scheduling
  remain open. Next: B3 kickoff `sub_B850`, ownership and the ordinary shot;
  NMI/RNG/whole-match tick remains B4. Details and reproduction:
  [GROUND_MOVEMENT.md](notes/GROUND_MOVEMENT.md).

## 2026-11-12 — B1 action transition; initial B2 planar helpers

- Added Game.Core `ClassicActionTransition` (AA19/AA14 pending requests,
  AAC8/AAC3 state reconstruction, 9927 initialization and 802D pointer selection)
  and `ClassicPlanarMotion` (994C/99EB velocity, 9A7A friction,
  9CE4/9CF8/9D19 facing/angle). Tables remain in the user's ROM; no Unity,
  floating point, RNG or original table bytes added to production code.
- Confirmed ordinary player order at 06:BD6A/BE32: apply pending action,
  fixed-bank C276 -> 03:B999, movement dispatch, B2A4, EB8C; only after all
  12 handlers does a separate loop reconstruct state through AAC8. Different
  mode/screen scheduling and NMI/RNG interactions remain open.
- Direct-ROM differential verification: 12,000 biased inputs per each of
  11 subroutines (132,000), no unknown reads, all non-stack RAM equal;
  3,328 dispatcher selections (13 object indices x 256 movement bytes).
  Four synthetic tests cover initialization/priority, vector rounding and
  friction zero crossing without private inputs.
- `MesenActionMotionReferenceTests` compares Core and an isolated original-ROM
  call with recorded A5 returns: 11,402 matched calls; 114 interrupted calls
  excluded explicitly, none truncated. AA14/AAC3/99EB were not observed in A5
  and retain generated-ROM evidence only. Private output:
  `research/traces/b-action-motion-references.json`.
- Confirmed 994C's non-$21 path uses nonzero LDA/BEQ pairs, not comparisons;
  it always selects speed row 7. Preserved the actual behavior. Vector
  multiplication requires arithmetic shifting per bit; final division alone
  loses rounding/scratch behavior. Friction clamps on a wrapped sign change.
- A5 interpretation correction: field object 0 initially has movement $8A.
  Early direction requests are sampled but rejected by movement priority;
  held Right reaches movement $20 at frame 3503. Both short Right taps precede
  that transition. This is not evidence of two successful movement starts.
- Updated execution/porting plans, Core/A5 notes and research index; added
  ACTION_DISPATCH.md. B1 is complete within the documented local-transition
  scope; B2 is partial. Full handlers 80FA/83F3, their dependencies and an
  autonomous idle/move/stop coordinate replay remain to be implemented.
- Validation: Release build 0 warnings/errors; Core 53 passed, Content 23,
  oracle 76 passed / 1 skipped, Python 49. No-ROM Core: 29 passed / 24 skipped.
  ROM is unchanged. Next: complete the idle/move handler dependencies and
  capture move/release after the initial $8A movement has finished.

## 2026-11-11 — Stage A5 completed; documentation synchronized (A6)

- Ran the actual pinned Mesen 2.1.1 build in headless `--testRunner` mode.
  Added `a5_prepare.lua`, `a5_scenarios.lua` and `Invoke-A5Capture.ps1`.
  Preparation uses the private FM2 menu prefix plus Right at frames 660..665
  to choose cooperative 2P; no ROM/RAM writes. The final preparer was rerun
  successfully: frame 3482, screen 0, two humans, P1=field 0, P2=keeper 10.
- Confirmed the pinned build's `LuaApi::SetInput` argument-stack defect:
  the documented two-argument call for P2 targets P1. Version-checked workaround
  `(input, 0, port)` is verified against ROM-sampled hold/press and actual
  controller reads. Earlier demo/short experiments were excluded and retained
  privately under `artifacts/a5/rejected/`. GUI operation was not tested;
  actual emulator execution replaces the manual GUI requirement for A5.
- Accepted all 26 scenarios from one savestate: idle, eight directions,
  A, B, A+B and Right twice for field and keeper. Each spans frames 3482..3513;
  all initial RAM images match. Private `a5-report.json` preserves CSV hashes,
  sample evidence and observed action/call counters. No captures/assets are
  committed or redistributed.
- CPU replay: 7,416,812 exec rows / 7,416,786 comparable transitions;
  7,411,984 verified, 338 unknown-but-matched, 4,464 adopted. All unknown
  reads are PPU; no RAM, PRG, PRG-RAM or controller guesses, no learned windows,
  no mismatches. `.ports.csv` supplies 5,856 observed controller values as
  external inputs, not CPU-result adoption or a controller/DPCM hardware model.
- Added `MesenPadReferenceTests`: 732 recorded router calls match all
  non-stack RAM bytes in Core, zero interrupted calls. Motion regression now
  verifies 2,463 / 2,493 entries across the deduplicated corpus (including the
  historical 35); 30 interrupted/mapping/audited-range exclusions are reported.
- Confirmed `$05E6=3` at all sampled input steps of this opening cooperative
  state. Removed the unsupported 60-logical-Hz assumption from the plan.
  Active timer/wind were not observed in A5; generated differential tests remain
  their evidence. Whole-match cadence, NMI/RNG scheduling and action meanings
  remain open.
- Added `a5_report.py` with four synthetic regression tests, controller-read
  replay tests, unknown-source accounting (including coincidentally matching
  reads), and conservative invalidation of seeded banks on an unknown $8001
  register selection. Recorder closes sidecars at limits/invalidation.
- Validation: Release build 0 warnings/errors; Core 36 passed, Content 23,
  oracle 76 passed / 1 skipped (existing empty capture), Python 49 passed.
  No-ROM run: Core 25 passed / 11 skipped, Content 21 / 2; oracle synthetic
  suite passed and private-ROM cases skipped. ROM hash is unchanged.
- Updated execution/porting plans, development/capture instructions, Core,
  control/RAM/motion/trace notes and research index. A1–A6 are complete.
  Next: stage B, find action dispatch consuming $0479 and port idle/move/stop
  under recorded-input regression before implementing the complete match step.

## 2026-11-11 — Stage A5 (tooling): start snapshot and input log

- `research/mesen/capture.lua`: new `scenario` label; at the first traced
  instruction writes `<capture>.csv.start.txt` (registers, PRG offset of each
  CPU window, 2 KiB internal RAM, raw mapper state keys); logs all controller
  ports at every `inputPolled` event to `<capture>.csv.input.csv`.
  Formats in `notes/TRACE_FORMAT.md`; capture procedure and scenario list in
  `notes/MESEN_SETUP_WINDOWS.md`.
- Oracle: `CaptureStart` parses and checks the snapshot against the first exec
  row; `Mmc3.TrySeedFromWindows` derives R6/R7 and bank mode; `TraceReplay`
  accepts the snapshot and reports adopted steps per `UnknownSource`
  (RAM / PPU / controller / APU / PRG-RAM / PRG mapping).
  `LocalAssets.TraceFiles()` skips input logs.
- Not yet verified: the script has not run in the Mesen GUI; `emu.getInput`
  key names and `inputPolled` timing are taken from the API documentation of
  build 137ae7ce, not observed. No new findings about the game.
- Tests: oracle 47 passed / 1 skipped (+9 synthetic: snapshot parsing,
  seeding, seeded replay); Core 35; Content 23; Python 45; Release build clean.

## 2026-11-11 — Stage A4: pad input to action number

- Added Game.Core `ClassicPadGestures` (07:FAEE) and `ClassicPadRouter`
  (04:B4C9). Correction to the stage plan: B4C9 does not jump to a handler;
  it ends with RTS after storing an action number in $0479+object, using
  context/class-selected 12-byte rule tables from bank 04.
- Confirmed by ROM execution: 100,000 gesture calls and 100,000 router calls
  on biased random RAM, all non-stack RAM equal, no unknown reads.
- Confirmed: the endless loop at 04:B5EB is unreachable with the ROM tables
  (negative rule byte 0 only in class-1 tables, which require state bit 7).
- Open: kickoff branch sub_B850, action handlers, meaning of action numbers,
  in-game frequency of each path (needs controlled recordings, A5).
- Tests: Core 35 passed (25 + 10 skipped without ROM); Content 23; oracle
  38 / 1 skipped; Release build clean.

## 2026-11-11 — Stage A3: all writes to control fields

- Added `research/tools/control_writes.py` (+ 6 synthetic tests): attributes
  trace writes in $0568..$056B, $0650..$065B, $068C..$068D to writer
  instructions, joins them with the direct inventory, lists indirect and
  indexed-other-base candidates, and reports observed index ranges.
  `listing_instructions` extracted from control_audit for reuse.
- Confirmed (traces): only two writers ran — 03:B1E7 (bit $40 of $065B) and
  the post-RESET page fill 07:ED46. Every observed write is explained.
- Confirmed (static, reviewed): of 12 indirect write sites only two reach the
  fields, both bulk clears (07:ED46 boot; 02:AE5A from screen setup, zeroing
  $0300..$05FF and $0601..$068E). The others target $0696+/$06B9+ or $0611..$061A.
- Indexed candidates: 451 sites, 53 within index $12; 46 executed in traces,
  none reached a field. 03:866E STA $0644,X ran up to X=$0B (one below
  $0650); 03:B0CE shows $067C indexed by object.
- Not observed: 29 of 30 static write sites, i.e. mode/match initialization.
- Tests: Python 45 passed; .NET suites unchanged. Details in
  research/notes/CONTROL_MODEL.md.
- Next: A4 (pad routing 04:B4C9 up to handler dispatch).

## 2026-11-11 — Stage A2: vertical motion setup

- Added Game.Core `ClassicVerticalMotion` (Stop = 06:9B34, Launch = 06:9B60,
  LaunchWithSharedProfile = 06:9B5D). Tables read via `ClassicPrgRom`.
- Confirmed by ROM execution: all 256 profile bytes and all 256 values of
  $0493 for 19 objects; 9B34 keeps X velocity; registers A/Y/C documented.
- Confirmed statically: callers reference all 12 profile words (0..11);
  $0493 writers store 0, 2, 3, 4, 7, 10. Profile meanings remain unknown.
- Tests: Core 26 passed (19 + 7 skipped without ROM); Content 23; oracle
  38 / 1 skipped; Python OK; Release build clean.
- Next: A3 (all writes to control fields, from traces and statically).

## 2026-11-11 — Stage A1: ROM table source

- Decision: mechanic tables are read from the player's ROM at run time.
  Added Game.Content `ClassicRomImage` and Game.Core `ClassicPrgRom` /
  `ClassicRomAddress`; oracle now reuses the single SHA-256 constant.
- Confirmed: listing addresses 06:9B7B and 04:B737 resolve to physical banks
  12 and 9; PRG reads match oracle MMC3 CPU reads in all 16 banks.
- Tests: Game.Content.Tests 23 passed (21 without the ROM, 2 skipped);
  oracle 38 passed / 1 skipped, Core 16 passed; Release build clean.
- Next: A2 (`sub_9B34`, `sub_9B60` with table domain review).

## 2026-11-11 — Repository layout and path normalization

- Topic notes moved from `research/` to `research/notes/`; `tools/` at the
  root renamed to `scripts/` to avoid confusion with `research/tools/`.
  All links and path mentions updated; no broken Markdown links remain.
- Root README.md documents the layout, private inputs and path conventions;
  research/README.md is now an index of notes and tool commands.
- Single SDK location `.tools/dotnet`; duplicate per-user SDK removed.
  Generated test logs go to ignored `artifacts/`.
- Test assemblies renamed to `Kunio.*`. Content of research findings is
  unchanged. Checks: Release build 0 warnings/errors; oracle 38 passed /
  1 skipped, Core 16 passed, Python 39 passed.

## 2026-11-11 — Strict recorded motion references and control inventory

- Added MotionReferenceExtractor to the test oracle and its synthetic tests.
  Recovers sparse call inputs from recorded CPU transitions and old-value RMW
  writes, without claiming that CSVs contain bus-read events or full RAM dumps.
- Added MesenMotionReferenceTests: deduplicates local CSVs by hash; 35/35
  complete calls from five recordings pass autonomous CPU verification through
  RTS (2,355 instructions), without register adoption or unknown reads.
  Core matches all 2048 final RAM bytes under two unknown-byte fill patterns.
  All observed calls have screen=0, action timer=0, wind gate=0; no runtime
  timer/wind or match-cadence claims were added. See research/notes/MOTION_REFERENCES.md.
- Added research/tools/control_audit.py and synthetic tests. ROM-matched printed
  instruction inventory: 61 direct position/control references (47 R/14 W),
  28 assignment references (14 R/11 W/3 RMW). Indirect accesses remain outside
  the completeness claim. See research/notes/CONTROL_MODEL.md for classification and offsets.
- Correction to earlier 11 November source-review conclusions: position/control
  bit 7 is NOT a set-means-human flag. The original direct-pad gate rejects
  set bit 7; ControlRoutingTests verifies 4,096 combinations against ROM.
  Team-derived initialization does not imply an exclusively team-wide lifetime.
  Other nibble/bit consumers are distinct. Earlier DF/MF/FW low-nibble naming
  and possession-triggered player-switch claims are not established.
- Updated PORTING_PLAN.md to remove those assumptions. No production input
  routing was changed; original ROM, sources and trace files remain unchanged.
- Next: trace indirect assignment writes and mode setup; validate a complete
  field-player/keeper input-action path before implementing Extended ownership.

## 2026-11-11 — SDK installation and first verified Core modules

- Installed official .NET SDK 8.0.428 locally under ignored `.tools/dotnet`;
  added `scripts/Use-LocalDotnet.ps1` and `docs/DEVELOPMENT.md`. System PATH
  unchanged. Existing solution restores and builds in Release, zero warnings/errors.
- Existing oracle tests: 32 passed, one header-only capture skipped. Additional
  private traces include confirmed IRQ vector entries; see research/notes/TRACE_INVENTORY_UPDATE.md
  for identities, lines and replay coverage/adoption limits. No new Mesen capture.
- Added FixedPointMath, NesRandom, InputEdges and ClassicMotionIntegrator in
  Game.Core, with boundary/synthetic and local-ROM differential tests.
  All 65,536 RNG states and 65,536 button-byte pairs match original routines;
  19,014 integrator calls match every non-stack RAM byte, no unknown reads.
  Core suite: 15 passed. Evidence and contract limits: research/notes/CORE_VERIFICATION.md.
- Confirmed isolated wind branch mutates shared wind words for eligible ball
  calls. Preserved the mutation and operation order rather than normalizing it.
- Open: in-match tick/call cadence, control ownership, full action/landing/
  collision semantics, controller hardware sampling and RNG call scheduling.
  Core differential checks do not establish full match parity.
- Final checks: all 36 Python tests passed again; source audit checked 88,079
  listing rows / 128,909 PRG bytes with zero mismatches. ROM SHA-256 unchanged.
  Without a ROM, Core tests give 12 passed / 3 explicitly skipped as intended.
  Git diff whitespace check passed. Additional CSVs contain mapped integrator
  entries for player and ball indices; exact counts/lines are in the inventory.
- Next: control access classification and targeted player/ball runtime evidence;
  then sub_9B34 and table-driven initialization after validating table domains.

## 2026-11-11 — Control model, main loop and RNG (static source review)

- Read-only review of `Kunio-kun_source/` (bank_ram.inc, banks 00/03/05/FF).
  No ROM, trace or source changes; nothing executed. Details and addresses in
  `docs/PORTING_PLAN.md` §1.2.
- Confirmed (static): team = object index AND 1 (loop `00:BC68`, file
  0x003C78). `$0650..$065B` bit 7 = human-controlled, copied per team from
  `$052C+team` bit 7. `$0568..$056B` = object controlled by each of 4 pads
  ($FF none), initialised from `tbl_BDB9` (file 0x003DC9).
- Confirmed (static): pads read via `$4016/$4017` bits 0 and 1 (Famicom-style
  4 players), repeated until two equal reads (`sub_EDCD`, file 0x01EDDD).
- Confirmed (static): main loop `07:C478` runs one logic step per iteration,
  then waits until NMI counter `$51` reaches `$05E6`. Lag delays steps but
  does not change step results. `$51`-dependent branch in `sub_EFAD` is
  reached from NMI (PPU upload scheduling).
- Confirmed (static): RNG `sub_EE35` (file 0x01EE45), 16-bit shift register
  at `$45..$46`, feedback = bit1($45) XOR bit1($46), ROR through both bytes.
  Called once per main-loop iteration plus `06:AED8`, `06:BEC1`, `07:D71A`.
  RESET seeds it from uninitialised RAM OR $25 (`07:FDEB..FE0B`).
- Hypotheses: in-match `$05E6` value is 1; no RNG call from NMI; meaning of
  each of ~25 reads of `$0650+X` (per-player vs per-team human check).
- Next: differential tests for `sub_EE35` and `sub_9B95` once the oracle
  exists; classify all control-flag reads (planned `research/notes/CONTROL_MODEL.md`).

## 2026-11-07 — Task 3: dynamic evidence and initial RAM map

- Read project instructions and existing research documentation. Analyzed three
  unique captures; capture.csv duplicates the preserved warm-reset file. No
  original trace or ROM was modified. Historical overwritten trace is excluded.
- Added research/tools/runtime_report.py, preserving existing CSV compatibility:
  internal-RAM write/change/value/frame statistics, mirror normalization,
  adjacency/change groups, physical-writer evidence, partial mapper replay,
  known-window switch counts, execution/call hotspots and profile comparisons.
  JSON reports exported under ignored research/traces/. No RAM reads were inferred.
- Added research/notes/TRACE_QUALITY.md, research/notes/DYNAMIC_BOOT_ANALYSIS.md, research/notes/MMC3_RUNTIME.md, research/notes/RAM_MAP.md.
  Confirmed $FE0D->$C3D4 reaches bank 14/file 0x1C3E4 in the warm reset.
  Initialization NMI uses the observed stack-unwind/RTS path; recurring NMI in
  boot.csv reaches INC $51 and RTI. No IRQ entry in supplied intervals.
- Confirmed 26/58/0 known-to-known PRG window switch events in capture-a,
  boot and warm-reset captures, versus 70/219/9 mapper writes. Initial unknown
  bank assignments and redundant writes are not counted as proven switches.
- RAM map documents confirmed byte uses and separate hypotheses (e.g. $51
  synchronization), with CSV lines, PCs and physical source offsets. Player/
  ball position and velocity remain Unknown; playable-match state is unrecorded.
- Local ROM hash and Mesen 2.1.1 metadata rechecked. Capture-session identity
  cannot be proven without metadata. All files remain partial/limit-sized.
- Recorder now uses unique filenames, optional short frame windows and stop
  metadata. These incremental Lua changes are source-reviewed but not GUI-run;
  existing valid captures validate the prior schema, not the new lifecycle.
- Next experiment: 8-frame idle/direction samples from a common match state,
  then controlled ball idle/kick samples; only shortlisted addresses need
  targeted watchpoints. Detailed steps and evidence requirements in research/notes/RAM_MAP.md.
- Final validation: all 33 tests passed (Python 3.14.2), including 9 new
  quality/statistics regressions beyond the previous 24. End-to-end report
  export ran on all three unique traces, including cross-state comparison;
  no continuity issues or mapper contradictions were reported. Local ROM
  SHA-256 remains 39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661.

## 2026-11-07 — RESET successfully captured

- New capture.csv SHA-256:
  `473b203e4480fd5a6c85391a73fa225a5359c8bbb0d0fb08e8c30f8826b299d1`.
  It replaces the previously reviewed capture.csv. capture-a.csv is unchanged.
- Preserved a byte-identical private copy as research/traces/reset-473b203e4480.csv.
- Confirmed CSV validation: 100000 exec events, 4714 writes, frames 1–12.
  Lines 2–3 record $FFF4 -> $FD8F, bank 15, file 0x20004 -> 0x1FD9F.
  RESET is now present. The user subsequently confirmed using Reset (warm
  reset), not Power Cycle. Pre-reset RAM/mapper state and other session
  settings remain Unknown; this capture is not evidence of cold boot defaults.
- Nine mapper writes observed. Lines 99645/99651/99656/99660 record
  $8000=7, $8001=13, $8000=6, $8001=12 at PCs
  $EEDC/$EEE6/$EEEE/$EEF5 (bank 15; file offsets documented in TRACE_REVIEW).
  Line 99673: PC $FDE8, bank 15/file 0x1FDF8, $A000=0.
- Line 100820 reaches CPU $C3D4 with mode=0, R6=12, R7=13;
  observed PRG offset 115668 = 0x1C3D4, physical bank 14 / offset 0x03D4,
  whole-file offset 0x1C3E4. This resolves the previously unknown static edge
  for this particular run. One NMI entry, no IRQ entry observed.
- boot.csv is a different runtime excerpt (frames 197–207), despite its name;
  it has no RESET entry. No trace originals were renamed or modified.
- Checks: all three supplied CSV files passed read_trace validation. No code
  changes or new gameplay conclusions. Next: analyze the preserved RESET
  sequence; request reset method/settings before making reproducibility claims.

## 2026-11-07 — First user Mesen captures

- Reviewed private capture-a.csv (10000 exec, frames 1155–1156) and capture.csv
  (100000 exec, frames 2517–2528); originals preserved.
- Confirmed format/ID/frame continuity, write snapshot consistency and mapping
  agreement for all complete ROM-space mapper snapshots. Found 1 / 11 NMI
  entry routes, 70 / 627 mapper writes; no RESET or IRQ entry in either file.
- These are usable runtime excerpts, not cold boot recordings. Capture metadata
  remains missing. Detailed line references, hashes, limits and recapture steps
  are in research/notes/TRACE_REVIEW.md. No gameplay interpretations were introduced.

## 2026-11-07 — Initial ROM inspection

- Initial workspace contained only root AGENTS.md and the private ROM.
  There was no Git repository (`git status` reported this); Git was not initialized.
- Added read-only header/layout/hash tooling and a standard MMC3 physical-bank
  viewer with explicit register-state address translation.
- Confirmed NES 2.0, mapper 4/submapper 0, 128 KiB PRG + 128 KiB CHR,
  exact file length, and fixed-bank vector entries. See research/notes/ROM_ANALYSIS.md for
  identity, offsets, derivations and reproduction commands.
- Manually inspected the three absolute JMP entry stubs in the local viewer.
- Automated validation: `python -m unittest discover -s research/tests -v`.
  Result: all 8 tests passed on Python 3.14.2, including local ROM SHA-256,
  vectors and JMP targets. Fixtures are synthetic; the private ROM identity
  test skips when absent. CLI mapping smoke check: mode 1, R6=3, R7=5 maps
  CPU $C123 to file 0x6133. Final ROM hash matched the initial hash.
- Unresolved: actual mapper register initialization, board revision, handler
  behavior, RAM layout and game algorithms. Header metadata alone cannot
  establish these. No gameplay hypotheses were introduced.
- Recommended next experiment: capture RESET and initial mapper writes in
  Mesen, then NMI/IRQ traces under documented execution conditions.

## 2026-11-07 - Static boot analysis and Mesen preparation

- Added `research/tools/disassemble_6502.py`: NMOS 6502 opcode/address-mode decoding,
  explicit MMC3 CPU-to-file mapping, conservative fixed-bank control-flow
  traversal, and direct/uncertain mapper-write candidate reporting.
- Added `research/tools/trace_tools.py`: normalized CSV validation, PC-to-PRG mapping,
  MMC3 write summaries, and ordered row/field comparison.
- Confirmed entry bytes from bank 15: RESET `$FD8F` at file `0x1FD9F` begins
  `78 D8 A9 08 8D 00 20`; NMI `$FBBB` at `0x1FBCB`; IRQ `$FCD9` at `0x1FCE9`.
  The vector targets and JMP stubs are detailed in research/notes/BOOT_ANALYSIS.md.
- Static graph traversal found store instruction sites for `$8000/$8001`,
  `$A000`, `$C000/$C001` and `$E000/$E001`. The bytes confirm candidate
  instructions only; actual execution, values and ordering require Mesen
  traces. Switchable-window edges remain unresolved without mapper state.
- Corrected incomplete initial availability note: Mesen exists in workspace
  `Mesen2/Mesen.exe`, Windows metadata 2.1.1, commit
  `137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1`. API documentation and source
  at this commit were inspected. Added `research/mesen/capture.lua` with exec snapshots,
  ordered write events, observed PRG offsets and unknown-initial-state tracking.
  Script GUI execution remains untested; manual validation steps are documented.
- Fixed opcode $0C (unofficial absolute NOP), decoded operands across known
  bank boundaries, and added explicit failure when graph traversal hits its limit.
- Expanded CSV handling for separate write events, observed physical mapping,
  malformed-row validation and event-aware comparisons. Full tests and CLI
  results are recorded below after final verification.
- Next: capture cold RESET, natural NMI and any naturally observed IRQ in
  Mesen2; send the CSV traces and metadata listed in research/notes/MESEN_SETUP_WINDOWS.md.
- Final validation: all 24 tests passed on Python 3.14.2. End-to-end static
  graph generation completed for all three roots; CPU $C123 translated to
  bank 3 / file 0x6133 under mode 1, R6=3, R7=5. Synthetic CSV summary and
  self-diff CLI checks passed (zero differences). These are tool checks, not
  Mesen execution traces. Final ROM SHA-256 remained
  `39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.

## 2026-11-08 - Supplied disassembly review

- Added research/notes/SOURCE_MECHANICS.md and read-only research/tools/source_audit.py with synthetic
  tests. Updated research/notes/RAM_MAP.md, research/notes/MESEN_SETUP_WINDOWS.md and research/README.md to target
  recovered movement code rather than requiring blind coordinate discovery.
- All 88,079 printed listing rows match the existing ROM hash; coverage is
  128,909 / 131,072 PRG bytes, with 2,163 bytes not checked. No assembly or
  supplied executable was run. Comments and build output remain unverified.
- Confirmed static 24-bit position integration with signed 16-bit velocity,
  screen/index gates and vertical update before conditional gravity subtraction.
  Source 16 KiB bank 06 maps to physical MMC3 banks 12/13.
- Added private-input ignore rule for supplied third-party sources/assets.
- Validation: all 36 Python tests passed, including three synthetic source-audit
  tests; local-ROM listing audit reported zero mismatches. ROM remained unchanged.
- Open: runtime slot/team ownership, calls per frame, caller transitions, wind
  gates, collision/landing and content table domains. No new Mesen trace exists.
- Next: capture pre/post sub_9B95 for a player and ball, then implement the
  isolated fixed-point primitive in Game.Core against emulator reference cases.


## 2026-11-18 ? E2 coverage integration

E2.2 confirmed attract-demo lifecycle by ROM analysis and two read-only Mesen probes; see research/notes/DEMO_MODE.md. E3.1.b mapped configuration bytes and initialization hooks (35 static anchors, 48,000 differential calls); see research/notes/MATCH_OPTIONS.md. E1.5.a provides opt-in multi-seed autonomous runs. E2.1.a generated six private initialized mode/weather/team captures with exact ROM/emulator identity and observed option checks; see task NOTES. E2.3 currently establishes deterministic supported prefixes and save/load equivalence, not complete matches. Initial Release measurement: 65,908 steps/s and 981.2273 bytes/step; allocation cleanup and complete-match acceptance remain separate follow-ups. No ROM or trace payload committed.


## 2026-11-18 - E3.1.a: menu-to-kickoff startup chain

Confirmed the normal menu-only startup route from accepted selection at frame 840 through condition update, field/control setup, team stats and the remaining menu display tail to first 07:C478 screen 0/sub 0 entry at frame 851. Three independent pinned Mesen cold boots (zero RAM profile, no memory interventions) matched complete 2 KiB RAM. Each probe logged 3,802 writes to 337 distinct bytes and reconstructed all 17 full-RAM boundaries. The kickoff entry precedes formation/pad initialization. Inherited menu state and seed provenance remain explicit work for E3.3.e, not assumed zero defaults. See research/notes/MATCH_START.md and the task NOTES.md.

Replaced the E3.3 placeholder with seven scoped cards for defaults, environment, reset/rain, final transition, inherited-state profile, terminal menu tail and state builder. E3.1.a scope now includes its originally requested E3.3 task decomposition. No production mechanics changed. Checks on base 4d72904: 36 startup instruction anchors, 35 option-map anchors, three Mesen probes; 72,000 focused ROM differential comparisons; full Release solution 489 passed/3 skipped, Python 51 passed. Existing E2 scope warnings remain; Game.Net.Tests has no tests. Private probe logs/snapshots remain ignored in research/traces/start-survey/.


## 2026-11-18 - E3.3.a: roster and condition defaults

Added ClassicStartDefaults.Initialize for 05:86B3..86F4 and a separate SelectInitialMenu for 05:86F5..8711. Verified interleaved roster defaults, bit-7 ordering, side counters, persistent conditions, control bytes and tactics. The menu selection table is read from the original ROM at runtime; the defaults method preserves screen bytes. No complete-match initial state is fabricated.

ROM oracle checks: 24,512 comparisons covering all 256 mode values, randomized RAM/registers/flags, the stop before menu selection and complete original calls; no rejected cases or mismatches. Comparison excludes only the oracle caller's two stack bytes. E2 replay regression matched 19/19 mode steps and 275/275 event steps. Full Release solution on base 51d5e72 plus this component: 498 passed, 3 skipped; Python 51 passed. Task notes: tasks/E3-match-start/E3.3-init-port/a-menu-defaults/NOTES.md. Next: E3.3.b environment selection; inherited-state profile remains E3.3.e.


## 2026-11-25 - E3 fix: CHR banks and direct PPU writes of the ported screens

Screenshots of the native start path showed broken sprites (title, menus, flags, cursor, first match frames). Cause, confirmed: the E3/E4 screen ports applied 07:EE9A (MMC3 R2..R5 := $05B8..$05BB) only as its RAM effect ($4E = 5) and never told the presentation, so sprites were drawn from the previous screen's banks (25 call sites; ROM step 0 sets R2 = $70, the presentation kept $00). Also not drawn: 05:BE34 (text/emblems copied from CHR to a name table: menu 3, half-time menu 8) and the direct writes of 05:8953/8947 (team marks and the three numbers of menu 2 and menu 9); the field setup's 07:EE7D (R0/R1) was applied only by the next full NMI. Core now reports these through the frame sink (ClassicNmi.SpriteBanks, PpuRoutine 05:BE34/8953/8947); the presentation ports them (ClassicChrTextCopy, ClassicResultsMarks). No simulation RAM changed.

New check StartPpuOracleTests: the ROM main loop's PPU and mapper writes replayed into a second PpuBus must equal the presentation's name tables, palette and CHR registers after every step (default and two-humans 900 steps, rain 245, through title, menus and into the match). Oracle limit: it runs no IRQs, so R0/R1 are not compared after a step with the HUD split (07:FCD9 writes R0 := X, R1 := $10 at FD3A..FD46). Open: OAM/sprite pixels are not compared (the oracle has no sprite DMA model); a Mesen frame capture of the menus would close that.


## 2026-11-25 - E3.6: screens against the ROM and Mesen

The start path, the half-time menus and break, and the match end now pass a per-step ROM check of the whole PPU state (name tables, palette, CHR banks, PPUCTRL/PPUMASK, mirroring, OAM buffer): 3 start routes (2,046 steps) and 11 private event captures. Mesen screen dumps along the start routes (every 8th frame) match the native picture pixel for pixel, sprites included: 169/169 frames; with the sprite-bank handling disabled only 68 match. Fixed on the way: the oracle raised NMIs at wait addresses in the wrong bank (02:AE41 vs bank 06 code at $AE41); the power-on NMIs did not reach the presentation, so the first title frames were grey instead of black. Findings: native frames lag behind Mesen along a route (Mesen lag frames during screen loads; Core has none); at the match end the status bar attribute row is drawn one step earlier than on the console because Core places all NMIs of a step after its main code (one observed case). Notes: tasks/E3-match-start/E3.6-screens-check/NOTES.md.


## 2026-11-25 - E4.8: Play from power-on; pause and kickoff delay ported

The client starts the game from power-on (boot screen "Play"). Two routines that a human player reaches were still external leaves, recorded as the Core frontier since E8: the paused tail of the play step 07:CB5F (league-mode code at 07:CBC7, 15 presses of pad 1 while paused: sound $38, score tiles $05A5..$05AA and $04F1..$04FB := $FF; otherwise the score tiles from 07:CB07 or blank by $0300 bit 0) and the kickoff delay 07:C87B. Both ported and checked with 4,000 ROM calls each. The pack's sparse ROM runs the start path, the presentation and four league matches identically to the full ROM (PackStartTests). Notes: tasks/E4-client/E4.8-play/NOTES.md.


## 2026-11-25 - E4.9: smooth real-time audio; client built optimized

The developer heard choppy sound. A real-time measurement (window, sound, 20 s) showed that about half of the audio frames were dropped and silence was inserted ~14 times a second. There were two causes:
- **Debug build.** The client and game libraries were built Debug (editor F5), so a logic step with its three PPU frames took ~33 ms; the Release benchmark gives 4.2 ms.
- **A hard 17-60 ms buffer window.**

The fixes:
- the client is now always built optimized, with the libraries in Release;
- the audio uses dynamic rate control (`AudioPacer`: ±1 % samples per frame around a 50 ms fill; the APU time stretches, the pitch does not change).

After the fixes: 0 drops, 0 refills and 0 skips after the first second.

Found: 07:CEA0 (the pad 3 Select freeze) hangs Core within one step (card E4.10). Notes: tasks/E4-client/E4.9-audio-smooth/NOTES.md.


## 2026-11-25 - E4.11: sound requests' APU writes

Confirmed against the ROM: the APU writes of the main code's sound requests (07:C2E4 → 00:8006) never reached the APU in Core. Request 0 writes `$4015 := 0` and then `$0F`, which stops every channel; without it, pause and screen loads left the last notes sounding.

Also missing:
- the power-on `$4017 := $40` and `$4015 := $0F` (07:FDC2..FDCB);
- the `$4015 := $0F` of 07:ECA9 (ECBA..ECBC; it stops a DMC sample) at every screen wait and its inlined copies in the half-time screens.

All of these are now stored to the step's APU. New check ApuWritesOracleTests: each step's main-code APU writes equal the ROM's along two routes into the match with Start presses (286 writes, 34 pauses). The client's audio target went from 50 to 40 ms, with a fast drain of start-up excess. Found: Start during the attract demo makes the game read a PPU register as terrain data (screen 01/0A); Core stops there (E4.12). Notes: tasks/E4-client/E4.11-sound-requests/NOTES.md.


## 2026-11-25 - E4.10: pad 3 freeze across steps

07:CEA0 (a new pad 3 Select press freezes the game until the next one) looped forever inside one Core step, because a host gives one set of pads per step. It was found with random 4-pad input, which hung on the title screen.

On the console the freeze is a CPU position inside the loop: each pass waits for one NMI and polls the pads. Core now carries it as `ClassicStepState.Pad3Freeze`: a frozen step is one frame, and the resuming step goes on at C482. The match snapshot is 0x801 bytes (RAM + flag); the hash covers the flag only while frozen.

Checked against the ROM: freeze and resume after 2, 4 and 9 frames give equal RAM and NMI counts (5/7/12). 2000 random 4-pad steps run without a hang (57 freezes). Notes: tasks/E4-client/E4.10-pad3-freeze/NOTES.md.


## 2026-11-25 - E4.12: PPU open bus in a terrain read

Start pressed during the attract demo leads to screen 01/0A. There, at step 1694, an object's terrain sample (07:E77E `LDA ($2C),Y`) reads $2CB6, a mirror of the write-only $2006. Core stopped there.

Mesen, run with the same input, takes the same path and returns $88: the last PPU write ($2000 = $4C, the NMI's final PPU access at FC34/FC9D). Core now models a main-code read of a write-only PPU register as `$4C`, and the oracle bus models the open bus as the last PPU write.

Checked:
- Core equals the ROM for 2601 steps of this input;
- the RAM after step 1694 equals Mesen's;
- random-state shot and roll tests now compare the formerly rejected open-bus cases.

Not covered: a $2001 write or the HUD split IRQ between the NMI and the read, and latch decay. Notes: tasks/E4-client/E4.12-demo-start-terrain/NOTES.md.


## 2026-11-26 - E11.a: what a wide view needs

The field map is 8 pages of 32 × 30 tile rows (4 across × 2 down = 1024 × 368 px; bank `$5F3`, table `$8014 + 2·$5E5`, puddle variants), but only 256 px live in the horizontally mirrored name tables. Camera: X $40..$2C0, Y 0..$AF; the field shows 184 lines above the HUD split.

Sprites pass EB8C (in a match only visible objects) → 04:B204 (8-bit screen positions, cull, depth sort) → 03:BF23 (the flicker: reversal or rotation on even frames) → 04:8031 (64-sprite OAM). The visibility flags written by 04:B204 are simulation state: the wide view must leave them alone.

Plan for E11.b-d: build the background from the map, emit sprites per object with 16-bit positions and without the flicker or limits, canvas 416 × 234. Note: research/notes/MODERN_VIEW.md.


## 2026-12-09 - E23.a: T358 super shots

T358 keeps the original's shot code (08/09 = 04) with new data and three hooks. On the machine (probe over 220 000 frames) a
model with T358's zones ($1FF/$290/$390 instead of $160/$290/$350), the human high-shot threshold 32 instead of 36 at difficulty 2
and a per-character super table predicted all 189 chooser results; forced supers confirmed the changed chains ($08 -> $2E,
$09 -> $11 -> $2F -> $30, $0F -> $12 -> $2C). From the code only: no super for ~12 frames after a ball caught in the air
(`$0725`), forced facing of the $5B one-touch skill shot (`$0776`). Open: `$0777`, the shot script records. Note:
research/notes/T358-SUPERS.md.
