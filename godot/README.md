# Godot client

Godot 4.7.2 **.NET** build, unpacked into `Godot4/` (git-ignored). Renderer: Compatibility
(OpenGL 3) for weak PCs. Minimum target: Windows 10, 2 cores, 4 GB.

The client contains no game logic. `Kunio.Client.csproj` references `src/Game.Core`,
`src/Game.Content` and `src/Game.Presentation` directly (no copied DLLs); everything runs on .NET 8,
the same runtime as the tests and the server.

| Command (PowerShell, repository root) | What it does |
|---|---|
| `./scripts/Open-GodotEditor.ps1` | builds the client and opens the editor with the workspace .NET 8 |
| `./scripts/Test-GodotClient.ps1` | builds and runs the headless smoke test (exit 0 = pass) |

Layout: `Scenes/` (`.tscn`, text), `Scripts/<Area>/` (C#). Commit the `*.cs.uid` files Godot
creates next to scripts; never commit `.godot/` (cache).
