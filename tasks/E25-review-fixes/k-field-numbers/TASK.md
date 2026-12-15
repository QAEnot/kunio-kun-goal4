---
id: E25.k
title: The field shows the humans' numbers, as the minimap
status: todo
estimate: 60m
depends: E25.j
scope: src/Game.Presentation/Modern/FieldNumbers.cs; src/Game.Presentation/Modern/SpriteLayer.cs; src/Game.Presentation/ClassicPresentation.cs; tests/Game.Presentation.Tests/Modern/FieldNumbersTests.cs; tasks/E25-review-fixes/k-field-numbers/
owner:
assignee: claude
needs: 
---

# E25.k The field shows the humans' numbers, as the minimap

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E25-review-fixes/GROUP.md`.

## Goal
The field's markers are the ROM's (07:CBD6: movement 2..5 follow `$0568+slot`, animation 07:CD23 = $80+slot), so with
`HumanControl` they show the RAM slot (captain slot t, the next human slot 2+t, `HumanWindow`) while the minimap shows
the human number: swapped inside a team when the captain is not the lowest number (developer 2026-12-15; decision:
the field shows the humans' numbers). With `HumanControl` the field view leaves out the slot markers and draws every
human's number (the minimap's 3 x 5 digits, doubled, outlined) where the ROM's marker floats (Z + $20 above the player).
Without `HumanControl` (pads = humans 1-4) the ROM's markers stay.

## Verify
```
python scripts/task.py test Game.Presentation.Tests "FieldNumbersTests|HudTests"
```

## Done when
- [ ] Tests pass; client smoke passes.
- [ ] `NOTES.md` written; `status: done`, owner cleared, committed with `E25.k: …`.
