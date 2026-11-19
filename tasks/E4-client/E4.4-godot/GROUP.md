---
id: E4.4
title: Godot client
depends:
---

# E4.4 Godot client

`godot/` (Godot 4.7.2 .NET, net8.0, ProjectReference to `src/`). Read `godot/README.md`. Scripts are grouped by
area in `godot/Scripts/<Area>/`; scenes in `godot/Scenes/`. Every leaf keeps `./scripts/Test-GodotClient.ps1`
passing and extends its smoke mode when it adds something testable headless.
