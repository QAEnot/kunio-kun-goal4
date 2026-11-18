# E1.4.a survey notes

Result: nothing left to port in the AI order dispatch.

- Order table 03:8359 has 44 entries ($00..$2B); `ClassicAiOrders.Step` handles every one of them
  (the `default` throw is only reachable for $2C+, which the table does not contain).
- Carrier targets of 03:983E come from 16-word tables selected per team type by 03:8DF5 (types 0..15 use
  five distinct tables: 03:8E15, 8E35, 8E55, 8E75, 8E95). All target addresses in them
  (8EB5 8EB8 8EC7 8ED6 8ED9 8EDF 8F06 8F0C 8F12 8F2E 8F3A) are handled by `ClassicAiOrders.Carrier`.
- Remaining `NotSupportedException`s in the AI code are original hangs or out-of-table indices
  (8B48, 9ABA, 8D01, 8D47, team requests > 3, $22 targets outside players 6..9), not missing ports.

No further E1.4 leaves are needed.
