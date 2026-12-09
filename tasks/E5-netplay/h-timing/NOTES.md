# E5.h notes: client clock sync, lead control and adaptive input delay

## Files
- `src/Game.Net/Client/Timing/ClientTiming.cs`: `OnPong(sentMs, serverMs, receivedMs, serverStep, localStep)`; `Rtt` (median of 9),
  `Jitter`, `OffsetMs` (from the smallest-RTT sample), `ServerNowMs`, `TargetLead`, `InputDelay` (2 s hysteresis),
  `LeadErrorMilli`, `StepPeriodScale` (per 10 000, within ±200).
- `src/Game.Net/Client/Timing/ClientStepClock.cs`: local step clock in the server's NES time units, stretched by the scale;
  re-bases to now when it lags more than 24 frames.
- `src/Game.Net/Client/Rollback/RollbackSession.cs`: `SetDelay` (±1 between steps), `MaxDelay`.
- `tests/Game.Net.Tests/Client/Timing/ClientTimingTests.cs`: 9 tests.
- `docs/NETPLAY.md` §6 "Client timing".

## Decisions
- Jitter = half the range of the last 9 RTTs without the highest and the lowest. With the plain range of §6 one late reply stays
  in the window 2.25 s, longer than the 2 s hysteresis, so a single spike flipped d to 1.
- The lead estimate adds half a step for the server's unknown phase within its step: the controller keeps the true lead about half a
  step above L on average, so the whole-step lead is below L under 5 % of the time (tested).
- Proportional control, stretch = error / 5 per 10 000 (one step of error = 2 %, made up in about 2.5 s), error averaged over 4
  replies (1 s).
- Changing d: raising it fills the skipped step with the next sample, lowering it drops the sample that lands on a step that already
  has one; every step gets exactly one own input, so no rollback from the switch.
- After a held break (or any long hold) the client clock re-bases instead of bursting; no separate message is needed: the lead
  control converges from the fresh Ping replies.

## Verification
- `FullyQualifiedName~Timing`: 9/9. All of Game.Net.Tests: 106/106 (ROM tests included).
- `LeadConverges` (250 s simulated, 5000 steps, ping every 250 ms): one-way 30 ms ±5 starting 3 steps behind or ahead, and 65 ms
  ±20 (d = 1): every per-second mean lead error after 12 s within 1 step, overall mean within 0.5 step, lead below L < 5 % of ms.

## Open questions / handoff
- The step period of a step is taken as 3 frames for the lead (`DefaultStepMicros`); steps of other lengths (`$05E6`) only shift
  the estimate briefly.
- E5.m wires it: send Ping every 250 ms with `Present`, feed replies to `OnPong`, step when `ClientStepClock.Ready`, call
  `Advance(match.Frames, StepPeriodScale)`, and `SetDelay(InputDelay)` between steps.
