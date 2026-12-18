---
id: E7.y
title: Team editor - skills as named flags instead of a raw byte
status: todo
estimate: 45m
depends: E7.l
scope: godot/Scripts/TeamEditor/; data/text/en.json; data/text/ru.json; tasks/E7-content-mods/y-editor-skill-flags/
owner:
assignee:
needs:
---

# E7.y Team editor: named skill flags

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The "skills" column of the team editor shows and edits the roster byte 3 (`$04F1`) as named flags (one checkbox
per bit) instead of a number 0-255. The stored value stays the same byte, so packs and Core do not change.

## Context
The registry of the bits, their moves, buttons and owners is `research/notes/T358-SKILLS.md` (2026-12-18, names
of $80, $40, $08, $04 confirmed by the developer). Today the editor edits the byte as a range with a binary
tooltip (E27.l, `TeamEditorView.SkillsTip`). The shot from the ball is not a skill (every character), so it gets
no flag.

## Read first
- `research/notes/T358-SKILLS.md`: tables "Registry" and "Who has what".
- `godot/Scripts/TeamEditor/TeamEditorView.cs`: `ColSkills`, `SkillsTip`, the edit at `case ColSkills`.

## Steps
1. Replace the range cell of `ColSkills` with a flags editor (popup with 8 checkboxes or a check list); the cell
   text lists the names of the bits that are on (short form), empty for 0.
2. Strings `editor.skill.<mask>` (RU/EN) in `data/text/*.json`, names from the registry:
   $80 dodge (Germany/England style), $40 jumping knee, $20 air volley (Sadzhi), $10 keeper's special B (GK only),
   $08 drill, $04 high jump, $02 jump at the carrier, $01 no slip in bad weather (normally set by condition).
   Names still marked hypothesis in the registry get a neutral name; the tooltip says what the move is.
3. A note in the tooltip of $10: works only for slot 5 (keeper).

## Do not
- Do not change the byte layout, pack format or Core.
- Do not add a flag for the shot from the ball.

## Verify
Open the editor, toggle bits on a Japan 1 character, save, reopen: the byte equals the sum of the masks
(Kunio $40, Geney $90 unchanged when nothing is toggled).

## Done when
- [ ] Flags edit the byte; reopen keeps it.
- [ ] RU/EN strings for 8 bits.
- [ ] `NOTES.md` written; `status: done`, committed with `E7.y: …`.
