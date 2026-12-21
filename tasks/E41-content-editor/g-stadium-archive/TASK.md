---
id: E41.g
title: Share complete custom stadiums in portable archives
status: done
estimate: 55m
depends: E41.f
scope: src/Game.Content/; tests/Game.Content.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E41-content-editor/g-stadium-archive/
owner:
assignee: codex
needs:
---

## Goal
Export and import one portable stadium including custom music.
## Context
Developer approved the sharing follow-up to E41.f.
## Read first
StadiumFile, MusicLibrary, StadiumEditor and match music selection.
## Steps
1. Add bounded ZIP handling, dependency resolution and non-destructive installation.
2. Connect editor controls, confirmation and refresh.
3. Test round trips, conflicts and rejected archives, document format and verify Windows build.
## Do not
Change network transfers or gameplay. Keep local assets outside Git.
## Verify
- python scripts/task.py test Game.Content.Tests "Stadium|MusicLibrary"
- Godot smoke
## Done when
- [x] A clean library can open an animated stadium with its music from one archive.
