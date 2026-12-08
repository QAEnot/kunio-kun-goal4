# T358 penalties (E12.c, 2026-12-01)

Runs of `T358Machine`: o_tie (minibattle 1-1 through the overtime), k_pk1 (PK tournament), k_pk2 (PK training), e1-e4 (the same modes with the kick counter or
the score written into RAM; kicks left to time out). 1 against 1 or 1 against 2 pads. Private dumps in `artifacts/t358`. The rules to implement are the
developer's (`docs/EXECUTION_PLAN.md`); this is how the hack does it.

## Modes (confirmed)
| Menu | `$005E` | `$57` | Clock of a kick |
|---|---|---|---|
| minibattle | 0 | $42, penalties: $62 (bit 5 set by 00/0C, as in the original) | 0:08 |
| PK tournament | 1 | $62 from the start | 0:08 |
| PK training | 2 | $22 | 9:59 (written as 0, 15, 0, 0 digits: `$5BF` = $FF, the next tick gives 9:59) |

- Minibattle toggles: **`$0061` = 1 switches overtime off, `$0060` = 1 switches penalties off**; 0 = on, the default is both on (header text "(+от) (+пк)",
  "(+от) (-пк)", "(-от) (+пк)"). Answers the open question of T358.md.
- The tournament goes 02/85, 02/86, 02/83, 02/84 like a match; the training goes from 02/86 straight to 00/01.

## Order of play (confirmed)
- It is the original's shot series (00:BBE7, `ClassicKickoffSetup.Series`): `$05CC` = kick, `$04D6` = kicking object = `$05CC` & $0F. So teams alternate after
  every kick and the kicker is slot kick / 2 of the team: MF, FW, FW, DF, DF, then (sixth) the **goalkeeper**, object $0A / $0B.
- **12 kicks (6 a team)** where the original has 10: e1 and e2 ran kicks 9, $0A, $0B; at $0C the score was compared (the original compares at $0A).
- Unequal at 12 -> 00/0A, 02/81 (e2, 1-0). **No early end**: at 5-0 after kick 5 the series went on to kick 9 and further (e3).
- Equal at 12 -> `$05CC` = $80: kicks from object 0 again, score compared after every pair (code path of the original; in e1 tied pairs went on to $86).
- A kick that times out: `$59` 2 -> 3 -> next kick (about 220 frames later). `$59` 00/04 + 05 follow a goal, as in a match.
- Copies: `$7BD4` = kick, `$0772` = kick modulo 4 (meaning unknown).
- The control bytes `$0650` of the keepers: the defending human keeper has bit 7 clear (objects $0B / $0A in turn), so the defending human has the goalkeeper
  in these runs (one human a team).

## Differences from the developer's rules
| Rule | T358 | Plan |
|---|---|---|
| time of a kick | 8 s | 10 s |
| order | slots 0-5, the sixth kick by the goalkeeper | by human numbers (1, 3, 5, ... / 2, 4, 6, ...) |
| who kicks with one human | not established: the pad -> object table was not found | the human, every kick (2026-12-08, E13.i; was: human and bot in turn) |
| keeper | the defending human | the human of that position, else one of the team's humans (captain), else AI (2026-12-08, E13.i) |
| 6 kicks, alternate, sudden death by pairs, no early end | same | same |

## The goalkeeper on the spot (E13.e, confirmed statically)
00:BD40 (`STA $0327,X` in the original) is `JSR $6E20` in T358 (RAM code, PRG bank 61): when X = (`$05CC` & 1) | $0A, the object's X is set to
$02E8 (the spot, `$78A0`/`$78C0` are T358's relocated X low/high), otherwise the high byte is stored as before. The series' position table 00:BDFA is
unchanged. T358 also NOPs the original's pad and `$0650` assignment of the series (00:BC44..BC66).

## Not found
The pad table, what `$0772` is for. The ends of a kick by catch and by the ball leaving the field were not seen in T358 runs; the original's code has
both in the series mode (`$5C` = $40 on a catch, `$59` = 3 instead of a set piece).
