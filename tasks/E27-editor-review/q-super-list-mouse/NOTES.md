# E27.q Notes

## Cause (confirmed)
Godot's `Tree` builds the popup of a `CELL_MODE_RANGE` cell with text from its comma-separated options, each read as
`text:id`: the item's text is `get_slicec(':', 0)`, its id `get_slicec(':', 1).to_int()` (the index when that part is
empty). A pick sets the cell's value to the id. 19 of the 48 classic super names have a colon ("Звено $09: плоский…",
"T358: ракета вверх (конец $0F)"), so their item showed a cut name and set the value 0 ("Обычный удар") or a digit of the
tail (`$09` → 9). Arrow keys step the index and worked, so only the mouse was broken. Custom supers named with a colon had
the same problem.

## Change
- `TeamEditorView.Options(names)`: the options string of every Tree list cell; `,` → " /" (as before), ": " → " — ",
  other `:` → "—".
- Used by the super column (classic and custom supers), contact and AI columns, and the supers tab's "after" and "next"
  columns (no colons there today; one path for all lists).

## Verify
- Client builds (0 warnings). Text check: RU/EN super options had 19 with ':' each, now 0 with ':' or ','.
- Smoke through `task.py finish`. A mouse pick in the editor's window was not driven here: the developer checks it.

## Handoff
- none.
