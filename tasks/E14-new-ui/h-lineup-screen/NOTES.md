# E14.h notes (survey, 2026-12-02)

T358 runs (`T358Tests.BootReachesAScreen`, the E12.b pad schedule: Start 350, 450; A on both pads every 60 frames 560-2200; then the
presses below). Texts read from the background tile dump (`tiles.txt`) through the T358 font map (`T358Font.Map`); frames in
`artifacts/t358/e14h` (private).

## The flow after the weather (confirmed)
02/86 settings and weather -> 02/83 versus (frames 2000-2350) -> 02/84 locker room (from about frame 2400).

## 02/84 locker room (confirmed)
```
⚽ Раздевалка
                 1й тайм   [board picture]
   Тактика      Погода
   Игроки       Информация
                Характ—ки
   В игру       Музыка
```
It is the original's 02/04 restyled: cursor positions 05:90EE (col, row): 0 (5, 18) Тактика, 1 (5, 20) Игроки, 2 (5, 24) В игру,
3 (17, 18) Погода, 4 (17, 20) Информация, 5 (17, 22) Характ—ки, 6 (17, 24) Музыка. Moves 05:90D2. Selection 05:92BF[2 x cursor + 1]
(family $40): 07, FF, 80, 08, FF, FF, 0B, i.e. Тактика -> 02/07, Погода -> 02/08, Музыка -> 02/0B, В игру -> pass the menu to team 2
(`$05CC` = 1), the others disabled. Runs: Start on cursor 0 -> `$59` = $87; cursor 3 -> $88; cursor 6 -> $8B; Start with the menu just
opened passed it to team 2 (`$05CC` 0 -> 1, cursor 2). Down moved `$05CA` 0 -> 1; A did nothing in these runs (Start confirms).

## 02/87 tactics (confirmed text; faces are sprites)
```
⚽ Сменить расстановку? Да Нет
  [field: GK on the left, DF / MF / FW]   ▶2—1—2
                                            1—2—2
                                            2—2—1
⚽ Сделать замены?        Да▶Нет
  1 Кунио   50 16 B ★     2 Ерицунэ  50 12 A ?
  3 Саджи   55 08 B ×     4 Хорибата 60 12 D ♥
  5 Ивакабэ 45 12 B ×     6 Гэнэй    60 12 C ♥
```
(numbers and values as in research/notes/T358-LINEUP.md; the icons there.)

## 02/8B music (confirmed text)
"⚽ Выбери музыку своей команде"; left column Рандом, Ромхак1-5; right column tune names (Карнавал, Гимн Кубка, УнбаБиБонба,
БКБК Самба NO3, Да!Да!Вперёд!, … FC, Тайфун, Финал Кубка; some letters were not in the font map).

## 02/88 weather: graphics only in the dump (no text found).

## Split
E14.h.1 locker room and the captain flow; E14.h.2 tactics; E14.h.3 player names (needs the developer); E14.h.4 weather; E14.h.5 music.
