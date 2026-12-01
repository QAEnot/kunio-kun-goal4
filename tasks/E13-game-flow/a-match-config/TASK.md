---
id: E13.a
title: MatchConfig: the settings of a match, serializable
status: todo
estimate: 60m
depends: E12.b
scope: src/Game.Core/Flow/MatchConfig.cs; tests/Game.Core.Tests/Flow/MatchConfigTests.cs; E13-game-flow/a-match-config/
owner:
assignee: claude
needs: 
---

# E13.a MatchConfig: the settings of a match, serializable

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`MatchConfig` (immutable record) holds every setting of the new menus with defaults and validation, and a stable binary form (netplay lobby E5.e, saves).

## Context
Developer's answers of 2026-12-01 (`docs/EXECUTION_PLAN.md`) override the text below where they differ: half time default 2 minutes; bot speed is the difficulty, default normal; humidity default 0 % (no puddles); rain and wind have 5 levels (off to maximum), lightning and tornado 4 (off, rare, medium, often), default off; surface grass / ground / sand, default ground; autoban flag and number; no win limit of the series.

Developer's decision (2026-11-27, `docs/EXECUTION_PLAN.md`): MatchConfig also holds, per team: the formation, position → character, position → controller (human or AI), the captain, and the setting "captain may move a human without consent" (yes/no).

Fields (developer, 2026-11-25):
- humans per team 1-6, or CPU for each team (CPU vs CPU allowed);
- mode: Minibattle / PK tournament / PK training;
- overtime: on/off, length 30 s-2 min, default 30 s;
- penalties: on/off;
- host side: which team plays on the left; the controls and the player numbers stay unchanged;
- SELECT player switch: yes/no;
- half time: default 2 min, custom values;
- bot level / speed: Normal / Fast / Turbo;
- start humidity: 0-100 %;
- weather: rain, wind, ground, lightning, tornado (levels as on the screenshot);
- teams and autoban (E13.c);
- view rule: Classic (4:3) / Wide (16:9), a gameplay rule (E11.g), part of the gameplay hash in netplay.

## Read first
- `research/notes/T358.md` settings table (E12.b).

## Steps
1. Write the record, defaults, `Validate()`, `Write(Span<byte>)`/`Read`.
2. Tests: round trip, every invalid value rejected, defaults equal the screenshots' defaults.

## Do not
- No Godot types; no Core RAM access here.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [ ] Config with tests; binary form documented.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E13.a: …`.
