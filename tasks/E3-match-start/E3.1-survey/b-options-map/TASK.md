---
id: E3.1.b
title: Survey: RAM bytes that define a match
status: done
estimate: 45m
depends: 
scope: research/notes/MATCH_OPTIONS.md; tasks/E3-match-start/E3.1-survey/b-options-map/
owner:
needs: rom
---

# E3.1.b Match option map

## Goal
A table in `research/notes/MATCH_OPTIONS.md` of every RAM byte that configures a match, with its
values, where the menus write it and where the match reads it. Known candidates (source-listing
labels): `$57` mode/difficulty bits, `$5D` players amount, `$052C/$052D` team numbers, `$0530/$0531`
formations, `$0532..$053D` player numbers, `$0494` rain/wind option, `$05FB` ground/wetness,
`$05E5` puddle map, `$05F2..$05F4` field banks/colour, `$05D5..` conditions, `$0650..` control bytes,
`$058B` demo flag.

## Steps
Grep the listings (`Kunio-kun_source/bank_*.asm`, labels are Russian) for writes to each byte;
confirm values from tables (`asm.py bytes`).
