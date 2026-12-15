# E27.b notes

## Files
- `src/Game.Content/Teams/TeamArtSheet.cs`: `HeadGroups` (frames by head composition, mirrors folded), `Geometry` → `TemplateLayout`
  (v2 positions), `HeadGroup` (first frame, frames, head box), `RectI`; `Export` writes v2, `ExportV1` the old sheet; `Import` reads
  v1 (by size) or v2; `Layout(..., bodies: false)` lays out head pieces only; palette entries 112-127 = preview copy of character 1's.
- `tests/Game.Content.Tests/Teams/TeamArtSheetTests.cs` (new).
- `research/notes/SPRITE_TEMPLATE.md` ("Template v2"), `docs/CONTENT_PACKS.md` §3.20.

## Findings
- T358's image: 136 frames with heads, 26 head groups (36 compositions; mirrored ones folded); the largest head is 24 x 24.
- v2 sheet 936 x 384 (v1 864 x 4672, 11x fewer pixels); PNG of Brazil 25 171 bytes (v1 208 984).
- With heads only in the cells, v2 can be read over any team's art; v1 only over the art it was exported from (a v1 sheet of team A
  read over team B's art gives BadIndex where B's transparent head pixels let a body pixel own the place).

## Tests
- `python scripts/task.py test Game.Content.Tests "TeamArtSheet|TeamRegistry"`: 17/17 (new: groups cover every frame once; v2 at least
  4x smaller; every classic team round-trips; a template carries every drawn head pixel (v2 over other teams, v1 over its own); one
  changed head pixel changes only its tile; a wrong size is refused).
- The editor's export / import buttons use the new code unchanged (`ArtEditorView`); the TEAM EDITOR smoke's round trip goes through v2.
