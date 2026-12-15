---
id: E25.m
title: The server confirms a step as soon as every active human's input is in
status: ready
estimate: 60m
depends: E25.l
scope: src/Game.Net/Server/ServerCore.cs; tests/Game.Net.Tests/Server/ServerCoreTests.cs; docs/NETPLAY.md; tasks/E25-review-fixes/m-early-confirm/
owner:
assignee: claude
needs: 
---

# E25.m The server confirms a step as soon as every active human's input is in

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
E25.l: the server confirms step k only at due(k) + D, though the inputs of every human usually arrive one or two steps earlier;
every step of that wait is one more step of mispredicted picture on every client (rollback depth 2.5 at RTT 40, 3+ at RTT 117).
Step k is confirmed as soon as every active human holding a number has sent its input for k (at most 3 steps ahead of the deadline
clock); the deadline stays the limit for a missing input. Ping keeps reporting the deadline clock's step (the clients' lead control
must not chase the early confirmations).

## Verify
```
python scripts/task.py test Game.Net.Tests "ServerCoreTests|NetplaySimulationTests|NetplayStressTests|ReconnectTests|ResyncTests"
```

## Done when
- [ ] Tests pass; stress numbers before/after in `NOTES.md`; NETPLAY.md §6 updated.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.m: …`.
