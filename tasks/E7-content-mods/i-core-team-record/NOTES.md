# E7.i notes

## Files
- `src/Game.Core/Teams/TeamRecord.cs` (namespace `Kunio.Game.Core`: a `Teams` namespace would hide `Flow.Teams`): gameplay
  fields, `FromClassic(rom, engineId)`, `Current(side)` from the step's state.
- `ClassicStepState.Teams`, `ClassicMatch.Teams`, `MatchStart.Teams`, `MatchStarter.Records` and an internal
  `Start(..., TeamRecord[]? teams)` (null = the original's tables, for the tests).
- Reads moved to the record (same arithmetic and scratch RAM): roster 01:BD18 (`ClassicTeamStats`), second half tactics and
  formation 05:BD18/19 (`ClassicSecondHalfSetup`), super and power 04:BD12/13 per character (`ClassicShot`), kickoff flag 00:BEF6
  (`ClassicKickoffSetup`), carrier AI 03:8DF5 (`ClassicAiOrders.Carrier`), AI group 03:BAA1 (`ClassicAi`), formation rule of ids
  6/9/A/B/E (`ClassicAiTeam.ForcesFormation1`).
- Tests `tests/Game.Core.Tests/TeamData/TeamRecordTests.cs`.

## Decisions
- Records are a match setting (like `Rules`), not in snapshots: constant for the match. Netplay matches (`MatchStart.Match`) get
  them; the local client's `PpuFrameSource` path keeps the ROM tables until E7.j wires custom teams (same bytes for classic teams).
- Scratch RAM (`$1C`, `$2C/$2D`) is still computed from `$052C/$052D`, so classic RAM stays byte-equal.
- Japan's story-mode condition (`ClassicTeamStats` `$57` bit 7) and the original flow screens are not moved (classic game only,
  decision 2026-12-10 a).

## Verification
- TeamRecordTests 8/8: ROM rows for all 16 ids; 4 CPU-vs-CPU matches of 2 × 600 s (Original and Hack rules) equal at every step
  with and without records, team supers shot; mirror match (team 5 both sides) deterministic; record HP and supers reach the match.
- Existing Core tests of shot, kickoff, AI, team stats, second half, MatchStarter, versus, T358 supers, held break, series, replay:
  169/169. Game.Net simulation/rollback: 17/17. Client build: 0 errors.

## Handoff
E7.n (display reads: palettes, faces, VS, half time, goal/victory, field set, music) carded; E7.j (loader, registry, client) next.
