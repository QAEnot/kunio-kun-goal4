# E41.c Flag and banner animation and fan sheet import

## Changes and evidence

- StadiumObject and StadiumSkin.Cloth implement an opt-in travelling wave on a flat flag or banner. A flag has a fixed pole and an anchored edge. Both ends of a banner stay in place. The 16-phase displacement, travel limit, speed and eight-tick default for new fan frames are local art choices. No simulation or network changes.
- StadiumChoice builds separate cloth buffers using the fixed layer owner maps. Fabric is composed in object order. Rebuilding the moving layer reveals the current crowd and rotating slides underneath. Folded artwork, including team badges, respects palette fades and scoreboard protection. Existing flags and boards without Cloth remain unchanged.
- StadiumCrowd, StadiumEditor.FanSheet, Crowd and Png support 12 × 14 PNG cells, 1–12 per selected reaction. Source and brush overrides stay separate in stadium JSON. Empty and partial cells fail before an undo snapshot. A flattened PNG uses one colour variant and carries no timing. docs/CONTENT_PACKS.md documents the format.
- StadiumEditor.Cloth, Boards, Objects and StadiumEditor coordinate object controls, preview and smoke tests. Speed and vertical travel are adjustable. Changing slides and moving the fabric have independent clocks.

## Verification

- Game.Content.Tests Stadium 27 passed. Game.Presentation.Tests StadiumSkinTests 20 passed. Coverage includes 2 × 2 sheet order, preserved durations, undoable edits, persistence, invalid cells, minimum sizes and one-pixel travel, anchored ends, occlusion, scoreboard, fade and independent page cycles.
- Godot smoke reimported an exported PNG and compared the result, checked invalid size and undo, then verified motion in preview and measured both flag and banner seams during the match break. A separate 1024 × 720 headless UI test created each new object and checked controls.
- The standalone demo under artifacts/E41c-build/kunio-editor includes a stadium with two flags, three hanging banners, and a fan sequence loaded from indexed sheet cells. The 3-second Windows kickoff check used this arena and an imported song. No audio underruns. The offline flags.html example uses the renderer's indexed frames. Node checked playback, seeking and 48 frame dimensions. The five template PNG files and preview are bundled in artifacts/E41c/fan-templates.zip.
- Prior builds and user files were left untouched. No local assets in Git.

## Handoff

Long matches and stress cases with dozens of overlapping full-size fabrics were not played manually. A possible next addition is a shared gallery of supporter reactions and PNG sheets.
