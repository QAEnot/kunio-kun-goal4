---
id: E14.q
title: Team emblems (and names on the versus screen) as T358 draws them
status: done
estimate: 60m
depends: E14.m
scope: src/Game.Core/Sprites/T358SpriteImage.cs; src/Game.Content/Packs/; godot/Scripts/Ui/VersusArt.cs; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Boot/RomPicker.cs; tests/Nes.Oracle.Tests/T358SpriteImageTests.cs; research/T358Sprites/; research/notes/T358-SPRITES.md; docs/CONTENT_PACKS.md; E14-new-ui/q-t358-emblems/
owner:
assignee: claude
needs: rom
---

# E14.q Team emblems (and names on the versus screen) as T358 draws them

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The versus screen shows each T358 team's own emblem; the original reuses other teams' emblems for Mexico (Mongolia's), Thailand (Cameroon's), England (KOREA), Guinea (Italy's), Senegal (Argentina's).

## Context
Developer, 2026-12-02: "7. Несоответствия выбранной команде, отображаемому логотипу (флаг правильный) и играемой команде. Выбрал корею, лого было от англии, игра началась за японию 2." Rendered all 14 versus screens (E14.p check): the map T358 id -> original team is right (Korea shows KOREA, its flag, かんこく); five teams show another team's emblem in the original ROM. "Played as Japan 2" not reproduced: ask what showed it (kit, names, scoreboard).

## Read first
- The developer's message of 2026-12-02 (review after E14.g), quoted in Context.

## Steps
1. Find T358's emblem tiles and its versus screen tables (T358Machine run of 02/83).
2. Extract them into the local pack; draw them on the versus screen.
3. Ask the developer how "Japan 2" showed.

## Do not
- Do not change the original's behaviour in Core without a rule or setting that keeps the original's path.

## Verify
Filtered tests of the touched classes and `./scripts/Test-GodotClient.ps1` (developer, 2026-12-02: short runs).

## Done when
- [x] Goal works; `NOTES.md` written; `status: done`.
