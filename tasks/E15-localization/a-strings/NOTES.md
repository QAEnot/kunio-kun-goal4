# E15.a notes

Files: `src/Game.Content/Text/TextTable.cs`, `Strings.cs` (new); `data/text/en.json`, `ru.json` (new, embedded into Game.Content);
`Packs/PackManifest.cs` (kind `text`), `Packs/ContentPack.cs` (text files, `ResolvedContent.Text`, presentation hash);
`tools/Kunio.PackBuilder/Program.cs` (`--check <pack>`); `docs/CONTENT_PACKS.md` §3.10, §6; client: `Settings/ClientText.cs` (new),
`ClientSettings.Language`, `SettingsStore` (`[interface] language`), `OptionsScreen` (every text by id, Language row, rebuild on change),
`Input/RebindDialog.cs` (prompt from the caller), smoke checks in `Boot/RomPicker.cs`; tests `tests/Game.Content.Tests/TextTests.cs` (new),
`Packs/ContentPackTests.cs` (+2).

Decisions:
- The game's own RU/EN text is our translation, not ROM data, so it is in the repository and built in; the classic pack has no text file and
  packs built before E15.a keep working. Pack `text` files (base or mod) apply over it per id in load order; a mod can add a language.
- Lookup: the language, then English, then the id (a gap is visible, never a crash). `Format` fills `{0}`... with the invariant culture.
- The setting is empty by default = the system's language (OS locale); a language without a table shows English.
- Text is presentation only: not in the gameplay hash; in the presentation hash only when a pack has text files (old hashes unchanged).

Not done / next: the boot screen (`RomPicker`) and debug texts are still English literals (not an E14 screen); the HUD and E14 screens take their
ids when they are written (E14.f adds the HUD strings). The pixel font is E15.b; the Options screen still uses Godot's theme font.

Tests: Content 46 passed (7 new); Core 600/5, Presentation 155/5, Oracle 87/1, Audio 51; 0 failed. Godot smoke
(`Test-GodotClient.ps1 -Play -Skip 3000 -Autoplay`): SETTINGS, VIDEO, OPTIONS (switches to Russian: "Настройки", "В окне"), match: ok.
`Kunio.PackBuilder --check artifacts/packs/classic`: valid.
