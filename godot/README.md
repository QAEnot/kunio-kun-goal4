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

## Windows build for other PCs

`./scripts/Export-Client.ps1 -Version <name> [-WithPack]` exports a self-contained release build
(`artifacts/export/kunio-<name>-windows.zip`, no ROM data) using the Godot 4.7.2 .NET export templates in `Godot4/templates`
(git-ignored). The script writes `godot/Kunio.Client.sln` (git-ignored) when missing: Godot's .NET export requires a solution file.
The release build loads the content pack from `packs/classic` next to `Kunio.exe`; `-WithPack` zips it separately.
