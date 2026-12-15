# E25.l notes: the netplay stress stand, baseline

`tests/Game.Net.Tests/Simulation/NetplayStressTests.cs` (needs the ROM; about 10 s for the three cases). The E5.i stand (server,
clients after a real lobby, in-memory network) with:
- wild pads per human (any combination but Start/Select, A+B one time in four, held 1-6 steps: `WildPads`);
- every client polled and ticked once per host frame (60 Hz: 16, 17, 17 ms), with its own phase, as the Godot client;
- `Recorder` (an `INetMatch` decorator): per step the objects 0-12 positions and the hash after the newest run, the depth of each
  rollback (present minus the loaded step, found by the saved snapshot's identity);
- `Host`: `NetMatchRunner`'s display queue (new steps, at most 4 newest, queue 3 console frames each; one console frame per NES frame
  due at 60.0988 Hz; a queue over 6 is dropped whole) and what was shown per step versus the confirmed run.
`NetplaySimulationTests.Peer` got `PadSource` (pads by step), `Run.Begin` is internal.

Columns: RTT/jitter/d/lead (ClientTiming), held steps, the longest gap between two presented steps (ms), gaps over 100 ms, clock
re-bases, rollbacks, mean/max depth (steps), shown steps, % of shown steps whose objects moved on the confirmation, such jumps over
8 px, the largest and the mean jump (px), display: console frames due with an empty queue (repeat), dropped, steps not drawn.

## Baseline (2026-12-15, before any optimisation; 2000 steps, 100 s)

| case | late inputs | depth mean/max | shown steps moved | jump > 8 px | max jump | repeats | dropped |
|---|---|---|---|---|---|---|---|
| 2 humans, RTT 36-40 (measured 50: polled per frame) | 1 | 2.4-2.6 / 4 | 9-12 % | 12-16 | 13-24 | 155 | 0 |
| 12 humans, RTT 36-40, loss 0-2 % | 8 | 2.5 / 3-4 | 64-65 % | 51-73 | 15-24 | 155 | 0 |
| 12 humans, RTT 100-120, loss 0-10 % | 254 | 3.0-3.2 / 4-5 | 73-78 % | 103-156 | 15-47 | 158-172 | 0-14 |

No desync, every hash compared; held steps 0-4 of 2000; no clock re-base.

Reading:
- **Display pacing** is the steadiest jerk: about 155 console frames in 100 s are due with an empty queue (a repeated picture,
  1.5 a second) at any ping, because the step clock (lead-stretched) and the display clock (NES 60.0988 Hz) run apart and the queue
  sits at 0-3 frames; with loss a burst after a hold drops 7-14 frames at once.
- **Rollback depth** 2.5 steps at RTT 40 and 3+ at RTT 117: the server confirms step k only at due(k) + D (50 ms), even when every
  human's input for k has arrived before; each step of that wait is one more step of mispredicted picture.
- With 12 wild humans most shown steps are corrected (one human's change is enough); the mean jump is 3-4 px, the worst 33-47 px
  (the ball after a kick that was not predicted).

Next leaves: E25.m the server confirms a step as soon as every expected input is in (Ping keeps reporting the clock's step);
E25.n the display follows the step clock (frames scheduled at the step's time, single-frame skip/repeat instead of whole-queue drops).
