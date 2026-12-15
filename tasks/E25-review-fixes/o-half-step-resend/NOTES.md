# E25.o notes: half-step resend

- `MatchClient.Tick`: after the Input of a step, the newest `OwnInput()` (what is still unconfirmed then) goes out once more
  `ResendMs` = 25 ms later if no newer Input went out; a hold now `break`s out of the step loop instead of `return`, so the resend
  also runs while held.
- `ServerCore`: the newest Confirmed's bytes are kept and sent once more 25 ms later (checked at the top of `Run`) if no newer step
  was confirmed; cleared at a match start.
- `ServerCoreTests.ConfirmedCarriesRedundantSteps`: each Confirmed now arrives twice.

## Stress numbers, E25.n → E25.o

| case | late inputs | depth mean | shown steps moved | jump > 8 px | repeats | dropped |
|---|---|---|---|---|---|---|
| 2 humans, RTT 36-40 | 2 → 0 | 1.1-1.3 → 1.1-1.2 | 3.5 % → 3.7-4.2 % | 0 → 0-1 | 1-2 | 0 |
| 12 humans, RTT 36-40 | 3 → 0 | 1.4-1.5 → 1.3-1.5 | 37 % → 35-40 % | 12-18 → 7-10 | 1-2 | 0 |
| 12 humans, RTT 100-120, loss 0-10 % | 211 → 18 | 2.4-2.7 → 2.2-2.4 | 63 % → 57-61 % | 56-85 → 38-52 | 9-17 → 2-3 | 4-8 → 0 |
| NetplaySimulationTests 12 h, 80 ms, jitter 15, loss 5 % | 950 → 111 | | | | | |
| NetplaySimulationTests 4 h, 30-80 ms, loss 2 % | 74 → 9 | | | | | |

No desync, held steps 0. Client side has no own unit test (no MatchClient test class); the stands cover it.
