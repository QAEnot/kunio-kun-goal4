# T358 font (E15.b, 2026-12-02)

How found: `T358Machine` (tests/Nes.Oracle) now records the CHR offset of every background cell of the last frame
(`BackgroundChr`, written as `tiles.txt` by `T358Tests.BootReachesAScreen`). On the team screen 02/85 the text cells use
CHR $5000-$5FFF (offsets after the 2 MiB PRG). Rendering those pages bit plane by bit plane showed the glyphs.

## Confirmed
- Tiles are 32 bytes; **plane 0 (the first 8 bytes) is the glyph**, plane 1 its inverse (the background), planes 2-3 empty.
- Page $5000: tiles 0-9 digits (split like a seven-segment clock: the HUD's "1:56"), 10-12 the numbers 10, 11, 12, 14 '+';
  32-63 Cyrillic capitals А Б В Г Д Е, (38: the two dots of Ё, for the row above), Ж З И Й К Л М Н О П Р С Т У Ф Х Ц Ч Ш Щ Ь Ы Э Ю Я.
  No Ъ, no one-tile Ё.
- Page $5800: 0-31 а-ю with ё (ъ ы ь at 27-29), 32 '.', 33 ',', 34 '?', 35 '!', 36 long dash, 37-40 arrows (left, left, right, right),
  41 ♥, 42 a face, 43 ★, 44 %, 45 ▶, 46 ▼, 47 я, 48 '+', 49 '-', 50 '(', 51 ')'.
- Page $4000: 4 the ball of the menu headers (mapped to U+26BD), 64-77 the player markers 1-12, P, C; 80-95 Latin A-P; 97-100 R S T U, 102-103 W X, 106-110 h k n s t, 112-116 another digit set
  (0 1 2 6 8), 117 apostrophe. **No Q, V, Y, Z** and no full small Latin set.
- Page $6000: the HUD (E14.f): panel frame tiles, 96-99 "L O S S", 100 ':', 101 '-', 102 a boxed P, 104-111 eight wind arrows, row 7 the five
  meter levels.
- The same glyph is used for Latin A and Cyrillic А.

## Decided (developer, 2026-12-02)
The missing glyphs are drawn for this project in the same style (data/font/extra.json: Q V Y Z Ё Ъ / · ; =); English text is written in
capitals, as on the NES.
