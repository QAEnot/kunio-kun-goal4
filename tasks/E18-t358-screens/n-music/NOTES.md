# E18.n Music as T358 02/8B — notes

## Files
- `godot/Scripts/Ui/Screens/MusicScreen.cs`:
  - the layout of the hack's 02/8B: title "⚽ Выбери музыку своей команде" from column 1 (x 8, y 16);
  - right column at x 88, left column at x 16, rows 6 + 3 × line (client y 40 + 24 × line);
  - every item white over a dotted rule 11 lines below its top (odd pixels, left x 17..71, right x 89..223);
  - rows without their tune in the pack stay dimmed (client only: the hack has them all);
  - the cheerleader (`Cheerleader` element, `Cheer` table, `CheerFrame`);
  - the cursor starts on Рандом;
  - Up/Down step through the whole list with a wrap;
  - Left/Right go to the other column on the same line;
  - the constructor no longer takes the chosen tune.
- `godot/Scripts/Ui/Screens/MusicView.cs`: counts frames for the animation (60 a second, as `LockerRoomView`).
- `godot/Scripts/Boot/RomPicker.cs` (scope extended): the music smoke starts on Рандом and walks Right, Up, Up, Up.

## Confirmed (emulator probe, `T358Machine`, 02/8B of side 0, capture `locker-47`)
- **Cells**:
  - title at row 3, the ball at column 1;
  - right column at column 11, left column at column 2;
  - text rows 6, 9, …, 27;
  - rules on NES line text top + 11, every other pixel from the cell's x + 1.
- **Cheerleader**:
  - object 0, type 7, at (48, 88);
  - colour block `$35`, menu kit 0 (E18.e);
  - animation from the screen's first frame, a 100-frame cycle: frame 0 ×16, 5 ×2, 4 ×3, 3 ×4, 1 ×16, 3 ×4, 4 ×3, 5 ×2, 2 ×16, 5 ×2, 4 ×3, 3 ×4, 1 ×16, 3 ×4, 4 ×3, 5 ×2.
- **Cursor `$05CA`**:
  - 0 on entry, the marker object at (8, 103);
  - rows: 0 Рандом, 1-5 Ромхак1-5, 6-13 the right column (the order of `T358Music.List`);
  - Up/Down: ±1 with a wrap (0 ↔ 13, 5 ↔ 6);
  - Left/Right: the other column on the same line (row r ↔ r + 8, both keys);
  - on rows 6 and 7 Left/Right do nothing;
  - `$055A` takes `T358Music.List[row]` at each move (the preview).
- **Tiles of "Nekketsu" / "Technos"** (background cells):
  - Latin small h k n s t u are page `$4000` tiles 106-111 (u = 111, not in T358-FONT.md);
  - e, c, o are the Cyrillic е, с, о (page `$5800` tiles 5, 18, 15).

## Comparison
`flow-18-Music-p0` against `locker-47` (client y = NES y − 8), the pack's white (255,254,255) counted as the hack's (252,252,252):

| Region | Pixels that differ |
|---|---|
| Title, left column, marker, rules | 0 |
| Right column | 550: "NEKKETSU" / "TECHNOS" in capitals (the pack font has no small Latin) and "Самба N03" with a space (client spelling) |
| Cheerleader | 1409: another frame of the animation |

Frames 1 and 2 rendered by the client (frames 30 and 55 of the screen) against the hack's at the same time: 0 pixels differ in x 0..79, y 30..83. At frame 5 the hack is still fading in.

## Hypotheses / open
- **Marker blink**: the marker object alternates its frame with `$7F` and is off one frame in four. On the capture it is steady; the client keeps it steady, as in the locker room.
- **Lower-case Latin**: drawing it needs h k n s t u (and е/с/о for e/c/o) in the pack font. Other mixed-case Latin strings ("Start", "Select") would then mix glyphs, so this is a font decision for the developer: a follow-up, not done here.
- **Side 1**: side 1's captain not probed (marker "2" expected, by `MarkerSide`).
- **Second visit**: the cursor on a second visit was not probed (the client always starts on Рандом).
- **Fade-in**: the hack fades in over the first ~10 frames; the client does not (all menu screens).

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors, 0 warnings.
- `Test-GodotClient.ps1` with a T358 pack (`pack18j`): all smokes ok.
  - `KUNIO SMOKE MUSIC ok (T358 tunes available)`.
  - FLOW ok: 5 locker rooms; Music screen in the flow.

## Handoff
Next in E18: i (settings, weather), l (tactics), m (forecast); h waits for the developer's screenshot. Font follow-up: small Latin, two-colour ⚽, Ё.
