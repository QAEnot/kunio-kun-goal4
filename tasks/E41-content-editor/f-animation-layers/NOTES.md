# E41.f Stadium animation and layers

## Changes

- Game.Content/Packs/StadiumAnimation and StadiumObject store immutable indexed frames, timings, trigger, playback and optional layer metadata. StadiumFile validates contiguous groups on each map. StadiumLayers supplies member selection, block ordering and group movement clamped at the first edge. StadiumObjectLibrary places independent copies. Old files have no required new fields.
- StadiumSkin.Animation, Cloth, StadiumSkin and StadiumChoice composite transparent clips in object order. Timing uses the visible frame counter for continuous clips and the existing crowd event clocks for goal, miss and victory. Hidden objects are omitted from fixed and moving overlays and implicit ambience. Locks are editor-only. Gameplay, soundtrack code and protocol are unchanged.
- StadiumEditor.Layers, Objects, StadiumCanvas, Gallery and Presets implement multiple selection, naming, hide, lock, grouped operations, templates and selection outlines. Groups are flat and local to a background. Members retain their own artwork and sizes. The frontmost selected position anchors a new group. A mixed visibility selection becomes visible when grouped.
- StadiumEditor.Animation, Timeline, StadiumAnimationCanvas and Png support drawing, transparent pixels, fill, onion skin, shifts and mirrors, canvas resizing, PNG sequences, sheet grids, durations, playback and draft history. Apply creates one undoable stadium edit. Boards, Cloth, Crowd, Effects and Sound coordinate previews. Play layers simulates the selected event even if the active item is locked. See docs/CONTENT_PACKS.md for limits and storage.
- StadiumAnimationExamples includes four original editable examples. They are generated as ordinary frames with no external assets. The size limit of 376832 indexed pixels per clip matches a full pitch picture and the existing file budget. Mode and trigger numbers are local design choices.

## Checks

- Game.Content.Tests Stadium 33 passed. Game.Presentation.Tests StadiumSkinTests 28 passed. Includes sheet order, immutable copies, bad inputs, constrained groups, timing, event selection, transparency, occlusion, scoreboard and composed live pitch through quiet resimulation.
- StadiumEditor.AnimationSmoke in Godot source and Windows export checks import and rejection, PNG round trip, frame history, placement, cancellation, reusable copies, naming, grouping, group move, lock, hide, ordering, duplicate, delete, undo, persistence, reaction side and PNG conversion. The editor smoke works on a temporary mods directory.
- Two additional headless Godot checks at 1024 × 720 injected a mouse stroke, duplicated a frame, applied a two-frame clip and used Ctrl-click to group and ungroup two pitch advertisements. The animation window fit at its 872 × 604 minimum with a 532 × 260 drawing area.
- The standalone artifacts/E41f-build/kunio-editor demo contains Арена в движении, a Russian quick guide, example sheets and the existing 845 tracks. Three-second Brazil vs Korea kickoff reported 174 picture frames, zero audio drops or underruns and seven dropped match clock steps as before. Exported pack smoke passed including NSF.
- Local artifacts/E41f/animation.html previews all four examples and lets users download sheets. Chrome headless tested play, frame selection, group visibility, narrow layout and four PNG downloads (192 × 32, 240 × 32, 216 × 40, 768 × 16). The local sheets are also in animation-sheets.zip. No exported content in Git.

## Handoff

No long manual game, full-size layer stress test or live multi-client session. Saved designs remain local. PNG does not carry timing or trigger metadata. A future step could package the stadium and its dependencies in a single portable archive.
