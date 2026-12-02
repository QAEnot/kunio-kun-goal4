# E15.b notes

Files: `src/Game.Content/Text/PixelFont.cs` (glyphs, merge, fallback, `Draw`, `Measure`, file format), `src/Game.Content/Packs/T358Font.cs`
(character → T358 CHR offset, extraction with the ROM's SHA-256 checked), `data/font/extra.json` (our glyphs, embedded), pack kind `font`
(`PackManifest`, `ContentPack.FontFiles`, `ResolvedContent.Fonts`, presentation hash), `ClassicPackBuilder.Build(..., t358)`,
`Kunio.PackBuilder --t358 <file>` (and `--check` lists fonts), `docs/CONTENT_PACKS.md` §3.11, `research/notes/T358-FONT.md`,
`T358Machine.BackgroundChr` + `tiles.txt` in `T358Tests` (research), tests `tests/Game.Content.Tests/FontTests.cs`.

Confirmed (T358-FONT.md): glyphs are plane 0 of 32-byte tiles; pages $4000 (Latin capitals), $5000 (digits, Cyrillic capitals), $5800
(Cyrillic small letters, signs), $6000 (HUD: colon, frame, wind arrows, meters). Found through the background tile dump of the team
screen; a rendered sample matches the T358 HUD screenshot ("Время 1:56", "Счёт 0-0").

Decision (developer, 2026-12-02): the glyphs T358 lacks are drawn by us in its style (Q V Y Z Ё Ъ, plus / · ; = and space); English is
written in capitals (small Latin falls back to the capitals). Unknown characters draw a box.

Coverage test: Latin A-Z, Cyrillic А-Я Ё а-я ё, digits, ". , ? ! - + ( ) : % ' / · ; = —"; every character of the RU/EN tables is covered
(only the placeholders { } are not).

Not done: the client does not draw with this font yet (E14.a UI kit, E14.f HUD). The HUD tiles of page $6000 (frame, arrows, meters) are for
E14.f. The local classic pack must be rebuilt with `--t358` to carry the font.

Tests: Content 52 passed (6 new); Core 600/5, Presentation 155/5, Oracle 87/1, Audio 51; 0 failed.
