---
id: E1.2.i
title: Invalid table entries $5D/$5E/$5F
status: done
estimate: 30m
depends: 
scope: src/Game.Core/Movements/Player/InvalidEntries.cs; tests/Game.Core.Tests/Movements/Player/InvalidEntriesTests.cs; tasks/E1-core-match/E1.2-player-movements/i-invalid-entries/
owner:
needs: rom
---

# E1.2.i Invalid entries of 06:803F

## Goal
Movements $5D, $5E, $5F point at `BD60` (inside other code), `$0459` and `$0630` (RAM). Establish
whether any code path can set these movement numbers (search writes of `$0459,X` with values
≥ $5D: action tables, AI, 8B6C next-movement tables 06:8BD5/8BCD). Register an explicit handler
that throws `NotSupportedException("movement $5x is an invalid table entry")` so the step reports it
clearly instead of "not ported", and document the evidence in `NOTES.md`.

## Verify
A unit test that the registry reports these entries as invalid; `MesenMatchStepTests` green.
