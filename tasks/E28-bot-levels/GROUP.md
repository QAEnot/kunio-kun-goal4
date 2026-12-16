---
id: E28
title: Bot levels Medium and Hard (T358's bot speed $070B)
depends: E14
---

# E28. Bot levels (developer, 2026-12-15)

The developer: only the normal bots play today; write the AI of the fast and turbo bots and rename them to medium ("средние")
and hard ("крутые"). The levels come from T358's bot speed (`$070B`, research/notes/T358.md, E12.b); Normal stays the original AI
(developer, 2026-12-01). Found in the hack (E28.a): its three readers of `$070B`, two of them gameplay patches.

## Keepers (developer, 2026-12-15)
The developer: keepers must behave unlike field players; at Hard their decisions are faster, they close the blind spots and adapt
better to close shots. Answers (2026-12-15):
- blind spots = the near post (a shot from a sharp angle), the far corner (a cross or a shot across), the ball behind the keeper
  (lobbed over or played past after a run-out);
- Medium: the keepers' faster decisions only; Hard: everything;
- every keeper the AI plays (the bots' teams and the humans' teams alike);
- values: the game's own tables read as the best keeper class where they exist, own rules for the blind spots, tuned by measurement.

## Keepers, second direction (developer, 2026-12-16)
After E28.c's first measurement (faster decisions and the best class's tables concede more): teach the keepers that supers launched
from a header or an overhead kick are knocked away by B in the right frame, the keeper standing at the point one can compute; taking
the ball in the hands costs the keeper HP, so only in the extreme case, and the catch rate can be the difficulty regulator. Bots should
also read the game and change tactics by level (E28.e).

## Tactics (developer, 2026-12-16)
Neighbouring bots join the attack on a dangerous carrier; the nearer the match's end, the more active the bots; ahead: more defence;
behind: attack regardless of positions (E28.e, `Flow/BotTactics.cs`).

## Order
a (T358 levels) -> b (smoke) -> c (keepers read shots: B in the right frame, the catch regulator) -> d (keepers: the blind spots left,
measured) -> e (tactics by level: the developer's definition of 2026-12-16).
