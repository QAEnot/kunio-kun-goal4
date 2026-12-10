# Team data: what the team id selects, and a per-side team record (E7.c, 2026-12-10)

Sources: the literal Core ports in `src/Game.Core` (each names its ROM routine), `Flow/Teams.cs`, T358-LINEUP.md,
T358-SUPERS.md, MATCH_OPTIONS.md. **Confirmed** = the port reads it and the port is tested against the ROM or the emulator.
**Meaning** = from the port's comments and the screens; where it is a guess it says *hypothesis*. Addresses are `bank:address`
(16 KiB banks of the original). No ROM bytes here.

## 1. The id

`$052C` (left side) / `$052D` (right side): bit 7 = side played by the CPU (`ClassicAi`, `ClassicKickoffSetup` 118, `MatchStarter`);
bit 6 = kickoff flag ORed from 00:BEF6[id]; low nibble = **team id 0-15**. Flow team (T358 order 0-13) → id: `Teams.Engine` =
0, 0, 11, 9, 14, 13, 7, 15, 2, 3, 10, 5, 6, 1 (Japan 1 and 2 both 0; Japan 2 = characters 6-11 through `$0532`).

The id is not only an index. The original's world is **Japan** (ids with `id & 3 == 0`: 0, and 4/8/12 repeat it) plus **12
opponents in 4 groups of 3**: group `g = id >> 2` (0-3), opponent number `n = id - (id >> 2)` (1-12 for the 12 non-Japan ids).

| Derived value | Code (Core file:line) | Effect | Status |
|---|---|---|---|
| `id == 0` / `id & 3 == 0` (Japan) | ClassicShot 104, ClassicScoreScreenMotion 39/51, ClassicHalfTimeMenu 239, ClassicMenuScreen7 436/535, ClassicKickoffSetup 196/200/204 (faces), ClassicTeamStats 44 (story condition `$05D5`) | **per-character data**: super, score-screen pose, half-time figure, faces come from rows `0x10 + $0532` (12 characters) instead of the team's row | confirmed |
| `g = id >> 2`, `id & 0x0C` | ClassicStartEnvironment 12 (05:BA8E → `$0529` stadium/weather set), ClassicMenuScreen2 100 (05:A6D1 → `$055A` music), ClassicMatchClock 101 (`$05AD` = gL + 4·gR + $29: background/CHR set), ClassicAi 48 (03:BAA1 AI table by group), T358SpriteImage (flag bank R4 = $70 + id/4) | stadium, weather odds, music, field background, an AI table, flag graphics bank | confirmed (meaning of `$05AD`: *hypothesis* field CHR set) |
| `n = id - (id >> 2)` | ClassicVictoryMotion 52 (02:B63F + 11·n: victory scene record), ClassicMenuScreen0E 141 (story tally `$053E[n-1]`) | victory scene; series/story progress per opponent | confirmed |
| id in {6, 9, $A, $B, $E} | ClassicAiTeam 960, 1046 | AI forces formation 1 (`$0530` low bits) when it reorders | confirmed |
| `id == $F` | ClassicPlayerAnimation 41 | in scripted contexts (goal, half end) this team skips the pose of 02:A242 | confirmed (which team is $F: T358 id 7) |
| bit 7 (CPU side) | ClassicAi 26, ClassicAiTeam 686/1149 (03:A79E row), ClassicSecondHalfSetup 91, ClassicKickoffSetup 118 | not team data: who controls the side | confirmed |

## 2. Tables indexed by the id

