# E12.b notes

## Questions and answers (developer, 2026-12-01)
1. Modes: minibattle = a series of matches of n people split into two teams (even / odd numbers), usually to 5 wins by habit, no limit;
   +overtime = two more halves when level after normal time; +penalties = when still level after overtime. After a match
   the team is marked red, "tacitly unavailable", but can be selected. PK tournament and PK training: not answered.
2. Half length default 2 min of game time; bot speed = difficulty, default normal; humidity = starting puddles, default 0 %.
3. Rain, wind, lightning, tornado: 5 levels, off to maximum (at maximum about every 5-10 s by observation), default off. Surface:
   grass / ground / sand, default ground; affects movement speed through the letter grades.
4. Autoban: optional (default no) with a number (at most available teams - 1); random, the same teams for both sides.
5. SELECT: see `docs/EXECUTION_PLAN.md` 2026-12-01.

## Part 1: driving the menus (2026-12-01, the card stays open)
`T358Tests.BootReachesAScreen` takes `KUNIO_T358_PADS` ("frame:mask", hex mask, bits 0-7 = A B Select Start Up Down Left Right, held
6 frames), `KUNIO_T358_FRAMES`, `KUNIO_T358_EVERY` (frame PNGs), `KUNIO_T358_DUMP` (RAM + $6000 RAM every n frames), `KUNIO_T358_OUT`.

Confirmed (runs; RAM compared with a run without presses):
- Start at frame 350 and 450 goes logo -> text (`$58/$59` 01/03) -> title (01/09) -> main menu (02/81).
- Main menu: `$05CA` = the value under the cursor in the current row (0 -> 5 with Right on the first row), `$05C9` = the row (1 -> 4 over four A presses).
  Down does not change the row. A confirms a row; after the last one the game goes to 02/85 (team select).
- A on the first row changed `$05C9` 01 -> 02, `$05CA` 00 -> 07, `$05E2` 02 -> 00 and `$05E3` E4 -> E3 in the window compared (frames
  540-570): not attributed byte by byte.
- `$78A2`/`$79A2` ($6000 RAM) move by $10 with the cursor (probably the cursor sprite).
- On 02/85 two presses of A changed `$05CA`, `$0694`, `$0696`, `$0762`, `$00A4-$00A6`; the next three (frames 1100-1220) changed nothing:
  the screen waits for something else.

Screen pictures (private, `artifacts/t358/`): the title, the main menu (teams, modes, SELECT switch, host, "OK" box) are recognisable;
the colours are wrong where PPU $A000+ is used, so the rows were read from the layout, not proofread.

Hypothesis: the `$05E2` change is the stored setting of the confirmed row.

Next: attribute each setting (one option changed per run, RAM at the first match step against the defaults), pass 02/85, find the
settings and weather screens; model PPU $A000-$BFFF if the texts must be read.

## Part 2 (2026-12-01, the card stays open)
Second pad in `KUNIO_T358_PADS` ("frame:mask:1"). 33 runs (base + 8 rows x 4 presses), 2340 frames each: the table "Menus and settings" in
`research/notes/T358.md`. 02/85 was stuck in part 1 because the second captain had to confirm. Next: main menu bytes, row names
(texts), the values at the first match step, 02/83.

## Final (2026-12-01)
Main menu and match start: "Main menu" and "Into the match" in `research/notes/T358.md` (about 50 runs). Done with these open points:
overtime / penalty toggle and PK mode names (E12.c, E12.d), surface value 0, CPU team, SELECT and host row names assumed.
Handoff: the pad schedule generator was temporary; the schedule: Start 350, 450; A every 60 frames from 560; both captains A x3 on
02/85; one A for each of 8 rows on 02/86; Start of both pads on 02/84.
