---
id: E12.f
title: T358 sprites: team sheets (all player frames) and super shot sheets as PNG
status: done
estimate: 60m
depends: E12.a
scope: tests/Nes.Oracle/T358/; tests/Nes.Oracle.Tests/T358SpriteTests.cs; research/T358Sprites/; research/tools/t358_dis.py; research/notes/T358-SPRITES.md; tasks/E12-t358-research/f-sprites/
owner:
assignee: claude
needs: rom
---

# E12.f T358 sprites: team sheets (all player frames) and super shot sheets as PNG

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Developer's request (2026-12-02): the hack's graphics for the client as PNG, one file per team with its characters in every state,
one file per super shot. A local tool builds them from the developer's T358 ROM into `artifacts/` (never committed).

## Context
The developer does not know how the hack stores its graphics, so they are read from the hack (rule of E12: ask first, then read).
`T358Machine` (E12.a) ran the hack but drew no players (sprite format, colours and CHR banking unknown). The sheets are input for
the new client graphics (M1.5); kits are colours, so the client can recolour (E16).

## Read first
- `research/notes/T358.md` (hardware, CPU), `T358-LINEUP.md` (team ids, roster indices).
- `tests/Nes.Oracle/T358/T358Machine.cs`.

## Steps
1. Find the sprite format: OAM layout, where tiles come from, colours.
2. Find the records of player and ball frames, the tile banks of the uploader, the colour tables, the super chooser, chains and
   shot scripts.
3. `T358SpriteData` (static model) and a test against the machine; `research/T358Sprites` writes the sheets and JSON.

## Do not
- Do not commit ROM-derived files (`artifacts/` only). Do not change the original or the hack's ROM, or the emulator's folder.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Nes.Oracle.Tests -c Release --filter "FullyQualifiedName~T358"
$DOTNET_ROOT/dotnet.exe run --project research/T358Sprites -c Release -- "research/roms/Goal 3 NST [T358].nes" artifacts/t358/sprites/out extract --names artifacts/packs/classic/text/en.json
```
Expected: T358 tests pass (sprite test: 2 cases); 14 team sheets, 30 super sheets, kits.

## Done when
- [x] Format, records, banks, colours, supers documented in `research/notes/T358-SPRITES.md`.
- [x] Static model checked against the machine (test + random-play verification).
- [x] Sheets written for all 14 teams and all supers.
- [x] `NOTES.md` written, `status: done`.
