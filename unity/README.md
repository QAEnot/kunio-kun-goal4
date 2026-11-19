# Unity client

Unity 6000.3.28f1 (Unity 6.3). Built-in render pipeline.

1. Build the engine-independent assemblies into the project (the folder is git-ignored):
   `powershell -File scripts/Build-UnityPlugins.ps1`
2. Open `unity/` in Unity Hub and run `Assets/Scenes/Boot.unity`.
3. Pick your own ROM (Japanese release, SHA-256 `39dac1bf…5661`). It is validated and read in place;
   only its path is remembered (PlayerPrefs).

Batch-mode helpers (run from the repository root):
- regenerate scenes: `Unity.exe -batchmode -nographics -projectPath unity -executeMethod Kunio.Client.Editor.KunioSceneBuilder.BuildAll -quit`
- smoke test of the plugins inside Unity: `Unity.exe -batchmode -nographics -projectPath unity -executeMethod Kunio.Client.Editor.KunioSmokeTest.Run -kunioRom <rom path>`
  (exit code 0 when the ROM validates and a frame renders).

The client contains no game logic: Game.Core simulates, Game.Presentation produces the PPU frame,
Unity shows it and reads the pads (tasks under `tasks/E4-unity-client/`).
