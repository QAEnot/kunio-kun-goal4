---
id: E8.d
title: Godot client starts from the content pack (ROM only as a developer option)
status: done
estimate: 60m
depends: E8.c, E7.b, E4.4.b, E4.7.a
scope: godot/Scripts/Boot/; godot/Scenes/Boot.tscn; godot/Scripts/Loop/MatchRunner.cs; tasks/E8-rom-free-data/d-client-pack/
owner:
assignee: claude
needs: 
---

# E8.d Godot client starts from the content pack (ROM only as a developer option)

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `docs/EXECUTION_PLAN.md` (section "Roadmap 2026-11").

## Goal
The client loads `packs/classic/` next to the executable (or a path from settings) through the pack loader and starts without any ROM; the ROM picker stays as a developer option.

## Context
Loader: E7.b (`ContentPack.Load`). The session object holds a `ClassicPrgRom` built from the pack (E8.b).

## Read first
- `godot/Scripts/Boot/*.cs`, `src/Game.Content/` pack loader, `docs/CONTENT_PACKS.md`

## Steps
1. Boot: look for the pack (export folder `packs/classic`, in the editor `../artifacts/packs/classic`), validate, and
   continue without asking for a ROM; show a clear error when it is missing.
2. Smoke mode: `--smoke-pack <dir>` loads the pack and renders a frame (like `--smoke-rom`).
3. `scripts/Test-GodotClient.ps1` is outside your scope: describe the needed `-Pack` parameter under `## Handoff`.

## Do not
- Do not remove the ROM picker; hide it behind a developer button.

## Verify
```
./scripts/Test-GodotClient.ps1
```
And by hand: `godot --headless --path godot -- --smoke-pack <artifacts/packs/classic>` prints `KUNIO SMOKE OK`.

## Done when
- [x] `NOTES.md`: files, decisions with reasons, verification results (numbers), open questions, handoff.
- [x] `python scripts/tasks.py --check` shows no new warning; `git diff --check` is clean.
- [x] `status: done`, `owner:` empty, committed as `E8.d: <summary>`.
