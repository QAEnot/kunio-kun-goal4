# Graphics in packs (E7.f, 2026-12-10)

Which graphics a pack can change, and how a modder edits them. Team art (the developer's "own graphics on every screen" for a new
team) is designed in [SPRITE_TEMPLATE.md](SPRITE_TEMPLATE.md) (E7.g).

## What draws what (confirmed from the code)

| View | Players | Faces, emblems | Source | Editable by |
|---|---|---|---|---|
| Classic game (original view) | CHR metasprites, OAM builder 04:8031 | CHR | `chr.bin` | `graphics` kind (§3.7), deferred |
| New modes (16:9 / 4:3) | T358 records, shared bodies, per-character heads | T358 emblems (bank $28) | `sprite-image` (§3.13) | **team art** (E7.g) |
| New modes, without the T358 image | CHR + `sprite-sheet` (§3.15) | CHR | `chr.bin`, sheets | `sprite-sheet` |
| Both | kit colours | | `kits` (§3.14) | kit file |

- Custom teams play only in the new modes (developer, 2026-12-10, option a), and there the T358 image draws the players
  (`T358Players`). So a team's graphics are T358 data: per character 256 head tiles (8 KiB, 4 bits per pixel, 32 bytes a tile) and
  5 colours (palette slots 7-11); per team the emblem (56 x 56, slots 3-15 its colours). Bodies are shared by every team (the kit is
  colours, slots 3-6), so a team needs no body graphics.
- **Developer (2026-12-10): team art uses the T358 tile system** (option "T358 tiles" of E7.g): the renderer does not change, the
  look stays T358's, packs stay small. A frame-image system (one picture per frame) is not built.

## Decisions

1. Team art is binary T358 data in the mod (`team-art` kind, E7.u), written by the editor; PNG is only the exchange format (template
   export / import, E7.g layout). Reason: tiles are shared between frames, so a PNG of frames is ambiguous without the previous art
   (which frame wins when two copies of a tile differ); the editor has the previous art, the loader does not.
2. Team art is display data: presentation hash only, allowed to differ in netplay (decision 2026-11-19); the room still transfers it
   (E7.m) so both sides see the same team.
3. The classic `graphics` kind (CHR banks as indexed PNG, §3.7) stays specified and deferred: no screen of a custom team uses it.
   Field graphics and the field layout likewise (no demand yet).
4. A team without art takes its template's (unchanged rule of §3.5).

## Leaves
- E7.g: template layout, frame survey (SPRITE_TEMPLATE.md).
- E7.u: `team-art` format, loader, renderer overlay (players, locker room, versus emblem, team select).
- E7.v: editor graphics tab: pixel tools on frames and tiles, colours, export / import of the PNG template.

## Open
- Flags (type-6 frames 0-7) are not drawn by the remake; a team's flag is not part of the art until they are.
- Victory pictures (type 7, banks $54/$56) look shared by all teams; not surveyed per team.
- Kits of a custom team: `kits` entries are keyed by team numbers 0-13; until a stable-id key exists the team uses its template's
  kits.
