---
id: E4.0
title: Scaffold Game.Presentation and its test project
status: done
estimate: 30m
depends: 
scope: src/Game.Presentation/; tests/Game.Presentation.Tests/; Kunio.sln; tasks/E4-unity-client/E4.0-presentation-scaffold/
owner:
needs: 
---

# E4.0 Projects

Create `src/Game.Presentation` (netstandard2.1, C# 8, references Game.Core, same analyzers and
banned-API settings as Game.Core — see `src/Game.Core/*.csproj`, `BannedSymbols.txt`,
`Directory.Build.props`) and `tests/Game.Presentation.Tests` (net8.0, xunit, references
Nes.Oracle for ROM access), add both to `Kunio.sln`. One trivial test. Only this task edits
`Kunio.sln`.
