---
id: E10.a
title: Performance budget, reference machine and release plan
status: deferred
estimate: 45m
depends: 
scope: research/notes/PERFORMANCE.md; tasks/E10-release/a-budget/
owner:
needs: 
---

# E10.a Performance budget, reference machine and release plan

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
`research/notes/PERFORMANCE.md`: a reference low-end configuration, frame-time budget per part (simulation, presentation port, PPU render, audio, Godot), measurement method, current numbers from the headless performance tests, and the release leaves (export presets, installer, logs/crash reports, filters).

## Context
Existing measurements: `tests/Game.Core.Tests/HeadlessPerformanceTests.cs`, `HeadlessFullMatchPerformanceTests.cs`.

## Read first
- The two performance tests; `godot/project.godot`

## Steps
1. Measure and record; 2. budget table; 3. leaves (card format).

## Do not
- No code.

## Verify
```
python scripts/tasks.py --check
```

## Done when
- [ ] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [ ] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [ ] `status: done`, `owner:` empty, committed as `E10.a: <summary>`.
