# E40.e — Advertising boards

## Changed
- Game.Content StadiumObject and StadiumFile support optional timed banner slides, caption and PNG
  rendering, validation and independent snapshots. No external files are required at match load.
- Boot/StadiumChoice records which object last painted each pixel and precomputes the visible
  portions of the slides. Game.Presentation StadiumSkin applies the prepared colours on a switch.
  ClassicPresentation ticks only after the quiet replay branch. No simulation or network changes.
- StadiumEditor.Boards, Objects, Gallery and StadiumEditor add the slide sequence, playback and
  temporary smoke fixtures. Usage is in docs/CONTENT_PACKS.md under local stadiums.
- Added tests to StadiumObjectTests.cs and StadiumSkinTests.cs.

## Evidence and limits
- MatchRate.FramesPerStep uses 60 presentation frames per second for 20, 30 and 60 logic rates.
  Clock is local to the stadium skin. Presentation replay with Quiet set does not count towards it.
  The editor uses elapsed preview time. A board on either map shows the page for the current time
  when it enters view. The clocks do not need to be synchronized between network peers.
- A banner loops through 1–12 pages of 1–60 seconds each. Imported slide pictures fit 256 × 96
  and share the banner colours and dimensions. These are editor limits. Up to 12 images per
  banner occupy less space than a full pitch picture. The v1 storage limit is unchanged.
- Above-board logos, players, scoreboard and NES fades stay visible. A static banner without
  Slides uses its original caption and does not register a clock. Older editors can discard slides.

## Verification
- Full Game.Content.Tests passed all 220. StadiumSkinTests passed all 10, including an actual
  kickoff rendering with quiet steps, independent cycles, exact 60-frame boundaries and overlays.
- Godot smoke on the local pack and exported Windows client passed. Edited a text / PNG / text
  sequence, reordered and undid, checked the preview loop, saved and reloaded, then compared
  the two composed board images on either side of frame 120 during the half-time presentation.
  Inspected artifacts/E40e/stadium-break.png and stadium-ad.png. No manual desktop mouse test.
- Windows export in artifacts/E40e-build/kunio-stadium. Included one optional standalone sample
  named Демо Реклама with three boards under mods/Stadiums in this build. Validated all pages
  after reload and confirmed no assignment. The sample and test images are outside Git.

## Follow-up
Consider optional transitions between slides for boards that need more motion.
