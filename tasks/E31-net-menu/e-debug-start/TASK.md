---
id: E31.e
title: "Debug mode screen: bots (1-11) with per-bot ping, jitter and loss; start a local room with them"
status: done
estimate: 90m
depends: E31.a, E31.c, E31.d
scope: godot/Scripts/Net/; godot/Scripts/Ui/Screens/; godot/Scenes/; src/Game.Net/Client/; tests/Game.Net.Tests/Client/; data/text/; tasks/E31-net-menu/e-debug-start/; tasks/E31-net-menu/f-debug-control/
assignee: claude
owner:
needs:
---

# E31.e Debug mode: screen and start

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
Дебаг-режим on the network screen opens a screen in the game's UI kit: «Ботов: N» (1–11, Left/Right), a list of bots with name,
ping, jitter, loss (Left/Right change the value under the cursor), «Применить ко всем» (the first bot's values), «Начать»,
«Назад». Settings are saved in `user://netdebug.cfg`. «Начать» starts the in-process host on a free port with a random key,
joins the player (the current config's player name) and then the bots, each a `NetSession.JoinExtra` over a `LagTransport`
(E31.c) with its values; in the match each bot's pad comes from `PadBot` (E31.d) instead of `SmokePad`.

## Bot names
Random short names (3–5 letters, from a small syllable table, seeded per run, no duplicates) + `_b`, e.g. `kato_b`; the lobby
lists them as any player (the name is the Hello name, so every screen shows it).

## Steps
1. Engine-free `DebugRoomSettings` (count, per-bot values, names, the key/value form) + tests.
2. The Godot screen, the scene, the start; `NetSession` marks the debug room (`DebugBots`) so `Tick` uses `PadBot` for them.
3. Leaving the room (Назад/Выйти) stops the host and the bots.
4. Smoke: a `--smoke-netdebug` run (or a NetSmoke option): 3 bots with 120 ms/20 ms/5 %, the match runs 10 s, hashes equal;
   line `KUNIO SMOKE NETDEBUG ok`.

## Done when
- [ ] The screen, saved settings, bots in the lobby with `_b` names, the match played by the bots over lag.
- [ ] `NOTES.md` written; `status: done`.
