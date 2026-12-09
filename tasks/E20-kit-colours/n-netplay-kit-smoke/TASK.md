---
id: E20.n
title: "Netplay smoke: two captains in clashing kits are refused, one changes, the match starts in the chosen kits"
status: done
estimate: 45m
depends: E20.m
scope: godot/Scripts/Net/NetSmoke.cs; godot/Scripts/Net/LobbyScreen.cs; godot/Scripts/Net/NetSession.cs; godot/Scripts/Ui/Screens/KitScreen.cs; godot/Scripts/Boot/; tasks/E20-kit-colours/n-netplay-kit-smoke/
owner:
assignee: claude
needs: rom
---

# E20.n Netplay kit smoke

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`--smoke-netplay` covers the kit flow end to end: two captains pick the same team and the same shirt, the server
refuses the move on, one captain changes the shirt, the match starts, and both clients draw the same kits (the picks).

## Read first
- `godot/Scripts/Net/NetSmoke.cs`; E20.k-m NOTES.

## Steps
1. Drive both clients through the net team select and locker room with a clash, the refusal, the change, the start.
2. Check both clients' `MatchKits` equal the picks; screenshots.

## Do not
- Do not edit files outside `scope:`.

## Verify
```
godot headless: --smoke-pack artifacts/packs/classic --smoke-netplay  (as E5.m NOTES)
```

## Done when
- [x] The clash case is refused, then starts after the change, both clients in the same kits.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.n: …`.
