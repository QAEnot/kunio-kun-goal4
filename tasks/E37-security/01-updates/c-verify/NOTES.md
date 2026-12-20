# E37.1.c

The downloader validates trusted signatures before payload requests. InstallLayout and UpdateInstaller recheck local trust, component and version, and VersionLauncher checks the selected entry and file hashes. Added bilingual refusal text, migration guidance and signed test fixtures. Game.Update.Tests 66/66, text and font checks 13/13. The standalone process has a separate launch path under src/Kunio.Updater, covered in E37.1.c.1 before integration.
