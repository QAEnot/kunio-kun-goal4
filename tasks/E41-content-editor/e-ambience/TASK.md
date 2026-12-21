---
id: E41.e
title: Stadium ambience and event-driven crowd audio
status: done
estimate: 55m
depends: E41.d
scope: src/Game.Audio/; src/Game.Content/; src/Game.Presentation/; tests/Game.Audio.Tests/; tests/Game.Content.Tests/; tests/Game.Presentation.Tests/; godot/Scripts/; docs/CONTENT_PACKS.md; tasks/E41-content-editor/e-ambience/
owner:
assignee: codex
needs:
---

## Goal
Mix optional supporter noise, chants, drum hits and match reactions with NSF and classic audio.
## Context
Developer approved the follow-up to E41.d.
## Read first
SoundMix, PpuFrameSource, StadiumSkin.Effects, StadiumEditor, MatchFact.
## Steps
Add local synthesis, event routing, settings, preview, tests and a playable demo.
## Do not
Change simulation or network data or store any audio assets in Git.
## Verify
- Game.Audio.Tests Stadium
- Game.Content.Tests Stadium
- Game.Presentation.Tests StadiumSkinTests
- Godot smoke and Windows export
## Done when
- [x] Audible configurable local stadium effects work alongside both music paths.
