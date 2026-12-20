# E22.r Compact match HUD, window size and scene gaps

## Confirmed

- Both match runners installed the localized HUD only for Wide and Fill. ModernView also copied the console status area directly for Classic. Both runners now attach the same Hud whenever a modern picture is available.
- Hud and ModernView keep the 256 × 184 pitch and 128 × 46 map unchanged. The two 62 px side boxes hold the original five rows. English weather labels over six cells use an abbreviation. The two-digit pause owner drops the space. The remaining six lines around the 50-line panel are cleared, three on each side. The original HUD is still available to the low-level renderer without a Hud.
- VideoApplier and SettingsMenuScreen retain the configured height, round the width to the closest pixel for 4:3 or 16:9, and list distinct effective sizes. Switching formats immediately applies the window mode. Fill keeps the configured pair. Integer scaling and pixel aspect remain separate. The local window preference is independent of the room's simulation rule.
- SceneTransition is a persistent Godot layer. The menu navy, moving arrows and existing WaitingBall cover gaps, including the first frame and fully black pictures in IntroView, MatchRunner and NetMatchRunner. The check excludes the HUD on field frames. The layer yields to break menus and sits below the settings overlay. No extra frames, changes to input handling, match timing or network messages.
- Extended RomPicker and FlowPilot smoke checks, RoomSettingsScreen and NetSmoke so the network smoke can select 4:3 through the room UI. HudTests now also compare compact and wide map pixels, probe label and score placement and render both formats from the local match data.

## Verification

- [x] Filtered Game.Presentation.Tests (HudTests, ModernViewTests, Waiting, FillCanvas and FillView) passed 58/58. Rechecked HudTests after refining the meter gutter, 15/15.
- [x] Godot headless same-team match with the local pack and classic view passed, 256 × 240, 46 colours.
- [x] OpenGL flow with --smoke-screen classic, --fixed-fps 15, intro through both halves and results passed. 55 frames with the transition over the run, cleared at results. Reviewed 1440 × 1080 screenshots of the loader and the match. The last meter gutter adjustment is covered by HudTests. Local pictures stay in ignored artifacts/E22r-check.

- [x] Godot -Netplay -Screen classic selected Classic in the room and on the match runner. All 90 confirmed hash checks agreed. Spectator, vote, held break and resume passed (5391 frames).

## Follow-up

No unresolved gameplay hypotheses. If another pack uses a tinted fade, check its blank colour separately. The current detector deliberately leaves dim visible artwork alone.
