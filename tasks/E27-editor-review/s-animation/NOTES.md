# E27.s — pixel tools and animation

- [x] Both toolsets work with protected artwork and custom skill frames. Tests and notes are complete.

## Changes

- `ArtEditorView.cs`, its Drawing and Palette partials, `ArtCanvas.cs` and Godot UID. Shared shapes, 1–9 px brushes, replacement by palette index, rectangular selection, move and paste previews, reflection, cursor-centred zoom and panning. A transfer checks all opaque pixels against the canvas and existing head/body mask. A rejected transfer leaves the source in place. Undo groups a drag or transformation as one edit. The private pixel clipboard uses the target's palette.
- `SkillsView.cs`, Preview and Timeline partials and Godot UID. Render the selected character on a scrollable strip. Every thumbnail corresponds to an existing phase. Moving it moves all commands, while frame transfer deep-copies only the currently visible artwork. The overlay uses the end of the preceding phase and the beginning of the next. The animation-only view hides gameplay controls. Preview rates and looping are local. Duration edits use the existing phase steps.
- `RomPicker.cs`, both language tables in `data/text`, `docs/ART_EDITOR.ru.md` and `docs/CUSTOM_SKILLS.ru.md`. No changes to the team format or simulation.

## Evidence and checks

- Game.Content.Tests TeamArt, SuperFileTests, TextTests and TeamRegistryTests passed 48/48. Game.Presentation.Tests T358PlayersTests passed 5/5.
- Godot smoke covers shapes, disjoint colour replacement, flips, overlapping moves, boundary rejection, paste history, frame isolation, phase order and transfer across skills with the destination's jump, speed and duration intact. The saved custom frame and palette were reloaded. Exported Windows editor startup and game smoke passed.
- A temporary SceneTree test injected mouse and key events for zoom, middle drag, timeline drag and scrolling, painting, copy/paste, area moves, undo, brush size, overlays, committing and reopening. Checked preview timing, wrap and stop. An early test caught Esc closing the whole painter. With the dedicated window, Esc cancels the colour edit, paste or selection and keeps the frame open in all three tests.
- Inspected Godot layouts at 1024×720 and 1366×768. The local test scripts, screenshots and Windows build are under ignored `artifacts/E27.s/`.

## Follow-up

No new gameplay hypotheses. Try a short animation with the intended art workflow before extending it with layers. Windows build only. No public release.
