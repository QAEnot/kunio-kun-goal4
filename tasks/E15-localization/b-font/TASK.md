---
id: E15.b
title: Pixel font with Latin and Cyrillic
status: todo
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
The T358 font is in the hack (private): it may be used only like the classic pack, built locally from the developer's ROM and never committed. Otherwise draw our own font. Decide with the developer.

## Read first
- E12.a notes (where T358 keeps its font).

## Steps
1. Ask the developer: our own font or one built locally from T358.
2. Implement the chosen source and the pack format (`font/`), with a glyph coverage test.

## Do not
- Do not commit glyphs taken from a ROM.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] Font covers both alphabets; coverage test passes.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E15.b: …`.
