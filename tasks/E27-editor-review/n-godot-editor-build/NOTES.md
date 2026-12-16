# E27.n notes

## Cause (confirmed)
- `global.json`: SDK 8.0.400, `rollForward: latestFeature` (only 8.0.4xx and later 8.0 feature bands).
- The system `C:\Program Files\dotnet` has a single SDK, 11.0.100 (installed 2026-11-18); SDK 8 lives only in
  `.tools/dotnet`. Our scripts (`Use-Godot.ps1` → `Use-LocalDotnet.ps1`) put `.tools/dotnet` first, the Godot
  project manager does not.
- `dotnet build` with the system SDK: "Install the [8.0.400] .NET SDK or update global.json". Godot's build
  callback fails before MSBuild, so `%APPDATA%\Godot\mono\build_logs\*_Debug` stayed at 2026-11-25.
- Reproduced: `Godot --headless --path godot --build-solutions --quit` with the system dotnet gives exactly
  `ERROR: An EditorPlugin build callback failed. at: call_build (editor/editor_node.cpp:7678)`.

## Fix
`rollForward: latestMajor`. `.tools/dotnet` still selects 8.0.428 (its only SDK), so tests, server and release builds
are unchanged; the system SDK 11 now builds `Kunio.Client.csproj` (net8.0, 0 warnings with TreatWarningsAsErrors).
The client then runs on the system 8.0.21 runtime.

## Checks
- System `dotnet build godot/Kunio.Client.csproj`: success, 0 warnings.
- Godot headless `--build-solutions` with the system dotnet: failed before, succeeds after.
- Godot `--team-editor` headless for 60 frames: no errors.
