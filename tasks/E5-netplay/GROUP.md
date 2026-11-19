---
id: E5
title: Netplay up to 12 players (dedicated Linux server and host in the client)
depends: 
---

# E5. Netplay

Milestone M2. Decided architecture (research 2026-11-19, docs/EXECUTION_PLAN.md):

- Star topology: every client connects to a server, either the dedicated Linux server (`src/Game.Server`, .NET 8,
  Docker/systemd) or a host started inside a Godot client. Connection by IP + room key; the dedicated server has an
  IP allowlist. The key is never sent: HMAC challenge/response.
- Deterministic rollback with a server-side input arbiter. The game polls pads once per logic step (3 frames = 50 ms),
  so the netcode works in steps (20 Hz).
  - Local input is applied at once.
  - Remote inputs are predicted (repeat the last one) and corrected by rollback.
  - The server fixes each step's inputs; a late input is replaced by the prediction, so no player stalls the others.
- Adaptive input delay of 0-1 step, rollback window up to 4 steps. A snapshot is the 2 KiB RAM (cheap).
- UDP via LiteNetLib (MIT). Every packet carries the unacknowledged inputs (redundancy instead of retransmits).
  State hashes on confirmed steps; on desync the server sends the state.
- Every peer must load the same content pack (pack hash compared in the lobby).
