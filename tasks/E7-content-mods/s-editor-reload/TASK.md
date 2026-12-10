---
id: E7.s
title: Team editor - a save succeeds while another mod of the folder is broken
status: todo
estimate: 20m
depends: E7.l
scope: godot/Scripts/TeamEditor/; tasks/E7-content-mods/s-editor-reload/
owner: claude
assignee: claude
---

# E7.s Team editor: save with a broken mod next to it

## Goal
After a save or a delete the editor loads the content again; a broken mod elsewhere in the folder made the save report a failure
(smoke TEAM EDITOR failed after E7.l's merge). Success = the saved team is in the registry (a deleted one is not); skipped mods are
still named in the status line.

## Done when
- [ ] Smoke TEAM EDITOR passes with the broken mod in its folder.
