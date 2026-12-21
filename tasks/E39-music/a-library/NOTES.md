# E39.a Local music and editor

## Changes
- [x] Game.Audio/NsfPlayer and scripts/Build-Gme.ps1 build and call the pinned libgme 0.6.4 NES decoder. Export-Client bundles the DLL, sources, build recipe and licenses. No ROM, audio, generated assets or third-party binaries in git.
- [x] Game.Content/Packs/MusicLibrary, TeamEditor/MusicEditor and TeamEditorView support checked multi-track import, preview, naming, levels, duration, looping, visibility, random eligibility, local cues and team selection. Keep the existing executable name for updater compatibility.
- [x] MusicScreen, MusicView, NetMusicView, Career, audio, runners, locker, results and select views use a common list and mixer. See docs/CONTENT_PACKS.md §3.8. No server install or auto-download of music.
- [x] Game.Net lobby and messages, NetWishes and docs/NETPLAY.md now use protocol 11. Only the tune byte reaches match state. A missing file leaves tune 4 (Nekketsu Carnival) playing. The NSF key stays in lobby state, including restored rooms. Command-only replays get the fallback.

## Evidence and checks
- ClassicSoundDriver.Init80B0 writes the active music byte to $0700. Drum8311 also uses effect channels. The presentation records requests alongside queued writes and runs effects on independent driver RAM when playing NSF. ClassicMatchStep requests $055A at kickoff, $0C after celebration and $09 on the break screens.
- Game.Core.Tests ClassicSoundDriverTests and SoundDriverTraceTests 2/2. Game.Audio.Tests 52/52. Game.Content.Tests Music, TextTests and FontTests 24/24. Game.Net.Tests LobbyTests, MessageCodec, ServerCoreTests, ClassicNetMatchTests and FrozenFloor 138/138.
- Godot full flow through results, editor smoke and netplay smoke (123 matching checks with rollback). Local Windows export passed --smoke-pack with an ignored two-track square-wave NSF generated for this test. Verified preview, favorite, selection, actual PPU kickoff request, nonzero PCM, mute, effect and fallback. Inspected the menu screenshot. Local test client and server binaries in artifacts/E39-build.
- [x] Board validation and git diff --check clean.

## Limits and handoff
- NSF v1 up to 1 MiB. No NSFe, NSF2 or automatic transfer. Local assignments and preferences use user://music.json. Reopen the game after editing. Track removal leaves source files available.
- The program follows native loops. An endless track with Loop disabled gets a timed fade. Checked digitally, no listening test. Test real tracks, expansion chips, several controllers and two machines with different libraries next. Linux server built, not run.
- A stadium editor is a separate follow-up. Future work can split field appearance, stands and crowds from terrain rules.
