---
id: E30.a
title: "Design: updates through the server, spectator role, waiting screens"
status: todo
estimate: 60m
depends:
scope: docs/UPDATES.md; docs/DECISIONS.md; tasks/E30-updates-spectators/
owner:
assignee: claude
needs: user
---

# E30.a Design: updates, spectators, waiting screens

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
The developer's answers to the open points below are recorded; `docs/UPDATES.md` specifies the update path (version layers,
frozen handshake floor, UpdateOffer, signed package, transfer, updater), the spectator role and the info
spectator; the leaves E30.b-k exist as cards with the decided content.

## Context
E30 GROUP.md "Proposal". Protocol 7 is taken by E29.i (ServerNotice); this epic's protocol change goes after it (8, or folded into 7
if E29.i is not merged yet: decide with the board).

## Read first
- `tasks/E30-updates-spectators/GROUP.md`; `docs/NETPLAY.md` §3, §4, §5 (Mods), §10 (spectators); `src/Game.Net/Auth/ServerHandshake.cs`,
  `ClientHandshake.cs`, `Mods/ModTransfer.cs`; `scripts/Build-Release.ps1`, `scripts/Export-Client.ps1`, `docs/BUILD.md`.

## Steps
1. The developer answered six of the seven points on 2026-12-16 (GROUP.md "Developer's answers"). Point 3 (signing) got a direction,
   not a scheme: no single vendor, the game belongs to the community, safe but simple UX. Proposed (agree with the developer):
   publishers = keys; the community publisher is a set of maintainers' keys with a threshold (k of n, TUF-style root that rotates
   by the same threshold); game servers are mirrors only (hash + signature checked, they can never alter code); forks are other
   publishers installed side by side after a one-time explicit trust; builds from the public repo by CI, reproducible where
   possible; mods stay data only (a whitelist of file kinds, never Godot resources, assemblies or scripts). Get the developer's
   choices (maintainers, threshold, fork trust, CI) before writing the transfer and updater parts.
2. Record the signing answer in docs/DECISIONS.md (the E30 line) and the full text in this card's NOTES.md.
3. Write docs/UPDATES.md (components as separate packages, versions side by side, the extensible RoomInfo, the waiting screen;
   the NETPLAY.md changes are written by E30.b); measure the client package size (`scripts/Export-Client.ps1`) and estimate
   the transfer time at 1-5 MB/s over LiteNet.
4. Create or rewrite the cards E30.b-k accordingly (≤ 60 m each).

## Do not
- No code.

## Verify
`python scripts/tasks.py --check` passes.

## Done when
- [ ] Answers recorded; docs written; cards created; committed with `E30.a: …`.
