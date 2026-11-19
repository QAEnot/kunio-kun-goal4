# E4.0 Notes

## Files
- `src/Game.Presentation/Game.Presentation.csproj` — netstandard2.1 (C# 9 via `Directory.Build.props`),
  references Game.Core, BannedApiAnalyzers with Game.Core's `BannedSymbols.txt` (linked, single source),
  `InternalsVisibleTo` the test project.
- `src/Game.Presentation/PresentationInfo.cs` — screen size constants.
- `tests/Game.Presentation.Tests/` — net8.0 xunit + SkippableFact, references Game.Presentation and
  Nes.Oracle (ROM via `LocalAssets`).
- `Kunio.sln` — both projects under the `src` / `tests` solution folders.

## Notes
- CHR is already available to Core code through `ClassicPrgRom(prg, chr)`, so the renderer can take
  its pattern data from the same object Unity builds from the user's ROM.

## Tests
- `dotnet test tests/Game.Presentation.Tests -c Release`: 1 passed.
