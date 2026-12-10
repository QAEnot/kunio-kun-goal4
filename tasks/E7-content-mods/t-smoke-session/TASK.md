---
id: E7.t
title: Smoke TEAM EDITOR restores the whole session after the editor reloads content
status: todo
estimate: 10m
depends: E7.s
scope: godot/Scripts/Boot/RomPicker.cs; tasks/E7-content-mods/t-smoke-session/
owner: claude
assignee: claude
---

# E7.t Smoke TEAM EDITOR restores the session

## Goal
The editor's save reloads content through `KunioSession.UsePack` (Prg, Rom, RomPath, SourceName); the smoke restored only
`Content`, so the later smoke lines named the smoke mod in the source. Restore all of them.

## Done when
- [ ] The final smoke line names only the base pack.
