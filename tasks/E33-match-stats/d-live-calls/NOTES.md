# E33.d Restart pictures and live calls

## Delivered

- Commentary.cs chooses between the original and a second line per recurring event, with bilingual calls in data/text. Goal, super shot, post, catch, parry, ordinary shot, pass, throw and foul have alternate reactions. All timing and variety stay in the picture.
- Hud.Commentator.cs adds five expressions to the four source poses. Pixel details for the eyes, cheeks and mouth and moving marks (spark, heart, sweat and anger) are drawn within the studio. The eight-cell compact call trims surplus spaces between letters. A named call has a separate line with a sliding window over text elements.
- NetMatchRunner resolves the current lobby slot by human number and its Players entry by player ID. Only an active, matching, non-waiting player can be named. PpuFrameSource supplies the pictured HumanControl. The HUD uses the four pad assignments or the extended human map and the stand-in keeper from Penalties.KeeperHuman. AI, missing names and own goals keep a generic call. The name is captured as the call starts. No new messages, recording requirements, ROM content or simulation changes.
- As in E33.c the picture is predictive. A later correction can invalidate a call and a quiet step can skip one. Names are from the currently available room roster. The pack font may lack glyphs for unusual characters. There is no voice audio.

## Restart evidence

- 06:9DFC selects the restart variant from the attacker's Y band. The three values at 06:9E6D feed 00:BDE8 via $055B. 07:C539 and the 07:C57D wait show those free kicks with a wall, then 07:C87B clears the variant. Classifying the victim's location in MatchFact.Foul is a different observation. The HUD says a foul in the box without promising a kick from the spot. Shootout mode uses $57 bit 5, with $05CC identifying the kicker.
- CommentaryTests starts controlled fixtures at 07:C539 for each of the three variants. Penalties use a normal PenaltyTournament start. The game places the players and draws the pitch, markers and map. Reviewed the fully lit pictures at 416 × 234 and 256 × 240, saved at 3×. The tests exercise the selected restart directly, not the preceding tackle. The old free-kick picture showed only the idle label.
- Local review at artifacts/E33d/HUD.pdf (5 pages) and HUD.html. The expression grids use synthetic events and names. Two real Godot network smoke captures show room nicknames ONE and TWO on passes including one in LOSS. Temporary periodic capture instrumentation was removed. Images and pack stay outside Git.

## Checks

- [x] HudTests, CommentaryTests and ModernViewTests 29/29. TextTests 6/6. CommentaryTests 5/5 again after adjusting the spacing of eight-character captions.
- [x] Godot -Netplay -Screen classic passed with 91 matching checks, 89 spectator checks and 240 rollbacks. No audio differences. This run preceded the final compact spacing adjustment.
- [x] Direct developer request, new task in a dedicated E33.d worktree. Claimed manually because task.py start expects a card on the main branch.

## Follow-up

Review the timing and frequency of lines in a human match, particularly long names or rapid consecutive shots.
