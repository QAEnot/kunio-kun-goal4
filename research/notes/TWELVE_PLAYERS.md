# Twelve human players (E6.a, 2026-12-08)

Survey and design for the extended mode: one human per footballer, up to 12, the AI on the other positions. The classic mode
(four pads, `MatchStarter` defaults) stays byte-exact with the ROM and keeps every oracle test. Sources: `CONTROL_MODEL.md`,
`KICKOFF_INPUT.md`, `T358-LINEUP.md`, `T358-PASSES.md` and the Core ports named below. Developer's decisions: `docs/EXECUTION_PLAN.md`
(2026-11-27, 2026-12-01) and the answers of 2026-12-08 (end of this note).

## 1. The original's model (confirmed)

| Piece | Where | What it does |
|---|---|---|
| Pad → object `$0568..$056B` | written by kickoff setup 00:BB13 (`ClassicKickoffSetup`) from 00:BDB9 at every kickoff; PK series 00:BBE7; title/results screens | four fixed assignments; in a match family `$40` pads 0-3 drive objects 0, 1, $0A, $0B (position 0 of each side, then the goalkeepers). Nothing in open play writes it: there is no switching to the player nearest the ball (also T358: `T358-PASSES.md`). |
| Human gate `$0650+obj` bit 7 | set on all 12 objects, then cleared on a mode table's list by 05:BC3C/BC62 (`ClassicSecondHalfSetup`) | per object: bit 7 clear = the pad may drive it (04:B4D1), set = the AI does. All AI gates (03:833E, 06:8C47, 06:96E2, 06:9EC7, 06:A2FD, 07:CC31 …) are per object, not per team. |
| Pad bytes | `$04/$08+pad` hold/press; `$056C..$0587` 7 gesture bytes ×4 (07:FAEE) | four-wide RAM arrays; no room for more pads in the 2 KiB RAM. |
| Router 04:B4C9 | `ClassicPadRouter.Route(ram, pad)` for pads 0..3 | object = `$0568+pad`; writes `$0479/$04B0+object`. |
| Kickoff input 04:B850 | `ClassicKickoffInput` | AND of `$0650/$0651` bit 7, then the first of 4 pads whose object owns the ball; A/B write `$0479+pad` (by pad, not by object). |
| Team input | `ClassicAiTeam.TeamPassTarget` reads `$0570+team`; `ClassicAi.PlayerCue`, `TeamCue`, `Receivers`, `TeamRequest` read `$0568+team` | the team's A+B requests and its "leader" are pad 0 (team 0) and pad 1 (team 1): one human per side. |
| Set pieces 01:BE88 | `ClassicFieldEvents.SetPieceSetup` | taker from 01:BF7E = `06 02 08 04 02 06 04 08 0A 02 0A 04 02 0A 04 0A` OR side: outfield objects 2-9 or the keeper, never 0/1; `$065A/$065B` bit 7 forced (keepers to the AI) and restored from `$068C/$068D` by animation `$F2`. **Set pieces are always taken by the AI in the original.** |
| Markers 07:CBE8 | `ClassicMarkers` | marker objects follow `$0568+pad` (4 at most). |
| T358 passes | `T358Passes` | press counters per pad (4), owner's pad searched in `$0568`. |
| Penalties | `Penalties` | moves the 4 pad assignments to kicker/keeper per kick. |

## 2. Probe (2026-12-08, not committed)

A throw-away test in the worktree (`ProbeE6Tmp`) ran `MatchStarter` 2 v 2 matches (half 120 s, no overtime/penalties) and, right after
every kickoff setup, moved pads 2/3 from the keepers to outfield objects (2/3, 4/5, 6/7, 8/9): `$056A/$056B` = objects, their
`$0650` bit 7 cleared, keepers' bit 7 set (also `$068C/$068D`).