Row index: `id` (1 byte per team), `2·id` (pointer or pair), `0x10 + char` (Japan's characters, same table continued).

| Table | Row | Read by | Meaning | Kind |
|---|---|---|---|---|
| 01:BD18 | 2·id → pointer | ClassicTeamStats 37, ClassicSecondHalfSetup 93 | **roster**: 12 × 4-byte character records (HP, speed class, contact, AI class, skills; T358-LINEUP.md); `$05D3` = first byte | gameplay |
| 04:BD12/BD13 | 2·id, Japan 2·(0x10+char) | ClassicShot 111-112 | **super id and power** (Hack rules: the same values through `$BE20/$BEF0`, T358-SUPERS.md) | gameplay |
| 00:BEF6 | id | ClassicKickoffSetup 48 | kickoff flag (bit 6 of `$052D`) | gameplay |
| 03:8DF5 | 2·id → pair | ClassicAiOrders.Carrier 134 | ball carrier's AI choice (`$1D/$1E`) | gameplay |
| 03:BAA1 | 2·g → pointer | ClassicAi 49 | AI table per group | gameplay |
| 07:C000 → name ptr, 03:AD4E | 2·id | ClassicAiTeam 823 (03:AADC) | team name and number tables used by the AI team routine | gameplay (*hypothesis*: display only) |
| 05:BA8E, 05:BA92, 05:BAA2 | g, id | ClassicStartEnvironment 12-17 | stadium / weather set and odds (`$0529`, `$05FB`) | gameplay (weather changes physics) |
| 05:BDD6/BDD7 | 2·id | ClassicKickoffSetup 185-187, ClassicStorm 60, ClassicHalfTimeMenu 241 | sprite palettes (`$05AF-$05B1`) | display |
| 05:BDF6/BDF7, 05:BE16 | 2·id | ClassicKickoffSetup 197-205 (05:BD38), ClassicMenuScreen7 296 | face CHR banks (`$05B9/$05BA`) and face pointer sets (Japan: own set) | display |
| 05:A6D1 | g | ClassicMenuScreen2 100 | music `$055A` | display |
| 05:8EB3, 05:8EC3 | id | ClassicMenuScreen3 92-93 | VS screen figures (object, palette) | display |
| 05:8FAF/8FB0 | 2·id | ClassicMenuScreen3 121 | VS screen palettes `$05AC/$05BD` | display |
| 05:BEDA | 2·id → CHR pointer | ClassicMenuScreen3 137 | VS screen team name (9 × 7 tiles) | display |
| 05:BFA2 | 2·(id + 4) | ClassicMenuScreen8 119 | team name (2 × 14 tiles) on a half-time / story page | display |
| 05:9313 | 2·id | ClassicHalfTimeMenu 212 | team title (6 tile pairs), screen $13 | display |
| 05:98A8 | id | ClassicMenuScreen7 283 | team's line-up screen id | display |
| 02:B4FF, 02:B501 | Japan?, id or 0x10+char | ClassicScoreScreenMotion 39, 51 | goal / score screen figures | display |
| 02:B63F | 11·n | ClassicVictoryMotion 57-64 | victory scene: palettes, figures, movements | display |
| 02:A242 | — (skip for id $F) | ClassicPlayerAnimation 42 | scripted pose | display |
| 05:89F9 | list of 12 | ClassicMenuScreen2 90, ClassicStartBuilder 219 | team select order (story) | flow |
| 05:B46C | n | ClassicMenuScreen0E | story points per beaten team | flow |
| 01:B5EB…, `Name` | id | ClassicCrowdSetup 61 | score board team name | display |

Not team data (the remaining code reads): resets and writes of the id (ClassicMenu1Helpers 22, ClassicMenu2Helpers 19,
ClassicMenuScreen0E 122, ClassicMenuScreen0A 46, ClassicMenuScreen0F 102-103, ClassicMenuScreen5 108-109, ClassicTitleAttract 23-24,
MatchStarter 115), the story's "is this team in the match" test (ClassicMenuScreen0F 148), the start-state check (ClassicStartBuilder
239-240). 61 code lines in all; the other 24 matches of `052C/052D` are comments.

T358 additions (Presentation, not Core): player graphics records per flow team and character (`T358SpriteImage`, 14 × 6),
emblems, flags, vehicles of the VS screen (`VersusArt`), names (`T358Names`), kits (E20), stadium image (E22.c).

## 3. Per-side team record (design for E7.i)

