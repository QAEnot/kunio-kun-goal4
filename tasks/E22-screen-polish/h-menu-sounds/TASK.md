---
id: E22.h
title: Menu sounds: move, choose and cancel as the original or T358 plays them
status: done
estimate: 60m
depends: E22.g
scope: godot/Scripts/Ui/; godot/Scripts/Audio/; research/notes/; tasks/E22-screen-polish/h-menu-sounds/
owner:
assignee: claude
needs: rom
---

# E22.h Menu sounds: move, choose and cancel as the original or T358 plays them

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E22-screen-polish/GROUP.md`.

## Goal
Moving the cursor, choosing and going back in every menu play the sound effects the original (or T358) uses there, through the APU synth.

## Context
The developer: "Не хватает звуковых эффектов при выборе каких либо пунктов меню и так же звука отмены, можно взять из оригинала или т358".

## Read first
- The original's menu code (sound requests 00:8006 from the menus), `ClassicSoundEffects`, `MenuMusic` (E14.o).

## Steps
1. Find the sound numbers the original's menus request on move, choose and cancel (ROM evidence, addresses in NOTES); T358 where the original has none.
2. Play them from the UI kit's navigation (one place).
3. Smoke: count of requested sounds.

## Do not
- Do not edit files outside `scope:`.
- Do not change Core's sound driver.

## Verify
```
python scripts/task.py test <Project> "<filter>"
```
Expected: the client smoke passes; sound numbers with their ROM addresses in NOTES.

## Done when
- [ ] Every menu plays move, choose and cancel sounds.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E22.h: …`.
