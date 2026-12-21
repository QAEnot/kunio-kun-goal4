# E22.v Misako beside the settings hints

## Result

- [x] T358SpriteImage.Build includes CHR units 1:$52 and 1:$53. HasMisako requires both. MisakoPose reads two 26 by 37 crops at (29,14) and (61,14) relative to unit 1:$52, matching E22.u's survey. The crops differ at two mouth pixels.
- [x] OptionsScreen passes the pack image to SettingsMenuScreen and uses the E22.u preview colours. The screen decodes the pair once, places the figure at (209,179) on all settings pages and alternates the poses every eight UI frames while a setting or key binding has help text. The timing is a UI choice. With no hint the figure holds still. Earlier sprite images retain the music screen's cheerleader. Music itself is unchanged.
- [x] Rebuilt with tools/Kunio.PackBuilder using the two developer ROMs and the existing palette. Only graphics/t358-sprites.bin (+4100 bytes) and its manifest size and SHA-256 changed. Updated those two files under artifacts/packs/classic after saving originals in ignored artifacts/E22v/previous. All 14 files passed --check. Gameplay hash unchanged. No ROM data or extracted artwork committed.

## Verification

- [x] Game.Content.Tests T358MisakoTests and FontTests passed 9/9. Game.Presentation.Tests HudTests and CommentaryTests passed 29/29.
- [x] Godot headless smoke passed for the old and new packs, including RomPicker.OptionsSmoke for the fallback, stationary pose, animation and return to idle. The build had zero warnings and errors.
- [x] Compared the captured character rectangle against the approved preview at integer scale. All 962 pixels matched. Reviewed the room and controls views. Local captures are in artifacts/E22v. The original hack's use of the pose remains unverified.
- [x] The new card was claimed directly in its worktree with scripts/link_private.py because task.py start needs a pre-existing card on the main branch. Board and whitespace checks passed.

## Handoff

Include the updated local classic pack with the client in the next release.
