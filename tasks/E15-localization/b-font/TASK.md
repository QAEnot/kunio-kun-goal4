---
id: E15.b
title: Pixel font with Latin and Cyrillic
status: done
estimate: 60m
depends: E15.a
scope: src/Game.Content/Text/PixelFont.cs; tools/; docs/CONTENT_PACKS.md; E15-localization/b-font/
owner:
assignee: claude
needs: 
---

# E15.b Pixel font with Latin and Cyrillic

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
An 8×8 pixel font (the game's style) with Latin, Cyrillic, digits and the symbols of the screens, delivered in the content pack.

## Context
Developer, 2026-11-25: the font is taken from T358. Like the classic pack, it is extracted locally from the developer's T358 ROM by the pack builder and never committed.

## Read first
- E12.a notes (where T358 keeps its font).

## Steps
1. Find the T358 font tiles (E12.a/b) and the character → tile mapping of its Russian text.
2. Pack builder step: extract the font from the T358 ROM into the local pack (`font/`), with the ROM's hash checked; a glyph coverage test (Latin, Cyrillic, digits, the screens' symbols).

## Do not
- Do not commit glyphs taken from a ROM.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Font covers both alphabets; coverage test passes.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E15.b: …`.
