# E25.m notes: early confirmation

`ServerCore`: `Run` confirms step k when its deadline is reached **or** `AllInputsIn(k)`: every human number with a `PlayerHealth`
in state Active and a holder has its input for k, and k − `DeadlineStep(now)` < `EarlySteps` (3). Without such a human (AI only)
the clock alone decides. `Confirm` keeps due(k) + D per step (ring of 64); `DeadlineStep(now)` = `NextStep` less the steps (at most
3) confirmed early whose due + D is still ahead: Ping reports it, so `ClientTiming`'s lead keeps its old meaning (no runaway:
earlier confirmations do not tell the clients they are behind).

Test: `ServerCoreTests.AStepIsConfirmedAsSoonAsEveryInputIsIn` (both inputs in → steps 0-1 at once, 40 ms before the deadline;
the third early step is refused at the cap; Ping step stays the deadline's).

## Stress numbers (E25.l stand), before → after

| case | depth mean | shown steps moved | jump > 8 px | max jump | late inputs |
|---|---|---|---|---|---|
| 2 humans, RTT 36-40 | 2.4-2.6 → 1.1-1.3 | 9-12 % → 3.5 % | 12-16 → 0 | 13-24 → 8 | 1 → 2 |
| 12 humans, RTT 36-40 | 2.5 → 1.4-1.5 | 64 % → 37 % | 51-73 → 12-18 | 15-24 → 12-24 | 8 → 3 |
| 12 humans, RTT 100-120, loss 0-10 % | 3.0-3.2 → 2.4-2.7 | 75 % → 63 % | 103-156 → 56-85 | 15-47 → 15-24 | 254 → 211 |

Display repeats unchanged (155-172 per 100 s): E25.n. Held steps 0-1; no desync; every hash compared. NetplaySimulationTests,
ServerCoreTests pass.

Hypothesis (next): at RTT 117 a lost input packet is late (the lead's margin, L·50 − RTT/2 ≈ 42 ms, is shorter than the 50 ms to the
next packet), so lossy links keep 200+ late inputs; a lead that covers one lost packet when loss is seen may help (E25.o, to measure).
