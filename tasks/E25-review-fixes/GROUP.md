---
id: E25
title: Fixes from the developer's review (2026-12-15)
depends: E22, E24
---

# E25. Fixes from the developer's review (2026-12-15)

The developer's list (2026-12-15, Russian, in short). Each line becomes a leaf when it is taken.
- Half time "1 мин" off the screen; no dotted line under "5 мин" — done in E22.q.
- Texts: "Скорость ботов" → "Сложность ботов"; kit menu "Шорты вратаря" → "Полоски вратаря"; the room key is not masked;
  the first item of "Количество игроков" is not marked as picked when chosen (E25.a).
- Menu keys always work: arrows, Enter = Start, Esc = B, Space = A, besides the player's own bindings.
- Penalty mode: a keeper taking a penalty catches the ball instead of kicking; extra marks on the minimap.
- Minimap: smaller numbers; numbers swapped inside a team (field vs minimap) — recheck.
- The transport animation after team select / weather does not start at the window's edge, offset on the far side.
- Pause at any time of the match (throw-ins, corners, goal kicks too).
- Corner kick: an opponent may not enter the corner area (keeper's box lines as limits) until the ball is in play.
- The keeper keeps the player's control at throw-ins and corners (not only at his own goal kick).
- Keeper bug (also in the original): up/down + A+B jumps to a random side; fix.
- Field tiles garbled after a goal sometimes (drawing only).
- Minibattle: the chosen kits stay with both teams over the series; the next team select shows them.
- Some gamepads act like turbo: one d-pad press counts several times.
- Netplay: the 2nd player jerky with many rollbacks at ping 36-40 (optimise); no locker room between the halves;
  the waiting screen (ready / don't wait / leave) after the locker room, in the game's style; music choice by captains
  (both chose: one of the two at random; one chose: his; none: the field's default); after leaving a room and a finished
  match the player no longer gets a captain seat in the draft (stays grey even with a new room key).
