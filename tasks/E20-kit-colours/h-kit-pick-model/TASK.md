---
id: E20.h
title: Kit picks from T358's kit table, saved per team; random non-clashing kit for an AI side
status: done
estimate: 60m
depends: E20.f
scope: src/Game.Presentation/Modern/; godot/Scripts/Boot/MatchKitChoice.cs; godot/Scripts/Boot/RomPicker.cs; godot/Scripts/Settings/; tests/Game.Presentation.Tests/; tasks/E20-kit-colours/h-kit-pick-model/
owner:
assignee: claude
needs: rom
---

# E20.h Kit picks from T358's kit table, saved per team; random non-clashing kit for an AI side

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
A side's kit is a pick of four colours (field shirt, field shorts, keeper shirt, keeper shorts) from T358's kit table
(16 shirts, 16 shorts); the pick becomes a `Kit` with RGB roles and so `MatchKits` (offline and netplay unchanged);
picks are saved per team in the client settings; an AI side gets a random pick that does not clash.

## Context
Developer, 2026-12-09 (docs/DECISIONS.md): the kit is chosen on team select (E20.i) and in the locker room's "Kit"
menu (E20.j); "the main thing: the changes are saved"; against the AI "random is fine, just not the same".
T358: kit byte low nibble shirt, high nibble shorts (`$07AC/$07AD` sides, `$07AE/$07AF` keepers), colours
`T358SpriteImage.KitColours` (6 bytes light/dark each, slots 3-6 = Shirt, ShirtShade, Shorts, ShortsShade).
The menus already draw players with a kit byte (`UiObject.Kit`, `MenuSprites`).

## Read first
- `godot/Scripts/Boot/MatchKitChoice.cs` (today: named kits from packs, `KitClash.Resolve`).
- `src/Game.Presentation/Modern/SpritePalettes.cs` (`Kit`, `KitRole`), `KitClash`, `MatchKits`.
- `src/Game.Core/Sprites/T358SpriteImage.cs` `KitColours`, `MenuKits`; research/notes/T358-SPRITES.md "Kit byte".

## Steps
1. `KitPick` (field byte, keeper byte; T358 kit bytes) in Presentation: `ToKit(T358SpriteImage, keeper)` → `Kit` with
   RGB roles; `Clashes(a, b)` by the existing shirt test.
2. Default pick when nothing is saved: the hack's boot bytes (sides `$00`/`$3A`; keepers: read `$07AE/$07AF` boot
   values, note them).
3. `ClientSettings.Kits`: team id → pick, saved with the settings; `MatchKitChoice` keeps the picks of both config
   teams for the match and builds `MatchKits` from them (no pack image: the old named-kit path stays).
4. `KitPick.RandomAgainst(other, rng)`: a pick that does not clash (AI side), deterministic for tests.
5. Tests: kit bytes → RGB match `KitColours`; clash; random never clashes over all 256 opponents.

## Do not
- Do not edit files outside `scope:`. Do not put kits into the gameplay hash or `MatchConfig`.

## Verify
```
python scripts/task.py test Game.Presentation.Tests "KitPick|KitClash"
```

## Done when
- [x] Picks become match kits, are saved per team and an AI side never clashes.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E20.h: …`.
