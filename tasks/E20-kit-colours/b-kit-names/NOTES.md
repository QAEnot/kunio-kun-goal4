# E20.b notes: named kit variants in kit files

## Files
- `src/Game.Content/Kits/KitFile.cs`:
  - `KitEntry.Name` ("" = default);
  - field `name`, checked by `KitFile.IsName`: 1-16 characters `a-z 0-9 -`;
  - key (team, keeper, name) at most once per file;
  - `MaxKitsPerTeam = 8` per team and keeper flag (`LimitExceeded`);
  - `MaxEntries` 28 → 224; `MaxNameLength = 16`.
- `src/Game.Content/Packs/ContentPack.cs` (`ResolvedContent`):
  - `Kits` now holds only the default (unnamed) entries, so the client's pack kits (E16.a, `PpuFrameSource.UseKits`) stay
    as before;
  - new `AllKits` (every entry, in load order);
  - `KitNames(team)`: "" first, then the names of field-player entries by first appearance;
  - `KitOf(team, keeper, name)`: role-by-role merge in load order; a missing keeper kit of that name falls back to the
    default keeper kit.
- `docs/CONTENT_PACKS.md` §3.14: the `name` field, the limits, merging by (team, keeper, name).
- Tests: `KitFileTests` (6 invalid-name cases, `NamedKitsAreVariantsOfATeam`, `AtMostEightKitsPerTeamAndKeeperFlag`),
  `ContentPackTests.NamedKitsMergeByNameAndListPerTeam`.

## Decisions
- **`Kits` keeps its old meaning** (default kits only), instead of changing the client in this leaf. E20.d switches the
  client to the match's kits.
- **Old files are unchanged:** no `name` means the default kit, as before.

## Tests
- `python scripts/task.py test Game.Content.Tests "Kit|ContentPack"`: 41 passed.

## Handoff
- E20.c and E20.d: `ResolvedContent.KitNames(team)` lists a team's kits; `KitOf(team, keeper, name)` gives the colours
  (role name → `KitValue`) to put into `MatchKits`.
