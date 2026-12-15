---
id: E27.g
title: Custom supers in mods: super files, art PNG, character refs, registry, hashes, ModWriter
status: todo
estimate: 60m
depends: E27.f
scope: src/Game.Content/; tests/Game.Content.Tests/; docs/CONTENT_PACKS.md; godot/Scripts/Boot/KunioSession.cs; tasks/E27-editor-review/g-super-loader/
owner:
assignee: claude
needs: rom
---

# E27.g Custom supers loader

Before you start: read `docs/CONTENT_PACKS.md` §3.5, §3.6 "Custom supers", §6; `src/Game.Content/Teams/TeamFile.cs`, `TeamRegistry.cs`,
`src/Game.Content/Packs/ModWriter.cs`.

## Goal
Kind `super` (format 2) loads from mods into a super registry (validated ranges; refs `<pack>/<id>`); a team's character may name one
(`"super": {"ref": ..., "power": n}`); `MatchRecords` give Core the two sides' custom supers (E27.f); the gameplay hash covers super files,
the presentation hash their art; `ModWriter` saves and deletes super files and their PNG.

## Steps
1. `SuperFile.Parse` (format 2), errors per §3.6; manifest kind `super`; art PNG checked (size = layout, indices 0-15, 253/254).
2. Registry: supers by stable id; team characters' refs resolved at load (`UnknownSuper`).
3. Match: the custom supers of both teams handed to Core with the records.
4. `ModWriter.SaveSuper/DeleteSuper` (a super used by a team cannot be deleted: refused).
5. Tests: a mod with a custom super loads, its team's record names the allocated id, hash changes; bad files refused per error.

## Verify
`python scripts/task.py test Game.Content.Tests "Super|TeamRegistry|ContentPack"`.
