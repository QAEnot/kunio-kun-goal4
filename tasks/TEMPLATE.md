<!-- Copy into tasks/<epic>/<group>/<leaf>/TASK.md and fill in every section. Remove this comment. -->
---
id: E0.0.a
title: Short English title
status: todo
estimate: 60m
depends: 
scope: path/one.cs; path/two/; tasks/E0-epic/E0.0-group/a-leaf/
owner:
needs: 
---

# E0.0.a Short English title

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
What exists when the task is done (1-3 sentences).

## Context
Why it is needed; what already exists and where; who uses the result next.

## Read first
- `path/to/file.cs` — what to look at.
- `research/notes/NOTE.md` section "…".
- ROM: `python research/tools/asm.py list 07 C344`.

## Steps
1. Create `path/one.cs` with `public static class X { public static void Run(Span<byte> ram, ClassicPrgRom rom) }`.
2. …
3. Write tests `tests/…/XTests.cs`: `[SkippableFact] public void MatchesRom()` …

## Do not
- Do not edit files outside `scope:`.
- …

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/… -c Release --filter "FullyQualifiedName~XTests"
```
Expected: all pass, N ROM calls compared, 0 skipped when the ROM is present.

## Done when
- [ ] …
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `<id>: …`.
