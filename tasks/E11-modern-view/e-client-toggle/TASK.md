---
id: E11.e
title: Client: aspect setting (4:3 classic / 16:9) and the modern view on screen
status: done
estimate: 60m
depends: E11.d
scope: godot/Scripts/Video/; godot/Scripts/Settings/; godot/Scenes/Options.tscn; E11-modern-view/e-client-toggle/
owner:
assignee: claude
needs: rom
---

# E11.e Client: aspect setting (4:3 classic / 16:9) and the modern view on screen

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
The Options screen has a Video setting "Aspect: 4:3 / 16:9" (default 16:9). The match shows the modern view, with integer scaling kept; the setting is saved and applied at once.

## Context
E4.7.b/c built the settings and the Options screen. With the classic menus replaced (developer, 2026-11-25), the modern view is the normal view. The software PPU stays for tests and the Mesen comparisons.

## Read first
- `godot/Scripts/Settings/OptionsScreen.cs`, `VideoApplier.cs`, `godot/Scripts/Loop/MatchRunner.cs`, `PpuFrameSource.cs`.

## Steps
1. Add `aspect` to `ClientSettings` (`classic`/`wide`), the Options row and the smoke check.
2. `MatchRunner` renders through `ModernView` (both aspects); the sprite-limit setting now only applies to the classic 4:3 debug view.
3. Smoke: both aspects render a picture; window resize keeps integer scaling.

## Do not
- Do not remove the software PPU path (tests use it).

## Verify
`./scripts/Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay` passes. With `aspect=wide` the frame is 16:9.

## Done when
- [x] Setting works, persists, smoke passes in both aspects.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E11.e: …`.
