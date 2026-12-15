# E25.p notes: fractional lead, measured and rejected (no code change)

Tried: `ClientTiming` target lead in thousandths of a step, (RTT/2 + jitter + 10 ms) / step, the lead error against it (the whole
step `TargetLead` kept for the start and a catch-up). Stand (E25.l), E25.o → this:

| case | late inputs | depth mean | shown steps moved | repeats / dropped |
|---|---|---|---|---|
| 2 humans, RTT 36-40 | 0 → 20 | 1.1-1.2 → 1.3 | 4 % → 4-5 % | 1-2 / 0 → 13-14 / 8-12 |
| 12 humans, RTT 36-40 | 0 → 123 | 1.3-1.5 → 1.7-1.8 | 35-40 % → 45-48 % | 1-2 / 0 → 9-14 / 8-12 |
| 12 humans, RTT 100-120, loss | 18 → 62 | 2.2-2.4 → 2.1-2.3 | 57-61 % → 55-60 % | 2-3 / 0 → 3-4 / 0 |
| NetplaySimulationTests 2 h at 30 ms / 4 h 30-80 ms | 0 → 294 / 9 → 322 | | | |

Worse at low ping: the measured lead carries about ±half a step of noise (the local step's phase, host frames of 16.7 ms), so
the rounded-up target was the margin that kept inputs before the early confirmation; late inputs make the server confirm without
them (a rollback of the own player too) and the early confirmation waits for the deadline. Reverted; the whole-step lead stays.
