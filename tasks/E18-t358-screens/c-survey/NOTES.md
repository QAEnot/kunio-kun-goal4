# E18.c notes: client screens against T358

Inputs:
- T358 captures from E18.a, in `artifacts/t358/screens/<run>/`: a PNG of 256×240 plus a TXT with objects, OAM, palettes and bg cells.
- Client captures from E18.b, in `artifacts/client/screens/`: PNGs of 256×224.
- Side-by-side pairs are in `artifacts/e18c/<screen>.png` (top row T358, bottom row client) and were made with a throwaway PIL script. They are private files, never committed.

Coordinates below are pixels in T358's 240-line frame. The client's UI canvas is 224 lines. Every T358 screen fits in y 8..231, so **client y = T358 y − 8** reproduces the picture.

## Common to every menu screen (E18.e)

| Element | T358 | Client | Source |
|---|---|---|---|
| Background | RGB (24, 60, 92), dark navy, from the hack's extended palette (not a NES colour) | NES `$01`, RGB (0, 42, 136), bright blue (`UiColors.Background`) | One colour value. The UI canvas needs a non-NES colour. |
| Dim text | RGB (0, 128, 136) | NES `$1C`, RGB (0, 124, 141) | Same in practice; keep. |
| Row cursor | The player-number sprite "1" (side 0) or "2" (side 1), black outline, left of the row (type-5 object frame 0, see E18.d) | ▶ in text, plus a dotted underline on the focused value | Type-5 menu record, bank `$29`. Not in the pack yet. |
| Choice rows (value lists) | Chosen value white, others teal; no underline | Same colours plus a dotted underline | Remove the underline. |
| Action lists (locker room menu) | Enabled items white, disabled teal; the "1"/"2" marker shows the cursor | Item under the cursor white, others teal, disabled grey | Change to T358 colours. |
| Hints "START — далее", "START — к матчу", "START — матч" | None | At the bottom of main menu, team select, settings, weather | Behaviour question Q4. |
| Frames | Solid 1-px white rectangle (inset 2 px, double look) around blocks | Same primitive on some screens | UiCanvas primitives, no asset. |

## Title and intro (01/01, 01/03, 01/0A)

| T358 | Client |
|---|---|
| 01/01: fade from black (logo). | None. The client opens at the main menu. |
| 01/03: story text, 11 lines, between two dotted rules, with a sprite of a monk, "Приветствую тебя, брат!…". | None. |
| 01/0A: title on a brighter blue: logo "Кунио-Кун из Неккетсу: Футбольная лига!", the hack's credits (romhacking, graphics, emulator mod, © 2026), ball sprite, "Нажмите Старт!" with a dotted rule, "© 1993 TECHNOS JAPAN CORP.". | None. |

Source: the logo and credits are background tiles of the hack (CHR plus nametable), so they would need a new pack asset. This is behaviour question Q1.

## Main menu 02/81 (E18.f)

| Element | T358 | Client |
|---|---|---|
| Rows | Headings at y 20, 75, 131, 179. Values at y 35/51 (teams), 91/100/107 (modes), 147, 195. Row spacing 16. | Headings at y 28, 76, 124, 172 (client y + 8). Teams 12 apart. Different spacing everywhere. |
| "Команда1", "Команда2" | No space before the digit; values `1 \| 2 3 4 5 6 CPU` all white | "Команда 1"; values other than the chosen one dim |
| Mode block | "Минибаттл" and "РК:Турнирные" / "РК:Тренировка" white; "+пенальти", "+овертаймы" teal, half-line offset | "ПК: турнир" / "ПК: тренировка" dim; texts differ (Q5) |
| Centre sprite | Boy with ball (type-0 player frame 0 plus ball) at x 118..148, y 140..172, between "Нет" and "Да" | None |
| Bottom | Framed box x 40..222, y 210..230: "★★★ Версия T358 ★★★" | "START — далее" |
| Cursor | Marker "1" left of the row's chosen value | ▶ and an underline |

## Team select 02/85 (E18.g)

