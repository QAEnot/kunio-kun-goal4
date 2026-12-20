# E33.f Compact height

- ModernView.Compose centred a 50-line band within 56 lines, leaving three black lines at both ends plus the inset. Hud now uses rows 184–239 for Classic. SceneTransition uses the same height helper. Wide and Fill keep their 50-line band.
- The compact panels meet the field at the top border. Rows of the clock and scores are nine pixels apart. Weather and the booth have more space, including two-line calls under a player name. The bottom three rows contain no essential content when a 240-line classic frame is centre-cropped to a 234-line Fill canvas.
- The map stays at y=189 with the original 128 × 46 contents. The compact margins repeat the bottom row of unmarked terrain. Repeating the top row would extend a bright stadium stripe. The goal lettering stays centred.
- HudTests checks both edges, the map and margins, series scores, LOSS, wind and goal rendering. CommentaryTests uses the full height in the expression gallery. Local captures under artifacts/E33f. No pack assets in Git.
- HudTests, CommentaryTests and ModernViewTests passed 30/30. After refining the map margins, HudTests and CommentaryTests passed 26/26. All 19 wide PNGs matched E33.e byte for byte.
- Follow-up if the HUD changes again: check the smallest Fill window in a Classic room. No gameplay changes.
