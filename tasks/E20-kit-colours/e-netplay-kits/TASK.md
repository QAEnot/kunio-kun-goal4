---
id: E20.e
title: Netplay: match kits in LobbyState and Start, captain MenuEdit "kit"
status: todo
estimate: 60m
depends: E20.c, E5.c, E5.e
scope: src/Game.Net/; tests/Game.Net.Tests/; docs/NETPLAY.md; tasks/E20-kit-colours/e-netplay-kits/
owner:
assignee: claude
needs: 
---

# E20.e Netplay: match kits in LobbyState and Start, captain MenuEdit "kit"

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The lobby shares the match kits: a captain's MenuEdit "kit" (name + 64 bytes) for their side; the server applies the clash rule and sends `MatchKits` in LobbyState and Start.

## Context
E20.a NOTES §2, §4. Colours travel, not only names, so peers with other packs draw the same kits.

## Read first
- `tasks/E20-kit-colours/a-design/NOTES.md` §2, §4.
- `docs/NETPLAY.md` §3 (LobbyState 0x10, MenuEdit, Start 0x14), §5.

## Steps
1. LobbyState and Start: `MatchKits` after `Ser`; MenuEdit action "kit" (side, name, 64 bytes), only from that side's captain.
2. Server: validate by the `MatchKits.Read` rules, apply `KitClash.Resolve`, bump the revision.
3. docs/NETPLAY.md: the new fields and sizes; tests for the messages and the lobby rules.

## Do not
- Do not edit files outside `scope:`.
- Do not put kits into the gameplay hash or into `MatchConfig`.

## Verify
```
python scripts/task.py test Game.Net.Tests "Lobby|Message"
```
Expected: all pass.

## Done when
- [ ] The lobby shares the match kits: a captain's MenuEdit "kit" (name + 64 bytes) for their side; the server applies the clash rule and sends `MatchKits` in LobbyState and Start.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E20.e: …`.
