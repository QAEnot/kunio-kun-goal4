---
id: E32.a
title: T358 skill patches - the flags $0740, $7A40, $0785 and the Krutyshka changes
status: todo
estimate: 90m
depends:
scope: research/notes/T358-SKILLS.md; tests/Nes.Oracle.Tests/; tasks/E32-t358-skills/a-research/
owner:
assignee:
needs:
---

# E32.a T358 skill patches

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
Every T358 change of the skills (registry column "T358 changes") is known exactly: who sets and clears the flags, and the
conditions, so E32.b can port them literally.

## Read first
- `research/notes/T358-SKILLS.md` (registry, Open).
- `tests/Nes.Oracle.Tests/T358SuperProbe.cs`: a probe with scripted pads and hooks on `T358Machine`.
- `python research/tools/t358_dis.py "research/roms/Goal 3 NST [T358].nes" 0C,0D,FE,FF A03F 75`.

## Steps
1. Static: `$0740` (3D:`$6EE9`, 08:`$BD45`, 0D:`$A0E5`), `$7A40` (writers; the $31 hook 09:`$BD2B`), `$0785`
   (0D:`$A0BC`, 12:`$89A0`, 3D:`$73B3`), `$9B60` in the $02 path, `$9EBF` and the missing A00C in the $5B handler 06:8A40,
   the context in which B at the carrier becomes $31 (Drill).
2. A skipped-by-default probe that forces each skill (roster bit set, scripted pads) and logs the movement chain; confirm the
   static model on the machine.
3. Check the shot from the ball on the machine (movements and ball chain) so E32.b can compare.

## Done when
- [ ] Registry updated (confirmed / hypothesis), Open emptied or narrowed.
- [ ] `NOTES.md`; committed `E32.a: …`.
