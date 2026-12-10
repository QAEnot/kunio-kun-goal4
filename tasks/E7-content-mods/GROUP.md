---
id: E7
title: Content packs and mods: team editor, custom teams, supers, graphics
depends: 
---

# E7. Content packs and mods

Requirement 6 of the plan, refreshed 2026-12-10 against what the T358 work (E12, E16, E23) has already found. The goal is now
concrete (developer, 2026-12-10): **a team editor** (separate exe) that shows and edits the existing teams, their characters,
stats and supers (with trajectories), exports a template for a new team, adds new teams **next to** the existing ones (never
replacing), hides or deletes them; new teams play locally and in netplay (server changes allowed).

Developer's answers (2026-12-10): the prototype's "team code" field is dropped (internal stable id `mod/team`, only the name
is shown); the editor is a Godot/C# exe, not the Go/HTML prototype; work starts now unless it disturbs E22/E24; mod teams can
be deleted or hidden, classic teams only hidden. Answers to E7.c/E7.d (2026-12-10): custom teams are playable **in every mode, the series
included** (more than 12 opponents: the series' progress record grows); stadium, weather odds, music and AI set are own fields
defaulting to a classic group; supers, faces and poses are per character for every team; **new supers composed of phases are
deferred** (format 1 picks existing supers); the supers get descriptive names chosen by us (from their trajectories, E7.k).

Prototype for the UI only (not its data or formats): `team_editor/TeamForge-source/` (untracked; tabs team / characters /
animations / supers / graphics / check, pixel editor with undo/redo, PNG template export/import).

## What is already known (no new ROM survey needed for it)

| Item | Where | Status |
|---|---|---|
| Character record: 4 bytes per character (HP, speed class, contact strength, AI class, skills) | 01:BD18 rosters; [T358-LINEUP.md](../../research/notes/T358-LINEUP.md) "Values on the screen"; `ClassicTeamStats` | confirmed, 84/84 |
| Roles per formation, kickoff places | 01:BD00, 00:BDE8; T358-LINEUP.md | confirmed |
| Per-character super and power (Hack rules) | `$BE20/$BEF0`, index team x 6 + character; [T358-SUPERS.md](../../research/notes/T358-SUPERS.md); `T358Supers` | confirmed 189/189 |
| Super chains and physics (next/subtype, scale/vz, timer) | `$8400/$8500/$8580`; T358-SUPERS.md "Chains" | confirmed for reachable ids |
| Japan split (Japan 1/2) | `Flow/Teams.cs`: same engine id 0, characters 7-12 via `$0532` | done (E16.c) |
| Player graphics, faces, colours | `sprite-image` (T358Sprites, E16.c), `sprite-sheet` (E16.b), research/notes/T358-SPRITES.md | done |
| Names, kits | `T358Names`, `kits` (E20) | done |

## Cost of more teams (assessment, 2026-12-10)

- **The engine has 16 team ids and no free one.** `$052C/$052D` low nibble; T358's 14 teams use ids 0-3, 5-7, 9-11, 13-15
  (Japan 1 and 2 share id 0); ids 4, 8, 12 repeat Japan's roster and carry its id semantics (`id & 3 == 0`).
- **The id is also behaviour.** Core tests bits of it: `& 3 == 0` (Japan / home side), `& 0x0C` (groups: start environment
  05:BA8E, `$05AD`), `== 0`, `== 0x0F`. About 25 ROM tables are indexed by it (first grep: 89F9, 8EB3/8EC3, 8FAF, 9313, 98A8,
  A242, A6D1, B4FF/B501, BA8E/BA92/BAA2, BD18, BDD6/BDF6, BE16, BED6/BEDA, BEF6, plus `$BE20/$BEF0`), and 85 lines of Core read
  `$052C/$052D`, some through scratch bytes the grep does not follow.
- **T358 did not extend the engine**: Japan 2 is a roster offset inside id 0. Our `Flow/Teams.cs` already separates the team the
  player picks from the engine id, which is the way forward.
- **Developer (2026-12-10):** a new team has its **own behaviour** (not inherited from a base), its **own graphics on every
  screen** (team select list, locker room, match, goal screens, victory screen, any other team screen), and the **same team
  may play itself** (later). So binding to a free engine id or to a base's id is not enough.
- **Plan: a team record per side.** At match start the two chosen teams become two per-side records (side 0/1) holding every
  per-team value: the rows of all team-indexed tables and the values the original derives from id bits (`& 3`, `& 0x0C`, ...),
  as named fields. Core's ~85 reads change from "table[id]" to "record[side].Field" with the same integer arithmetic and the
  same order; a classic team's record is filled from the ROM rows, so the original stays byte-equal (existing ROM-equality and
  trace tests must pass unchanged). Mirror matches need nothing special. `$052C/$052D` keep an engine id only where RAM
  equality with the original needs it.
- **Graphics** follow the same idea in Presentation: every screen that draws team-specific art (flag, name, faces, player
  sprites, kit, goal/victory/score screen parts) reads it from the side's team record, not from a classic slot.
- **Effort:** larger than an overlay, still not a rewrite: inventory 1-2 leaves (gameplay and display), Core record 2-3 leaves
  (mechanical, guarded by the existing tests), Presentation screens 2-3 leaves, then loader, editor, UI, net. Main risk: an
  indirect read missed by the inventory; a test plays every classic team through the record path against the original.

## Order

1. **c** inventory of team-indexed tables (gameplay and display screens) and id bits, record fields (research, ROM). → 2. **d** supers as data: which super
   ids and parameters a team may set (research). → 3. **h** format: §3.5/§3.6 of CONTENT_PACKS.md, team registry, hide list.
   → 4. **i** Core: per-side team record, classic teams byte-equal; Presentation screens read team art from it. (**n**: display/environment reads) → 5. **j** loader + registry, records in the local client
   → 5a. **o** team select of the registry: team numbers past 14 in MatchConfig/Series, hidden teams setting, mod team names/art. → 6. **k** editor exe: mods folder, view (roster, stats, supers) → 6a. **q** super preview and names → 6b. **r** animations. → 7. **l** editor:
   edit, new team from template, save as mod, hide/delete. → 8. **f/g** graphics template export/import and pixel tools.
   → 9. **m** netplay: room's mod list, hash check, pack transfer server → client, smoke with a new team.

Leaves h..m are written as cards when c and d are done (their steps depend on the inventory). e (NSF) is outside this chain:
music already comes from T358's `sound-image` (E14.h.5); it stays deferred.
