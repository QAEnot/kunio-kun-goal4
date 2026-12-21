# E41.h Stadium gallery

## Files and findings

- StadiumFile.cs and StadiumArchive.cs support optional creator details and independent previews. Author is one line (64 UTF-16 code units). Description allows line feeds (500 units total). No format bump. A legacy design can omit both. StadiumArchiveTests.cs verifies compatibility, Unicode search, validation, sharing and preview isolation.
- EditorHome.cs and StadiumEditor.cs open the gallery. StadiumEditor.Browser.cs previews the draft, saved designs and incoming ZIPs. Thumbnails are generated on demand, one per frame. Pitch and stand views use the same maps and scene event logic as the layer editor in StadiumEditor.Animation.cs. Music is opt-in. The archive is held in memory until cancellation or import confirmation. StadiumEditor.Archive.cs keeps the conflict and unsaved draft prompts.
- StadiumEditor.Credits.cs applies edits through the undo stack. BrowserSmoke covers controls and track preview. docs/CONTENT_PACKS.md describes use and limitations.

## Checks

- All 244 Game.Content tests passed in Release, zero skipped.
- Godot smoke with KUNIO_TEST_NSF exercised the archive, gallery, player and ordinary music checks. An independent headless script tested the Russian Home link at 1024 × 720, gallery at 800 × 548, all four 192 × 69 thumbnails, playback and switching, the uppercase query СЕВЕР, opening the credits form and importing Волжский берег (2) as a fifth stadium. No manual desktop session.
- The standalone Windows editor in artifacts/E41h-build/kunio-editor loaded 14 teams, four local examples and 845 tracks. Each demo ZIP was read back for creator details. The exported client passed smoke, including real NSF preview. A 3.01 s kickoff on the sand stadium selected song 003, produced 174 pictures and reported no audio drops or underruns. Eight match steps dropped. No long match, stress or network test.

## Handoff

The first Windows export reported success despite an MSBuild error after splitting the smoke file. Fixed the missing Godot import and rebuilt into an empty directory. Checked the export log, assembly and running client. The shared export script is outside scope and should check the log or require the published DLL in a separate task. No generated assets or local releases committed.
