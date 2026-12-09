---
id: E24.a
title: "Design: the captains' draft in the lobby (rules, messages, protocol 3)"
status: done
estimate: 45m
depends: E20.n
scope: docs/NETPLAY.md; docs/DECISIONS.md; tasks/E24-lobby-draft/
owner:
assignee: claude
needs: 
---

# E24.a Design: the captains' draft in the lobby

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E24-lobby-draft/GROUP.md`.

## Goal
docs/NETPLAY.md §5 describes the Room phase as the captains' draft (GROUP.md) instead of human numbers taken by the
players, with the exact LobbyState fields and LobbyRequest actions of protocol 3.

## Context
Developer, 2026-12-09 (GROUP.md). Today the Room phase uses LobbyRequest 1/2 (take or leave a human number, odd/even =
team) and everyone's ready (E5.e, `Lobby.cs`). Team select (E20.l) and Tactics (E20.m) follow unchanged.

## Read first
- `docs/NETPLAY.md` §3 (messages), §5 (lobby), §10 (leave and return).
- `src/Game.Net/Lobby/Lobby.cs`, `LobbyMessages.cs`; `src/Game.Core/Flow/MatchConfig.cs` (`TeamLineup`).

## Steps
1. Before writing, ask the developer about the working assumptions of GROUP.md that are still open (positions incl. the
   keeper, handover = swap, who picks first, spectators, what Reset keeps), in one short list.
2. Write §5: draft rules, the order of the stages, how the placement becomes `MatchConfig` humans and the line-ups'
   controllers, leaves and joins during the draft.
3. §3: LobbyState (list order, captain per side, 2 x 6 positions, turn, selection per captain, ready per captain, reset
   request), LobbyRequest actions (select, place, return, give captaincy, ready / not ready, reset ask / answer), sizes.
4. DECISIONS.md line updated with the answers.

## Do not
- Do not edit files outside `scope:`. No code.

## Verify
Read-through: every step of GROUP.md maps to a message and a rule.

## Done when
- [x] NETPLAY.md §3 and §5 describe the draft and protocol 3.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E24.a: …`.
