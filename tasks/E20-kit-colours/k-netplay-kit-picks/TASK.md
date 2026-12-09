---
id: E20.k
title: "Netplay protocol and server: kit picks (T358 table), AI random non-clashing, clash refuses ready and Start"
status: todo
estimate: 90m
depends: E20.g
scope: src/Game.Net/; src/Game.Server/; src/Game.Presentation/Modern/; godot/Scripts/Net/; godot/Scripts/Boot/; docs/NETPLAY.md; tests/Game.Net.Tests/; tests/Game.Presentation.Tests/; tasks/E20-kit-colours/k-netplay-kit-picks/
owner:
assignee: claude
needs: rom
---

# E20.k Netplay: kit picks in the protocol and on the server

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Netplay kits follow the offline rules (E20.h-g): a side's kit is a `KitPick` (field byte, keeper byte of T358's
table); a captain sends it in Team select and in Tactics; a side without humans gets a random non-clashing pick from
the server; two humans' clashing picks refuse the move to Tactics and Start, with the reason in LobbyState; no
automatic guest change.

## Context
Developer, 2026-12-09: "for netplay the flow must be the same as for local"; the server will be given the pack it
needs. Today (E20.e/f): MenuEdit 3 carries a named kit's 64 bytes, Tactics only; the server's `KitRules.Classic`
darkens the guest. The server's packs give `ResolvedContent.SpriteImage` (T358 image, the kit table) when the T358
pack is installed; without it the picks go out as chosen and no clash is checked (logged).

## Read first
- `docs/NETPLAY.md` §3 (LobbyState, Start, Kits), §5 (phases, MenuEdit 3); `src/Game.Net/Lobby/Lobby.cs` (kits,
  `CanStart`), `KitRules.cs`; `src/Game.Server/ServerKits.cs`; `godot/Scripts/Net/NetSession.cs`.
- `src/Game.Presentation/Modern/KitPick.cs`; E20.g NOTES (handoff).

## Steps
1. Wire: MenuEdit 3 = B config team, B field kit, B keeper kit (Team select after the side's pick, and Tactics, from
   that side's captain); LobbyState and Start carry the two picks (and a B "kit clash" reason); protocol version +1.
2. Lobby: picks reset when the lobby enters Team select (a human side starts from the default `KitPick.Default`;
   the client then sends its saved pick); a side without humans takes `RandomAgainst` (server seed) after both
   picks and again when a human's change clashes; two humans clashing: no Tactics, no Start, reason set.
3. Server: the kit table from `content.SpriteImage` (T358SpriteImage.Parse); none: no clash test.
4. Client: `MatchKits` from the picks (`KitPick.ToMatchKits`) for the match; NetSession rule removed.
5. Tests (Game.Net.Tests): payload checks, AI pick never clashes, clash refuses Tactics/Start, change clears it.
   NETPLAY.md updated.

## Do not
- Do not edit files outside `scope:`. Do not put kits into the gameplay hash or `MatchConfig`.

## Verify
```
python scripts/task.py test Game.Net.Tests "Lobby|Kit"
godot headless: --smoke-pack artifacts/packs/classic --smoke-netplay  (as E5.m NOTES)
```

## Done when
- [ ] Picks travel in the protocol, the AI side never clashes, a human clash refuses Tactics and Start with a reason.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E20.k: …`.
