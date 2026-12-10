---
id: E7.u
title: Team art: T358 heads, colours and emblem of a mod team (format, loader, renderer)
status: todo
estimate: 60m
depends: E7.f, E7.g
scope: src/Game.Core/Sprites/; src/Game.Content/; src/Game.Presentation/Modern/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E7-content-mods/u-team-art/
owner:
assignee: claude
needs: rom
---

# E7.u Team art: format, loader, renderer

Before you start: read `research/notes/GRAPHICS_PACKS.md`, `research/notes/SPRITE_TEMPLATE.md`.

## Goal
A mod team's `art` file (kind `team-art`) gives each character its own heads (8 KiB of T358 tiles) and five colours and the team
its emblem; the new modes draw them on every screen that draws the team's players or emblem; the PNG template can be exported
and imported (SPRITE_TEMPLATE.md).

## Context
Part of E7 order step 8 (graphics); custom teams play only in the new modes, drawn by the T358 image.

## Read first
- `src/Game.Core/Sprites/T358SpriteImage.cs`, `src/Game.Presentation/Modern/T358Players.cs`.

## Steps
1. `TeamArt` (Core, engine-free): parse/write, from the classic image (a team's current art), template PNG export/import with
   conflict report.
2. Loader: `art.file` of §3.5, presentation hash.
3. Presentation: per-side art in `T358Players` (heads, colours), versus emblem, locker room, team select.

## Do not
- No ROM-derived images in the repository.

## Verify
```
python scripts/task.py test Game.Content.Tests "TeamArt"
```

## Done when
- [ ] A mod team with art shows its heads and emblem in a match and on the screens; classic teams unchanged.
