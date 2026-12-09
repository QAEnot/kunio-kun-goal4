---
id: E23.a
title: T358 super shots: finish the reading (no-super window, forced facing, new chains and scripts)
status: done
estimate: 90m
depends: 
scope: research/notes/T358-SUPERS.md; research/notes/T358-SPRITES.md; research/RESEARCH_LOG.md; tests/Nes.Oracle/T358/; tasks/E23-super-rules/a-t358-supers-research/
owner:
assignee: claude
needs: rom
---

# E23.a T358 super shots: finish the reading (no-super window, forced facing, new chains and scripts)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`research/notes/T358-SUPERS.md` describes every difference of T358's super shots from the original's (GROUP.md list), each point
confirmed or marked as a hypothesis, with enough detail for E23.b to port it.

## Context
GROUP.md lists the static reading of 2026-12-09. Open: what sets the no-super window (ball movement $91, owner `$0486` $D0/$D8),
who sets `$0776`, how chain entries $2C-$33 read (some bytes look odd: $FF, $B2), the shot scripts of the new supers (1C:`$8300`),
what `$0777` and `$0784/$078B` do. Ask the developer about a mechanic before reading more of the hack (memory: T358 usage).

## Read first
- `research/notes/T358-SPRITES.md` "Super shots"; `research/notes/T358-PASSES.md` (RAM moved to `$79xx`).
- `src/Game.Core/ClassicShot.cs` (the original's chooser, aim, physics, chain).
- Disassembler: `python research/tools/t358_dis.py "research/roms/Goal 3 NST [T358].nes" 08,09,FE,FF BA1B 80`.
- The T358 machine: `tests/Nes.Oracle/T358/T358Machine.cs`.

## Steps
1. Callers of bank 12 `$8EA0` and of `$0776`'s writers; meaning of ball movement $11 in the original.
2. Chains: walk 08:`$8400` from every super a chooser can give, list each chain with subtypes; check against the machine (super of a
   Japan 1 slot 4 character, $08 -> $2E).
3. Animation scripts of supers $2C-$33 (1C:`$8300`): where the remake's animation would take them (pack data, not git).
4. Write `T358-SUPERS.md`; shorten the "Super shots" part of T358-SPRITES.md to a link; log in RESEARCH_LOG.md.

## Do not
- Do not change game code. Do not commit ROM bytes beyond addresses and small tables quoted as evidence.

## Verify
A machine check (test or probe) that a T358 super fires at a height the original rejects (threshold 32) or in a zone only T358 allows.

## Done when
- [ ] `T358-SUPERS.md` written; every GROUP.md point confirmed or a stated hypothesis.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E23.a: …`.
