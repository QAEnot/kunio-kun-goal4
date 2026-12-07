# E18.d notes: the hack's menu objects in the sprite image

## Files
- `src/Game.Core/Sprites/T358SpriteImage.cs`:
  - Banks $29 and $2A added to `OptionalPrgBanks`, plus the CHR banks 1:$54-$59 and the heads of the type-5 small frames in `Build`.
  - `ObjectFrame(type, frame, pieces)` and `ObjectTile(type, frame, tile, team, character, keeper)` for types 0, 4, 5 and 7, with `HasMenuObjects`.
  - Player record reading moved to the shared `Record`.
- `tests/Nes.Oracle.Tests/T358SpriteImageTests.cs`: `MenuObjectsMatchTheUploader`.
- `research/notes/T358-SPRITES.md`: new section "Menu objects: types 5 and 7".

## Confirmed
- Details are in T358-SPRITES.md.
- Type 5 below $10 is a record in bank $29 with tiles from CHR 1:$58. Its frames are the markers "1"/"2", the arrow and the tactics labels.
- Type 5 from $10 is a player frame. The coach and captain are D0-D3.
- Type 7 is a record in bank $2A with tiles from 1:$54/$56. Frame 2 is the cheerleader.
- Every menu object is mirrored: x = -dx - 8, attribute bit 6 toggled.

## Hypotheses and open points
- Colours: slots 1-2 are stage colours and slots 7-11 the character's colours. Slots 3-6 (the kit) and the screen's own blocks (the cheerleader's 1A:$92FC) still need work by E18.f or E18.n; see T358-SPRITES.md "Open".
- The test reaches the music screen without the team select's players, the main menu boy (type 0) or tactics. Type 0 is the existing player path, which `ImageHoldsTheRecordsTilesAndColoursOfEveryPlayer` covers.

## Tests
All filtered runs passed, 0 skipped:
- `T358SpriteImageTests`: 6 of 6 (1 min 27 s). The new test compared these uploaded tiles with 0 differing:

  | Kind | Tiles |
  |---|---|
  | Menu (type 5 below $10) | 901 |
  | Menu player (type 5 from $10) | 1 259 |
  | Type 7 | 11 899 |
  | Player | 21 555 |

  It also placed 30 objects against the OAM with 0 misses (3 ambiguous).
- `Game.Content.Tests ~T358`: 6 of 6.
- `Game.Presentation.Tests ~T358`: 1 of 1.

## Handoff
- E18.f (common look) and the screen leaves draw these objects. They should use `ObjectFrame` and `ObjectTile`, placed as above.
- The local pack must be rebuilt from the T358 ROM to get the new banks. Without it, `HasMenuObjects` is false.
