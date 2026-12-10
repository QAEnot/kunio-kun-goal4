---
id: E7.q
title: Super preview in the team editor (trajectory from Core) and descriptive names of the supers
status: todo
estimate: 90m
depends: E7.k
scope: src/Game.Core/Shots/; src/Game.Content/Teams/; godot/Scripts/TeamEditor/; data/text/; tests/Game.Core.Tests/Shots/; research/notes/SHOT_DATA.md; tasks/E7-content-mods/q-super-preview/
owner: claude
assignee: claude
needs: rom
---

# E7.q Super preview in the team editor and descriptive names of the supers

Before you start: read `research/notes/SHOT_DATA.md` (§4 preview design), `research/notes/T358-SUPERS.md`.

## Goal
`ShotPreview` runs a super in Core (no separate model) and records the ball's path; the editor draws it (top and side view) for the
selected character's super; every super id 0-$30 gets a descriptive RU/EN name (developer: "назови сам"), shown in the sheet.

## Steps
1. `ShotPreview.Run(rom, rule, superId, ...)`: a scratch match with the ball shot by one player; ball X/Y/Z per frame until the shot ends.
2. Tests: each super id runs to its end; the classic team supers' paths differ from the generic shot's.
3. Editor: path drawing, chain (next ids) and timer kind; names `super.<id>` in text, research note table of names.

## Done when
- [ ] Preview drawn for every super; names in the sheet; tests pass.