| Element | T358 | Client |
|---|---|---|
| Header | "⚽ Минибаттл (+от)(+пк)" at y 27. The mode string includes the options. "1 на 1" at y 43. | "⚽ Минибаттл" at y 28; "1 на CPU" |
| List | Two columns at x ≈ 56 and 160. A header row at y 59, then 5 rows at y 84..148, step 16. **The emulator draws the team names with wrong tiles**: the positions are known, the glyphs are not. Needs the developer's screenshot. | Columns at x 24 and 136; header "Команды / Статистика" at y 59; rows at y 79..139 step 16; "Автобан? ▶Нет" row first |
| Characters | Four players of the two chosen teams plus a ball in the middle, at y 170..215: two of side 0 on the left, two of side 1 on the right. Type-0 frames with the teams' heads, ball type 1. "1"/"2" markers beside the outer players. | None |
| Score | "00-00" at x 112, y 171 | "00-00" at y 207 |
| Cursors | Markers "1" and "2" left of the row | ▶ and ★ |

## Match settings 02/86, page 1 (E18.h)

| Element | T358 | Client |
|---|---|---|
| Rows | Headings at y 35, 99, 163; values at y 59, 123, 187 (step 64 per block) | Headings at y 28, 92, 156 (≈ the same blocks, a few px off); values at y 52, 116, 180 |
| Minutes | "2 мин 3 мин 4 мин 1 мин". The fourth value is **1 мин**, the chosen one has marker "1". | "2 мин 3 мин 4 мин 5 мин" (Q6) |
| Bottom | Nothing | "START — далее" |

## Weather, 02/86 page 2 (client: WeatherScreen) (E18.h)

| Element | T358 | Client |
|---|---|---|
| Title | "♥ Погода ♥" at y 27 | Same at y 20 (client y + 8 = 28) |
| Blocks | Dotted-rule headings at y 59, 91, 123, 155, 187; values at y 75, 107, 139, 171, 203. The rules start at x 0 (full width). | Same order; headings at y 52, 86, 120, 154, 188 (17 px step instead of 16 + 16); "Покрытие поля" values on a separate row |
| Bottom | Nothing | "START — матч" |

## Presentation 02/83 (E18.n)

