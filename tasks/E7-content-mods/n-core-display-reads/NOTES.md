# E7.n notes

## Done
- `TeamRecord` fields: `Palette0/1` (05:BDD6/BDD7), `ScriptPose` (not team $F), `FieldGroup` (`$05AD` group), `Stadium` (05:BA8E[g]),
  `WeatherRow` (05:BA92[id]), `Music` (05:A6D1[Stadium]); `FromClassic` fills them.
- Reads through the record, scratch RAM still from `$052C/$052D`:
  - palettes: `ClassicKickoffSetup.Palettes`, `ClassicStorm.TeamPalettes` (lightning), `ClassicHalfTimeMenu` figures, `ClassicMenuScreen7` (line-up);
  - `ClassicPlayerAnimation` script pose; `ClassicMatchClock.TeamBackground` (`$05AD`);
  - `ClassicStartEnvironment` stadium and weather row (only runs for `$57` 0/≥$80 — the classic game, which has no records).

## Not moved (decision in this task)
Faces 05:BDF6/BDF7/BE16, half-time title 05:9313, line-up screen 05:98A8, score-screen poses 02:B4FF/B501, victory scene 02:B63F,
score board names: CONTENT_PACKS §3.5 says the team's art gives them (E7.g); until then a custom team shows its template's. So the loader
(E7.j) sets a custom team's `EngineId` to its template's engine id, and these reads by the id already give the template's rows.
Moving their bytes into the record now would add fields without a source; E7.g defines them with the art format.

## Stadium and music (developer 2026-12-10: keep as now)
New modes fix `$0529` = 0 (MatchStarter.Environment) and so the music A6D1[0] and weather from the room. The team's `Stadium`/`Music`
are carried but unused there. Original: stadium and music of the right-hand team. Developer: the new modes keep today's (DECISIONS.md).

## Tests
- TeamRecordTests 10/10: ROM rows of the new fields for 16 ids; 5 CPU matches 2 × 600 s (3 with lightning and rain, so the storm
  palettes run; every match has goals and both halves) equal at every step with and without records; record palettes reach
  `$05AF-$05B1` and the field group `$05AD`.
- Existing: Storm|Kickoff|HalfTime|MenuScreen7|PlayerAnimation|MatchClock|StartEnvironment|MatchStarter|Versus|Weather|Lightning|Series|ClassicStart 54/54.
