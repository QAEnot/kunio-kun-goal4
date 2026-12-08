---
id: E19.c
title: Core: match config version 2 with a view-rule byte (Classic, Wide, Fill)
status: todo
estimate: 60m
depends: E19.b
scope: src/Game.Core/Flow/MatchConfig.cs; tests/Game.Core.Tests/Flow/MatchConfigTests.cs; docs/NETPLAY.md; tasks/E19-fill-view/c-config-fill/
owner:
assignee: claude
needs: 
---

# E19.c Core: match config version 2 with a view-rule byte (Classic, Wide, Fill)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`MatchConfig` can carry `ClassicViewRule.Fill`: binary form version 2 with a view-rule byte; one encoding per config.

## Context
The flags byte (byte 4) is full; bit 6 is Wide (E19.a NOTES, confirmed findings).

## Read first
- `src/Game.Core/Flow/MatchConfig.cs` (remarks, `Write`, `Read`).
- Callers of `MatchConfig.Version`/`Size` (grep) and `docs/NETPLAY.md` (settings shared).

## Steps
1. Version 2: bit 6 of byte 4 becomes reserved (must be 0); a view-rule byte (0 Classic, 1 Wide, 2 Fill) is added; `Size` grows by 1. Update the remarks.
2. `Read` rejects version 1 or keeps reading it (decide by the callers: if v1 bytes are stored anywhere, read them; else reject) and every non-canonical byte.
3. Tests: round trip of all three rules; reserved bit and unknown rule rejected.
4. `docs/NETPLAY.md`: one line on the view-rule byte.

## Do not
- Do not edit files outside `scope:`.
- Do not change the meaning of other fields.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Core.Tests -c Release --filter "FullyQualifiedName~MatchConfig"
```
Expected: all pass.

## Done when
- [ ] `MatchConfig` can carry `ClassicViewRule.Fill`: binary form version 2 with a view-rule byte.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E19.c: …`.
