# E27.p notes

## What the files now say (editor language, data/text `superjson.*`, 44 ids RU/EN)
- Format 2 (own super; export and the mod's saved `supers/<id>.super.json`): header (how to make a new super: "+ Новый" →
  "Экспорт…" → edit JSON/PNG → "Импорт…" → "Сохранить супер" → "Назначить игроку"; where the saved files live), **where the ball's
  sprite comes from** (with art: `look` N = PNG cell N, 8 a row; without art: the game's ball frame byte, +128 = not mirrored, e.g.
  frame $18 mirrored → 24, not mirrored → 152), a note before every block/field (`format`, `id`, `name`, `startSound`, `art` and its
  fields with the PNG size rule), the phase reference before `phases` (every field incl. the optional ones the writer omits:
  range, default, example), "Фаза N" in each phase.
- Format 1 (classic export): what it is and that the game never loads it; what the import reads (`super`, `rule`, `sheet`, `looks`);
  `frame`/`mirrored`/`spriteSet`/`bank` are pointers into the game's graphics, read, not written (the match picks set and bank);
  per look cell: its own-super look number with art (cell) and without (frame byte); phases and path explained, mapped to format 2.

## Mechanism
- `src/Game.Content/Teams/JsonNotes.cs` (new): writers put marker properties `"//": "id|args"` before the property they explain (never
  last, so commas stay right); `Apply` turns marker lines into `//` lines at the same indentation (text ids from `Strings`, `\n` =
  new comment line). `ReadOptions`: comments skipped, trailing commas allowed.
- `SuperFile.ToJson(..., notes)`, `SuperSheet.Json(..., notes)`, `ModWriter.SaveSuper(..., notes)`; `SuperFile.Parse` reads with
  `ReadOptions` (pack loader); the editor's import and the TEAM EDITOR smoke too.
- Gameplay hash: of `CustomSuper.Canonical()`, so comments never change it. The manifest's file hash is of the bytes (as before).
- A text table entry is at most 1000 characters: the phase reference is one id per field (`superjson.f2.p.*`).

## Tests
- Content `SuperFile|SuperSheet|Text|PlayerNames`: 33/33. New: `CommentedFileIsTheSameSuper` (ru/en, with and without art: no
  markers left, notes present, canonical bytes equal, hand-added `//`, `/* */` and trailing commas accepted);
  `CommentedExportHoldsTheSameValues` (ru/en: per-cell notes, plain JSON readers refuse, values equal to the plain export).
- Samples (Brazil $1D, RU) looked through: format 1 999 lines, format 2 107 lines.
