# E27.g notes

## Files
- `src/Game.Content/Teams/SuperFile.cs` (new): `SuperFile` (format 2 parser and writer of the parts format, E27.f), `SuperArtLayout`
  (export layout), `SuperArt` (decoded looks: pixels with own RGB, indices 1-252; 0 transparent, 253-255 ignored), `SuperPixel`.
- `Packs/ContentPack.cs`: kinds `super`, `super-art` (mods only); art checked against the super's layout at load; registry built with
  the supers; gameplay hash adds every custom super (after the teams); presentation hash adds super art after team art.
- `Packs/PackManifest.cs`: kinds list. `Packs/ModWriter.cs`: `SaveSuper` (json + optional PNG, manifest, version bump), `DeleteSuper`
  (refused while a team file of the mod names it), helpers `Put`/`Remove`.
- `Teams/TeamFile.cs`: character `super.ref` (`<pack>/<id>`), not together with `id`.
- `Teams/TeamRegistry.cs`: `SuperEntry` (stable id, pack, file, art PNG, decoded `Art`), `Supers`, `FindSuper`; refs resolved
  (`UnknownSuper`); a template's custom super is kept when the file gives no super.
- `Teams/TeamSheet.cs` (`SheetCharacter.SuperRef`), `Teams/TeamDraft.cs` (`CharacterDraft.SuperRef`, written as `ref`).
- Docs: CONTENT_PACKS §3.5 (ref), §3.6 (errors, loader), §6 (hashes).

## Match
Nothing else needed: `TeamRegistry.MatchRecords` clones the records (custom supers included), `ClassicMatch.Teams` →
`ClassicStepState.Teams` builds the `SuperTable` (E27.f); net matches build records the same way (NetSession, server factory). Peers
must load the same supers: the gameplay hash covers them.

## Tests
`SuperFile|TeamRegistry|SuperSheet|ContentPack|ModSet`: 30/30. New `SuperFileTests`: round trip and every refused value; looks past the
art; art decodes own colours (index 200 → own RGB); a mod super saved by `ModWriter` with art, a team naming it: loads, record holds it,
a match gives it $31-$33, gameplay hash changes with the super, a repainted PNG changes only the presentation hash, delete refused while
used, the mod disappears after both deletes, a ref to a missing super is refused (`UnknownSuper`).
