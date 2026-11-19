# E5.a notes

## Files
- `docs/NETPLAY.md` (new): protocol 1 — model, transport, 16 messages with binary layouts and sizes, handshake,
  lobby/start, timing (server step clock, deadline, clock sync, lead, input delay, rollback window), client
  simulation and rollback, rendering and audio under rollback, desync/resync, leave/reconnect/spectators, server modes.
- `tasks/E5-netplay/b-transport` … `n-audio-rollback`: 13 leaves (`deferred`, unassigned), `GROUP.md` order.

## Decisions (with reasons)
- **12 slot bytes on the wire from the start**, mapped to Core input by a mode adapter (classic: 4 NES pads assigned
  to slots): E6 (12 humans) then changes only the adapter, not the protocol.
- **Server simulates and confirms at a deadline** (due + 1 step): a late player never stalls the others; his slot
  gets the prediction for that step.
- **Input delay 0 or 1 step** by RTT ≤ 80 ms and jitter ≤ 15 ms with 2 s hysteresis; **rollback window 4 steps** and
  hold beyond it (never an unbounded rollback).
- **Predicted audio**: sounds from the first simulation of a step, silent re-simulation, register state fixed after a
  rollback. Confirmed-only audio would delay every sound by d + RTT/2 (≈ 50–100 ms); the cost is a rare doubled or
  missing effect inside 200 ms. To be measured (E5.n).
- **No LiteNetLib connection key** (sent in clear); HMAC-SHA256 challenge/response with mutual proof and domain
  strings; key bytes = SHA-256 of the typed key. No encryption in protocol 1 (inputs are not secret).
- **Same `ServerCore` for dedicated and in-client host**; the host joins its own server over loopback.
- **Leaves deferred**: the milestone order is fixed (M1 first); `--ready` does not offer them to either agent.

## Verification
- `python scripts/tasks.py --check`: no warning; `--ready` shows no E5 leaf except E5.a itself before this commit.
- Self-review against the card's step list: messages (hello/challenge/auth, lobby, input with redundancy, confirmed
  with hash every K = 20, resync, ping, leave/reconnect) §3; timing §6; server modes §10; rendering/audio §7; leaves
  for transport, messages, auth, lobby, arbiter, rollback with simulated latency/loss, CLI + Dockerfile, Godot
  screens, desync, reconnect, plus timing and audio.

## Open questions
- `ClassicMatchOptions` wire format waits for E3 (Start may carry a development capture state until then).
- NAT traversal / relay: not planned (requirement is IP + key).

## Handoff
- E6.a: the 12-player design plugs into the mode adapter (`docs/NETPLAY.md` §1).
- Coordinator at M2: set the E5 leaves to `todo` and assign them (ASSIGNMENTS.md).
