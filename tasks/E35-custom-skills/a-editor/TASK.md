---
id: E35.a
title: Create phase-based skills in the team editor and play them in a match
status: done
estimate: 60m
depends: E32.j, E27.h
scope: src/Game.Core/; src/Game.Content/; src/Game.Presentation/; src/Game.Net/; src/Game.Server/; godot/Scripts/; tests/; data/text/; docs/SKILLS.ru.md; docs/CUSTOM_SKILLS.ru.md; tasks/E35-custom-skills/
owner:
assignee: codex
needs:
---

# E35.a Custom skill editor

## Goal
Create and assign custom multi-phase moves with editable animation and actions. Play the moves in offline and network matches.

## Context
Requested by the developer after reviewing the character skills. The existing editor supports builtin flags and custom super shots.

## Read first
- docs/SKILLS.ru.md, tasks/E35-custom-skills/GROUP.md
- src/Game.Core/ClassicMatchStep.cs, Teams/TeamRecord.cs and Flow/T358Skills.cs
- src/Game.Content/Teams/TeamFile.cs and godot/Scripts/TeamEditor/TeamEditorView.cs

## Steps
1. Define and validate declarative phases, controls and assignments in user teams.
2. Execute moves deterministically with snapshot support and draw the selected animation.
3. Build the editor, preview and save flow. Check old and new teams and network replay.

## Do not
- Do not modify the ROM, include extracted assets or execute user scripts.

## Verify
- `python scripts/task.py test Game.Core.Tests "CustomSkill|BallShotStandingTests|T358SkillsTests|ClassicPadInput"`
- `python scripts/task.py test Game.Content.Tests "CustomSkill|TextTests|TeamRegistryTests|SuperFileTests"`
- `python scripts/task.py test Game.Presentation.Tests "T358PlayersTests|CustomSkill"`
- `python scripts/task.py test Game.Net.Tests "CustomSkill|ClassicNetMatchTests|MessageCodecTests"`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1`

## Done when
- [x] A new move can be authored, assigned, persisted and used.
- [x] Tests, documentation, notes and client smoke pass.
