# E16.a notes

## Files
- `src/Game.Content/Kits/KitFile.cs`: kit files (kind `kits`, docs/CONTENT_PACKS.md §3.14): `KitValue` (`#rrggbb` or `nes:XX`),
  `KitEntry` (team 0-13, keeper flag, role → colour), `KitFile.Parse`, `KitFile.Roles`.
- `src/Game.Content/Packs/PackManifest.cs`, `ContentPack.cs`: kind `kits`; `ContentPack.KitFiles`, `ResolvedContent.Kits` (load order),
  presentation hash (`kits 0 <length>` after the sprite image; without kit files the hash is unchanged).
- `src/Game.Presentation/Modern/SpritePalettes.cs`: `KitRole` (8 roles), `KitColour` (default / NES / RGB), `Kit` (immutable,
  `Original`, `With`), `SpritePalettes` (the RGB table of indices $40-$FF, kits per team and keeper flag, `Update`, `ChrColour`).
- `src/Game.Presentation/Modern/SpriteLayer.cs`: `SpritePart.Owner` (player object of a 2-bit part, modern parts only),
  `SpriteLayer.Palettes`, a `Render` overload that colours player parts by their kit.
- `src/Game.Presentation/Modern/T358Players.cs`: writes its rows into a `SpritePalettes` (new constructor; the old one makes its own);
  the kit slots 3-6 moved to `SpritePalettes` unchanged (colour 2 of the side's palette, dark shade a row darker).
- `src/Game.Presentation/ClassicPresentation.cs`: updates the palettes after the T358 players; renders with them.
- Godot: `PpuFrameSource.UseKits`, `HasExtraColours`; frames copy `Palettes.Colours`; `MatchRunner` applies the pack's kits
  (`KunioSession.Content.Kits`) in matches of the new menus with the modern view.
- `docs/CONTENT_PACKS.md` §3.14 (and the kind table, §6 hash order).
- Tests: `tests/Game.Presentation.Tests/KitTests.cs`, `tests/Game.Content.Tests/KitFileTests.cs`,
  `ContentPackTests.KitFilesOfModsReachTheSetInLoadOrder`.

## Model
- A kit = 8 roles: outline, skin, hair, shirt, shirtShade, shorts, shortsShade, socks. Each is default (the original's colour, from
  the live PPU palette, fades included), an NES colour, or RGB. Kits are per team (new modes' numbering) and keeper flag.
- Colour indices $40-$FF of the modern canvas: 12 rows of 16, row o for player o (T358 slots 1-15). Slot 0 of each row is
  transparent for T358 parts, so the 12 slot-0 indices hold the kit colours of the original's 2-bit player sprites: group g
  (side + 2 × keeper), value v at row 3g + v − 1.
- 2-bit player parts: value 1 → outline, 2 → shirt, 3 → skin. A default role keeps the PPU's index; an NES role gives that index
  (greyscale bit applied as the PPU does); an RGB role gives the group's slot-0 index.
- T358 parts: slots 3/4 shirt and shade, 5/6 shorts and shade. Default shade: NES colour a row darker (E16.c) of an NES light
  colour, 5/8 of an RGB light colour (project's choice, not from the ROM).

## Confirmed
- 04:83BC (object → sprite palette): `01 02` for objects 0-11 (even 1, odd 2, keepers alike), 0 for 12+. 05:BDB0 sets palette 1 and
  2 from the two teams via 05:BDD6 (palette 3 from 05:BDD7 of team 2).
- T358 slots 3-4 shirt, 5-6 shorts; the hack has separate keeper kits (research/notes/T358-SPRITES.md).
- Default kits give the modern view's frames of before, index for index (16:9 and 4:3, 3 415 field frames each).

## Hypotheses / open
- An NES or RGB kit colour does not follow the original's fades (brightness $05B4) or the greyscale of RGB colours; only default
  roles do. Fine for play, visible in fade-ins.
- `hair` and `socks` have no renderer yet (E16.b art); `skin`/`outline` do not apply to T358 parts (character colours).
- The client loads kits from the pack set it was given; mods in the client's pack list are not checked on screen here.

## Tests
- `Game.Presentation.Tests` `KitTests`: 4 passed (model, `Darker`, default kits identical and a team kit colouring only its team:
  Wide and Classic, 1 200 steps, 3 415 field frames, 505 921 pixels recoloured: 132 387 shirt, 373 534 outline; E16.c slot colours).
- `Game.Presentation.Tests` filtered (Sprite, Modern, T358, Kit, Wide, Hud): 55 passed.
- `Game.Content.Tests` filtered (Kit, ContentPack, Manifest, PackBuilder, T358): 41 passed.
- `Test-GodotClient.ps1 -Flow`: OK (MainMenu … MatchRunner × 3, LockerRoom × 2, Results).

## Handoff
- E16.b: 4 bpp art should colour its pixels by `KitRole` through `SpritePalettes` (add rows or a role table there).
- A kit editor / team mods (E7): write `kits/*.json`; `PackBuilder --check` validates them through the loader.
