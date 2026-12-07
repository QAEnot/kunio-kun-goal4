# E18.a notes: T358 reference captures of every non-game screen

## Files
- `research/T358Sprites/Screens.cs` (new): `Screens.Run(rom, outDir, only)`, four scripted runs of `T358Machine` from power-on
  (`menus`, `locker`, `match`, `pk`) and the `Tour` helper (press / wait / shot, clock poke).
- `research/T358Sprites/Program.cs`: the `screens [menus|locker|match|pk]` command.

Output (private, ROM-derived): `artifacts/t358/screens/<run>/<run>-<nn>-<screen>-<label>.png|.txt`. Each TXT: frame, `$58/$59`,
`$05C9` (row), `$05CA` (cursor), `$57`, `$5E-$61` (mode, SELECT, penalties off, overtime off), half `$0559`, clock; the objects of
the `$7A00` table (type, frame, on), the non-empty OAM, the palette rows, the background CHR offsets / 16 per cell (30 × 32).
A run deletes only its own earlier `<run>-*.png|txt`.

## Screens captured (153 shots)
| Screen | What | Run, how reached |
|---|---|---|
| 01/02, 01/03 | intro text, then the title | menus: no input, frames 200 and 340 |
| 01/0A | title "Нажмите Старт!" | menus: Start |
| 02/81 | main menu, rows 1-5 with Right / Left on each | menus: A confirms a row and moves to the next (`$05C9`); Down does nothing |
| 02/85 | team select (both captains, Down on each, A steps) | menus |
| 02/86 | settings page (half time, bots, humidity) and weather page | menus: Down 1-9 |
| 02/83 | presentation (emblems, flags, ship), every 30 frames for 600 | menus |
| 02/84 | locker room: cursor on every row of both columns, captain 1 then captain 2 | locker |
| 02/87 | tactics: "Сменить расстановку? / Сделать замены?", formation list, the "План на игру" page | locker: row 0, A walk |
| 02/88 | weather forecast | locker: row 3 |
| 02/89 | information (mode, SELECT, players, half time, bots, current match) | locker: row 4 |
| 02/8B | music choice (cheerleader sprite, 16 tunes) | locker: row 6 |
| 00/08 | scoreboard between halves ("HALFTIME 0-0"; after half 2 team names) | match |
| 00/0A | end of a won game (scoreboard) | earlier run, won 1-0 (not in the final run, which forces a draw) — see below |
| 00/0C | draw after half 4, before the series | match: score poked to 0-0 |
| penalty series | field screens 00/02, 00/03 with `$57` bit 5 | match (after 00/0C), pk (PK tournament, `$5E` = 1) |

## Confirmed
- Locker room cursor `$05CA`: left column 0 tactics, 1 players (inactive), 2 play; right column 3 weather, 4 information,
  5 characteristics (inactive), 6 music. Down cycles a column, Right switches columns (0 -> 3, 2 -> 6). Captain 1 first; after
  "play" the cursor "2" of captain 2.
- Sub-screens have their own ids: 02/87 tactics, 02/88 weather, 02/89 information, 02/8B music. Rows 1 and 5 open nothing.
- The tactics screen is left by A on "Нет" for both questions (B does not leave it); 02/88, 02/89, 02/8B are left by A.
- **Cursors blink**: the captain's number is off one frame in four (02/84). A shot is the fullest of four frames.
- Match flow seen: 02/84 -> 00/01 kickoff -> 00/02 play -> 00/03 (end of half) -> 00/08 scoreboard -> 02/84 ..., half 4 draw ->
  00/0C -> series. 00/06 is a field screen (seen with a fallen player).

## Hypotheses / open
- **Team names on 02/85 are drawn with wrong tiles** by `T358Machine` (player fragments instead of letters): the bank of those
  background cells is not emulated right. The names' position is visible; their look must come from the developer's screenshot
  or a fix of the machine (not in scope).
- 00/0A in the final run: the forced draw replaces it; the earlier run (won 1-0) showed it as the scoreboard with team names and
  the score. Re-run without `tie` if E18.c needs it in the folder.
- The penalty tournament run kicks nothing (no input on the field): the series repeats the same kick; enough for the HUD and
  screen layout, not for the series' end screen.
- Screens not reached: PK training (`$5E` = 2), the "series" end in a cup flow, any credits/ending, the pause ("Пауза" text
  was not drawn by this machine, E12.d).
- Old trial outputs from this task are in `artifacts/t358/screens/*.png|txt` (root level) and `artifacts/t358/screens2..4/`:
  private, safe to delete; use only `artifacts/t358/screens/<run>/`.

## Tests
- `dotnet run --project research/T358Sprites -c Release -- "<main>/research/roms/Goal 3 NST [T358].nes" "<main>/artifacts/t358/screens" screens`:
  menus 59 shots (frame 3669), locker 56 (5614), match 27 (9634), pk 11 (4308). Key shots opened and checked by eye.
- Research tool only: no game code and no test project changed.

## Done when
- [x] Every non-game screen captured or listed as not reached with the reason.
- [x] `NOTES.md` written.
- [x] `status: done`, owner cleared, committed.

## Handoff
- E18.c: compare with E18.b's client shots; tactics has a second page "План на игру" (automatic / on command options) that the
  client may not have.
