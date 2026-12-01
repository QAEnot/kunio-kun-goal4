---
id: E12.b
title: T358 screens and settings: RAM of the menus and how they set up a match
status: todo
estimate: 60m
depends: E12.a
scope: tests/Nes.Oracle.Tests/T358Tests.cs; research/notes/T358.md; research/mesen/t358_*.lua; research/traces/t358/; E12-t358-research/b-screens-ram/
owner:
assignee: claude
needs: rom
---

# E12.b T358 screens and settings: RAM of the menus and how they set up a match

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
Each new screen of T358 is mapped to its code and RAM: main menu (players per team 1-6/CPU, modes, overtime/penalties, SELECT switch, host side), team select (autoban, series score), match settings (half time, bot speed, humidity), weather (rain, wind, ground, lightning, tornado). For each setting: which original RAM byte it ends up in at kickoff.

## Context
E13 builds the same match setup natively. The original engine's variables (weather $0466, ground, time, AI speed) are already known in Core.

## Read first
- The six screenshots of 2026-11-25 (developer's `maybe/`, private).
- `research/notes/T358.md` (E12.a).

## Steps
1. Ask the developer the concrete questions of this card (list them in `NOTES.md` with the answers); for what they answer, use the answer plus the original ROM and skip the hack.
2. Record Mesen traces through each screen with every option changed once (Lua like `research/mesen/start_capture.lua`).
3. Diff the RAM at the first match step against the defaults; name each byte.
4. Write the table setting → RAM byte(s) → values into `T358.md`.

## Do not
- Do not start porting; this is the evidence.

## Verify
Every option on the screenshots has a RAM entry or is marked unresolved.

## Done when
- [ ] Settings table complete with trace references.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E12.b: …`.