| Check | Result |
|---|---|
| Pad 2 holds Right, pad 3 Left, 900 steps | the objects run as told: X $1F4→$366 / $230→$9D (2/3), $1F4→$370 / $230→$8D (4/5), $130→$363 / $300→$9D (6/7), $100→$373 / $2D0→$8D (8/9) |
| Random pads to the end, humans kept on the objects | **stuck** in every case at sub-screen 6, `$5C` = $44 (set piece): the taker from 01:BF7E is the human object; its pad yields action $30 (A or B) but the set piece never ends (`$5C` stays) |
| Same, the taker's `$0650` bit 7 set while `$59` = 6 (AI takes the set piece) | **all four reach the end**: 5502, 4460, 5882, 6611 steps, scores 1:0, 0:0, 2:1, 2:1 |
| Control: untouched 2 v 2, same random pads | ends after 10662 steps (19:3) |

So the per-object gates already let a human drive any outfield object; the only blocking assumption found is the set-piece taker.
The random runs are coverage, not proof that every AI path is right with humans on positions 1-4 (see §5).

## 3. Design

### 3.1 State (`HumanControl`, outside the RAM)
- Active only when the `MatchConfig` is not the four-pad line-up (`MatchStarter.Supported` today rejects it with "need E6").
- Per human number 1-12: the object it drives (`$FF` none / AI), its hold and press bytes and its 7 gesture bytes (the `$056C..$0584`
  column), and its T358 press counter. 12 × 10 bytes; saved in the snapshot after the T358 pass state and hashed while active
  (as `T358Passes`). Classic snapshots keep their size.
- The RAM keeps its meaning: `$0650` bit 7 = AI, `$0568..$056B` = four "resident" pads (below).

### 3.2 Resident slots and the pad window
- RAM pad slot 0/1 = the **captain** of team 0/1 (developer 2026-12-08); slots 2/3 = scratch window. With the classic line-up the
  captain is position 0's human, so the classic layout is unchanged. A team without humans leaves its slot `$FF` (as now).
- `ClassicMatch.Step` takes 4 bytes (classic) or 12 (extended, by human number).
- Routing (extended `ClassicInputDispatcher`): for each human in ascending number, swap its record into a RAM slot (its team's slot for
  the captain, slot 2 or 3 otherwise), set `$0568+slot` = its object, run the literal `ClassicPadRouter.Route`, swap the record back,
  restore `$0568+slot`. The ROM ports stay untouched; the classic path is the same call as now. The ordering and the final scratch
  bytes `$1C..$21`, `$43` are part of the contract and fixed by this order.
- Kickoff (`$5C` bit 0): find the human whose object owns the ball and route through the original `ClassicKickoffInput` with only that
  slot assigned (the by-pad write of A/B lands on `$0479+slot`; place the owner's human in slot `owner & 1`; at a kickoff the owner is expected to be
  object 0 or 1, so the write lands on the owner as in the classic game — E6.c verifies this).
- Team requests (`$0570+team`) and the AI's leader (`$0568+team`) are the captain's: they stay in the resident slots.
- `T358Passes`: press counters per human (12), owner's human searched in `HumanControl`.

### 3.3 Setup
- `MatchStarter`: accept any valid line-up; after the original setup clear `$0650` bit 7 on every human position's object and set it on
  the AI's; after each kickoff setup (00:BB13 rewrites `$0568`) and each half setup (05:BC3C rewrites `$0650`) re-apply both.
- Keepers: set-piece force (01:BE88) and its restore (`$F2`, `$068C/$068D`) keep working; `$068C/$068D` must hold the human/AI bit of
  the keepers from `HumanControl`, not from the mode table.

### 3.4 Set pieces (developer 2026-12-08: the AI takes them)
- When `SetPieceSetup` picks a human taker (01:BF7E), set its bit 7 for the set piece and restore it when `$5C` is cleared (sub-screen 6 →
  2), as the original does for the keepers. The human gets control back after the throw or kick.
- SELECT "choose own character for the reset" (2026-12-01) is a later feature on top of this.

