# T358 in the match: overtime, pause, HUD, series (E12.d, 2026-12-01)

Runs of `T358Machine` from the menus (minibattle, +overtime, +penalties on, 1 against 2; Japan against Italy; default settings). Configured
experiments: the clock and the score were written into RAM (`KUNIO_T358_POKE`), so the flow is the hack's, the results are ours. RAM dumps and background
frames: `artifacts/t358` (o_tie, o_win, p_10, p_11; private). Bytes "found by difference" are named only where two runs agree.

## Halves and overtime (run o_tie: 1-1 forced)
| `$0559` | What | Clock at its start | Kickoff (`$052A`/`$052B`) |
|---|---|---|---|
| 0 | first half | 2:00 | 80 01 |
| 1 | second half | 2:00 | 01 80 |
| 2 | overtime half 1 | **0:40** | 80 01 |
| 3 | overtime half 2 | **0:40** | 01 80 |

- Between halves (also before and inside the overtime): 00/08 (scoreboard), 02/84 (the tactics menu of both captains), 00/01 kickoff. The kicking side alternates
  every half; teams stay on their sides (`$052C`/`$052D` unchanged).
- A tie after half 4 -> 00/0C -> penalties: `$57` $42 -> $62 (bit 5, the original's series), clock 0:08 per kick. A win after half 2 -> 00/0A -> 02/81.
- 0:40 is what these runs show; no row of the settings menu changes it (E12.b), where it comes from was not traced. The developer's own setting
  (30 s to 10 min) replaces it. A goal in overtime does not end it (developer; not run).

## Pause (runs p_10, p_11)
- `$5C` = $80 while paused, as in the original. **`$075C` (copy `$7BCC`) = the pad that paused** (0/1). Only that pad resumes: Start of the other one did nothing
  (p_10: pad 1 at frame 4000, then pad 0 at 4200).
- After Start the pause lasts on: counter `$7BD3` from 64 down to 0, one per logic step; the HUD shows counter / 16 + 1 = 4, 3, 2, 1 after "Время". Play
  continued 250-260 frames after Start (both runs). The developer chose T358's countdown.
- The word "Пауза" and the pad number are sprites or were not drawn by this machine: not seen.

## HUD (background frames)
Left panel: "Время" (+ countdown digit), half number in a box + m:ss, "Счёт", line `и` (game) n-n, line `м` n-n (the minibattle score: developer). Middle: the field map,
about 108 x 44 pixels at (74, 185). Right panel: Ветер, Влага, Дождь, Гроза, Смерч, with meters of four bars (Ветер has an arrow area).
Inputs: `$0559`, `$05BE-$05C1`, `$052E/$052F`, weather bytes of T358.md. **Not found**: T358's object positions (the original's `$0314...` are unused in it) and its sprite
table, so the map's scale and dots are not established; E14.f scales the field to the panel.

## Series (run o_win)
- Team screen after game 1: 01-00, after game 2: 01-01. Game 2 was ITALY 2-1 JAPAN on the scoreboard: the host had changed and the win went to the other side.
  So the score belongs to the side (its players), not to left/right. One game = one point.
- After a game the flow is 02/81 (main menu again, host row included) -> 02/85 -> 02/86 ...; settings are kept.
- The red marks of used teams were not found in RAM (developer's rule used).

## Goal and victory screens (E22.b, 2026-12-10; Mednafen captures, CPU against CPU, 2-minute halves)
- After a goal (sub-screen 3) a black band with orange "GOAL!" covers the HUD area of the field picture (t358-0331/0332). Then 00/05:
  the original's stadium layout (crowd, scoreboard with the score, TECHNOS band, a running player), the camera panning as in the original.
- 00/08 (half time) and 00/0A (victory, scoreboard with the final score, the winner jumping) use the same stadium.
- Differences from the original, by colour (Mednafen RGB -> NES index): band blue $12 (original green), scoreboard digits orange
  $26/$27 (original white), the ground striped grass $2A/$1A (original orange dirt), figures in T358's sprites.
- E22.c (T358Machine, 00/08 after a clock poke, a goal by running right and shooting): the hack keeps the original's stadium name tables
  and attributes cell for cell, except the ground rows 24-29 (tiles $10, $20, $02, $02, $20, $20 for the original's $11, $21 ×5) and the
  crowd, whose tiles come from a state the runs do not share. Background tile n = the 32-byte tile at CHR $A000 + n × 32; palette rows 0-3:
  band $21/$12, ground $2A/$1A, scoreboard $00/$27, crowd $2B/$26 (+ $30 white, $0F black). The "GOAL!" band: the HUD name table's
  rows 24-26 (tiles $04-$0E, $4C; $14-$1C, $1E, $1F; $24-$2F; CHR $0000), shown from HUD pixel line 187 at screen line 184; letters from
  the sub-screen's 11th frame, a white shine (attribute $FF, palette row 3) over 32-pixel groups, 3 frames each, 1-7 from frame 16, then
  1-6 every 24 frames from frame 43; from frame 196 the hack fades its RGB colours. Sub-screen 3 after a goal: `$5C` = $42.
- E22.d (T358Machine; `T358StadiumProbe.DumpVictory`, KUNIO_T358_VICTORY): the hack's RAM on these screens is not the original's
  (objects' positions, `$0459`, `$0074` stay 0), so the figures come from its own code. 00/05 and 00/08 show one figure, an object of type 4
  (player frames) on screen from the sub-screen's 4th frame, frame $7F until frame 6, then 9 frames each: 00/05 $E1 $EC $E2 $EC, 00/08
  $EE $EF $EC $ED, repeated (confirmed frame by frame on 00/08, 400 frames). Its place matches the original's figure (object 1, X $0150 with
  the camera at $0100) within a few pixels. 00/0A: in three T358Machine runs (the player's side won 1-0) the hack drew no figure and no
  pan for 778 frames; the E22.b Mednafen run (CPU against CPU) showed two figures, one standing, one jumping arms up. Not traced: what
  the hack's choice depends on.
- E22.p (developer 2026-12-10): the remake draws no figures on 00/0A with the stadium art (decision, not evidence); tracing the hack's 00/0A is closed as not important for now.
