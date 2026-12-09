---
id: E23
title: Super shot rules: Original or Hack (T358), a game setting
depends: E17, E13
---

# E23. Super shot rules: Original or Hack (T358), a game setting

Developer, 2026-12-09: "Нужно вынести в настройку выбор правил выполнения супера "Оригинал"\"Хак" при этом так же добавить
в игру режим выполнения как в т358". Answers to the plan's questions, same day:
- **Where:** the game's general settings (not the match settings screen). In a network game the host's value is the match's
  (it travels in `MatchConfig`, like the view rule); a dedicated server takes it from its options.
- **Default:** Hack.
- **Scope:** super shots only; the T358 passes (E17.c) stay as they are.
- The classic game (original menus, a match without `MatchRules`) keeps the original's supers.

## What differs (static reading 2026-12-09, original 04:BA1B..BE0B against T358 banks 08/09)
Same: the chooser's logic, `$BB16`, the low-shot thresholds, power adds, aim and flight code (only RAM moved to `$79xx`),
personal super numbers and powers per team (identical values).
Different:
1. Zones (`$BB0E`): original $160 / $290 / $350, T358 $1FF / $290 / $390.
2. High-shot threshold, human, difficulty 2: 36 -> 32 (`$BDD7`+2).
3. Personal super per character: Y = `$052C[side]` x 6 + `$0532[owner]`, power `$BE20,Y`, super `$BEF0,Y` (original: by the
   team nibble, Japan by roster number).
4. No-super window: bank 12 `$8EA5` sets `$0725` = $0C, `$0726` = owner when the ball's movement is $91 and the owner's
   `$0486` is $D0/$D8; for those frames the same owner's shot is zone 0 (`$7160`/`$7167`). Event not identified.
5. Forced facing once (`$0776`, `$6750`): by the side, or side 0 when `$57` is $22/$62. Setter not found.
6. Chain table 08:`$8400` (next, subtype): $08 -> $2E, $11 -> $2F, $12 -> $2C, $23 ends; new entries $2C-$33; physics 08:`$8500`
   and timers 08:`$8580` with a new subtype $0A (07 00 7F).
7. Side effects: super $02 writes `$0777`; the reset clears `$0784/$078B/$078F`; T358's own shot animation scripts (1C:`$8300`).

## Leaves
- E23.a research: the open points (4, 5, chains $2C-$33, animation scripts of new supers, `$0777`), checked on the T358 machine.
- E23.b Core: `ShotRule { Original, Hack }` in `MatchConfig` (version 3) and `MatchRules`; the hack's chooser and chains.
- E23.c client and netplay: the general setting (RU/EN), saved; the host's value in the lobby; the dedicated server's option.
