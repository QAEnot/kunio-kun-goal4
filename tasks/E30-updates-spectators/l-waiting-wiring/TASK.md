---
id: E30.l
title: "Client: show the waiting screen where players wait"
status: done
estimate: 60m
depends: E30.d, E30.e
scope: godot/Scripts/Net/; godot/Scripts/Ui/; data/text/; tasks/E30-updates-spectators/l-waiting-wiring/
owner:
needs:
---

# E30.l Client: show the waiting screen where players wait

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Whoever only waits sees E30.e's animated waiting screen (`WaitingView`: locker room figures left and mirrored right, the ball
rolling in place, «Команды в раздевалках делают что то важное») instead of the captains' read-only screens: a non-captain (and a
spectator) in team select and in the locker room, a held half break, the wait for the start; mod downloads show its progress line.

## Context
- docs/UPDATES.md §6 (developer 2026-12-16): the screen is shown to whoever waits: a non-captain in team select and in the locker
  room, a held break, the wait for the start, info spectators (E30.j), downloads.
- E30.e built `WaitingView` / `WaitingScreen` / `WaitingLayout` but wired nothing (its NOTES.md "Handoff"); E30.d added the
  spectator role (`NetClient.IsSpectator`), so a spectator is one more "non-captain".
- Today: `NetTeamSelectView` drives `TeamSelectScreen.UseNet(-1, …)` read-only for non-captains; `NetLockerView` shows
  `net.locker_watch` «Ждём капитанов» when `!_captain`; `NetMatchRunner.ShowBreak` creates `NetLockerView { InBreak = true }` or
  the `RoomInfoView` wait (`BreakWait`, with the vote) for non-captains; `NetSession.Download` (E7.w `ModDownload`) has
  `Received` / `Total` but nothing on screen.
- E30.h (client update download) reuses the same progress line later.

## Read first
- `tasks/E30-updates-spectators/e-waiting-screen/NOTES.md` ("Handoff": the hooks and the text ids).
- `godot/Scripts/Ui/Screens/WaitingView.cs` (`Left`/`Right`, `WaitingView.Figures(config, team, kit)`, `Message`, `Progress`).
- `godot/Scripts/Net/LobbyScreen.cs` (`ShowOverlay`: Teams, Locker), `NetTeamSelectView.cs`, `NetLockerView.cs`,
  `NetMatchRunner.cs` (`ShowBreak`), `BreakWait.cs`, `NetSession.cs` (`Download`).

## Steps
1. `data/text/ru.json`, `data/text/en.json`: `wait.locker` («Команды в раздевалках делают что то важное» / "The teams are doing
   something important in the locker rooms") and `wait.progress` («Загрузка {0} / {1} МБ» / "Loading {0} / {1} MB"); the screen
   takes them instead of `WaitingLayout.DefaultMessage/DefaultProgress`.
2. `LobbyScreen.ShowOverlay`: in Team select and Tactics a client that is not a captain (`HumanNumber == 0`, a spectator, or a
   slot without `Captain`) gets `new WaitingView { Left = WaitingView.Figures(config, host, lobby.Pick(host)), Right =
   WaitingView.Figures(config, host ^ 1, lobby.Pick(host ^ 1)) }` instead of `NetTeamSelectView` / `NetLockerView` (the Leave and
   E30.d's role buttons stay in the corner). A non-captain still readies in Tactics: today `NetWishes.Tick` (ticked by
   `LobbyScreen`, not by the view) sends it; keep `_wishes` ticking whatever view is shown.
3. `NetMatchRunner.ShowBreak`: a non-captain's (and a ready captain's) held break shows the waiting screen; the break vote
   (`BreakWait.Vote`, humans only) and Leave stay reachable (e.g. the waiting screen's message line plus the existing buttons, or
   the RoomInfoView over a key); keep `NetSmoke`'s break path working.
4. The wait for the start (Tactics, everybody ready, the host has not started yet): the waiting screen for everybody but the host.
5. Mod downloads: while `NetSession.Download` runs, the lobby shows the waiting screen with `Progress = (Received, Total)` and
   `Message` = the mod download text.
6. `NetSmoke`: count the frames the waiting screen was shown to a non-captain (the line gets `waiting=ok N`) and, with
   `KUNIO_SCREENSHOTS`, save `e30l-waiting.png`.

## Do not
- Do not edit files outside `scope:` (the server, `src/Game.Net/`, `src/Game.Presentation/` are read only here).
- Do not change `WaitingLayout`'s layout or the ball's frames (E30.e, tested).
- Do not remove the captains' screens: captains keep team select and the locker room.

## Verify
`python scripts/task.py test Game.Presentation.Tests "WaitingScreen"` (12 pass), `dotnet build godot/Kunio.Client.csproj` (0 errors),
and the netplay smoke (`--smoke-pack <pack> --smoke-netplay`): `KUNIO SMOKE NETPLAY hashes-equal … spectator=ok … waiting=ok N`.

## Done when
- [x] The goal holds; tests pass; the smoke line has `waiting=ok`.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E30.l: …`.
