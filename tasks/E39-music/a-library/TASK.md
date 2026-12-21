---
id: E39.a
title: Import, choose and play local NSF music
status: done
estimate: 60m
depends: E38.a
scope: src/Game.Audio/; src/Game.Content/; src/Game.Net/; tests/Game.Audio.Tests/; tests/Game.Content.Tests/; tests/Game.Net.Tests/; godot/Scripts/; data/text/; scripts/Build-Gme.ps1; scripts/Export-Client.ps1; docs/; tasks/E39-music/
owner:
assignee: codex
needs:
---

## Goal
Import a local soundtrack and play selected tracks in the editor and game.

## Context
E7.e was deferred. E25.s sends byte selections, E18.n uses a fixed table.

## Read first
MusicScreen, MenuMusic, ApuPlayer, TeamEditorView, NETPLAY and CONTENT_PACKS.

## Steps
1. Test the pinned decoder and integrate the shared library.
2. Connect editor, menus and match playback. Keep classic fallback and captain selection.
3. Exercise invalid input, selection, audio and client flow.

## Do not
Commit assets or modify the simulation.

## Verify
- python scripts/task.py test Game.Audio.Tests
- python scripts/task.py test Game.Content.Tests "Music"
- python scripts/task.py test Game.Net.Tests "LobbyTests|MessageCodec|ServerCoreTests|ClassicNetMatchTests"
- scripts/Test-GodotClient.ps1

## Done when
- [ ] Tests pass and NOTES.md records limits and evidence.
