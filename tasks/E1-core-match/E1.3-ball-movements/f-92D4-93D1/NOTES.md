# E1.3.f notes

Files: `src/Game.Core/Movements/Ball/Ball92D4.cs`, cases `Cases92D4.cs`, `Cases93D1.cs`;
`Ball926B.Tail` (92C8) made internal. Test infrastructure: the generic ball test now enters a
registered handler with A = its address high byte, as 06:8C9D does (`LDA $8CB0,Y / STA $2D /
JMP ($2C)`), and the "changes ball/owner" requirement became a per-case hint
(`Case(..., contacts: false)` for 9FE0, 8D43, 8D55, 93D1).

Confirmed (listing + ROM differential, 12,000 states each):
- 92D4 ($10): fresh path of 929F with 949C A = 1, then d = $034D,ball − $034D,owner;
  v = (d·256) >> 2 (arithmetic, word $2C/$2D); $0404/$0412 += v; v negated when its sign equals the
  sign of $03F6; $03E8/$03F6 += 2v; $2C/$2D keep 2v. Tail 92C8. Non-fresh: only the tail.
- 93D1 ($0D) as a table handler: A = $93 from the dispatcher → `AngleVelocity` with factor $93
  (multiplier $DD); no 9927, the movement byte keeps its fresh state.

Hypotheses: $10 = a ball knocked off the owner with a vertical offset; $0D looks like an unused or
transient entry (the factor comes from the address byte, not from game data).

Tests: `ContactAndRollingHandlersMatchRom` 21/21; match replay green; headless run advanced to step
2554 (player movement $56, E1.2.f).
