# E41.a Workshop, stand tiles and local music

## Files and findings

- Export-Client.ps1 adds KunioEditor.exe and its PCK alongside the legacy editor. EditorHome and TeamEditorView provide section links, saved design preview and match settings. The stadium shortcut explicitly saves before launch. EditorTest, RomPicker and MatchRunner start an offline test on the current client, skip referee recording and close at full time or F10 on the pitch.
- NsfCollection and MusicEditor read the chosen folder, skip reparse points, preserve existing edits and parse adjacent M3U names and lengths. Only tracks on the lists are enabled for random selection and the locker room during folder import. The local user collection has 14 NSF v1 files, 845 subsongs and 91 distinct entries from five lists. Decoding the initial 4,800 samples of each subsong succeeded with kunio-gme. No assumption about which unlisted tracks are music.
- StadiumFile, StadiumChoice, StadiumSkin, StadiumPreview, StadiumArt and ScanlineRenderer use the same mapping from displayed tile, palette and pixel to the 512 × 128 sheet. Original phase and name-table coordinates come from the existing break presentation. Tile edits use the same NES colour-plus-one convention as paint. Protected scoreboard, sprites, opacity and simulation are preserved.
- StadiumCanvas and StadiumEditor (including Tiles and Png) select on the map, paint on a grid, erase, undo and import differences from either original PNG. CONTENT_PACKS documents both paths.
- The standalone local build is under artifacts/E41a-build/kunio-editor. The local examples under artifacts/E41a are ignored, as are all music files, the demo design and the classic pack. No assets in Git.

## Verification

- Game.Content.Tests Release 221 passed, Game.Presentation.Tests StadiumSkinTests 12 passed including atlas parity, fade, compositing and unchanged simulation during live rendering.
- Godot headless pack smoke and exported Windows smoke passed. The latter used KUNIO_TEST_NSF for two-track import, audio preview, kickoff PCM, mute, effects and fallback. Both original PNGs import cleanly. The grid smoke edits a pixel, checks preview, undoes and reimports the edited sheet.
- Windows export opens Home with 14 teams, one saved stadium and 845 tracks. A separate headless UI script exercised all tabs and tile controls in Godot. Exported client launched with the test arguments for Brazil vs Korea, the existing demo stadium and an imported song. Three seconds produced 174 picture frames, active NSF, audio without underruns. Manual testing through both halves remains open.

## Handoff

- Verify long listening sessions and classify the unlisted subsongs by ear if desired. The automatic updater still uses KunioTeamEditor as the optional editor entry. Review Build-Release.ps1 manifest grouping before publishing the unified editor as an optional download.
