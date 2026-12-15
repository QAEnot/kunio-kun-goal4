---
id: E25.q
title: Netplay half-time break on the game's locker room (captains' Тактика and В игру; the others watch)
status: done
estimate: 90m
depends: E25.o
scope: godot/Scripts/Net/NetMatchRunner.cs; godot/Scripts/Net/NetLockerView.cs; godot/Scripts/Net/NetTacticsView.cs; godot/Scripts/Net/NetWishes.cs; src/Game.Net/Lobby/Lobby.cs; src/Game.Net/Server/ServerCore.cs; tests/Game.Net.Tests/Server/; tests/Game.Net.Tests/Lobby/; data/text/; docs/NETPLAY.md; tasks/E25-review-fixes/q-net-break-locker/
owner:
assignee: claude
needs:
---

# E25.q Netplay half-time break on the game's locker room

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In a network match the held half break shows the game's locker room (`LockerRoomScreen`, the half from `$0559` + 1) instead of
the Godot button panel: a captain steers it with the own pad (Тактика edits the side's line-up through MenuEdit 5, В игру sends
CommandRequest EndBreak); others watch "waiting for the captains". The captains' break readiness reaches every client (the slot's
Ready flag in LobbyState while the break is open), so the screen can say who is ready.

## Context
Developer's review 2026-12-15: "no locker room between halves" in netplay. The server already holds the break, accepts Lineup
edits in it and EndBreak requests (`ServerCore.OnCommandRequest`, `HoldBreak`); `NetMatchRunner.BuildBreakPanel` shows Godot
buttons. The pre-match Tactics phase already uses the locker room (`NetLockerView`, E20.m).

## Steps
1. Lobby: `MarkBreakReady(number)` sets the slot's ready flag while `BreakOpen`; opening/closing the break clears the flags.
   ServerCore's EndBreak request calls it. Test in `tests/Game.Net.Tests/Server/`.
2. NetWishes: in Match with the break open, a captain's line-up wish goes out as MenuEdit 5 and the ready wish as EndBreak.
3. NetLockerView: `Half` and `InBreak`; in a break only Тактика and В игру (no Форма: one kit per match), Tactics closed once ready.
4. NetMatchRunner: the overlay (locker / tactics) while `InHeldBreak`; removed when the break ends (pads re-armed, menu tune stopped).
   The vote buttons stay until E25.r.

## Do not
- No kits or music in the break (E25.s does the music); no Weather / Information (they are scene changes offline).

## Verify
`python scripts/task.py test Game.Net.Tests "ServerCoreTests|LobbyTests|BreakVote"`; client build and smoke by `finish`.

## Done when
- [ ] The locker room appears in a held break; ready captains are shown; the break ends with the edited line-ups.
- [ ] `NOTES.md` written; NETPLAY.md §8/§10 updated.
