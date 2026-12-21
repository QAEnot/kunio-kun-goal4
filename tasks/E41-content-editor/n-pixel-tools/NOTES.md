# E41.n Stadium drawing tools

## Implementation

- StadiumPatch in Game.Content implements bounded rectangular crop and paste, optional transparent skip, mirrors, quarter turns, shift and connected fill. It holds detached indexed pixels. No changes to the saved schema, gameplay or network.
- StadiumAnimationCanvas tracks selection, previews the clipboard at the cursor and commits stroke masks. StadiumEditor.Pixels applies operations in timeline order to Ctrl or Shift selections. Copy one region to stamp several frames or copy multiple frames to the same number of targets. The clipboard remains internal to this editor session.
- StadiumEditor.Animation and Timeline keep frame selection and rectangle in undo history. Each batch produces one history entry when pixels or canvas dimensions change. Whole-clip turns can swap dimensions. Turning a non-square region replaces pixels in the destination rectangle. Fixed canvases reject oversized rotations.
- StadiumEditor.PixelSources, Crowd and Tiles open the same tools on current reaction frames and individual tiles. Changed pixels become overrides. Erasing restores the underlying pose or tile on Apply. Existing timings and source poses survive. Layer locks prevent opening fan edits.
- Updated the content guide and Russian release instructions. Local artifacts/E41n contains the Windows export, example, test logs and UI probe. No assets or binaries committed.

## Checks

- Game.Content.Tests Release passed 254 of 254, including StadiumPatchTests for bounds, transparency, shifts, connectivity and non-square transforms.
- Godot smoke covers multi-frame copy, selection, stamp, unequal frame counts, independent fills, rotation, history and fan and tile overrides with parent undo. The first rotation fixture left all pixels unchanged and was replaced by an asymmetric fixture to exercise a real history entry.
- A separate headless UI probe exercised the canvas in an 872 × 604 dialog. Moving shortcut handling to the canvas fixed keyboard dispatch. The final run drew into two frames, selected 5 × 2 pixels, copied and pasted at (9, 8), rotated to 2 × 5 and undid to 5 × 2. All buttons fit.
- Exported Windows editor startup and client smoke passed with no reported errors or leaks. Music import counted 14 NSF files, 845 tracks, 91 visible. Saved a local eight-layer demo through the editor with four editable animations of 6, 6, 8 and 6 frames. Headless Brazil vs Korea loaded it with NSF playback and stands enabled. No audio drops or underruns. Clock dropped 4 and 3 steps at 148 and 265 ms and none thereafter in 10 seconds. Manual visual and audio assessment remains open.

## Follow-up

Consider a movable floating selection with live transform preview before committing.
