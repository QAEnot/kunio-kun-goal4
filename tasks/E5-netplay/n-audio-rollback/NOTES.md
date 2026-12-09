# E5.n Audio under rollback — notes

## Files
- `godot/Scripts/Net/AudioRollback.cs` (new): register-shadow correction before each drawn step, and the measurement.
- `godot/Scripts/Net/TappedNetMatch.cs`: the session match's `ClassicMatch.Apu` shadow is saved with every snapshot the session saves
  and put back when the session loads it (a rollback); each entry carries the shadow before the step, the step number and the
  step's APU writes.
- `godot/Scripts/Net/NetMatchRunner.cs`: aligns the picture's shadow with the session's at the start, calls `Correct` before each
  drawn step, feeds the measurement; the smoke line gets the audio numbers.
- `godot/Scripts/Video/PpuFrameSource.cs`: `ApuRegisters`, `SetApuRegisters`, `WriteApu` (a write between steps joins the next frame).
- `godot/Scripts/Net/NetSmoke.cs`: prints the audio numbers.
- `docs/NETPLAY.md` §7.2 Audio: the implementation and the numbers.
- Core's sound driver is unchanged.

## Decisions
- **First simulation passes, re-simulation is swallowed, by construction.** The synth hears only the picture, and the picture runs a
  step once, when the session's present passes it (E5.m). No wrapper around the synth's write sink is needed.
- **The register shadow lives in the tap, not in the snapshot.** `ClassicMatch.Apu.Registers` is presentation output, not match state
  (hashes and snapshots stay as they are). The tap keeps a copy per saved snapshot (512, more than the session's ring) and finds it
  again by the snapshot array the session passes back (`Overlaps`). A server state (resync) is not one of them: the shadow stays the
  predicted run's (`UnknownLoads`), the next step numbers come from `Sync(present)`.
- **Correct by difference, before every drawn step.** The picture's shadow (what the synth was told) is compared with the session's
  shadow before that step; only differing registers are written, $4015 first (a disabled channel ignores the length load of
  $4003/$4007/$400B/$400F), $4014/$4016 never. Without a rollback both runs are the same and nothing is written (0 corrections in the
  normal runs below confirms the two shadows stay equal); steps the picture skipped (more than 4 due in one frame) are caught up too.
  A differing $4003/$4007/$400B/$400F write restarts that channel's note: intended, it is the corrected run's note.

## Verification
`--smoke-netplay` (host + 2 clients on loopback, real pack, view Wide), numbers from the new smoke line:

| run | steps compared | re-simulated | writes differ | note starts differ | corrections (registers) | rollbacks |
|---|---|---|---|---|---|---|
| 20 s, pads change every 400 ms | 340 | 91 | 1 | 1 | 0 (0) | 43 |
| 60 s, pads change every 400 ms | 1141 | 293 | 2 | 2 | 1 (2) | 143 |
| 60 s, pads every 100 ms (temporary local change, not committed) | 1142 | 1117 | 50 | 48 | 14 (46) | 571 |

"Writes differ": the first (predicted) and the last (confirmed) simulation of a step made different APU writes. With the smoke's
pace (400 ms) that is 0.2 % of the steps; with an input change every 100 ms from both players 4.4 %, about one doubled or missing
sound start per 1.2 s, each inside the rollback window (RTT 27 ms on loopback; at most 200 ms by NETPLAY's limits).
Hashes equal in all runs (checked 17 / 57 / 57). `audio_skipped=0`, `audio_unnumbered=0` (no resync).
Game.Net tests: see finish. No audible check (headless; no speakers on this machine's runs).

## Open questions
- Whether 4 % in a hectic match is audible enough to matter; a listening test on two machines (the E5.m LAN procedure) would tell.
  If it does, an option is to delay effect requests by the input delay (costs latency) — not done.
- The DMC (`$4010..$4013`) shadow is corrected like the others, but a sample already playing is not stopped unless $4015 differs.

## Handoff
Done. Next on the board: E20.e (netplay kits).
