# E7.y notes

## Files
- `godot/Scripts/TeamEditor/TeamEditorView.cs`: the skills column is a Tree custom cell (`SkillsCell`); a click
  (`CustomPopupEdited`) opens `_skillsMenu`, a PopupMenu with 8 check items ($80..$01, tooltip each) that XORs the
  mask into `CharacterDraft.Skills` (`SkillToggled`). Cell text = names of the bits on (empty for 0); tooltip = `$XX`,
  the on-skills' tips, the column tip. `case ColSkills` in `CharacterEdited` now returns (the custom cell also fires
  ItemEdited with range 0). Column width 70 -> 160. Byte layout, pack format, Core unchanged.
- `data/text/en.json`, `data/text/ru.json`: `editor.skill.<XX>` + `.tip` for 8 bits (names from
  research/notes/T358-SKILLS.md; $10 tip says slot 5 only; $01 says set by condition); `editor.col.skills.tip`
  rewritten (no raw-bit text; the shot from the ball is not a skill).

## Verified
- `dotnet build godot/Kunio.Client.csproj`: 0 warnings, 0 errors.
- Game.Content.Tests `TextTests`: 6/6.

## Open (visual check by the developer)
- Click a skills cell: popup appears under the cell (position uses `GetScreenTransform`), toggles stay open,
  save/reopen keeps the byte (Kunio $40, Geney $90 unchanged when nothing is toggled).
- Read-only (classic) teams show the names as plain text.
