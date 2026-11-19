---
id: E4.4.a
title: Godot project skeleton and ROM loading
status: done
estimate: 60m
depends: E4.0
scope: godot/; scripts/Use-Godot.ps1; scripts/Open-GodotEditor.ps1; scripts/Test-GodotClient.ps1; tasks/E4-client/E4.4-godot/a-skeleton/
owner:
needs: user
---

# E4.4.a Godot project skeleton and ROM loading

Godot 4.7.2 .NET project in `godot/` (`Kunio.Client.csproj`, net8.0, project references to Game.Core and
Game.Presentation), a boot scene with a ROM file picker that validates the ROM with `ClassicRomImage` (SHA-256) and
shows the error otherwise, and a headless smoke mode. The ROM is never copied into the project.

History: first done in Unity 6000.3 (commit 62c0266); redone in Godot after the engine decision of 2026-11-19
(see `NOTES.md` and `docs/EXECUTION_PLAN.md`). The Unity project and its plugin build script were removed.
