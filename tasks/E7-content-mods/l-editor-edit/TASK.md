---
id: E7.l
title: Team editor editing - new team from a template, save as a mod, hide and delete
status: todo
estimate: 150m
depends: E7.q
scope: src/Game.Content/Teams/; src/Game.Content/Packs/; godot/Scripts/TeamEditor/; godot/Scripts/Boot/RomPicker.cs; data/text/; tests/Game.Content.Tests/Teams/; tasks/E7-content-mods/l-editor-edit/
owner: claude
assignee: claude
needs: rom
---

# E7.l Team editor: edit, new team from a template, save as a mod, hide and delete

Before you start: docs/CONTENT_PACKS.md §2, §3.5, §3.19; `TeamFile`, `TeamRegistry`, `ModSet`, `TeamEditorView` (E7.k, E7.q).

## Goal
The editor changes teams without hand-written JSON: a classic team is read-only (hide, or make a new team from it); a mod
team's fields, characters and supers are edited and saved back into its mod; a new team is saved into the editor's mod
(`mods/my-teams`); a mod team can be deleted (confirmation), any team hidden (`settings.HiddenTeams`).

## Steps
1. Content: `TeamDraft` (every §3.5 field of a registry team, names in both languages, template = the classic root for its art),
   `ToJson()` checked by `TeamFile.Parse`; `ModWriter.SaveTeam / DeleteTeam` (manifest created or updated: file entry, sha256,
   size, patch version bump; a mod folder left without files is removed).
2. Tests: draft of a classic team written and loaded back gives the same record; save, edit, delete through a temp mods folder.
3. Editor: editable controls for a mod team (spin boxes, check boxes, names, super pick by name with the preview), buttons
   New from template / Save / Hide-Show / Delete, reload of the registry after a change; wider layout (scroll) for 1024 px.
4. Smoke TEAM EDITOR: new team from Brazil saved, loaded, deleted.

## Done when
- [ ] A team made in the editor appears in team select after a restart; tests and smoke pass.
