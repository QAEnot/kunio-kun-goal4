---
id: E5.a
title: Netplay protocol and timing specification, split into leaves
status: todo
estimate: 60m
depends: 
scope: docs/NETPLAY.md; tasks/E5-netplay/a-protocol-spec/
owner:
assignee: claude
needs: 
---

# E5.a Netplay protocol and timing specification, split into leaves

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`docs/NETPLAY.md` specifies the protocol and the rollback scheme completely enough to implement; and the E5 implementation leaves exist in card format (≤ 60 min each).

## Context
Architecture is fixed (E5 GROUP.md). Facts from the code: `ClassicMatch.Step(pads)` runs one step; `SaveState/LoadState` copy 2 KiB; `Hash()` gives a 64-bit state hash; the sound and the picture are produced from the confirmed or predicted state by the client only.

## Read first
- `tasks/E5-netplay/GROUP.md`, `src/Game.Core/ClassicMatch.cs`, `src/Game.Core/ClassicReplay.cs`, `src/Game.Server/Program.cs`
- LiteNetLib README (API: `NetManager`, `EventBasedNetListener`, delivery methods)

## Steps
1. Messages (binary layout, sizes): hello/challenge/auth with HMAC-SHA256 over a server nonce; lobby (slots 1..12,
   pad assignment, ready, pack hash, game version); input (step number, pad byte, redundant last N); confirmed step
   (server → all: step, 12 inputs, every K steps a state hash); resync (full 2 KiB state); ping/clock; leave/reconnect.
2. Timing: client clock sync, step scheduling at 60.0988/3 Hz, input delay selection rule (from RTT), rollback depth,
   what the server does with late inputs (deadline in steps), spectators.
3. Server modes: dedicated (command line: port, key, allowlist file, max players) and in-client host (same code as a
   library: move the server logic into `src/Game.Net`).
4. Rendering on rollback: the client renders the predicted state; audio is generated from confirmed steps only?
   (decide and justify: audio glitches vs latency).
5. Create the implementation leaves under `tasks/E5-netplay/` (transport wrapper, messages + serializer with tests, auth,
   lobby, server arbiter, client rollback core with deterministic tests using simulated latency/loss, dedicated server
   CLI + Dockerfile, Godot host/join screens, desync detection, reconnect) with dependencies.

## Do not
- No code in this leaf.

## Verify
```
python scripts/tasks.py --check
python scripts/tasks.py --ready
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E5.a: <summary>`.
