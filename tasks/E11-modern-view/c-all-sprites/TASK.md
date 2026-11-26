---
id: E11.c
title: All objects drawn every frame: no OAM limit, no rotation, no 8-per-line limit
status: todo
estimate: 60m
depends: E11.g
scope: src/Game.Presentation/Modern/SpriteLayer.cs; src/Game.Presentation/Port/ClassicSpriteOam.cs; tests/Game.Presentation.Tests/SpriteLayerTests.cs; E11-modern-view/c-all-sprites/
owner:
assignee: claude
needs: rom
---

# E11.c All objects drawn every frame: no OAM limit, no rotation, no 8-per-line limit

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`SpriteLayer` builds the sprites of every object for a given view rectangle, without the 64-sprite limit, the rotation or the 8-per-line limit. This removes the original flicker (developer's point 2).

## Context
The OAM builder (E11.a) culls to the 256-pixel window and rotates when over 64 sprites. A presentation-only re-run with a wider window and no limit gives every sprite each frame. Priority between objects follows the original order without rotation.

## Read first
- `research/notes/MODERN_VIEW.md`; the ported OAM builder in Core (found in E11.a).

## Steps
1. Refactor `ClassicSpriteOam` into a per-object emitter (entry type, 16-bit screen X/Y → sprite parts to a sink); the classic path keeps its 8-bit edge tests and 64 limit through it (`MODERN_VIEW.md` §3).
2. `public sealed class SpriteLayer { void Build(ReadOnlySpan<byte> ram, ClassicPrgRom rom, int viewX, int viewWidth); void Render(...); }`: takes Core's sprite list `$A1..` (under `ViewRule.Wide`, E11.g, it already holds every object visible in the 16:9 view), 16-bit positions against the view (`WideView`), the B20D depth order without the BF23 flicker, no 64 limit, parts cut at line 184. If the builder cannot express the wide view, rewrite it (developer, 2026-11-26).
3. Test 1: with the classic window and when the original has ≤ 64 sprites and ≤ 8 per line, the sprite pixels equal the software PPU's.
4. Test 2: a crowded scene (from a capture or a route) has no frame where an object present in RAM is missing.

## Do not
- Do not change the classic OAM buffer $0200 or Core's RAM.
- Do not change sprite sizes or positions.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```
Expected: equal pixels when the original is under its limits; no missing object in crowded frames.

## Done when
- [ ] No flicker and no dropped sprites in the crowded test; equal to the classic view otherwise.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E11.c: …`.