### 3.5 Changes during a match
- Commands applied before a given step (server-authoritative, hashed): set a position's controller (human n / AI) — disconnect,
  SELECT held 10 s in pause; captain's position/formation changes in pause or half break (`MatchRules.WriteLineup`, E14.n).
- Applying one: update `HumanControl`, `$0650` bit 7 (respecting a running set-piece force and `$068C/$068D`), resident slots.
- Done (E6.g): `ClassicMatch.SetController` / `SwapControllers` (`HumanCommands`); open: only resident humans can pause (`PauseFlow`).

### 3.6 Penalties
- Kicker/keeper order is the developer's (2026-12-01); `Penalties` maps them to the four RAM slots per kick. Extended: map the kicker's
  and keeper's humans through the window (or the resident slots) instead of pads 0-3.
- Done (E6.f): the team's humans by number; `$0568+team` = kicker, `$0568+(team^1)` = keeper when a human drives them; in a shootout
  the window's residents are the humans of the slots' objects and the original's routing runs on the slots; the other humans rest.
- E13.i (developer, 2026-12-08): only humans kick for a team with humans; a defending goalkeeper without its own human is driven by
  the side's captain (`Penalties.KeeperHuman`), so a side with humans never has an AI keeper.

### 3.7 Client
- Local play: up to 4 pads (developer 2026-12-08); more humans only over the network (E5). Extended line-ups with ≤ 4 local humans on
  any positions are allowed.
- Markers: the RAM's markers follow the resident slots; the presentation draws a number marker for every human from `HumanControl`.

## 4. Implementation leaves

| Leaf | Content | Depends |
|---|---|---|
| E6.b | `HumanControl` state, snapshot and hash | E6.a |
| E6.c | 12-pad step: the pad window for router, gestures, kickoff input, T358 press counters | E6.b |
| E6.d | `MatchStarter` and setups: any line-up, `$0650` bits, resident captain slots | E6.c |
| E6.e | Set pieces: human taker handed to the AI for the set piece | E6.d |
| E6.f | Penalties with humans on any position | E6.d |
| E6.g | Controller changes during a match (AI hand-over, captain's changes) as step commands | E6.d |
| E6.h | Client: extended line-ups with local pads; markers for every human | E6.d |
| E6.i | Soak: 12-human matches to the end, determinism and snapshot round trips | E6.e, E6.f, E6.g |

## 5. Hypotheses and open questions
- AI code with object-number shortcuts (e.g. `ClassicAiTeam` pass target: `$2C < 2`, `y == 1` with `$052C` bit 7) was written for
  humans on objects 0/1/$0A/$0B only. The probe did not hang or throw, but behaviour with humans on positions 1-4 is unverified;
  E6.i should look for oddities (AI passing to a human, team orders addressed to a human).
- `ClassicAi.PlayerCue` gives the "controlled player" cue only to the leader (`$0568+team`); other humans get only the pass-target cue.
  The cue's meaning is unknown, so the effect is unknown.
- Why a human taker's action $30 does not finish the set piece was not traced (not needed with §3.4).
- The order of routing humans (§3.2) is our choice; it only affects scratch bytes, which nothing reads across routines.
- E6.i soak (18 seeded matches 6v6/4v2/1v3 with overtime and penalties, `TwelveSoakTests`): all over, deterministic, snapshot round
  trips identical. In open play AI→human same-side ball changes 0/36/42 (AI→AI 0/171/119; classic 2v2 control 17 vs 48); the pass
  target `$067A` never names a human (03:9BE4 filters on `$0650`); support orders `$065C` reach human objects (6047/5829/3359), as in
  the classic game (2184 of 6498): 03:A4A8 writes them regardless of control. Still open: the `$2C < 2` / `y == 1` exclusions for
  AI objects 0/1, and `PlayerCue` for non-leader humans.

## 6. Developer's answers, 2026-12-08
1. Set pieces in the 12 mode: the AI takes them for the human (as the original does for keepers).
2. Team input and the AI's leader: the captain.
3. Local pads: up to 4; the rest over the network.
