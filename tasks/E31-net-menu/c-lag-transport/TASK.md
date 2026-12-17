---
id: E31.c
title: "LagTransport: an ITransport wrapper with ping, jitter and loss changeable at run time"
status: done
estimate: 60m
depends:
scope: src/Game.Net/Transport/LagTransport.cs; tests/Game.Net.Tests/Transport/; tasks/E31-net-menu/c-lag-transport/
assignee: claude
owner:
needs:
---

# E31.c LagTransport

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
`LagTransport : ITransport` wraps another transport (the debug bots' `LiteNetTransport` client) and adds, both ways, a one-way
delay of ping/2 ± jitter and a loss chance, all changeable while connected (`Set(pingMs, jitterMs, lossPercent)`).

## Rules
- Unreliable channel: a lost packet is dropped; delayed packets may reorder (jitter).
- Reliable and Bulk channels keep their guarantees: never dropped; a "lost" one is delayed by one more round trip (the
  retransmit the real link would make); order of the Reliable channel kept (a packet is never delivered before an earlier one).
- Connected/Disconnected are passed on at once (no delay). `RoundTripMs` = inner + ping.
- A clock (`Func<long>` ms) and a seed are injected; `Poll` delivers what is due, `Send` queues outgoing packets and flushes
  the due ones on `Poll`.

## Steps
1. `src/Game.Net/Transport/LagTransport.cs` with the rules above.
2. Tests `LagTransportTests` over `MemoryTransport`: delay both ways, loss ratio on Unreliable within a tolerance for a fixed
   seed, Reliable never lost and in order, settings changed while connected, zero settings pass through unchanged.

## Done when
- [ ] Tests pass; `NOTES.md` written; `status: done`.
