# E27.a notes

## Files
- `godot/Scripts/TeamEditor/RosterView.cs` (new): the six characters standing, team art + default kit, character 5 (keeper slot) with
  the goalkeeper's body; cells cut to the union of the six frames' pixels, zoom 2; number + name under each; redrawn on every change
  (graphics edits included) and on a name edit.
- `godot/Scripts/TeamEditor/TeamEditorView.cs`: "+ Новая команда" in a header row over the team list (outside the list's scroll; tooltip
  "new team from the selected one"); the right tool row keeps Save / Hide / Delete; roster under the team fields; the list column has a
  minimum width of 230 px.
- `godot/Scripts/Boot/RomPicker.cs`: TEAM EDITOR smoke checks the roster's frame.
- `data/text/ru.json`, `en.json`: `editor.new` ("+ Новая команда"), `editor.new.hint`, `editor.roster`.

## Findings
- Neutral pose = movement $01 (standing): its T358 script shows frame $00 only. Movement $00's script shows frame $88, which has no
  record (scratch run over the pack's image, 2026-12-15).
- Movie Maker frames of the editor (`--write-movie`) are cut to the project's 1024 x 720 viewport while the window opens larger, so the
  list column looks collapsed in them; a screen capture of the real window shows the layout as it is.

## Checked
- Editor window (Brazil): list with the pinned button, roster of six with their heads, kit and the keeper's body.

## Left for E27.c
- The trajectory preview still sits under the characters' table; it moves to the supers tab there.
