# E22.n: notes

## Cause
`UiScreenView._Ready` called `SetAnchorsPreset(FullRect)`: this changes the anchors only.
- A scene root (.tscn with offsets 0) filled the window.
- A view the lobby adds from code (draft, team select, locker room, kit, tactics, room info) kept size 0 x 0. `Layout` then gave scale 1 (integer scaling: `Math.Max(1, 0)`), so the 256-wide picture sat 1:1 in the window's corner.

## Fix
`SetAnchorsAndOffsetsPreset(FullRect)`: every view takes its parent's full rect.

## Checks
- New `--smoke-netplay` check `fill=ok N/0`: on every lobby frame the shown game screen has the lobby's size.
  - Without the fix: `FAILED fill=WRONG 0/236`.
  - With the fix: `hashes-equal … fill=ok 279/0` (draft and kits checks pass too).
