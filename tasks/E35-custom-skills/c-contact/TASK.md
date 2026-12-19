---
id: E35.c
title: Author attack and protection phases, bot actions, sounds and visual effects
status: done
estimate: 55m
depends: E35.b
scope: src/Game.Core/; src/Game.Content/; src/Game.Presentation/; godot/Scripts/; tests/; data/text/; docs/CUSTOM_SKILLS.ru.md; docs/SKILLS.ru.md; docs/UPDATES.md; tasks/E35-custom-skills/c-contact/
owner:
assignee: codex
needs:
---

# E35.c Phase interactions

## Goal
Implement the requested next editor features including ground and air attacks, slides, protection, adjustable contact, bot use and effects.

## Context
Follow-up to E35.b. Preserve unmodified teams. Reuse existing contact, AI commands and movement tables.

## Read first
- tasks/E35-custom-skills/GROUP.md, b-air/NOTES.md
- ClassicPlayerContact, ClassicBallCollision, ClassicAiOrders, CustomSkillState and T358Players

## Steps
1. Add validated data, presets, editor controls and feedback in preview and match.
2. Resolve one successful player contact per attack phase with rollback and invulnerability timing.
3. Opt into skills on native CPU decisions. Test the actual simulation and saved files.

## Do not
- Do not change original ROM data or include extracted assets.

## Verify
- Game.Core.Tests CustomSkill, ClassicPlayerContact, T358SkillsTests, SimulationVersionTests and BallShotStandingTests
- Game.Content.Tests CustomSkill, TextTests, TeamRegistryTests and SuperFileTests
- Game.Presentation.Tests T358PlayersTests
- Game.Net.Tests ClassicNetMatchTests and MessageCodecTests
- scripts/Test-GodotClient.ps1

## Done when
- [x] Attacks, protection, bots and effects work from the editor, checks pass and behaviour is documented.
