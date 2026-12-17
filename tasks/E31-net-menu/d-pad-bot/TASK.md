---
id: E31.d
title: "PadBot: a simple pad AI for a network client (run to the ball, dribble, shoot, pass)"
status: done
estimate: 90m
depends:
scope: src/Game.Net/Client/PadBot.cs; tests/Game.Net.Tests/Client/; tasks/E31-net-menu/d-pad-bot/
assignee: claude
owner:
needs:
---

# E31.d PadBot

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
An engine-free `PadBot` that gives the pad byte of one human number each frame from the client's own predicted match state:
the controlled player runs to the ball; with the ball it dribbles to the opponents' goal and shoots in range (B/A as the game's
kick/pass buttons), sometimes passes; without the ball near its own goal it falls back. A seeded random adds a little
variety. Debug only: no claim of faithfulness to the NES AI.

## Context
GROUP.md answers: bots are real clients; their inputs go over the network (E31.c ping/loss). `NetSession.Tick` today gives the
extra clients `SmokePad`. Find in `NetClient`/`MatchClient`/`RollbackSession` how the present state and the human number's
controlled player are read (positions of players and the ball, sides, facing); reuse the Core's readers, do not duplicate
memory addresses.

## Steps
1. `src/Game.Net/Client/PadBot.cs`: `byte Pad(state, humanNumber)`.
2. Tests `PadBotTests`: from a kick-off state the bot's player moves towards the ball; a bot with the ball heads to the right
   goal for each side; over N seconds of a match of two bots the ball reaches a goal area at least once (seeded, stable).

## Done when
- [ ] Tests pass; `NOTES.md` (which state it reads, buttons used); `status: done`.
