---
id: E34.b
title: Reduce Mednafen traffic and support a dedicated room authority
status: done
estimate: 60m
depends: E34.a
scope: src/Game.Net/; src/Game.Server/; godot/Scripts/Net/; data/text/; tests/Game.Net.Tests/; tests/Game.Server.Tests/; docs/MEDNAFEN.ru.md; tasks/E34-mednafen/b-host/
assignee: codex
owner:
needs:
---

# E34.b Relay improvements

## Goal
Improve 6v6 performance, show relay diagnostics and keep the game alive when the first player leaves.

## Context
Mednafen broadcasts every private packet to the whole room. The developer requested improvements after the E34.a measurements.

## Read first
- docs/MEDNAFEN.ru.md and E34.a notes
- ServerCore, MednafenTransport, HostCommand and NetMatchRunner

## Steps
1. Share authenticated confirmation packets and measure bandwidth.
2. Show latency, rollbacks and late inputs in the existing HUD.
3. Add a dedicated authority, test departures and evaluate host migration.

## Do not
- Do not expose reconnect tokens or change direct UDP sessions.

## Verify
- Run Mednafen and host tests, local relay checks and client smoke.

## Done when
- [x] Protected 6v6 traffic drops and the dedicated authority survives player loss.
- [x] Tests, documentation and limitations are recorded.
