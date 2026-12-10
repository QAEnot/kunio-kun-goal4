# E7.j notes

## Done
- `src/Game.Content/Teams/` (namespace `Kunio.Game.Content.TeamFiles`: `Teams` would hide `Flow.Teams`, as in E7.i):
  - `TeamFile.Parse`: §3.5 fields, unknown fields refused, ranges, super ids 0-$2C/$2E-$30 (`UnknownSuper`; "0x0F" strings or
    numbers), `extra` only the record's other bits (byte 1 & $FC, byte 2 & $3C), without `template` every field required.
  - `TeamRegistry.Build`: 14 classic teams `classic/japan-1` … `classic/korea` (index = `Teams` numbering), then mod teams in load
    and manifest order; `UnknownTeam` (template not earlier), `DuplicateTeam`; `Offered(hidden, classicOnly)`, `MatchRecords`.
  - A mod team = its template's record copied, then the file's fields. `ClassicIndex` = root of the template chain (Japan 1 without
    a template): its `EngineId`, screens and art until E7.g. Characters map to rows `FirstCharacter(ClassicIndex) + i`.
  - Names: mod teams own (ru/en); classic teams use the text `team.N`. A team from a classic template must name itself.
  - Not in the format and copied from the template: second-half tactics/formation (05:BD18), roster pointer.
- `ContentPack`: kind `team` read (base pack refuses it); `ResolvedContent.Teams` (lazy when no mod has teams: synthetic packs
  have no ROM rows). Gameplay hash: unchanged without mod teams; with them `team <id> <len>` + `TeamRecord.Canonical()` per mod team.
- Core: `TeamRecord.Clone`, `Canonical`; `MatchStarter.Start(config, rom, seed, teams)` public.
- Client: `PpuFrameSource.Teams`, `KunioSession.StartTeams` (from `MatchStart.Teams`, cleared on reset and captures), `MatchRunner`
  sets them: the local match now plays with records (classic: byte-equal, E7.i).

## Split
Team select with mod teams needs team numbers past 14 in `MatchConfig` (bytes) and `Series` (14-bit masks, saved): card E7.o.

## Tests
- `TeamRegistryTests` 5/5 (ROM): classic order and records; all 14 classic teams written as full files give the same record;
  errors UnknownTeam/DuplicateTeam/UnknownSuper/missing fields/template defined later; hidden and classic-only lists; hash changes
  with a mod team and its values; a mod team (HP $77) reaches the start RAM and plays a match to the end against its template.
- `ContentPackTests` 14/14 (the reserved-kind check now uses `shot`); Core `TeamRecordTests|MatchStarter` 19/19; client build 0 errors.
