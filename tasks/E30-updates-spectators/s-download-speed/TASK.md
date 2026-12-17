---
id: E30.s
title: "Update download speed: measure what limits it and reach the server's limit"
status: in-progress
estimate: 60m
depends: E30.p, E30.r
scope: src/Game.Update/; src/Game.Net/Transport/LiteNetTransport.cs; tests/Game.Net.Tests/Transport/; godot/Scripts/Net/UpdateReleaseSmoke.cs; docs/NETPLAY.md; src/Game.Net/Update/; godot/Scripts/Net/UpdateFlow.cs; tests/Game.Update.Tests/; tests/Game.Net.Tests/Update/; docs/UPDATES.md; tasks/E30-updates-spectators/s-download-speed/
owner: claude
needs:
---

# E30.s Update download speed: measure what limits it and reach the server's limit

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A download outside a match runs at the server's limit (default 4 MB/s) on localhost and at a simulated 50 ms round trip; the cause of
today's 2.0-2.5 MiB/s is measured, not guessed.

## Context
E30.p: 46.4 MiB in 18-24 s over real UDP on localhost; `-Rate 100` gives the same time, so the server's limit does not hold it.
Hypothesis, not measured: the client's window (64 requests × 4 KiB = 256 KiB) over a round trip stretched to about 80 ms by client
frames and timer steps of both ends. The server refuses more than 128 waiting requests a peer.

## Read first
- `tasks/E30-updates-spectators/p-two-build-run/NOTES.md` (Numbers, Hypotheses); `docs/UPDATES.md` §4.
- `PackageDownloader` (`Window`, `Lookahead`, the 5 s re-send rule), `UpdateTransfer` (token bucket, 50 ms bursts, queue of 128).

## Steps
1. Measure the request → chunk time and the requests in flight per second in a real run; log them in NOTES.md.
2. Fix the measured cause (for example a larger or adaptive window with the server's queue limit to match; an old server that
   refuses above 128 must still work).
3. A match must not suffer: keep the quarter rate during a match and channel 2; check the re-send rule with the new window.
4. Repeat `scripts/Test-UpdateRelease.ps1` and a run with simulated latency; numbers before and after.

## Do not
- Do not change the messages' layout or raise the default server limit.

## Verify
`python scripts/task.py test Game.Update.Tests "PackageDownloader"` and `python scripts/task.py test Game.Net.Tests "UpdateTransfer|UpdateSmoke"`:
all pass. `scripts/Test-UpdateRelease.ps1`: `UPDATE RELEASE ok` with the rate near 4 MB/s.

## Done when
- [ ] The cause is measured; before and after numbers on localhost and at 50 ms.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E30.s: …`.
