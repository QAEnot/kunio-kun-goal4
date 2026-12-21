# E22.aa Shared background

## Result

- [x] BootMenuScreen now keeps the standard UiCanvas clear colour. The old ink still draws selected lettering. The menu reference is UiColors.BackgroundRgb, RGB 24, 60, 92 (#183C5C).
- [x] IntroView uses the same colour in the logo backdrop slot. The story already had this colour. The intro and presentation keep their fades. Original data, artwork, layout, team editor and match simulation are unchanged.
- [x] Backdrop, UiScreenView, VideoApplier and the local and network runners share the window background. No sampling of the moving crowd or menu edges. Blank frames remain blank, the vehicle draws over the margins and the Fill mode retains its decorative frame. Busy dialogs dim both picture and margins by half.
- [x] RomPicker checks blank frames, both wide margins, the title and submenu background index and dimming. The presentation capture now draws the bars before the vehicle as in the actual game. The decision is in docs/DECISIONS.md.

## Checks

- [x] Local loopback netplay passed 103 state checks, including the half break and spectator. Both runs produced 157 UI captures with dominant outer columns matching the reference plus one dimmed connection dialog (#0C1E2E). Count excludes gameplay and frame art. The final dimming adjustment has its own boot smoke check.

- [x] Game.Content.Tests TextTests and FontTests passed 14/14. Godot compiled cleanly. The local flow passed through the intro and both halves to Results and opened the match archive. Captures are local under artifacts/E22aa.
- [x] A separate headless check at 1280×720 verified full-size background rectangles and #183C5C at the logo, story, title, Game and setup. The sandboxed check logged a Windows certificate warning. It used no network.
- New card created in its own worktree with scripts/link_private.py because task.py start needs an existing card on main.
- No gameplay hypotheses. Suggested follow-up is to review the colour on the target display.
