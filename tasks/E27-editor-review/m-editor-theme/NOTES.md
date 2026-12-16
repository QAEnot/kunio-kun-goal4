# E27.m Notes

## Change
- `godot/Scripts/TeamEditor/EditorTheme.cs` (new): the editor's theme, built in code and set on `TeamEditorView` (its tabs,
  dialogs, popups and tooltips inherit it). Dark slate palette (background `#1b2030`, panels `#232a3b`, fields `#2c3548`) with one
  blue accent `#4c9aff`:
  - check boxes: own 18 px marks with a light frame in all four states (unchecked / checked, enabled / disabled); the disabled
    unchecked box of the default theme was nearly invisible (classic teams show their flags disabled); the same marks for Tree;
  - buttons and option buttons: bordered, distinct hover / pressed / disabled (disabled text `#8a93a6`, still readable);
  - line edits and spin boxes: bordered fields, focus in the accent, read-only values in light grey (classic teams are read-only);
  - tabs with an accent top line on the selected one; tables and lists with a selection in the accent, framed headers;
  - opaque framed tooltips (the default ones were translucent over the table), popup menus, scroll bars with a visible grabber.
- `TeamEditorView._Ready`: `Theme = EditorTheme.Build()`.

## Checks
- Client build clean; Movie Maker captures of the Team, Graphics and Super shots tabs; a window capture with a tooltip.

## Not changed
- The phase table keeps its "—/✓" option cells (they work in read-only rows where Godot draws no check box).
