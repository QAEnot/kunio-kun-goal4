# E22.u Settings review

## Changes and evidence

- SettingsMenuScreen places the aspect ratio before the size list. VideoApplier.WindowSize already derives width from height for 16:9 and 4:3 and preserves the free size for Fill. For example, 960 lines give 1707 or 1280 pixels respectively. The 18-row room variant leaves space for two 23-cell lines beside the cheerleader. The settings retain volume and navigation to controls and versions.
- The RU/EN text tables explain integer scaling, fit, automatic Fill scaling, 4:3 pixel shape, short taps, match speed and the commentator. The overlay follows keyboard, pad and mouse focus. See also docs/REFEREE.ru.md, docs/emu-land/guide.bbcode.txt and docs/DECISIONS.md.
- ClientSettings and SettingsStore ignore legacy video.fps_cap, video.sprite_limit and network.referee even on upgrade. Existing keys survive saves for older builds. VideoApplier sets Engine.MaxFps to zero. VSync remains independent. PpuFrameSource disables the console scanline limit in both constructors. The reference PPU and the simulation are unchanged.
- MatchRunner and NetSession enable the existing recorder for eligible local matches and player-hosted rooms. Penalty training and automated match runs retain their exclusions. Dedicated server configuration is unchanged. interface.commentator defaults to true. ClientText sets the HUD flag. Hud.Render can omit the right panel while clocks, weather, the map and report collection continue. SettingsOverlay updates active local and network runners after saving. A resumed offline match also picks up the setting.
- PadReader samples presses seen between logic polls. NetMatchRunner previously sampled and immediately cleared them on every render frame. MatchClient.Tick accepts input only when the step clock is ready. The runner now keeps the combined buttons across network polls and clears them after a local clock advance or reset, at held breaks and when ignoring held buttons. Input buffering remains optional and off by default. A press never sampled by a rendered frame can still be missed.

## Sprite survey

- The music and settings screens use type 7 frames 0 through 5. A local render with MenuSprites showed the same poses in 6 through 11, and no visible character at 12. The two additional type 5 heads at 8 and 9 are small variations on the tactics head.
- The developer's misaco.png matches two extended-hand figures in the local T358 CHR. With unit 1:$50 at the top of a 16-tile-wide sheet, their bounds start at (29,78) and (61,78) and measure 26 by 37 pixels. Only the two mouth pixels differ. These poses use units 1:$52 and 1:$53. The current local t358-sprites.bin includes 1:$50 and 1:$51 and skips both subsequent units. The HUD uses the upper poses in 1:$51. CareerMeeting displays text for Misako's phone call.
- This confirms availability in T358 and absence from the current client pack. Whether any screen of the original hack uses the gesture remains unverified. No equivalent claim for the Japanese ROM.
- Local review files in ignored artifacts/E22u show the current layout (settings.png) and two alternative frames (misako.png and misako-speaking.png). The mock-up uses a preview palette. The shipping screen retains the cheerleader. No artwork or ROM data in git.

## Verification

- [x] RomPicker exercises legacy and new settings, menu order and sizes, both commentator values, hints in a network room and buffered presses. FontTests checks both languages fit. HudTests checks 256, 416 and 640 px, including restoring the panel without changing the map.
- [x] Game.Presentation.Tests passed 32/32 for HudTests, CommentaryTests and SpriteLimitTests. Game.Content.Tests passed 14/14 for FontTests and TextTests.
- [x] Godot 4.7.2 headless client smoke passed. Inspected local screenshots including the room layout. First network run matched 129 state checks with 127 spectator checks and 328 rollbacks.
- [x] Final Godot network smoke with the tap buffer enabled matched all 129 state checks, 127 spectator checks and 2581 audio comparisons with 361 rollbacks. The settings overlay, break vote and resume passed. The smoke uses simulated input. No manual gamepad timing trial.
- [x] Additional coverage passed 18/18 for ClientTimingTests and RollbackSessionTests and 32/32 for ModernViewTests, FillCanvasTests, FillViewTests and SpriteLayerTests. Initial sandbox attempts could not reach NuGet or read the Windows root certificate store. Repeated with access and the checks passed.
- [x] Board validation and git diff --check passed.
- [x] The new card was claimed in its own worktree with scripts/link_private.py because task.py start requires an existing main-branch card.

## Handoff

If the developer chooses Misako, include the two extra units in the local pack builder and support older packs with the existing cheerleader. The two mouth frames can alternate while a hint is displayed.
