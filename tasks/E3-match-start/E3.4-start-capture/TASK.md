---
id: E3.4
title: Capture power-on to first kickoff in Mesen
status: todo
estimate: 60m
depends: E3.1.a
scope: scripts/Invoke-B7StartCapture.ps1; research/mesen/b7_*.lua; tests/Game.Core.Tests/MesenMatchStartTests.cs; tasks/E3-match-start/E3.4-start-capture/
owner:
needs: rom, mesen
---

# E3.4 Reference capture of a match start

Record, with scripted menu input from power-on, the RAM at the first kickoff step for several
option sets (at least: default, other teams, rain, 2 humans), and a test that compares
`ClassicMatch.NewMatch(options)` with those snapshots byte by byte (except interrupt-domain bytes,
see `MesenMatchStepTests.IsInterruptDomain`).
