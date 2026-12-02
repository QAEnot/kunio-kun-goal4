---
id: E14.h.5
title: Locker room "Музыка" (T358 02/8B): the team's music
status: done
estimate: 60m
depends: E14.h.1
scope: godot/Scripts/Ui/Screens/; godot/Scripts/Audio/MusicPreview.cs; godot/Scenes/Ui/Music.tscn; godot/Scripts/Loop/MatchRunner.cs; godot/Scripts/Video/PpuFrameSource.cs; godot/Scripts/Boot/; src/Game.Core/Sound/; src/Game.Core/ClassicMatch.cs; src/Game.Core/ClassicMatchStep.cs; src/Game.Core/ClassicPadPoll.cs; src/Game.Content/Packs/; tools/Kunio.PackBuilder/; docs/CONTENT_PACKS.md; data/text/; tests/Game.Content.Tests/; tests/Nes.Oracle/T358/; tests/Nes.Oracle.Tests/T358Tests.cs; E14-new-ui/h-lineup-screen/5-music/
owner:
assignee: claude
needs: rom
---

# E14.h.5 Locker room "Музыка" (T358 02/8B): the team's music

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
T358's screen (decoded, `../NOTES.md`): "⚽ Выбери музыку своей команде", a list (Рандом, Ромхак1-5 and tune names). Developer, 2026-12-02: the music comes from T358 (read from their T358 ROM into the local pack, not committed): find T358's tune
table and sound data for this list, and how the team's choice is stored and played.

## Context
- The original's music screen 02/0B (`ClassicMenuScreen0B`) writes the match's tune `$055A` (list 05:A6C9).

## Read first
- `src/Game.Core/Sound/ClassicSoundDriver.cs`, `ClassicMenuScreen0B`, `T358Machine`.

## Steps
1. Find T358's driver, tune table and list; check our driver plays its tunes as T358 does.
2. Pack file, Core image, client screen with preview; the choice into `$055A`.

## Do not
- Commit T358 bytes; change the original's sounds.

## Verify
- `T358MusicTests`; smoke `KUNIO SMOKE MUSIC ok`.

## Done when
- "Музыка" in the locker room lists T358's tunes, plays the cursor's one, and the match plays the chosen one.

## Result (2026-12-02)
See NOTES.md.
