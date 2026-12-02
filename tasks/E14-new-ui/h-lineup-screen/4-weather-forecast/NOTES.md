# E14.h.4 notes

## The puddles (confirmed, ROM)
05:BB84 (the break's exit) grows the wetness `$05FB` & $F0 by 05:BD0C[2 × rain + (`$0300` & 1)]:
`00 00 | 00 10 | 10 10 | 20 30 | 30 30` for rain off, light, medium, strong, downpour; capped at $50 (the "sea", the whole field
water). Sand (ground 2) is reset to dry. So rain in one half makes the next one wetter, and the frame parity at the break decides
light rain's and strong rain's step.

`ClassicSecondHalfSetup.Wetness(ram, rom)` returns what BB84 will leave, without changing the RAM; at a held break (E14.n) that is
the coming half's exact level (tested for rain 0-4, three surfaces: equal to `$05FB` after `EndBreak`). Before the first half the
level is the set humidity (BB84 does not grow it at `$0559` = 0).

## The screen
`ForecastScreen` (locker room "Погода"): the half, rain, wind, surface, lightning, tornado as set, "Лужи": Нет / Мало / Есть / Много /
Очень много / Море (levels 0-5), and a field picture (surface colour, 2 puddles a level, all water at 5, rain streaks). A, B or Start
of the captain goes back (02/08 takes any of A/B/Select/Start). Frame: `artifacts/screens/e14h4/e14h4-forecast.png`.

## Hypothesis
The level words are ours (T358's 02/88 has no text in the dump).
