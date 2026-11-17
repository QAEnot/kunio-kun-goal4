---
id: E1.3.g
title: Ball table entry $19 (BD60)
status: todo
estimate: 20m
depends: 
scope: src/Game.Core/Movements/Ball/BallInvalidEntries.cs; tests/Game.Core.Tests/Movements/Ball/BallInvalidEntriesTests.cs; tasks/E1-core-match/E1.3-ball-movements/g-invalid-entry/
owner:
needs: rom
---

# E1.3.g Invalid ball entry $19

`06:8CAF` entry $19 points at `BD60` (middle of other code). Confirm no code sets ball movement
$19 (search writes of `$0465` / `$0459,X` with X = 12), register an explicit invalid-entry
handler, document in `NOTES.md`.
