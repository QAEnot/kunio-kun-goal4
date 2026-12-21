# E41.k Object catalogue

## Implementation

- StadiumObjectLibrary and StadiumFile support bounded single and multi-layer presets, renaming, independent copies, transfer between maps, external JSON import/export and collision suffixes. StadiumArchive shares its custom team badge attachment helper.
- StadiumEditor.Presets and StadiumEditor.Layers add six animated thumbnails per page, the detail view, event simulation, pause, type and personal filters, search by layer, slide or text, multi-selection and single-undo placement. Examples include a two-slide board and a four-layer supporters' section.
- The object library keeps old templates in mods/Stadiums/Objects. Saving a grouped member includes its whole group. Imported copies receive fresh IDs. A pasted group is visible and unlocked on the current map. The exchange file holds the objects, with no soundtrack, entire stadium or team pack.

## Verification

- Stadium subset passed 48 tests. Coverage includes the new grouped transfer, cross-map scale, collisions, embedded badge, trigger, durations, crowd, bad file and size checks. Godot source smoke passed. The headless UI probe at 1024 x 720 and a 740 x 466 catalogue showed six thumbnails with no scrollbar, uppercase Russian search and activation. Final Windows export smoke passed including live thumbnails, pause, categories, export/import, cross-design placement, undo and capacity refusal. Local preview and QA logs are under artifacts/E41k.
- Before E36.g, 247/248 Game.Content tests passed. TextTests.EveryIdTheCodeNamesIsInTheTables failed twice. E36.e introduced two uses of the literal prefix career.round concatenated with a round number in LobbyScreen and DraftScreen. The tables include career.round0 through career.round3 in both languages. These files are unaffected by E41.k.
- The developer authorized the separate E36.g correction. After integrating d907a89, all 248 Game.Content tests passed in Release with zero skips, including the formerly failing text check. Results are in artifacts/E41k/combined. The E36.g client smoke passed.
- docs/CONTENT_PACKS.md and deploy/release/README.ru.txt document the catalogue and exchange workflow. No changes to published releases.
