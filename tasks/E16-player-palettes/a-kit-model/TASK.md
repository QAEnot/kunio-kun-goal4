---
id: E16.a
title: Kit colour model and per-object RGB palettes in the modern view
status: todo
estimate: 60m
depends: E11.c
scope: src/Game.Content/Kits/; src/Game.Presentation/Modern/SpritePalettes.cs; tests/Game.Presentation.Tests/KitTests.cs; E16-player-palettes/a-kit-model/
owner:
assignee: claude
needs: rom
---

# E16.a Kit colour model and per-object RGB palettes in the modern view

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A team kit is up to 8 RGB colours with roles (skin, hair, shirt, shorts, socks, …). The modern view colours each object from its team's kit. The default kits reproduce today's NES colours exactly.

## Context
`SpriteLayer` (E11.c) knows each sprite's object and palette. Kits go into the pack (`kits/*.json`) and later into mods (E7).

## Read first
- E11.c; `docs/CONTENT_PACKS.md`.

## Steps
1. Model + JSON; mapping of the 3 NES sprite colours to kit roles per team; a test that default kits give pixel-identical frames.

## Do not
- Do not change Core.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] Default kits pixel-identical; model documented.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E16.a: …`.
