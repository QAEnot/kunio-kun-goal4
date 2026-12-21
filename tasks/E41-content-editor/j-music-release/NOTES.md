# E41.j Release music

The developer confirmed distribution permission for the music collection on 2026-12-21. Future full ZIPs include it by default. Published v0.7.0 stays as released.

Build-Release.ps1 takes the approved E:\.music directory or an explicit -MusicSource. Kunio.PackBuilder --music uses NsfCollection.Import and reads back the result in an empty release mods directory. The supplied KunioMusic library is read-only and the user's MyMusic overrides matching IDs. Music stays outside the server, update manifests and Git. BUILD-INFO records the file, track and visible counts. See docs/BUILD.md, docs/DECISIONS.md and deploy/release/README.ru.txt.

## Verification

- All nine MusicLibraryTests passed, including personal override, duplicate and gameplay mod isolation checks.
- Missing, empty, malformed, unlisted-only and occupied destination fixtures failed as intended. A missing source also stopped Build-Release before export.
- A local full build with -KeepPack and the default source produced artifacts/E41j-qa/kunio-music-qa.zip. All 14 NSF payloads were byte-identical to their sources. The index covers 845 distinct subsongs, with 91 visible and random-enabled entries from five M3U playlists. No NSF in the server or personal library in the archive.
- After correcting the test command's track selection, a five-second exported client match with the unpacked mods directory played a bundled track with no dropped audio samples, underruns or missing DMC. Seven NES clock frames dropped at startup as in E41.i.
- The collection can change between releases. Check the music counts in BUILD-INFO before publishing. No change to release tags or the hosted release.
