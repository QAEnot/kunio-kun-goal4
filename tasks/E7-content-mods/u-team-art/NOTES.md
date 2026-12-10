# E7.u notes

## Files
- `src/Game.Core/Sprites/TeamArt.cs` (new): heads 6 x 8 KiB, colours, emblem slots + colours; file "KTEAMAR1" (52 425 bytes); from a
  classic team of the image.
- `src/Game.Core/Sprites/T358SpriteImage.cs`: `AddArt`/`ClearArt`/`Art`/`Classic`/`TeamCount`; art head tiles at offsets from
  `ArtBase` (PlayerTile, Pixel); `CharacterColours` and `Emblem` read the art; `EmblemSlots`, `CopyHeads`, `HeadOffset`, `PlanarPixel`;
  flags, vehicle and bodies by the art's classic team.
- `src/Game.Content/Teams/TeamArtSheet.cs` (new): template PNG layout (SPRITE_TEMPLATE.md), `Export`, `Import` with BadIndex /
  Conflict problems, `Layout` of one frame (for the editor).
- Loader: kind `team-art` (ContentPack, PackManifest), `art.file` (TeamFile, was `sheet`), `TeamEntry.ArtData` (template's when the
  file names none), presentation hash; `ModWriter.SaveTeam(..., art)` and `DeleteTeam` write/remove `graphics/<id>.art.bin`;
  `IndexedPng.Decode(png, maxSide)`.
- Client: `KunioSession.ArtTeam` (adds a mod team's art to the image once per content), `TeamChoice.ArtTeam/ImageTeam`; match
  players (`T358Players.SetArtTeam`, RAM side 0 = host's team), versus emblem, locker room, kit and tactics faces.
- `docs/CONTENT_PACKS.md` §3.5, §3.20, §6.

## Decisions
- Art teams are image team numbers 14+ added per content: every consumer that took a classic team number takes it unchanged.
- A team's `art.file` must be in its own pack; inherited art comes as data (`ArtData`), not as a path.

## Not done / open
- No tests (developer: none in the E7.f/g chain); the template round trip is checked by eye in E7.v.
- Net screens (NetLockerView, NetKitView, NetTacticsView) still use the classic look: E7.m.
- The 4:3 frame decoration (`SpriteFrameArt`) draws classic teams.
