---
id: E33.a
title: Record match events, participation and statistics for broadcast
status: in-progress
estimate: 60m
depends: E32.j
scope: src/Game.Core/; src/Game.Content/; src/Game.Server/; src/Game.Net/; tests/; godot/Scripts/; data/text/; docs/REFEREE.ru.md; scripts/obs/; tasks/E33-match-stats/
owner: codex
assignee: codex
needs:
---

# E33.a Match referee

## Goal
Record match statistics for each team, player, character and position. Export a live scoreboard and lineups.

## Context
Developer request. The server confirms authoritative inputs. The classic simulation resolves contacts within a step.

## Read first
- src/Game.Net/Server/ServerCore.cs and src/Game.Core/ClassicMatchStep.cs
- src/Game.Core/ClassicBallContact.cs and ClassicPlayerContact.cs
- Local Goal3 tracker save and goal attribution notes

## Steps
1. Observe kicks, resolved contacts, restarts, fouls and goals without changing the state.
2. Keep participation and counters in a minibattle series. Log the last touch for corners. Separate shootouts and tournaments, skip training.
3. Write the journal and live snapshot on either host and offline. Expose controls, browser overlay and CSV. Test attribution and replay equivalence.
4. Browse local results and series, compare player cards, display the timeline and share results with opted-in room clients.

## Do not
- Preserve gameplay, existing wire formats and pack. Do not copy tracker code or data.

## Verify
- `python scripts/task.py test Game.Core.Tests "Referee|BallShotStandingTests"`
- `python scripts/task.py test Game.Content.Tests "Referee|TextTests"`
- `python scripts/task.py test Game.Net.Tests "Referee|ServerCoreTests|MessageCodecTests"`
- `python scripts/task.py test Game.Server.Tests "Referee|AdminSmokeTests"`
- `python -m unittest discover -s scripts/obs`
- `powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Test-GodotClient.ps1 -Flow` with KUNIO_SCREENSHOTS set. Confirm matching hashes, a readable completed game, UI navigation and a sample overlay.

## Done when
- [ ] Both hosts offer recording with documented metrics and limits.
- [ ] Tests pass and NOTES.md records evidence and handoff.
- [ ] Status done, owner cleared, committed with E33.a.