| Element | T358 | Client (`e14m-versus.png`: the original's screen with the hack's emblems, E14.q) |
|---|---|---|
| Background | Navy | The original's dark teal |
| Header | "⚽ ПЛЫВЁМ / В АЗИЮ" in two lines at x 104, y 15..30 | The original's Japanese text |
| Boxes | Emblems at x 32 and 160, y 48, with a black shadow 8 px right and down | Emblems at x 40 and 160 (the original's boxes) |
| VS | The hack's "VS" logo with shadow at x 108..140, y 70..95 | The original's VS |
| Names | "ЯПОНИЯ", "ИТАЛИЯ" centred at y 123 | "ЯПОНИЯ 1": the variant digit is shown |
| Flags | Flags 24×16 with shadow under the names at y 136 (type-6 frames 0..7) | The original's flags |
| Vehicle | A ship sprite (type-6 frames from `$0C`) sailing right to left, x 140 → 25 over ~600 frames, y 150..200 | None |

## Locker room 02/84 (E18.i)

| Element | T358 | Client |
|---|---|---|
| Title | "⚽ Раздевалка" at y 27 | y 28 |
| Half | "1й тайм" centred above the board at y 43 | At the left (x 25, y 43) plus the team name at y 59 (T358 has no team name) |
| Board | Tactics board x 130..206, y 48..115: white frame, field with centre circle and both boxes, two legs | Field x 128..207, y 48..108: no frame, no centre circle, legs only |
| Characters | Coach and captain of the side whose turn it is, x 52..110, y 80..117. Side 0: player in red pointing. Side 1 (`locker-54`): the other team's coach (type-5 frame D3, shouting, with lines) and captain. | None |
| Menu box | x 25..231, y 129..215; items at x 49 / 145, rows y 147, 163, 179, 195 | Box x 25..231, y 120..210; rows y 147..195 (≈) |
| Item colours | Enabled white, disabled teal (Игроки, Характ-ки); marker "1"/"2" | See the common section |
| "Музыка ♪" | With a note glyph | "Музыка" |
| Информация | Enabled; opens 02/89 | Disabled (Q2) |

## Tactics 02/87 (E18.j, E18.k)

| Element | T358 | Client |
|---|---|---|
| Header | "⚽ Сменить расстановку? Да1Нет": marker "1" between Да and Нет on the chosen answer | "Да ▶Нет" |
| Board | Field x 25..182, y 40..118 with a goal box at the left; **faces** of the five outfield players (16×16 head sprites of the team's characters) with position labels in Latin "GK", "DF", "MF", "FW" left of each face; captain marker "1©" | Labels in Russian "ВР", "ЗЩ", "ПЗ", "НП" with player numbers, no faces |
| Formations | "▶2-1-2", "1-2-2", "2-2-1" at x 196, y 83..115, all white | Same place, dim when not chosen |
| Substitutes | "⚽ Сделать замены? Да▶Нет" at y 131; box x 17..239, y 144..222; 2 × 3 entries; the number in an inverse square, name white, stats "50 16 B ★" with numbers in white and blue, coloured state icon (★ yellow, ? violet, × red, ♥ green) | Plain digit, stats all dim, icons one colour |
| Plan | **Separate page** "⚽ План на игру" (A after the substitutes): two framed blocks, each with "Автомат ——— По команде" on the frame's top edge; inside, dotted-rule headings "Нападение" / "Бить по воротам" and "Оборона" / "Выход вратаря", values in one row | On the same page under the board, no frames, no "Автомат / По команде" (Q3) |

## Forecast 02/88 (E18.l)

| Element | T358 | Client |
|---|---|---|
| Rows | "Label:" white at x 25, value white at x 193; rows at y 52..172, step 24: Влажность поля, Дождь, Сила ветра, Покрытие поля, Молния, Смерч | Labels dim, no colon; rows step 14; no "Влажность поля"; extra "Лужи"; "1й тайм" line under the title |
| Picture | None | Field picture in the surface colour |
| Exit | "1Выход" at bottom right (x 200, y 220), the only row | Leaves with B |

## Information 02/89 (E18.q, if Q2 = yes)

T358 shows the following lines, each with "1Выход" at the bottom right:
- Режим
- Переключение на SELECT
- Кол-во игроков
- Время тайма
- Скорость ботов
- "⚽ Текущий матч:" followed by "Япония 1 00-00 Италия"

The client has no such screen.

## Music 02/8B (E18.m)

| Element | T358 | Client |
|---|---|---|
| Title | "⚽ Выбери музыку своей команде" at x 12, y 27 | x 16, y 28 |
| Character | Cheerleader with pompoms (type-7 object, frame 2) at x 18..65, y 50..90 | None |
| Lists | Right column (8 tracks) at x 88, y 51..219, step 24; left column (Рандом, Ромхак1..5) at x 16, y 99..219. **Every item white and underlined with a dotted rule.** | Step 16, right column y 67..179, left column dim, no rules |
| Names | "Карнавал Nekketsu", "Гимн Кубка Technos", "БКБК СамбаN03", "Nekketsu FC", "Финал Кубка Technos" (mixed case) | "NEKKETSU", "TECHNOS" in capitals; "Самба N03" with a space |
| Cursor | Marker "1" (starts on Рандом) | ▶ (starts on the first track) |

## Halftime scoreboard 00/08 and tie 00/0C (E18.r)

- T358 shows the original's scoreboard with the crowd and the TECHNOS banner.
  - The heading is "HALFTIME" at the break and the Latin team names ("ITALY   JAPAN") on 00/0C.
  - This is the original's screen with the hack's texts.
- The client draws these inside MatchRunner, from the original. E18.b did not capture them.
- The leaf captures them and compares texts only.

## Results (client only)

- T358's minibattle has no results screen: after the match it goes back to its flow (not captured).
- The client's "Итог матча" gets the common look (E18.e) and nothing else.

## Penalties

- The penalty series is played on the field (00/02 and 00/03, with the HUD band), so it is not a menu screen.
- The camera and the HUD belong to E19 or to the match, not E18.

## Graphics sources

| Element | Hack data | In the pack? | How to get it |
|---|---|---|---|
| Players with heads (team select, main menu boy) | Type-0 records, banks 21..24, heads at CHR `$100000 + index × $2000` | Yes (E16.c, `T358SpriteImage`) | Draw a player frame onto the UI canvas: needs only a drawing call. |
| Ball | Type 1, banks 25..27 | Yes | Same |
| Cursor markers "1"/"2", coach, captain (locker), other menu figures | **Type 5**, records in bank `$29` (pointers `$8930/$8A30`) | No: `PrgBanks` lacks `$29` | E18.d. Find the tile upload for type 5 (20:$9000 path, mapper nibble and R-registers per frame), add bank `$29` to the image, and test against `locker-00` / `locker-54` / `menus-03`. |
| Cheerleader (music) | **Type 7**, banks `$2A..$2D` (pointer `$8500`) | No | E18.d, same route. |
| Flags, VS logo, ship (presentation) | **Type 6**, bank `$28` (`$8970`), frames 0..7 flags and frames from `$0C` vehicle | Bank `$28` yes (emblems only); flag and ship tiles no | E18.d. Flags: R4 = `$70` + team / 4. Vehicle: R0 = `$44` + 2 × frame (T358-SPRITES.md §02/83). |
| Faces on the tactics board | Head tiles of the team's characters (16×16) | Partly: heads are in the image as parts of player frames | E18.d. Locate the record used on 02/87 (TXT objects of `locker-09`). |
| Background (frames, rules, board) | Hack nametables | Not needed | UiCanvas primitives |
| Title logo, credits | Hack bg CHR plus nametable | No | Only if Q1 = yes: a new pack asset. |

## Behaviour questions for the developer

1. Title and intro screens (01/01 logo, 01/03 story, 01/0A title with the hack's credits): should the client show them?
2. Information screen (02/89), read-only: should the client add it to the locker room?
3. Tactics: should the plan move to its own page "План на игру" with "Автомат / По команде" per block? What does "Автомат" do?
4. Should the START hints at the bottom go away, as in T358?
5. Main menu mode texts: should the client use T358's "РК:Турнирные" / "РК:Тренировка" instead of "ПК: турнир" / "ПК: тренировка"?
6. Half time: should the fourth value be "1 мин" as in T358, instead of "5 мин"?

## Answers

Developer, 2026-12-07:
1. Add all three intro screens. They go to E18.p (title) and E18.q (logo fade and story).
2. Add the Information screen. It goes to E18.k.
3. Keep the tactics plan as it is: on the same page, with no "Автомат / По команде".
4. Remove the START hints (E18.f).
5. Take "РК:Турнирные / РК:Тренировка" (E18.g).
6. Keep "5 мин" (the developer did not take "1 мин").
7. Keep the client's spelling of the track names.

## Leaves

| Leaf | Work | Depends on |
|---|---|---|
| E18.d | Pack: menu objects of types 5 and 7 (markers, coach, captain, cheerleader). Re-scoped from ex-E14.s. | — |
| E18.e | Pack: type 6 (flags, VS logo, ship) and type 9 (monk). | E18.d |
| E18.f | Common look: background, sprite layer, marker cursor, no START hints. | E18.d |
| E18.g | Main menu. | E18.f |
| E18.h | Team select. Needs the developer's screenshot. | E18.f |
| E18.i | Settings and weather. | E18.f |
| E18.j | Locker room. | E18.f |
| E18.k | Information screen. | E18.j |
| E18.l | Tactics. | E18.f |
| E18.m | Forecast. | E18.f |
| E18.n | Music. | E18.f |
| E18.o | Presentation. | E18.e, E18.f |
| E18.p | Title. | E18.e, E18.f, E18.k |
| E18.q | Intro. | E18.p |
| E18.r | Halftime scoreboard and tie screen texts. | E18.o, E18.k |

## Tests

- No code was changed.
- `python scripts/tasks.py --check` passes.
