# E18.e notes: presentation objects, monk, colours

## Files
- `src/Game.Core/Sprites/T358SpriteImage.cs`:
  - Types 6 and 9 in `ObjectFrame` / `ObjectTile`: flags (6: 0-7), emblems (8-B), vehicles (`$0C`-`$14`), the monk (9: 0-3).
  - New `Vehicle(team)`: the first frame and colour block of the presentation screen's vehicle for the left team.
  - New `KitColours(kit)`: the four kit colours of a kit byte.
  - New `ColourBlock(block)`: palette slots 3-15 of a colour block; block team + 1 is the team's.
  - New `VersusLogo(slots)`: the VS logo, 48×24 colour slots.
  - Constants `MenuKits`, `MonkBlock`, `CheerleaderBlock`, `FirstVehicleFrame`, `VehicleFrames`, `MonkFrames`; `HasPresentationObjects`.
  - The image holds bank `$16` now, and `Build` adds the CHR units of the flags, vehicles, monk and VS logo.
- `godot/Scripts/Ui/UiCanvas.cs`: `UiObject` has `Kit`, `Block`, `BlockKit` (scope extended at the claim: E18.f's handoff).
- `godot/Scripts/Ui/MenuSprites.cs`: slots 3-6 from the kit, slots 7-15 (and 3-6) from a colour block.
- `tests/Nes.Oracle.Tests/T358SpriteImageTests.cs`:
  - `MenuObjectsMatchTheUploader` covers types 6 and 9: tiles, and the OAM placement.
  - New `PresentationAndMenuColoursMatchTheHack`.
- `research/notes/T358-SPRITES.md`: new section "Presentation objects, colour blocks and kits"; E14.q's "rows 8/9" corrected (rows 4/5); the open points of E18.d answered.

## Confirmed
Details and addresses are in T358-SPRITES.md.
- **Types 6 and 9**:
  - The tile uploaders: flags R4 = `$70` + team / 4; vehicles R0 = `$44` + 2 × frame; the monk R2 = `$50`, second table.
  - All uploaded tiles equal the image.
  - Placement is the menu rule (mirrored, attribute ^ `$40`).
- **Vehicles**: 3 kinds of 3 frames (ship, jeep, second ship), chosen by the left team through 16:`$93E0`. Their colour block is 16:`$9410`[team].
- **VS logo**: background tiles (CHR unit `$38`), black/white over the menu background.
- **Colours**: the palette loader 1A:$8000 replaces rows 4, 5, A, B with a colour block when `$05AE` + index ≠ 0. The block also replaces the kit slots when `$7B3B` allows.
  - Blocks: team + 1 for the teams, `$31` the monk, `$35` the cheerleader, `$32`-`$34` the vehicles.
- **Kits** are stored as-is (bank `$1B`). The menus use kit bytes `$00` / `$3A`.

## Hypotheses
- Type 9 tiles from `$40` would use R3 = R2 + 1 (the hack never sets R3; the monk's tiles are all below `$40`).
- Frames `$0F`-`$14` are taken from the formula, checked for one team per vehicle kind (teams 0, 6, 2).

## Tests
Filtered runs, all passed, 0 skipped:

| Test set | Result | Time |
|---|---|---|
| `T358SpriteImageTests` | 7 of 7 | 2 min 5 s |
| `Game.Content.Tests ~T358` | 6 of 6 | 16 s |
| `Game.Presentation.Tests ~T358` | 1 of 1 | |

- `MenuObjectsMatchTheUploader` adds flag, emblem, vehicle and monk tiles (0 differing) and placed types 6 and 9.
- `PresentationAndMenuColoursMatchTheHack` checks against the hack's palette:
  - the monk's row 4 (01/03);
  - the left and right teams' and the vehicle's rows (02/83) for left teams 0, 6 and 2, and the vehicle frames;
  - the VS logo pixels;
  - both menu kits (02/84);
  - the cheerleader's row 4 and its kit slots (02/8B).
- Client build (`godot/Kunio.Client.csproj`): 0 errors.

## Handoff
- E18.o (presentation):
  - flags: `new UiObject(6, (team & 3) + 4 * side, …, Team: team, Block: team + 1, BlockKit: true)`;
  - emblems: as before;
  - vehicle: `Vehicle(left)`, `Block`, `BlockKit: true`;
  - the VS logo: `VersusLogo`.
- E18.q (intro): monk `new UiObject(9, frame, …, Block: MonkBlock)`.
- E18.n (music): cheerleader type 7, `Block: CheerleaderBlock`, `Kit: MenuKits[0]`.
- The developer's local pack must be rebuilt (bank `$16` and the new CHR units).
