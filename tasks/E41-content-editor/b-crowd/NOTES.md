# E41.b Animated crowd sections

## Files and design

- StadiumCrowd, StadiumObject and StadiumFile add opt-in crowd sequences to existing fan objects. Eight original 12 × 14 poses, two shirt colours, per-frame indexed paint, 1–12 frames per reaction and 2–60 display ticks per frame. Old objects stay static and disabling preserves custom edits. Copies own their sequence arrays.
- StadiumEditor.Crowd, Objects, Boards and StadiumEditor add the shortcut, editor and preview. The selected reaction is relative to that section. The opposite side previews a complementary reaction. The frame grid paints overrides and erases back to the underlying pose.
- StadiumChoice, StadiumSkin.Crowd, ClassicPresentation and PpuFrameSource share the owner mask with the advertising boards. A wave offsets eight groups of columns. A frame paints only exposed pixels in groups whose pose changed. Changes affect neither RAM nor collision masks. The visual clock advances only during displayed unpaused frames.
- MatchFact.Goal detail comes from ClassicBallBounds.Goal. The score for the 00/0A victory scene is the pair used by ClassicMatchFlow. The other stadium scenes are 00/05 goal, 00/08 break and 00/0C draw (E22.c). MatchReferee.Record and Process supply the evidence for using woodwork, restarts after shots and stopped balls as miss signals. Ordinary contacts cancel the pending attempt. These are local visual cues and do not change statistics.
- The two-second in-play reaction, alternating poses, wave, opponent cheers for a miss and disappointment for conceding are presentation choices. To see reactions during play use the Pitch layer. No extra cutaway was added. Penalty and network rollback edge cases were not individually played through.
- docs/CONTENT_PACKS.md covers controls and serialization. All pack assets, music and demos remain local.

## Verification

- Game.Content.Tests filtered to Stadium passed 24 cases. Game.Presentation.Tests StadiumSkinTests passed 14. Tests cover eight distinct poses, optional paint persistence, copy isolation, bounds and invalid sequences, ticks, occlusion, opposite sides and score changes.
- Godot headless and exported Windows smoke passed. The smoke draws one fan pixel, checks undo, redo, disabling, duplication, ordering, preview, reload, motion at half-time and existing advertising overlays. Headless UI navigation at 1024 × 720 checked + Fans, common controls and switching back to Tiles.
- A separate 3-second Windows startup test used the new demo stadium and an imported song. Active NSF with no audio underruns. This is a startup test only. The five interactive HTML examples were generated from the same renderer, with animation and loop checks in Node.
- Local examples in artifacts/E41b and standalone export in artifacts/E41b-build/kunio-editor. The arena includes both teams on both layers, the previous demo's advertising and flags and a local copy of the E41.a music library.

## Handoff

Consider a reusable gallery of fan animation sequences and frame sheets. Check extended live play and penalty reactions separately.
