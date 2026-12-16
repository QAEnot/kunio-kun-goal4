# Computer-controlled players (bank 03, far calls $00 and $02)

Status: ported to Game.Core and verified routine by routine against the user's ROM
(`SubroutineRunner`, bank 03 in physical banks 6/7). Every C# routine names its
original address. Sources: the supplied listing `bank_03.asm`, ROM calls on
generated states, and the hybrid replay of 32 Mesen captures.

## Entry points

| Far id | Address | Core | Called from |
|---|---|---|---|
| $00 | `03:8015` | `ClassicAiTeam.TeamStep` | once per step in sub-screens 1 and 2 (`07:C57D`, `07:C615`) |
| $02 | `03:B999` | `ClassicAi.PlayerCue` | per player from the object step `06:BD6A` |

`ClassicMatchStep` runs far $00 on a RAM copy with the C344 effects ($F6, $4E = 6).
When Core rejects the state (`NotSupportedException`), the call goes to the host
as a whole, so a partial result is never applied.

## Team step 03:8015 (confirmed)

1. Keeper zones `B0AE`, pass targets `9BD2` (`$0678/$0679` requests, `$067A..`).
2. `$0668+X |= $F0`, `$065C+X = 0` for all 12 players.
3. When the ball is airborne ($0492 bit 7), the ball position is replaced by its
   prediction (`98D0`, $1C = $0524 steps) and restored after the search.
4. `07:F9DE` nearest six objects to the ball → `$0674/$0675` per team (the owner when
   its team holds the ball) with distances `$0676/$0677`.
5. Decision-timer ranks: the nth nearest gets high nibble n, low nibble capped at n
   (not for the owner); `$0672/$0673` low nibble ≥ 2 → $22.
6. Sub-screen 1 (`$59` = 1): no team orders; with `$5C` bit 5 player `$052A & 1`
   gets order 6. Otherwise team
   orders `81A9` (by ball state: `A106` attack, `A39C` defence, `A59B` loose ball;
   set pieces `8298` on sub-screen 6; mode `$57` bit 5 → order $2B), requests
   `A017`, status text `A7A1`.
7. Per player: `$0668+X--`; when the low nibble reaches 0, the order handler
   `8339` runs and the timer reloads from the high nibble.

## Order handlers 03:8339 (confirmed)

Gate: nothing happens while an action is pending (`$0479+X` < $80) or the player is
human-controlled (`$0650+X` < $80). `JMP ($2C)` leaves the handler address in
`$2C/$2D`. All 44 entries of `tbl_8359` are ported:

| Orders | Address | Meaning |
|---|---|---|
| 0, 1, 2, 4 | `83B1`, `86C4`, `873F`, `8734` | stop, follow slot, hold, stand |
| 3/6, 5, 7/$21, 8, 9 | `85F7`, `83CA`, `84B9`, `84D1`, `8529` | challenge, keeper intercept, mark, press, tackle |
| $0A..$0D | `8636`, `8763`, `87D1`, `8858` | formation, set-piece slot, support, keeper position |
| $0E | `89DD` | keeper dive/catch ($28/$29, $3E/$3F, $52/$54) |
| $0F | `8AC8` | carrier: route `tbl_B76E`, direction masks, blocked reactions by team type (`tbl_8DF5` via `9812`), pass search `8FBB`, shots `903E`/`920B` |
| $10..$1F | `8FAB`..`912F` | pass direction, pass search, set-piece walks and kicks (`$068A` stage counter) |
| $20/$22, $23, $24, $25 | `9158`, `920B`, `92EC`, `9376` | goal side of the ball/opponent, shot, chase ball, chase shot/header |
| $26..$2B | `9493`..`972D` | sprint, keeper to spot, keeper run-out, stay in field, press deep owner, special mode |

## Original behaviour that Core rejects explicitly

These states make the ROM hang or read hardware. Core throws
`NotSupportedException` and never guesses:

- `8D01` (`JMP` to itself) when every direction of the $0F carrier is blocked, and
  `8D47` with an empty direction mask;
- `8B48` when the fallback route entry is negative again;
- route pointers into `$2000..$7FFF` (I/O or PRG-RAM) with class/route indexes
  outside the original data;
- order $22 for players other than 6..9 (`tbl_84C7+X` holds code bytes there);
- team requests above 3 (`tbl_9CD9`, `tbl_A055`) and orders above $2B;
- `$2C+Y` scans that reach the stack page.

Literal quirks kept: `8EB8`/`8EC7`/`8F3A` index `$05D3` with whatever Y is left by
the `9812` dispatch; `8FD4`/`8FDC` write `$067E+X` (X-indexed); `94A5` reads the
action of player `X & 1` and writes `$0674+X`; `9601..962C` is unreachable.

## Verification

- 12,000 ROM calls per routine on generated states (`ClassicAiTests`); every ported
  handler matches the whole non-stack RAM and the registers its callers use.
- Order $0F: 11,121 matches, 879 states rejected (route pointers into I/O/PRG-RAM).
- Team step `8015`: 11,871 complete steps match; 129 states rejected (requests ≥ 4,
  order $22 outside 6..9, unknown orders, I/O reads).
- Hybrid replay (`MesenMatchStepTests`): all 230 far $00 calls of 32 captures run in
  Core; 23,376 full-RAM boundaries match Mesen.

## Open

- Orders seen in captures: $00, $02, $06, $08, $09, $0A, $0B, $0C, $0D, $0F, $22.
  The other handlers are verified only on generated states.
- Goal, half-time and set-piece sub-screens (orders $15..$1F, $27, $29) need captures.

## Keeper saves and the bot levels (E28.c, 2026-12-16)

Confirmed from the ROM: a keeper's contact category (06:B097, keeper column) decides between a knock-away (category 7, 06:AF36: no
power duel, no HP, needs the keeper facing against the ball's X velocity; movements $19 $22 $28 $2B $3B $3E $41 $54 $5C) and a catch
(category 6, 06:AEAA through the duel 06:AF63 and its HP loss). A human keeper's B is $22/$28/$41 on the ground and $54 in the air
(04:B737 context 5). Own rules on this (not in the ROM): `Flow.BotKeepers`, measured in tasks/E28-bot-levels/c-keeper-decisions/NOTES.md.

## Keeper blind spots (E28.d, 2026-12-16)

Confirmed in Core: the keeper's knock-away 06:92D4 (ball movement $10) sets the ball along the keeper's facing (angle facing|$40,
factor 2), then adds (ball Y − keeper Y)·64 to the Y velocity and cuts X by twice that; a centred contact returns the ball to the
shooter. Own rules in `Flow/BotKeepers.cs`: meet the ball 7 px off centre toward the goal middle (rebound goals 326 → 44), act within
24 px whatever the speed (slow balls met the contact box before the 3-step lead), and at Hard knock away a free ball rolling into
the goal. Measurements: tasks/E28-bot-levels/d-keeper-blind-spots/NOTES.md.

## Tactics by level (E28.e, 2026-12-16)

Own rules (developer's definition), not in the ROM: `Flow/BotTactics.cs` runs in `TeamStep` between 03:81A9 and 03:A017 at Medium
and Hard and only re-picks the original's orders for AI field players: $09 for the nearest free teammates of a dangerous carrier
(an opponent in the team's half, Medium: its third), $20 (goal side of the ball) when ahead, $0C (support) when behind with the
ball, and a shorter `$0668` reload late in the second half. Evidence used: side 0 defends low X (03:A106 depth), clock digits
`$05BF..$05C1` (07:D6E7), BCD scores `$052E/$052F`. Measurements: tasks/E28-bot-levels/e-tactics/NOTES.md.
