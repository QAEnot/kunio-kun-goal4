# E33.h The last seconds and the studio

## Changes and evidence

- [x] Commentary.cs and Hud.Commentator.cs read the displayed clock (ClassicMatchClock, 07:D6E7), BCD scores and MatchFacts. At 30 and 10 seconds, a clock call can fill a quiet moment. Stronger calls interrupt it. A margin of at most one goal brings anxious pauses, faster beats in the final ten seconds and special calls through LOSS. The keeper reaction uses the existing ThreatensGoal estimate for a catch or parry. RU and EN each gain 17 short lines in data/text.
- [x] 07:D77E and ClassicFieldEvents.Run (07:C89C) distinguish an interval from GAME SET and the shootout announcement in field scene 3. The existing overtime and draw rules decide the message. The studio reacts during the whistle (07:C699, up to 64 steps before fade), including the break before extra time. Players may skip as usual. The HUD is absent in the locker room and on the results screen.
- [x] PpuFrameSource.cs supplies the zero-based kick for finite shootouts with rules. A catch also writes $40, so it cannot be treated as an interval. Penalties.Setup compares scores after full pairs from the twelfth kick. Allow the last kick its own call before the result. Training has no final reaction. Only visible forward steps advance the studio, subject to the same predictive corrections as E33.d.
- [x] Hud.Studio.cs composites original pixel details with the local pack's portraits. The wider shot uses a 36 by 22 canvas and the existing compact caption layout. The presenter sips, gets scalded, jumps twice or throws a bottle that rebounds. A late post or foul still unresolved by another major play at a close finish selects the throw. A one-goal finish or dramatic draw otherwise gets the jump. A clear win or quiet draw gets relief. She supports neither team. Older packs keep captions only.
- Timings, emotion thresholds and gags are UI choices. No gameplay, ROM, audio, server, packet or snapshot changes. No new ROM hypotheses. Created and claimed this direct request in its own worktree because task.py start needs a pre-existing card.

## Checks

- [x] CommentaryTests covers event priority, BCD 10–9, resets, shootout decisions, 64 repeated draws per sequence per layout and isolation from the rest of the HUD. The simulation tests start a match and set the clock and score before the normal whistle. All four scenarios show the expected call on at least 30 displayed steps. CommentaryTests plus compact text fit passed 13/13. TextTests passed 6/6.
- [x] Reviewed Classic and Wide samples. Local artifacts/E33.h/index.html plays the controlled strips from the tests, with selected play facts and the real clock and field-event routines for the whistles. Checked all eight previews, pause, seek, resume and narrow layout in Chromium. No captures or private assets in Git.

- [x] Godot -Flow -Screen wide ran through both halves, the held break, results (0–8) and the match archive. The flow captures goals and scoreboards. The close finishes in the preview are controlled fixtures. No network session was run.

## Follow-up

Review the timing in human matches at 60 steps per second, especially when people skip the whistle.
