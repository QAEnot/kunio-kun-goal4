---
id: E25.o
title: Input and Confirmed are sent again half a step later (one lost packet costs half a step)
status: ready
estimate: 60m
depends: E25.n
scope: src/Game.Net/Client/MatchClient.cs; src/Game.Net/Server/ServerCore.cs; tests/Game.Net.Tests/Server/ServerCoreTests.cs; tests/Game.Net.Tests/Client/; docs/NETPLAY.md; tasks/E25-review-fixes/o-half-step-resend/
owner:
assignee: claude
needs: 
---

# E25.o Input and Confirmed again half a step later

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
E25.m: at RTT 117 with loss every lost Input is late (the lead's margin, about 42 ms, is shorter than the 50 ms to the next
Input), 211 late inputs in 100 s; a lost Confirmed delays the client's confirmed edge a whole step. Both are redundant already
(every Input repeats the unconfirmed inputs, every Confirmed the last 8 steps): send each once more half a step (25 ms) after it
went out, when nothing newer went out meanwhile. Bandwidth: Input about +16 B × 20/s up, Confirmed +120 B × 20/s per client down.

## Verify
```
python scripts/task.py test Game.Net.Tests "ServerCoreTests|MatchClientTests|NetplaySimulationTests|NetplayStressTests|ReconnectTests|ResyncTests"
```

## Done when
- [ ] Tests pass; stress numbers before/after in `NOTES.md`; NETPLAY.md updated.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.o: …`.
