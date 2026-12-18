---
id: E32.a
title: T358 skill patches - static model of the flags
status: todo
estimate: 60m
depends: 
scope: research/notes/T358-SKILLS.md; tasks/E32-t358-skills/a-static/
owner:
assignee:
needs:
---

# E32.a T358 skill patches - static model of the flags

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
Exact static model of every T358 skill change (registry column "T358 changes") for a literal port.

## Context
E32 (GROUP.md): the developer wants the skills as in T358. Registry: `research/notes/T358-SKILLS.md`. Found so far by a reading of A03F only; writers of the new flags not followed.

## Read first
- `research/notes/T358-SKILLS.md` (registry, Open).
- `python research/tools/t358_dis.py "research/roms/Goal 3 NST [T358].nes" 0C,0D,FE,FF A03F 75`.

## Steps
1. `$0740`: 3D:`$6EE9`, 08:`$BD45` (wind), 0D:`$A0E5`; callers and conditions.
2. `$7A40` writers and the $31 hook 09:`$BD2B`: how B at the carrier becomes $31 (Drill).
3. `$0785` (0D:`$A0BC`, 12:`$89A0`, 3D:`$73B3`); `$9B60` in the $02 path; `$9EBF` and the missing A00C in 06:8A40.
4. Whether T358 sets the $01 bit (condition) anywhere.

## Do not
- Do not run long machine sessions (E32.b does that).

## Verify
Every claim cites its address; disassembly snippets reproducible with t358_dis.py.

## Done when
- [ ] Registry updated, each change marked static.
- [ ] `NOTES.md` written; committed `E32.a: …`.
