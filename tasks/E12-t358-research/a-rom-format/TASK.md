---
id: E12.a
title: T358 ROM: real mapper, bank layout, relation to Goal 3 and the Japanese original
status: done
estimate: 60m
depends: 
scope: research/tools/; research/notes/T358.md; tests/Nes.Oracle/; tests/Nes.Oracle.Tests/T358Tests.cs; E12-t358-research/a-rom-format/
owner:
assignee: claude
needs: rom
---

# E12.a T358 ROM: real mapper, bank layout, relation to Goal 3 and the Japanese original

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
`research/notes/T358.md` documents the hack ROM: SHA-256, real mapper and bank layout, vectors, which banks equal the Japanese ROM or Goal 3 code, and what the oracle and Mesen need to run it.

## Context
10 MiB file with a 2 MiB header (see the group). Mesen must run it to record traces; our `Nes.Oracle` knows MMC3 only.

## Read first
- `research/roms/README.md`; the existing ROM layout notes of the original (`research/notes/`).

## Steps
1. Hash it, parse the header, scan for the vectors and for code identical to the original's banks (byte comparison per 8 KiB).
2. Run it in Mesen 2 (`Mesen2/`) and record the mapper writes at power-on to identify the mapper (e.g. COOLGIRL 342 or similar).
3. Decide how the oracle loads it (mapper class) and write the plan into `T358.md`.

## Do not
- Do not modify or commit the ROM; no extracted data in git.

## Verify
`T358.md` exists with the hash, mapper and layout; any tool has tests.

## Done when
- [x] Mapper and layout confirmed by running the hack in `T358Machine` (Mesen cannot run its CPU).
- [x] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [x] `status: done`, owner cleared, committed with `E12.a: …`.
