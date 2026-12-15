# E27.h notes

## Files
- `godot/Scripts/TeamEditor/SupersView.cs` (rewritten): list = classic ids, "— Свои —", the mods' supers (★ name [pack]), an unsaved draft;
  "+ Новый" (from a classic super: `ShotPreview.FromClassic`; from a custom one: a copy with its art); phase table of parts (16 columns,
  tooltips; editable for a custom super, read-only text for a classic one with its chain link); id/name fields, "+ Фаза", "− Фаза",
  "Сохранить супер", "Удалить супер" (confirm; refused while a team uses it), "Импорт…" (PNG + JSON beside: format 2 opens that super with
  its art; format 1 classic export maps the original frames to cells; PNG alone replaces art of the same layout), "Экспорт…" (custom:
  format 2 file + art PNG, own art or the original frames drawn), "Назначить игроку" (event to the team editor), timeline seek.
- `ShotPreviewView.cs`: own art drawn for custom ids (`Art`), timeline strip of phases (runs of ids, playhead, click = seek).
- `TeamEditorView.cs`: super column lists classic ids then custom supers (`SuperRef`); `AssignSuper`; `ReloadKeepingDraft` (a super
  saved/deleted reloads the mods without dropping the team draft); `--new-super` launch flag (opens the supers tab with a new draft).
- `RomPicker.cs`: TEAM EDITOR smoke `OwnSuperSmoke`: new from Brazil's $1D flies the same, a phase bent (aim Y), export → import with own
  art, saved into my-teams, previewed from $31, given to the new team's kicker, team saved with the ref, delete refused while used; then
  team and super deleted, the mod folder gone.
- `src/Game.Core/Shots/ShotPreview.cs`: `FromClassic(rom, rule, id, key)`; `CustomSuper.cs`: `SuperPhase.LoopFrom` (the `$FC` target).
- `src/Game.Content/Teams/SuperFile.cs`: `loopFrom`; names up to 40 characters.
- `data/text/{ru,en}.json`: editor.supers.* (columns, tooltips, options, messages); `new_later` removed.
- Docs: CONTENT_PACKS §3.6 (`loopFrom`, names, editor).

## Findings
- Every classic super of both rules written as parts (chain → phases, subtype → speed/lift/timer/strength/clamp, script → steps with
  hold/loop-from/next) runs frame for frame as the original (`ClassicAsCustomTests`, X, Y, Z, ball frame, frame count, end).
- Godot's Tree does not draw a read-only range cell with options, and the unchecked check icon is nearly invisible in the dark theme:
  read-only cells are text, flags are "—/✓" option cells.
- Cameroon's vanishing ball ($19 holds frame $45, blank in CHR) shows on the timeline as phase 1 running with no ball drawn, as in the
  original (developer: it is the super's look).

## Tests
- Core `CustomSuper|ClassicAsCustom|ShotPreview` 12/12; Content `SuperFile|TeamRegistry|SuperSheet|TextTable` 17/17.
- Client build clean; screenshots (Movie Maker, 1024x720 crop): supers tab classic ($19 with timeline), new super editing view.
