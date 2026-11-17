---
id: E3.5
title: Server command: play a headless match from options
status: todo
estimate: 45m
depends: E3.2
scope: src/Game.Server/Program.cs; tasks/E3-match-start/E3.5-server-play/
owner:
needs: rom
---

# E3.5 `play` command

`Kunio.Game.Server play <rom> [options] --seed N --out match.knrp`: creates a match with
`NewMatch`, plays it headless with seeded pads (or AI-only), writes a `ClassicReplay` and prints
the result. This is the end-to-end check of E1 + E3 without Mesen.
