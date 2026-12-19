---
id: E35.b
title: Jump phases, aerial skills and interruption by player contact
status: done
estimate: 55m
depends: E35.a
scope: src/Game.Core/; src/Game.Content/; src/Game.Net/; godot/Scripts/; tests/; data/text/; docs/CUSTOM_SKILLS.ru.md; docs/SKILLS.ru.md; docs/UPDATES.md; tasks/E35-custom-skills/b-air/
owner:
assignee: codex
needs:
---

# E35.b Jump and air moves

## Goal
Author airborne moves and jumping phases with normal contact and interruption.

## Context
Developer follow-up to E35.a. Preserve movement and timing for previous grounded custom skills.

## Read first
- tasks/E35-custom-skills/GROUP.md, a-editor/NOTES.md
- ClassicAirMovement, ClassicPlayerContact, ClassicBallCollision and CustomSkillState

## Steps
1. Add takeoff and air conditions to skill data and the team editor.
2. Use native jump profiles and flight, and honour the opponent contact result regardless of player order.
3. Exercise replay, editing, landing, collision and the client.

## Do not
- Do not change original ROM data or apply a second hit calculation.

## Verify
- Game.Core.Tests CustomSkill, ClassicPlayerContact, T358SkillsTests, SimulationVersionTests and BallShotStandingTests
- Game.Content.Tests CustomSkill, TextTests and SuperFileTests
- Game.Presentation.Tests T358PlayersTests
- Game.Net.Tests ClassicNetMatchTests and MessageCodecTests
- scripts/Test-GodotClient.ps1

## Done when
- [x] Jump, air activation, preview and interruption are verified and documented.
