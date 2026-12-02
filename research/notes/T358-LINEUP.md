# Line-up screen, positions and player values (E12.e, 2026-12-01)

T358 sources: runs of `T358Machine` (RAM dumps, background-only frames; `KUNIO_T358_NOSPRITES`). Original sources: the ROM tables named
below and their literal Core ports. Frames stay in `artifacts/t358` (private).

## Position, object, character (confirmed)
- T358's screen is the original's sub-screen 02/07 (`ClassicMenuScreen7`): same states (1 change formation?, 2 formation list, 3 substitutions?,
  4 slots, 5 tactics) and the same bytes. Runs: formation list changed `$0530` 0 -> 1 -> 2; Right in slot 0 changed `$0532` 0 -> 1.
- A **position is a slot** 0-5 of the team; its **object is team + 2 x slot**. Kickoff places (00:BDE8) and roles belong to the slot.
- Roles (01:BD00, bits 4-5 of `$0650`; marker tiles 05:9EF6 agree, looked at on the rendered original screen):

| `$0530` | Name | slot 0 | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|---|
| 0 | 2-1-2 | MF | FW | FW | DF | DF | GK |
| 1 | 1-2-2 | MF | FW | FW | MF | DF | GK |
| 2 | 2-2-1 | MF | FW | MF | DF | DF | GK |

  Role values: $00 FW, $10 MF, $20 DF, $30 GK. The name is DF-MF-FW. Index 3 of the table is not a formation.
- **The goalkeeper is always slot 5** (objects $0A, $0B; the AI's keeper code uses x + $0A).
- **A character is the number in `$0532` + team + 2 x slot** (roster index). Moving a character = writing that number; far $1F (01:BC12) then reloads
  HP, speed, defence and skill of the object, 05:BD38 its face. Nothing else moves: object, role and kickoff place stay with the slot.
- **Who controls a slot** is separate: pad -> object `$0568-$056B`, AI bit 7 of `$0650`. So the developer's three layers (human/AI -> position <- character)
  exist in the original as independent bytes. Pads 0-3 start on objects 0, 1, $0A, $0B in a team match: slot 0 (MF) and the goalkeepers.
- The "1P" mark of the original screen is at slot 0. How T358 stores the captain was not found (all runs were 1 against 2).

## Values on the screen (confirmed: 84 of 84 players of T358's 14 teams against the original rosters 01:BD18)

| Shown | Source (roster record, 4 bytes) | RAM | Meaning in Core |
|---|---|---|---|
| number, name | roster index + 1 (Japan 2: 7-12) | `$0532` | |
| first number | byte 0 | `$04E4` | HP |
| second number | 20 - 4 x (byte 2 & 3) | `$04FD` bits 0-1 | contact strength: 06:B03C adds 20, **15**, 12, 8 to HP in contacts |
| letter A-D | byte 1 & 3 = 0-3 | `$04D7` | speed class: row of 06:99BC |
| icon ? heart x star | byte 2 >> 6 = 0-3 | `$04FD` bits 6-7 | AI behaviour class |
| not shown | byte 3 | `$04F1` | skills (special moves) |

- The displayed 16 is 15 in the original's table; T358 also holds a table 20, 16, 12, 8 (file $2C232) - which one its contacts use was not traced.
- The letter is not a grade: the speed of a class depends on the terrain under the player (06:99BC rows: 64 54 52 50, 52 51 50 48, 36 40 44 48, 39 42 45 48,
  minus 8 6 4 2, with the ball 16 12 8 4): A is fastest on the first row, D on the third and fourth. Which row is which terrain: not traced.
- The icon is not the condition `$05D5` (that one is used by family $80 for team 0 only, 01:BC2A).
- The text did not follow anything in these runs (screen data per team); whether T358 redraws HP at half time was not run.

## T358 team ids (confirmed by the rosters above)
List order = cursor 0-13 on 02/85 (Down): ids 0, 2, 3 ... 13, 1. Original roster of each T358 id:

| T358 id | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| original `$052C` | 0 | 0 | 11 | 9 | 14 | 13 | 7 | 15 | 2 | 3 | 10 | 5 | 6 | 1 |
| players | 1-6 | 7-12 | 1-6 | | | | | | | | | | | |

Team names in list order (developer, 2026-12-02): Япония 1 (id 0), Италия (2), Германия (3), Аргентина (4), Бразилия (5), Камерун (6),
Мексика (7), Монголия (8), Тайланд (9), Англия (10), Гвинея (11), Сенегал (12), Корея (13), Япония 2 (1). Strings `team.<id>` (E14.c).

T358 id 0 is Japan 1, id 1 Japan 2 (`$0532` stays 0-5 there; T358's team byte selects the record). Original ids 4, 8, 12 are Japan again
(same roster pointer). So the pool is 12 + 2 = 14, as the developer said.

## Surfaces (resolves the question in T358.md)
Rendered original field with `$05FB` = 0, 1, 2: green with mown stripes, brown, yellow = grass, ground, sand (developer: grass green, ground brown, sand
yellow). T358's field shapes agree (stripes at 0). Which one the menu shows first depends on the earlier choice (developer).

## Hypotheses / open
- Captain mark, T358's substitutions with 6-player teams (slots cycle within the six), meaning of behaviour classes beyond the Core call sites.
