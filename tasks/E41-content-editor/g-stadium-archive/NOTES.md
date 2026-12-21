# E41.g Stadium ZIP sharing

## Files and confirmed behaviour

- StadiumArchive.cs, StadiumFile.cs and MusicLibrary.cs handle a bounded version 1 package, integrity checks, a checked preview, fresh IDs and non-overwriting imports. An exception while installing a new track rolls back the new design. The existing song mix, other tracks and team assignments stay local.
- StadiumObject.cs, StadiumChoice.cs and StadiumEditor.Objects.cs preserve custom badge pixels on emblems and animated flags until a team is selected again. Classic badges use the installed pack.
- StadiumEditor.Archive.cs and StadiumEditor.cs expose import and export alongside the status line. Export reads the draft, including weather and music. MusicEditor.cs and TeamEditorView.cs append the selected song while keeping pending music edits. The Godot importer checks playback before writing.
- docs/CONTENT_PACKS.md describes archive contents and limits. Source bytes and local releases are outside Git.

## Checks

- StadiumArchiveTests.cs covers clean library transfer, real layer data, snapshots, duplicate names, mix conflicts, corruption, extra or missing members, oversize, rollback on write failure and partial exports. The failed-write test handles both access denial on Windows and IO errors. The localization test flagged the first NSF filename as a text key. Renamed it to stadium.nsf and repeated all 243 Game.Content tests successfully, zero skipped.
- Windows export under artifacts/E41g-build/kunio-editor. The transfer check created Арена в движении.stadium.zip (18,321 bytes) from the previous demo, compared reloaded stadium JSON except for the fresh ID and checked NSF bytes in an empty library. All eight animations and one selected song survived. The bundled editor opened with 14 teams, one imported stadium and 845 songs. The separate clean-mods kickoff used the imported soundtrack without a command-line override. Three seconds produced 174 pictures, zero dropped audio or underruns and seven dropped match steps as in E41.f.
- Godot smoke covers a current draft, collision, assignment and match rendering. KUNIO_TEST_NSF also decodes a real bundled song, installs it and verifies selection.

## Handoff

No network changes. No full online match, manual file dialog interaction or maximum-size stress test. Audio transfers a complete NSF with only one track registered. No crash recovery across processes. A future option is thumbnail browsing before import.
