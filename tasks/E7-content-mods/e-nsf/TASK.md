---
id: E7.e
title: Survey and split: NSF music playback for packs
status: deferred
estimate: 45m
depends: E4.6.b
scope: research/notes/NSF.md; tasks/E7-content-mods/e-nsf/
owner:
needs: 
---

# E7.e Survey and split: NSF music playback for packs

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/NSF.md` specifies how pack music in `.nsf` is played: NSF header, init/play calls at the NSF rate, a 6502 core in production code (`src/Game.Audio`), bank switching, mixing with the game's sound effects, and creates the implementation leaves.

## Context
NSF files contain 6502 code; playing them needs a CPU core. The test oracle has one (`tests/Nes.Oracle/Cpu6502.cs`, our own code): decide whether to move it to production or write a minimal one.

## Read first
- NESdev wiki "NSF"; `tests/Nes.Oracle/Cpu6502.cs`; `src/Game.Audio/ApuSynth.cs`

## Steps
1. Write the note; 2. create leaves (card format).

## Do not
- No code.

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E7.e: <summary>`.
