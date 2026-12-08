# E18.l Tactics as T358 02/87: notes

## Files
- `godot/Scripts/Ui/Screens/TacticsScreen.cs`. The look of 02/87 page 1:
  - **Questions**: at y 16 / 120, Да at x 192, Нет at 216, both white. The marker sits between them on the active question; the other questions show "▶" before Нет.
  - **Board**: 160 × 80 at (24, 32), a 2-px edge, the halfway line at x 101. The goal box is 26 wide, y 48..95, its side open from y 56 to 87.
  - **Positions**: per position the face (menu object type 5 frame 7, head of the position's character) and the label (frames 3-6: GK, DF, MF, FW) at the hack's places. Without the hack's objects the role text is drawn instead.
  - **Humans**: a human's marker ①–⑫, with Ⓒ for the captain, at (x − 16, y − 23).
  - **Formations**: white at x 200, y 72 / 88 / 104; ▶ or the marker at x 192.
  - **Cards**: a 2-px box (16, 136)-(239, 215), cards 104 apart and 24 down. Each card has the number in the hack's square (❶–❻) and the name, both white. A row lower: HP white, strength blue, the speed letter white, and the behaviour icon in its colour (★ yellow, ☹ red, ? violet, ♥ green).
  - **Assign stage**: positions not yet filled show no face.
- `src/Game.Content/Packs/T358Font.cs`: new glyphs, taken from plane 0 unless noted:
  - ❶–❻: page `$5000`, tiles 16-21;
  - ①–⑫, Ⓟ, Ⓒ: page `$4000`, tiles 64-77;
  - ☹ (`CardCross`, the card icon "×"): tile 119, taken by its shape (`Masked`: every colour except 0 and 2), because its colour 6 has no plane-0 bit.
- `godot/Scripts/Ui/UiCanvas.cs`, `UiScreenView.cs`: the extended colours `Stat`, `Star`, `Cross`, `Question`, `Heart` (`$43`-`$47`). They are the hack's background row 0, slots 3-7: 2090D0, FCD830, FC3030, A070E0, 30FC30.

## Confirmed (emulator probe `T358Machine`, 02/87, 2-1-2, t = 120)
- **Objects** 0-11 come in pairs at the same point: even objects are faces (frame 7), odd objects are labels (frames 3 GK, 4 DF, 5 MF, 6 FW). Position p is objects 2p and 2p + 1.
- **Characters**: on this screen `$0532[o]` holds position o / 2's character. The team is `$052C[o & 1]`.
- **Places** (hack x, y): MF (120, 87); FW (160, 63) and (160, 111); DF (80, 63) and (80, 111); GK (48, 87). Facing is 0 for every object.
- **Background tiles**:
  - the squares: `$5000` tiles 16-21;
  - "1©": `$4000` tiles 64 and 77, at row 9, columns 13-14;
  - the strength digits: `$4000` tiles 112-116, the same shapes as the font's digits, colour 3;
  - the icons: tiles 117 (♥), 118 (★), 119 (the "×", a face), 120 (?). ★ ♥ ? have the font's shapes; 119 does not.
- **Comparison** with `tac-120` (the probe's frame), counting the pack's white as the hack's:

| Region | Pixels that differ | Cause |
|---|---|---|
| Board, faces, labels, box, cards, formations | 0, except below | |
| Board | 36 | the black outline of ①Ⓒ (plane 0 has only the white part) |
| Questions | 14 each | the ⚽'s black |
| Question 1 | 29 | the blinking marker |
| Box | 6 | Ё (the hack writes Ёрицунэ; the font has no one-tile Ё) and the ♥ highlight (2 white pixels drawn green) |

## Hypotheses / open
- **Places for 1-2-2 and 2-2-1**: taken from 2-1-2's columns (one player of a role at y 87, two at 63 / 111). Not probed.
- **Human marks**: "①Ⓒ" for the other humans' positions and for side 1 is inferred: the probe had one human, the captain.
- **Assign stage**: the hack's look while assigning was not captured. The client keeps its own: no face on open positions, the marker by the filled one, used cards dim.
- **Plan page**: stays on this page (developer). Not restyled here.
- **Pack**: the new glyphs need a pack rebuilt with `--t358`. An older pack draws nothing for ❶–❻, ①Ⓒ and ☹.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors, 0 warnings.
- `Game.Content.Tests` filtered Font|T358: 16 of 16, 1 min 26 s.
- `Test-GodotClient.ps1` with a pack built from this branch (`pack18l`): TACTICS ok, FLOW ok (5 locker rooms), all smokes ok.

## Handoff
Next in E18: m (forecast), then k, p, q, r. Font follow-ups: two-colour glyphs (⚽, ①Ⓒ), Ё.
