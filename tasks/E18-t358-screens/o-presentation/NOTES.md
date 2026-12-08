# E18.o notes: presentation screen as T358 02/83

## Files
- `godot/Scripts/Ui/VersusArt.cs`: rewritten. Over the original's versus screen (02/03), which keeps its timing, music, Start skip and fades, it draws the hack's whole screen into its own 256 × 240 picture. The picture is dimmed by the brightness of the original's emblem box corner, as in E14.q. It contains:
  - navy background;
  - the header by the left team's continent;
  - emblems at (32, 48) and (160, 48) with black shadows;
  - the VS logo at (104, 72);
  - names without the variant digit ("ЯПОНИЯ", not "ЯПОНИЯ 1"), centred over emblem and shadow on row 15;
  - flags, type 6, with their team's colour block;
  - the vehicle, moving by its own speed and wrapping.

  It returns null (the original's screen, unchanged) when the pack lacks the hack's presentation objects.
- `godot/Scripts/Ui/MenuSprites.cs`: `WrapX`. A piece's x is a byte, as in the OAM, so the vehicle comes back in at the right.
- `godot/Scripts/Loop/MatchRunner.cs`: counts the versus frames shown and passes the number to `VersusArt.Draw`.
- `godot/Scripts/Boot/RomPicker.cs` (smoke): the new `Draw` argument, and the log line says "T358 presentation".
- `data/text/ru.json`, `data/text/en.json`: `versus.{asia,europe,america,africa}.{1,2}`. RU is the hack's text with its spacing (from column 9); EN is ours.
- `research/notes/T358-SPRITES.md`: section "Presentation screen 02/83: layout and motion (E18.o)".

## Confirmed
- The header depends only on the left team. Four variants, which are the left team's continent; all 14 left teams were checked in the emulator.
- Flag frame (team & 3) + 4 × side and emblem frame 8 + (team & 1) + 2 × side, checked for 5 pairs.
- Vehicle speeds (ship 2/8, jeep 3/8, plane 4/8 px a frame), start x 254, frame cadence 8: every frame of 858 matches for the 5 pairs.
- **Client against T358, left half and header, lines 3..169** (smoke shot `e14m-versus` against `menus-34-0283-t120`): 25 pixels differ.
  - The dots of Ё: the hack puts them in the row above; our glyph is one cell (11 px).
  - The ⚽ black pixels: a one-colour font glyph, as on every header (E18.g; 14 px).
  - The emblem, its shadow, the VS logo, the name and the flag with its shadow match exactly.
- The ship has the capture's shape (70 px wide) and speed. The E18.a capture labels are 42 frames behind the screen's t, so the ship's x in each capture fits the formula.

## Hypotheses / open
- The hack's 02/83 is assumed to start on the same frame as the original's 02/03, whose length and fades the client keeps (T358: 858 frames). Not compared side by side.
- The right half (right team's flag and emblem) uses the same code with side 1; the smoke pair is Japan 1 / Japan 2, so it was not compared against a T358 shot of the same pair.
- The jeep and the plane were checked by position and frame numbers, not by a picture.
- English headers are our wording.

## Tests
- Client build: 0 errors, 0 warnings.
- `Test-GodotClient.ps1` with the developer's pack (rebuilt today): "VERSUS art T358 presentation", "WEATHER ok", "FLOW ok: 0-6 ... Results".
- No unit-test change: the drawing rules are client code, and the sprite data was already covered by `T358SpriteImageTests` (E18.e).

## Handoff
- The ⚽ and Ё glyph differences belong to the font (two-colour ⚽, Ё with the dots above): a common-look follow-up.