**Why not more ids.** All 16 ids are taken or mean Japan; the id's bits carry behaviour (§1); a mirror match puts one id on both
sides. So Core stops indexing by the id and reads **the record of the side** (0 left, 1 right).

`TeamRecord` (one per side, filled at match start, part of the match snapshot and the gameplay hash):

- `Characters[12]`: the 4-byte record, super id, super power, face set, score-screen pose, half-time figure (every team
  per character; a classic opponent repeats its team row in all 12, Japan takes its `0x10 + char` rows: same bytes as today).
- Team rows: kickoff flag, carrier AI pair, palettes (3), face CHR banks (2), VS figures/palettes/name, titles, line-up screen,
  victory scene record, music, stadium/weather set and odds.
- Behaviour fields that replace the id tests: `AiGroup` (0-3, picks the 03:BAA1 table), `ForceFormation1` (the {6,9,A,B,E} test),
  `SkipScriptPose` (the `$F` test), `PerCharacter` (Japan's branches; with per-character rows for every team it is only needed
  where the original's branch also changes something else, to be checked per site in E7.i).
- `EngineId`: the classic id written to `$052C/$052D` so RAM stays equal to the original for classic teams. For a custom team
  any id whose bits nobody reads any more (Core no longer tests them); suggested 0 with `PerCharacter` set.

Each of the 61 reads becomes `record[side].Field` with the same arithmetic and order; where the original keeps a pointer in RAM
(`$2C/$2D`, `$2E/$2F`) the record holds the classic pointer for classic teams (RAM equal) and the reader takes the bytes from the
record instead of following it. A test builds the records of all 14 classic teams and runs the existing ROM-equality and trace
tests unchanged; a second test plays a mirror match.

Story/series flow (89F9 order, tally `$053E[n-1]`, B46C points, 0F's "is this team in the match") counts opponents by `n`.
Custom teams there are a separate decision (NOTES.md, question 1).

## Open
- `$05AD` meaning (field CHR set by groups) and 03:AADC's name tables in the AI: verify while implementing E7.i.
- Original ids 4, 8, 12 only repeat Japan (no own rows read anywhere above except through `g`): confirm on the machine.

## 4. Screens that draw team-specific art (for the Presentation leaves)

| Screen | Team art | Source today |
|---|---|---|
| Team select (`TeamSelectScreen`) | names, characters' sprites, kit dressing | `T358Names`, `T358SpriteImage` via `MenuSprites`, `kits` |
| Kit pick (`KitScreen/KitView`) | field player and keeper in the kit | `T358SpriteImage`, `kits` |
| VS screen (`VersusArt`) | emblem, flag (bank by id/4), vehicle, name | `T358SpriteImage` type 6, `T358Names` |
| Locker room, tactics (`LockerRoomScreen`, `TacticsScreen`) | names, numbers, stats, faces/sprites | roster records, `T358Names`, `T358SpriteImage` |
| Lobby draft (`DraftScreen`, E24) | player names and values | same as locker room |
| Match (`MatchRunner`, `NetMatchRunner`, `T358Players`, `MatchKits`, `SpritePalettes`) | player sprites and faces, kits, palettes | `T358SpriteImage` by `Teams.FromEngine`, 05:BDD6/BDF6 rows |
| Score board (`ClassicScoreBoard`, `ClassicCrowdSetup`) | team names | name tables by id |
| Goal and score screens (`ClassicScoreScreenMotion`, E22.c stadium) | figures, poses | 02:B4FF/B501 rows, `stadium-image` |
| Half time (`ClassicMenuScreen7/8`, `ClassicHalfTimeMenu`) | title, line-up screen, figures, faces | 05:9313, 98A8, BDF6, BFA2 |
| Victory (`ClassicVictoryMotion`, E22.d) | victory scene, palettes, figures | 02:B63F[n] |
| Results (`ResultsScreen`) | names, score | `T358Names` |
| Fill view frame (decision 2026-12-09) | characters' sprites | `T358SpriteImage` |

Every row reads by flow team or by id today; with the record they read the side's team (flow team id → registry → art).
