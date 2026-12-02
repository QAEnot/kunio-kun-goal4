---
id: E15.a
title: String tables and the language setting
status: done
estimate: 60m
depends: E12.a, E11.e
scope: src/Game.Content/Text/; godot/Scripts/Settings/; tests/Game.Content.Tests/TextTests.cs; E15-localization/a-strings/
owner:
assignee: claude
needs: 
---

# E15.a String tables and the language setting

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`Strings` loads `text/<lang>.json` from the content pack (ids → text). The Options screen has Language: Русский / English, applied at once.

## Context
E14 screens and the HUD get all text through it. The pack format (E7) gets a `text/` folder.

## Read first
- `docs/CONTENT_PACKS.md`; `godot/Scripts/Settings/OptionsScreen.cs`.

## Steps
1. Format, loader, fallback to English for a missing id, validation in the pack builder; setting + Options row.

## Do not
- No text hard-coded in screens.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test Kunio.sln -c Release
```

## Done when
- [x] Strings and setting work; tests.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E15.a: …`.
