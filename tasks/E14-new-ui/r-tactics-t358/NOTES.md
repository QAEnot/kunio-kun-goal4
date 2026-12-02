# E14.r notes

## T358's 02/87 (runs of `T358Machine`, frames 2500-3700 after the locker room schedule)
- A on the formation question went through the list at once (one held press); Start on it leaves to 02/84.
- "Сделать замены? Да" opens state 4 (`$05C9` = 4), the original's 02/07 state 4: the positions are filled in turn (slot 0-5);
  moving the cursor writes the slot's character at once (05:9D51 StorePlayer, `$0534` 00 -> 01 -> 03), A confirms when the character is
  not on an earlier slot (05:9D73, else sound $34) and goes to the next slot; A after slot 5 opens state 5.
- State 5 "⚽ План на игру" (text from the tile dump):
  ```
  Автомат ······ По команде
  Нападение:        Пасовать  Средне  Вестись
  Бить по воротам:  Всегда    Иногда  Никогда
  Автомат ······ По команде
  Оборона:          Агресс.   Средне  Пассивн.
  Выход вратаря:    Всегда    Иногда  Никогда
  ```
  Right on each row in turn: `$05D3` 95 -> 96 -> 9A -> AA, so the rows are the two-bit fields of `$05D3` in order (bits 0-1 attack,
  2-3 shooting, 4-5 defence, 6-7 the keeper; the fourth was 2 already), values 0-2 left to right (05:9CDE shifts, 05:9D07 mask/value).
- "Автомат / По команде": not in `$05D3`; where T358 keeps it was not found (open).

## Ours
- Assignment as the developer asked: the cursor skips characters already put (the original refuses them with a sound); B goes back a
  position and frees its character; the field marks the position being filled, later ones show "?".
- The plan writes `$05D3` + side of the human teams: into the start state and, at half time, into the held match
  (`TacticsView.Plans`, reset for a new match). For the team's computer players (05:BC8A gives CPU teams their own).
- Faces: not drawn yet (T358's are sprites; E14.s).

## Open
- "Автомат / По команде" rows; the faces.

## Tests
Smoke `TACTICS` (assignment with skip and back, plan $55 -> $52, the match start bytes). Frames: `artifacts/screens/e14r`.
