# E4.4.a Notes

First done in Unity 6000.3 (commit 62c0266), then redone in Godot 4.7.2 .NET after the engine
decision (2026-11-19: minimum Windows 10, Godot chosen over Unity; see docs/EXECUTION_PLAN.md).
The Unity project and `scripts/Build-UnityPlugins.ps1` were removed.

## Files
- `godot/project.godot` — Compatibility renderer, nearest texture filter, main scene `Scenes/Boot.tscn`.
- `godot/Kunio.Client.csproj` — Godot.NET.Sdk 4.7.2, net8.0, ProjectReference to Core/Content/Presentation.
- `godot/Scenes/Boot.tscn`, `godot/Scripts/Boot/RomPicker.cs`, `KunioSession.cs` — ROM picker
  (path field, Godot FileDialog, validation with `ClassicRomImage`, path remembered in
  `user://settings.cfg`), headless smoke mode `-- --smoke-rom <path>`.
- `scripts/Use-Godot.ps1`, `scripts/Open-GodotEditor.ps1`, `scripts/Test-GodotClient.ps1`.
- `godot/README.md`.

## Verified
- `./scripts/Test-GodotClient.ps1`: ROM validates, `ScanlineRenderer` renders a frame inside Godot,
  .NET 8.0.34, exit 0. With `-Rom README.md`: `NotINes`, exit 1.
- Not clicked through interactively (the developer should open the scene once).
