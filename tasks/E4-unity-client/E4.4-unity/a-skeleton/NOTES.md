# E4.4.a Notes

## Files
- `unity/` — Unity 6000.3.28f1 project (version chosen by the developer, installed at
  `E:\Unity\6000.3.28f1`), created in batch mode; built-in pipeline; `com.unity.multiplayer.center`
  removed. `productName` = Kunio Soccer.
- `scripts/Build-UnityPlugins.ps1` — builds Game.Core, Game.Content, Game.Presentation (Release,
  netstandard2.1) with the local SDK and copies dll/pdb to `unity/Assets/Plugins/Kunio/` (git-ignored,
  with the generated Unity solution files).
- `unity/Assets/Scripts/Kunio.Client.asmdef` — client assembly; references only the three plugin dlls.
- `unity/Assets/Scripts/Boot/RomPicker.cs` — IMGUI first screen: path field, Windows open-file dialog
  (`NativeFileDialog.cs`, comdlg32), validation with `ClassicRomImage` (layout, mapper, sizes, SHA-256),
  error message by `ClassicRomError`; remembers the path only.
- `unity/Assets/Scripts/Boot/KunioSession.cs` — the validated ROM in memory.
- `unity/Assets/Editor/KunioSceneBuilder.cs` — builds `Assets/Scenes/Boot.unity` and the build list in
  code (batch-mode reproducible).
- `unity/Assets/Editor/KunioSmokeTest.cs` — batch-mode check inside Unity's runtime.
- `unity/README.md`.

## Verified
- Batch-mode import compiles without errors or warnings.
- Smoke test in Unity: the ROM validates (SHA-256 matches) and the `ScanlineRenderer` renders a frame
  (exit 0); README.md as ROM is rejected with `NotINes` (exit 1).
- Not verified interactively: the IMGUI screen and the file dialog were not clicked through (no
  display session in batch mode). The developer should open the scene once.

## Follow-ups
- E4.4.b needs the CHR as a byte array: `ClassicPrgRom` exposes only `ReadChr(bank, offset)`;
  copying 128 KiB once at load (as the smoke test does) is enough, or add a span accessor in Core.
