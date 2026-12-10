# E7.v notes

## Files
- `godot/Scripts/TeamEditor/ArtEditorView.cs` (new): graphics tab: character 1-6 or emblem, frame (136 frames with heads), zoom;
  pencil, eraser, fill (4-way, through the frame's ownership map), picker; undo/redo (64 steps, whole-art snapshots); swatches of the
  15 slots, colour pickers for slots 7-11 (character) and 3-15 (emblem); export / import of the PNG template (problems listed in
  the status line, at most 8). `ArtCanvas` draws the frame (head area lighter, body dimmed, anchor cross).
- `godot/Scripts/TeamEditor/TeamEditorView.cs`: tabs "Команда" / "Графика"; the shown art (`ArtOf`: own or inherited file, else the
  classic team's from the image); a new team starts with the shown art; Save writes the art file only when the art differs from its
  classic team's (or the team already has one); `--art` opens the graphics tab.
- `godot/Scripts/Boot/RomPicker.cs`: TEAM EDITOR smoke: the unchanged template round trip keeps the art, one changed head pixel makes
  the new team save an art file and get an image team (14+).
- `data/text/ru.json`, `en.json`: `editor.tab.*`, `editor.art.*`.

## Checked
- Frame of the editor (demo mod team "Волки" from Brazil, graphics tab): player 1 frame $00, head editable, body dimmed, swatches.
- No test runs (developer: none in the E7.f/g chain); the smoke runs with E7.r.

## Open
- An animated preview of the edited frames is E7.r.
- Tiles that no frame draws (120 of 256 per character) are not shown.
