---
id: E33.b
title: Triage seven pre-existing test failures reproduced during referee verification
status: todo
estimate: 45m
depends: E33.a
scope: tasks/E33-match-stats/b-baseline/
owner:
assignee: claude
needs:
---

# E33.b Triage the baseline test failures

## Goal
Identify the causes of the seven failures reproduced on ece6192 and determine which still affect the current branch.

## Context
The developer approved a separate follow-up after the referee passed focused checks.

## Read first
- tasks/E33-match-stats/a-referee/NOTES.md, Baseline failures
- tests/Game.Content.Tests/FontTests.cs
- tests/Game.Net.Tests and tests/Game.Core.Tests, the six named methods below

## Steps
1. Compare focused runs on the current checkout to the baseline recorded in E33.a.
2. Distinguish stale assertions, environment issues and actual regressions.
3. Document evidence and propose separate fix cards by subsystem for remaining failures.

## Do not
- Do not change production code or weaken assertions during triage.

## Verify
- `python scripts/task.py test Game.Core.Tests "EachLevelPlaysAMatch|ASetPieceKeepsItsForcedAi"`
- `python scripts/task.py test Game.Net.Tests "MaxPlayersRejectsTheNextAuthAsFull|AnotherSimulationIsWelcomedFloorOnlyAndOfferedThePackagesOfItsPlatform|BotsBringTheBallToAGoalAndScore|AfterFiveMinutesTheSlotIsFreed"`
- `python scripts/task.py test Game.Content.Tests T358FontWithTheBuiltInGlyphsCoversTheScreens`
- Expect seven results and record each outcome, including any failures.

## Done when
- [ ] Each baseline failure has a disposition and supporting evidence in NOTES.md.
- [ ] Any follow-up work is scoped, the card is done and the owner is cleared.
