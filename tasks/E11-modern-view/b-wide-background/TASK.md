---
id: E11.b
title: Whole-field background layer for any view width
status: done
estimate: 60m
depends: E11.g
scope: src/Game.Presentation/Modern/FieldLayer.cs; tests/Game.Presentation.Tests/FieldLayerTests.cs; E11-modern-view/b-wide-background/
owner:
assignee: claude
needs: rom
---

# E11.b Whole-field background layer for any view width

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`FieldLayer` holds the whole field as tiles (colour indices) and renders any rectangle of it; within the classic 256-pixel window it equals the software PPU's background.

## Context
E11.a says how the game builds columns. The layer runs that builder (presentation-only) for every column at kickoff setup and when the ground changes, so a view of any width has tiles.

## Read first
- `research/notes/MODERN_VIEW.md` (E11.a).

## Steps
1. `public sealed class FieldLayer { void Build(ReadOnlySpan<byte> ram, ClassicPrgRom rom, PpuState ppu); void Render(int x, int y, int w, int h, Span<byte> indices); }`.
2. Build the full map with the column builder found in E11.a (or its data directly), using the current CHR banks and palettes.
3. Footprints and other name-table changes: under `ViewRule.Wide` take the full field column that E11.g records; under `Classic` mirror the name-table writes (`MODERN_VIEW.md` §1).
4. Test: along the default route's match, for every frame the classic 256×(field) window of `FieldLayer` equals the software PPU background pixels (sprites off).

## Do not
- Do not change the classic renderer or Core.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```
Expected: `FieldLayerTests` compare thousands of frames, 0 differing pixels in the field area.

## Done when
- [x] Pixel-equal to the classic background inside the 256-pixel window.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E11.b: …`.
