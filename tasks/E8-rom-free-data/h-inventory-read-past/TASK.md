---
id: E8.h
title: The inventory generator keeps 05:8DBB (reads past a table's end)
status: done
estimate: 30m
depends: E8.g
scope: research/tools/rom_inventory.py; research/notes/ROM_DATA.md; data/rom-ranges.json; E8-rom-free-data/h-inventory-read-past/
owner:
assignee: claude
needs: rom
---

# E8.h The inventory generator keeps 05:8DBB

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules") and `AGENTS.md`.

## Goal
E8.g added the byte 05:8DBB to `data/rom-ranges.json` by hand; regenerating the inventory with `research/tools/rom_inventory.py`
must keep it.

## Context
05:8D4A (`ClassicMenuScreen5`) prints the text 05:8DA9, 19 bytes, through 05:8DBB, an `RTS` that the listing flags "C D" (run and
read as data). The generator groups only `.byte`/`.word`/`.dbyt` rows into tables, so that byte fell out.

## Steps
1. `READ_PAST` in the generator: confirmed reads past a table's end, each joining the table before it (like `INDEXED_REACH`).
2. The range's source back to plain `"listing"`, which the generator writes.
3. Notes: ROM_DATA.md.

## Verify
`load_tables` before and after differ only in 05:8DBB (PRG 0x14DBB), which joins the 19-byte text table 0x14DA9-0x14DBB.
