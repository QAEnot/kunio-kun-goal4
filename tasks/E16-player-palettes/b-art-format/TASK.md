---
id: E16.b
title: Sprite art with more than 3 colours: format and renderer support
status: todo
estimate: 60m
depends: E16.a, E15.b, E14.f
scope: src/Game.Presentation/Modern/SpriteSheets.cs; tests/Game.Presentation.Tests/SpriteSheetTests.cs; docs/CONTENT_PACKS.md; E16-player-palettes/b-art-format/
owner:
assignee: claude
needs: 
---

# E16.b Sprite art with more than 3 colours: format and renderer support

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The pack can carry sprite sheets with up to 8 colour roles per pixel (e.g. 4 bpp indexed PNG). When present, the modern view uses them instead of the 2 bpp CHR. Without them it falls back to CHR + kit.

## Context
This is the foundation; drawing the art is a later content task.

## Read first
- E16.a.

## Steps
1. Format and loader; renderer path; a test with a synthetic 8-colour sheet.

## Do not
- Do not ship new art in this task.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] Format documented and tested.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E16.b: …`.
