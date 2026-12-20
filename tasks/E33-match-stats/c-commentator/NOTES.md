# E33.c Live commentary and LOSS

## Changes

- Hud.cs and ModernView.cs keep the 128 × 46 map centred. The 416+ layout has separate score and weather boxes to its left. At 256 px the weather is a five-icon row below the scores. The goal animation replaces only the map during celebrations. The unmodified console view keeps the full-width band.
- Wind uses the eight sectors of 04:B492 indexed by the top three bits of $05FE, the same force vector as ClassicWind.Update. The arrow points downwind. Calm hides it. In 4:3 the arrow takes the place of the air icon.
- T358SpriteImage.Build adds optional CHR unit 1:$51. Comparing the developer's supplied sheet with the local T358 CHR located the matching four poses in that unit, in column order 0, 2, 3, 1 for the reference's first row. The palette uses HUD NES indices. Rebuild the local pack with --t358 for portraits. The old pack still displays captions. No runtime ROM or PNG dependency. Only the local sprite file and its manifest entry changed, by 2050 bytes in the file. The gameplay hash is unchanged.
- Hud.Commentator.cs registers a 20 × 22 bust for each Commentary.Expression. Extend the expression enum and register a Pose, then choose its reaction in Commentary.Advance. Poses are cached per HUD. Speech alternates the mouth frames, pauses on reactions, and blinks at rest. Priority, durations and layout are UI choices. Text only, no speech synthesis.
- PpuFrameSource shares transient E33 MatchFacts with the offline recorder, including when a match has recording disabled. ClientText supplies the pack and RU/EN calls from data/text. Captions need no disk access, protocol changes or stats export. Only visible forward picture steps drive the calls. Quiet net replay cannot double-call an event. A prediction can still be corrected after a call or an event skipped on a quiet step. Calls are local and advisory.
- Original ROM files and the developer's misaco.png were read only. The new leaf was created in its own worktree and claimed manually because task.py start requires a card already present on the main branch.

## Confirmed clock behaviour

- Japanese ROM 07:C615 and C7D0 call 07:D6E7 during play and restarts. A pause bypasses the tick. 07:C89C and 01:BE88 route throws ($44), corners and goal kicks ($48) to sub-screen 6. The foul script ($60, 06:9DFC) takes the status-screen branch, as do goals ($42). There is no separate per-foul, per-goal or per-restart bonus.
- 07:D6E7..D707 excludes $57 bit 5 (shootout). Otherwise count each tick in sub-screen 6, or when the ball is held ($0492 bit 6) by a keeper ($04D6 >= 10) whose $067C + owner has bit 7 clear. 03:B0AE sets that flag from the keeper's own field band. These conditions count once even if both hold.
- 07:D7A4 increments $05C2. Every 40 eligible calls carry to the seconds units, tens and minutes at $05C3..$05C5, saturating at 1:59 with the fraction cleared on overflow. A normal running second takes 20 ticks (reload 19). This is a nominal half-rate credit.
- At 0:00 the accumulation test still happens first. 07:D74A checks whole LOSS seconds. If positive, it decrements the same $05C2, borrowing a second on underflow and reloading 19. With no more qualifying ticks and N > 0 seconds plus remainder R, it takes R + 1 + 20 × (N − 1) ticks to reach zero whole seconds. The following tick normally whistles. For example, 80 qualifying ticks from zero leave 2 seconds and remainder 0. They run out in 21 ordinary ticks, then whistle on the next. With N = 0 the remainder alone does not buy play time.
- During LOSS a qualifying tick normally cancels the decrement. If $05C2 reaches 40 the carry and borrow can happen in the same tick. With no whole seconds 07:D77E still defers the whistle during a restart (07:D794), even though a keeper alone cannot defer it. 07:DE83..DEAD displays LOSS when normal digits are zero and any LOSS byte including the fraction is nonzero. Modern HUD follows that display test outside shootouts. Gameplay and timekeeping are unchanged.

## Verification

- ClassicMatchClockTests exercises both ROM routines on explicit restart states, keeper gates, saturation and the 0:00 transition, including a fraction-only restart and deferred whistle. The existing randomized differential tests also pass. Together with RefereeFactTests, 24/24.
- HudTests covers captions, priority, four distinct rendered poses from the private pack, the goal banner, weather and arrow sectors, pause owner 12, 10:00, LOSS, 4:3 and wider layouts. TextTests passed 6/6.
- Local preview captures and pack backups are in ignored artifacts/E33c. No extracted assets in Git.
- [x] Game.Presentation.Tests (HudTests, ModernViewTests, FillCanvas, FillView) passed 48/48 after the goal-band change. Godot classic smoke and the full wide flow passed. Reviewed the goal capture in final-flow/flow-match-0003-goal.png. The two-half match finished 0–7 and the archive opened. The journal includes a shot, catch and pass at clock zero on steps 3021, 3043 and 3080 in the first half, and a shot at step 6672 in the second.

- [x] Godot -Netplay -Screen classic passed with 91 matching checks, 89 spectator checks and 244 rollbacks. The only changes in the presentation step are local event collection and display.

## Follow-up

The clock rules above are confirmed for the base simulation. No independent T358 clock comparison was needed. Review the frequency of calls in human games, especially in netplay, before expanding the phrase set or adding team and scorer names.

