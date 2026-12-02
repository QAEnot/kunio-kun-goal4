# E14.h.3 notes

## Files changed
- `src/Game.Content/Packs/T358Names.cs` (new): `Extract` (SHA-256 of the T358 ROM checked, as `T358Font`), `Char`, `Transliterate`,
  `PackFiles` (`text/ru.json` with the names, `text/en.json` transliterated), ids `player.<T358 team id>.<card 0-5>`.
- `src/Game.Content/Packs/ClassicPackBuilder.cs`, `tools/Kunio.PackBuilder/Program.cs`: `--t358` also writes the two text files.
- `tests/Game.Content.Tests/PlayerNamesTests.cs` (new).

## Confirmed (T358 ROM, SHA-256 9145c807…)
- The names are not in PRG: a search for the small letters' differences ("унио": −6, −5, +6) over the PRG found nothing; over the whole
  file each of "унио", "рицунэ", "орибата", "вакабэ" is found once, in CHR at $78037-$780F7.
- CHR $78000 + $200 x T358 team id (0-13; 14+ are $FF): ASCII title at +0 ("JAPAN 1", "JAPAN 2", "ITALY" … "KOREA", the developer's list
  order), the tactics cards as name-table bytes at +$30..+$12F (card number $90 + n − 1: Japan 2 uses $96-$9B, then blank $02, the name;
  then HP, strength, speed, icon bytes), "END_LINE" at +$130, "TEAM'S NAME" at +$1B2, the team's name at +$1D5.
- The bytes are the font's tiles: $80 + digit, $A0 + capital, $C0 + small letter, $EF я; $02 blank, also a space inside a name (names of
  two and three words: Argentina's, Cameroon's, Korea's).
- 84 names, 2-12 characters (test).

## Choices
- English names: a plain transliteration (Кунио -> Kunio); the original's names are kana graphics, not text.
- Neither the names nor the CHR bytes are in the repository; the tests name a few as examples (as the font tests do).

## Tests
- dotnet: Core 602 / 5 skipped, Presentation 176 / 5, Content 66, Oracle 87 / 1, Audio 51; 0 failed. Godot smoke ok.
