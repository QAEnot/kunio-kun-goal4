# E40.b — Editable stadium objects

## Changes
- Game.Content/Packs/StadiumFile.cs and StadiumObject.cs store and draw ordered records on either map.
  Optional Objects keeps previous stadiums readable. The 64 object limit and 8 pixel minimum are
  editor choices. These have no simulation meaning.
- Godot StadiumEditor, StadiumEditor.Objects, StadiumCanvas and StadiumEditor.Png support selection,
  drag, scaling, exact bounds, stacking, duplication, deletion, palette, text, undo and redo.
- Boot/StadiumChoice resolves stable IDs from the installed pack, including custom team badge layers.
  It maps the team palette to the 64 local NES colours and preserves transparent slot zero.
  The editor and game share the same compositing path. No new game state, protocol or pack data.
- StadiumObjectTests, docs/CONTENT_PACKS.md §3.8.1.

## Evidence and limits
- EmblemSlots, TeamArt.BadgeLayers and StageColour use the existing T358SpriteImage sources.
  Banners use PixelFont. The supporter motif and two-colour flag are original editor decorations.
- The pitch and stands are separate maps. A 256 × 48 banner at (256,144) covers the board under
  the half-time score. The sides of the wide frame wrap into the other 256 pixels.
- Stadium files contain no copied team graphics. A missing team leaves the emblem blank. Team art
  changes appear on the next preview refresh or match load. Existing paint-only PNG export stays
  independent. Editing in older builds can discard object records.

## Checks
- Ten Game.Content.Tests matching Stadium passed, including a file without Objects, invalid bounds
  and ink, independent copies, stacking, missing logos, crowd and flag colours.
- Godot headless flow reached results 2–7. The editor smoke generated mouse events, checked a
  two-motion drag and single undo, resize, stacking, deletion and exact preview after reload.
- Export in artifacts/E40b-build/kunio-stadium. Exported Kunio.exe passed pack smoke with six
  objects. Inspected artifacts/E40b/stadium-{field,stands,kickoff,break}.png. The two match shots
  come from a private kickoff and break with the saved design via ClassicPresentation and ModernView.
  No manual desktop mouse session. The network protocol and gameplay are unchanged.

## Follow-up
Consider a custom PNG as an individually movable object for advertising designs.
