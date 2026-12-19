# E27.r — palette and drawing

- [x] The player and emblem palettes are distinct and reversible, custom skill frames can be painted and the editor smoke covers editing and reloading.

## Changes and evidence

- `ArtEditorView.cs`, its Palette and Frames partials, `ArtCanvas.cs` and their Godot UIDs implement direct selection, two inks per target, colour sampling, usage highlighting, heads at a larger scale, grid, five thumbnails and a 64-step history. The canvas interpolates dragged strokes. The first changed pixel records the previous state. No-op clicks retain redo.
- The existing TeamArt and TeamArtSheet layouts keep slots 7–11 editable on players and 3–15 on emblems. All 15 opaque indices remain available. A temporary RGB override drives the canvas, thumbnails and animation until the user applies it. Copying transfers the five RGB triples. Recent colours are local to the view.
- `TeamEditorView.cs` exposes saving from Graphics. `SkillsView.cs` and `SkillsView.Preview.cs` open the painter on a copy of the active pose and palette. Accept writes changed pixels to this phase and changed palette entries to the selected character. Untouched poses remain references. Ctrl+Z on Graphics follows the affected character even if the emblem was previously selected.
- `data/text/{ru,en}.json`, `docs/{ART_EDITOR.ru,CUSTOM_SKILLS.ru,SKILLS.ru,BUILD}.md`, `scripts/Build-Release.ps1` and `deploy/release/README.ru.txt` cover UI text and distribution of the Russian guide. No changes to gameplay, content formats or networking.

## Verification

- Game.Content.Tests filtered to TeamArt, SuperFileTests, TeamRegistryTests and TextTests passed 48/48. Game.Presentation.Tests T358PlayersTests passed 5/5.
- `RomPicker.cs` extends the Godot editor smoke with preview and cancellation, invalid HEX, undo and redo, shared slots, two inks, copying, head and emblem painting, a blocked click, an empty skill frame and a changed frame with palette edits. Saved data was reloaded and used in a match. The client build, project smoke, exported Windows editor startup and exported game smoke passed.
- A temporary SceneTree test delivered pointer and key events at 1024×720 for thumbnail selection, left and right swatch clicks, X, sampling with right click and Alt, HSV application, drawing, keyboard tools and accepting a skill frame. Also reviewed the palette and preview at 1366×768 with HEX input. Local screenshots and the Windows preview are under ignored `artifacts/E27.r/`.

## Follow-up

No new gameplay hypotheses. Try a full drawing session with a real team to assess tool placement and zoom preferences. The release packaging script includes the new guide for the next release. This task built only a local preview.
