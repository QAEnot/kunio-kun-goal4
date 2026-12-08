# E20.c notes: match kits per side, wire form, clash rule

## Files
- `src/Game.Presentation/Modern/MatchKits.cs` (new):
  - `MatchKits`:
    - 4 kits (side 0 field and keeper, side 1 field and keeper) and 2 names;
    - `For(side, keeper)`, `Name(side)`, `WithSide`;
    - `ToBytes`/`Write`/`Read` with `ByteCount` = 128 + 2 + the name lengths.
  - `KitClash`:
    - `PaletteNumber(rom, team)`, `PaletteColour(rom, team, value)`, `Clash`, `Resolve`, `Darkened`;
    - `Threshold = 48`.
- `src/Game.Presentation/Modern/SpritePalettes.cs`: `Match` (a `MatchKits` or null). When set, object o wears side
  `o & 1`'s kit (keeper: o ≥ 10), both for the T358 rows and the 2-bit groups. The per-team kits (`SetKit`) are then not
  used.
- `tests/Game.Presentation.Tests/Modern/MatchKitsTests.cs` (new, 4 tests).

## Confirmed findings (ROM)
- **05:BDB0** fills `$05AE..$05B1`:
  - `$05AE` = 1;
  - `$05AF` = `05:BDD6[2 × (team id & $0F)]` (side 0);
  - `$05B0` = the same for side 1;
  - `$05B1` = `05:BDD7[2 × team 1]`.
- **07:D12E** (palette loader) turns palette number N into the 4 colours at the pointer `07:D1B7[2N]`. Brightness
  applies (`$05B4`, 07:D15F); at full brightness the colours are unchanged.
- **The tables match the live PPU palettes 1 and 2** (`$3F15-$3F1B`) after 300 steps of a match, colours 1-3. Checked
  for teams 0/2, 2/0, 0/3 and 5/0. Other pairs are not in the original's team choice 05:8CFE.
- **Classic ROM: every team's shirt (colour 2) is $30.** Palettes 4-7 are `0F 0F 30 26`, `0F 0F 30 17`,
  `0F 07 30 27`, `0F 0F 30 27`. So the original's sides differ only by outline and skin colour.

## Decisions
- **The clash rule, refined from E20.a §3** because of the finding above:
  - **Both shirts the original's:** they clash only when both sides have the same palette number (the same team).
    Otherwise every default-against-default match would clash, and the guest would change in every match.
  - **At least one shirt chosen:** the shirts' RGB are compared (the original's shirt resolved through the tables).
    They clash when every channel differs by less than 48.
- **On a clash, the guest side (side 1)**:
  - takes its first kit in the given order whose name differs from its current one and that does not clash; the keeper
    kit comes with it;
  - else keeps its kit darkened: shirt and shorts as RGB at 5/8; an explicit shade at 5/8 too, a default shade follows
    (5/8 of the light colour); the keeper is unchanged.
- **`Resolve` returns the same object when nothing clashes.** It is deterministic (same bytes for the same input).
- **A same-team match with the original kits:** the guest gets white ($30) at 5/8, a grey shirt.

## Tests
- `python scripts/task.py test Game.Presentation.Tests "MatchKits|KitTests"`: 8 passed (43.6 s):
  - wire round trip and 8 rejected forms;
  - live palettes for 4 team pairs;
  - the clash rule cases;
  - side kits over 600 steps: 1733 field frames, side 0 shirt 64 244 px, side 1 shirt 1995 px. Each side's shirt index
    carries its own RGB, and the per-team kit is ignored.
- `python scripts/task.py test Game.Presentation.Tests "Sprite|T358|Hud"`: 49 passed.
- `KitTests` (E16.a, default kits pixel-identical): still passes, so `Match = null` keeps the old behaviour.

## Hypotheses / open
- Side 1's shirt shows far fewer pixels (1995 against 64 244) in this run. That is the classic sprite pixels of that
  team's art or position in this seed, not checked further.
- A pack (T358) may change 05:BDD6 or 07:D1B7. `KitClash` reads them through the pack's PRG, so it follows the pack.
- A black shirt darkened stays black, so it may still clash. Accepted: the rule changes the guest once.

## Handoff (E20.d)
- Build `MatchKits` from the captains' choices with `ResolvedContent.KitOf(team, keeper, name)` (E20.b), converting
  role names to `KitRole` as `PpuFrameSource.UseKits` does.
- Then call `KitClash.Resolve(kits, team0, team1, guestKits, rom, systemPalette)`, where `guestKits` lists team 1's
  kits from `KitNames`.
- Then set `SpritePalettes.Match`.
