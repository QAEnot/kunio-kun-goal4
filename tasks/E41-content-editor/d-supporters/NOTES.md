# E41.d Supporter library and animated effects

## Implementation

- StadiumObject, StadiumFile and StadiumObjectLibrary handle per-object template storage, validation, independent copies, resizing and placement on either layer. Object kinds 5–7 are new. Existing files retain their version and defaults. Missing or invalid templates do not block healthy entries.
- StadiumEditor.Presets has 11 bilingual examples, search, preview, placement, save and confirmed deletion. StadiumEditor.Effects and the existing inspector handle colours, bounds, order, tempo, density and triggering side. The preview repeats a 120-tick goal with a 36-tick gap. See docs/CONTENT_PACKS.md.
- StadiumChoice and StadiumSkin compose the procedural art with the existing cloth and static owner maps. A burst can start on the field on MatchAction.Goal and starts again when entering the 00/05 cutaway. The home marker follows ClassicBallBounds.Goal. PpuFrameSource collects facts even for a stadium with effects and no crowd. No new gameplay, sound, replay or network rules.
- The 16-step drum, 96-step plume, parabolic streamers and their timings are new local design choices. Drums are visual only. No claims of original game effects.

## Checks and local artifacts

- Game.Content.Tests Stadium covers template persistence, independent copies, invalid inputs, resizing and stadium round trips. Game.Presentation.Tests StadiumSkinTests covers score side, a miss, expiry, layer ordering, scoreboard, drum speed and smoke. The cutaway test enters the goal transition with a home goal and counts the confetti ink on composed frames with each team's trigger.
- Godot smoke on the source and Windows export passed. It previews all 11 entries, checks animated pixels, insertion, saving, filtering, copies, undo, smoke controls and confetti. At 1024 × 720 the headless window check showed the library controls and all 11 entries, including a 298 × 233 preview at minimum window size.
- Local artifacts/E41d-build/kunio-editor adds Арена болельщиков and the previously imported 845 tracks from 14 NSF files. KunioEditor.exe and the three-second Brazil vs Korea kickoff ran headless. NSF playing=True, 0 audio drops or underruns. The match clock logged 7 dropped steps, also seen in E41.c under this check. No full manual match or long performance test. Exported pack smoke checked a local NSF and fallback.
- artifacts/E41d/effects.html uses the renderer's indexed frames for the two sectors, 52 frames each for idle and both goal sides. Chrome headless checked switching, play, seeking and mobile width. Builds, generated media and local assets stay outside Git.

## Follow-up

Consider optional drum audio and crowd chants with their own volume control and simultaneous playback with NSF music.
