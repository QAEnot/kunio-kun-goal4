---
id: E27.p
title: Super JSON with comments: how phases work and where the sprites come from
status: todo
estimate: 1h30m
depends: E27.h
scope: src/Game.Content/Teams/SuperFile.cs; src/Game.Content/Teams/SuperSheet.cs; src/Game.Content/Packs/ModWriter.cs; godot/Scripts/TeamEditor/SupersView.cs; godot/Scripts/Boot/RomPicker.cs; data/text/; docs/CONTENT_PACKS.md; tests/Game.Content.Tests/Teams/; tasks/E27-editor-review/p-super-json-comments/
owner:
assignee: claude
needs:
---

# E27.p Commented super JSON

## Goal
The developer (2026-12-16): make the export and import of supers clearer. The JSON should explain in comments how to use the
phases and where the sprite comes from: e.g. to add a new super, how would one know what to write in a look
`{ "frame": "$18", "mirrored": true, "spriteSet": "$01", "bank": "$0B" }` and the other structures.

## Plan
- The editor writes `//` comments (editor language, data/text) into both exports (format 1 classic, format 2 custom) and into the
  mod's saved super file: a header (what the file is, how to make a new super), and a note before every block and field.
- Readers skip comments (and trailing commas): `SuperFile.Parse` (pack loader), the editor's import, the smoke.
- The gameplay hash is of the parsed super, so comments do not change it.

## Verify
SuperFile/SuperSheet tests (commented files parse, values round-trip); client smoke (export → import of a commented file).
