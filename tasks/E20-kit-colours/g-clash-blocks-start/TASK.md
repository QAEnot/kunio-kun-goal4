---
id: E20.g
title: A kit clash blocks the match start and tells the captain to change the kit
status: todo
estimate: 60m
depends: E20.f, E19.j
scope: src/Game.Presentation/Modern/; src/Game.Net/; godot/Scripts/Boot/; godot/Scripts/Ui/Screens/; godot/Scripts/Net/; data/text/; docs/NETPLAY.md; tests/; tasks/E20-kit-colours/g-clash-blocks-start/
owner:
assignee: claude
needs: rom
---

# E20.g A kit clash blocks the match start and tells the captain to change the kit

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
When the two sides' kits clash, the match does not start and the screen says plainly that a kit has to be changed;
the automatic change of the guest side (second kit or darkened, E20.a §3) is no longer applied to sides chosen by
humans.

## Context
Developer, 2026-12-09, answer to the open question of E20.d: "on a kit colour clash the game does not start and makes
it clear that the colour must be changed". Replaces E20.a answer 3 (the guest changes automatically). The clash test
itself (shirts, every RGB channel < 48) stays. Today: offline `MatchKitChoice.Build` → `KitClash.Resolve`
(godot/Scripts/Boot/MatchKitChoice.cs), netplay `ServerOptions.KitRule` / `MatchKitChoice.NetRule` and
`KitRules.Classic` on the server.

Open point (ask the developer if unclear): a side without a human captain (AI) cannot choose. Proposed: an AI side still
takes its first non-clashing kit automatically; the block applies when both sides' kits were chosen by humans, or when
a human's choice clashes and the AI side has no kit left.

## Read first
- `tasks/E20-kit-colours/a-design/NOTES.md` §3-4; E20.d, E20.e, E20.f NOTES.
- `docs/NETPLAY.md` §3/§5 (MenuEdit Kit, LobbyState, Start).

## Steps
1. Presentation: `KitClash` reports the clash (which sides) without changing a human-chosen kit; tests.
2. Offline: the locker room's "start" with a clash stays on the screen with a message (RU/EN) naming the side to
   change, and moves the cursor to the "Kit" item.
3. Netplay: the server refuses Start while the kits clash (reason in LobbyState); the lobby shows the message to both
   captains; NETPLAY doc updated.
4. Smoke: offline clash refused then accepted after a change; netplay smoke forces a clash, sees the refusal, changes
   the kit, starts.

## Do not
- Do not edit files outside `scope:`.
- Do not put kits into the gameplay hash or into `MatchConfig`.

## Verify
```
python scripts/task.py test Game.Presentation.Tests "KitClash"
./scripts/Test-GodotClient.ps1 -Flow
```
Expected: tests pass; `KUNIO SMOKE OK`; the clash case is refused with the message, then starts after the change.

## Done when
- [ ] When the two sides' kits clash, the match does not start and the screen says plainly that a kit has to be changed; the automatic change of the guest side is no longer applied to sides chosen by humans.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E20.g: …`.
