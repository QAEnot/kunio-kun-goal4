# E22.ac Match banners

## Confirmed
- 07:E170, table 07:E219 and ClassicStatusBar draw three rows of 21/20/21 tiles. The supplied pack has KICK OFF (0), GOAL! (1), GAME SET (2), PK! (3), PENALTY! (4), FREE KICK (5). Entry 6 is blank. The request bit of $05F8 clears during upload.
- 07:CF93 requests kickoff, PK or free kick during setup. 07:C89C requests the goal, final whistle, shootout announcement or foul. PENALTY! here is the original foul notice, including fouls followed by FREE KICK. The break between halves and a missed shootout kick leave the status blank. 07:C91A clears the status at the transition into scene 4 before the stadium picture.
- The previous HUD replaced the map only with stadium art and a nonzero goal frame. The first ten frames were black. It could show the map again at the transition to the scoreboard. Commentary alternates hud.goal and hud.net independently. No evidence that every other goal failed or that the score was wrong.

## Changes
- Hud.Banners.cs and Hud.cs select the message from the pictured phase and status. GOAL! starts with visible letters, keeps the shine and covers the transition into the scoreboard. Without pack art the HUD uses the interface font. The map resumes during play. The console renderer and simulation are unchanged.
- KunioSession.cs supplies the local pack's PRG to StadiumArt.cs. Decode and centre the other five messages once using existing HUD art. Trim blank columns and fit the longer captions to 120 of 128 pixels. The score, weather, commentator and frame remain intact.
- MatchBannerTests.cs exercises status changes, both teams' goals, the actual pack and the fallback. HudTests.cs checks map margins in play. CommentaryTests.cs captures free kicks and the last brightness level before shootout play, plus 25 distinct calls in each layout.

## Verification
- [x] Focused runs of HudTests, CommentaryTests, T358StadiumTests and MatchBannerTests passed. The goal test invokes 06:BA31 twice per match and inspects every rendered celebration frame through the transition. Classic, Wide, Fill and a Wide shootout cover eight goals, with an early skip on each second goal.
- [x] Test-GodotClient.ps1 -Flow -Screen wide completed 1–8 with the classic pack. The full flow captured one in-play goal and the stadium, plus both career halves. The flow captures only the first goal. No network session was run.
- [x] Local artifacts/E22.ac contains the six-message panels at 256, 416 and 640, font fallbacks, Classic/Wide-expressions and restart examples. The flow subfolder contains the full client captures. No assets in Git.

## Handoff
The artwork's lettering stays in English. A future localization pass could add alternative banner artwork if requested.
