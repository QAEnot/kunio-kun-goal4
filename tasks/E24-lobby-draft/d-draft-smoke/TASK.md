---
id: E24.d
title: "Netplay smoke: captaincy handover, alternating picks, swap, return, reset by both, ready"
status: done
estimate: 45m
depends: E24.c
scope: godot/Scripts/Net/NetSmoke.cs; tasks/E24-lobby-draft/d-draft-smoke/
owner:
assignee: claude
needs: rom
---

# E24.d Netplay smoke: the draft

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md` and `tasks/E24-lobby-draft/GROUP.md`.

## Goal
`--smoke-netplay` goes through the draft with at least four clients: the first captain hands the captaincy over, the
captains pick in turn, one moves a player to another position, one returns a player to the list and uses the extra pick, a reset asked and
agreed, the teams drafted again, both ready; the match starts with the drafted controllers and equal hashes.

## Context
E24.b and E24.c. The smoke already covers team select kits (E20.n).

## Read first
- `godot/Scripts/Net/NetSmoke.cs`; E24.b and E24.c NOTES.

## Steps
1. Extend the smoke's pilots with the draft steps (through the screen's events, as a pad would).
2. Check the Start's line-ups against the drafted positions; print one line `draft=…`.

## Do not
- Do not edit files outside `scope:`.

## Verify
Run `--smoke-netplay` directly (output to a file, own timeout): `KUNIO SMOKE NETPLAY hashes-equal … draft=ok`.

## Done when
- [x] The smoke passes twice in a row.
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E24.d: …`.
