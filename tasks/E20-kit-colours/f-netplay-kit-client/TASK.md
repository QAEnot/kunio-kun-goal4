---
id: E20.f
title: "Netplay kits in the client and the hosts: clash rule, captain's picker, Start.Kits drawn"
status: done
estimate: 45m
depends: E20.e, E20.d, E5.m, E5.l
scope: godot/Scripts/Net/; godot/Scripts/Boot/MatchKitChoice.cs; src/Game.Server/; data/text/; tests/Game.Net.Tests/; tasks/E20-kit-colours/f-netplay-kit-client/
owner:
assignee: claude
needs: 
---

# E20.f Netplay kits in the client and the hosts

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
In a network game a captain chooses their side's kit in Tactics, both hosts apply the clash rule, and every client draws the
kits the server sent in Start.

## Context
E20.e put `MatchKits` into LobbyState and Start and MenuEdit 3 "kit" into the lobby, with the clash rule as a delegate
(`ServerOptions.KitRule`, `KitRules.Classic`). Nobody sets the delegate, the E5.m lobby has no kit choice and `NetMatchRunner` does
not draw `Start.Kits` (E20.e NOTES "Not done").

## Read first
- `tasks/E20-kit-colours/e-netplay-kits/NOTES.md`; `docs/NETPLAY.md` §3 Kits, §5 MenuEdit 3.
- `godot/Scripts/Boot/MatchKitChoice.cs` (offline kits, E20.d) and how the offline match gives them to `PpuFrameSource`.
- `godot/Scripts/Net/NetSession.cs` (`StartHost`), `LobbyScreen.cs`, `NetMatchRunner.cs`; `src/Game.Server/HostCommand.cs`.

## Steps
1. Hosts: `KitRule = KitRules.Classic(rom, palette, team kits)` in the in-client host (from `KunioSession`) and the dedicated server
   (from its pack; without a palette or kits: no rule, logged).
2. Lobby (Tactics): for the own side's captain a kit list of the own team (names from the packs) that sends MenuEdit 3; every
   client shows both sides' kit names from LobbyState.
3. NetMatchRunner: draw `Start.Kits` (the same path as the offline match).
4. Smoke: `--smoke-netplay` picks a non-default kit when the pack has one and prints the kits; NOTES with numbers.

## Do not
- Do not edit files outside `scope:`; do not put kits into the gameplay hash or `MatchConfig`.

## Verify
```
python scripts/task.py test Game.Net.Tests "Lobby|Message"
```
Expected: all pass; the netplay smoke still shows `hashes-equal`.

## Done when
- [x] Captains choose kits in a network game, the hosts apply the clash rule, and the match draws `Start.Kits`.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.f: …`.
