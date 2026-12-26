# Content packs (format 1)

Status: specification (task E7.a, 2026-11-19). Implemented by E7.b (loader), E8.c (classic pack builder),
E8.d (client), E7.h–j (teams, supers), E7.e–g (music, graphics). Sections marked **pending** are filled by the task named.

A content pack is a folder (or a zip of that folder) with a `manifest.json` and data files. The game runs from
exactly one **base** pack (the classic pack, built from the player's or developer's ROM by E8.c) plus zero or more
**mods** applied on top in a fixed order. Nothing in a pack is code that the game executes natively; the only
6502 code is inside local NSF files, decoded separately on the client (E39.a).

Words: *must*, *must not*, *should* as in RFC 2119. Offsets are hexadecimal strings `"0x1C000"`; sizes are decimal
numbers. All text files are UTF-8 without BOM; JSON follows RFC 8259 (no comments, no trailing commas).

## 1. Layout

```
classic/                         (base pack, built by E8.c; never committed to git)
  manifest.json
  rom/prg.bin                    PRG byte ranges, concatenated in index order
  rom/prg.index.json             where each range of prg.bin goes in PRG
  rom/chr.bin                    the whole 128 KiB CHR ROM (tiles; also the screen streams Core reads)
  palette/nes.pal                64 × RGB system palette for display (192 bytes)
  LICENSE.txt                    distribution note (non-commercial, fan use)

my-team-mod/                     (a mod)
  manifest.json
  teams/nekketsu.team.json       typed data (E7.c)
  graphics/players-a.png         indexed PNG replacing CHR banks (E7.f)
  patches/fix-cursor.patch.json  raw byte patch inside the classic ranges
```

Path rules (every path in the manifest): relative, `/` as separator, no `..`, no leading `/`, no drive letter, no
backslash, case-sensitive, at most 200 characters, characters `[A-Za-z0-9._/-]` only. The loader rejects any other
path. Unknown files in the folder are ignored (not hashed, not loaded).

**Zip form.** A pack may be distributed as `<id>.kpack`: a zip archive whose root contains `manifest.json` (no
enclosing folder). Entries use the path rules above; compression *store* or *deflate* only; no encryption; the
loader rejects duplicate entry names, entries outside the path rules ("zip slip"), more than 4096 entries, and
more than 64 MiB uncompressed in total. Folder and zip forms of the same pack have the same pack hash (§6).

## 2. manifest.json

Example (`<...>` are placeholders):

```json
{
  "format": 1,
  "id": "classic",
  "name": "Nekketsu Soccer League (classic)",
  "version": "1.0.0",
  "kind": "base",
  "provides": { "core": "classic-1" },
  "requires": [],
  "source": { "romSha256": "<sha-256 of the iNES file>", "builder": "Kunio.PackBuilder 1.0.0" },
  "files": [
    { "path": "rom/prg.bin", "kind": "prg-ranges", "index": "rom/prg.index.json", "sha256": "<hex>", "size": <bytes> },
    { "path": "rom/prg.index.json", "kind": "prg-index", "sha256": "<hex>", "size": <bytes> },
    { "path": "rom/chr.bin", "kind": "chr", "sha256": "<hex>", "size": 131072 },
    { "path": "palette/nes.pal", "kind": "system-palette", "sha256": "<hex>", "size": 192 },
    { "path": "audio/dmc.bin", "kind": "dmc-samples", "index": "audio/dmc.index.json", "sha256": "<hex>", "size": <bytes> },
    { "path": "audio/dmc.index.json", "kind": "dmc-index", "sha256": "<hex>", "size": <bytes> }
  ]
}
```

| Field | Type | Rules |
|---|---|---|
| `format` | integer | Must be `1`. A loader rejects any other value (§8, `UnsupportedFormat`). |
| `id` | string | `^[a-z0-9][a-z0-9-]{0,47}$`. Unique among the loaded packs. |
| `name` | string | 1..80 characters, display only. |
| `version` | string | Semantic version `MAJOR.MINOR.PATCH` (no pre-release tags in format 1). |
| `kind` | string | `"base"` or `"mod"`. |
| `provides` | object | Base packs only: `{"core": "classic-1"}` names the Core data layout the pack fits (the Classic Core of this repository reading ROM-layout tables). Mods must not have it. |
| `requires` | array | Mods: at least one entry `{"id": "<pack id>", "version": "<range>"}`; range syntax `">=1.0.0 <2.0.0"` (space-separated comparators `=`, `>=`, `>`, `<=`, `<`). Base packs: empty. |
| `source` | object | Base packs built from a ROM: `romSha256` (must equal `ClassicRomImage.ExpectedSha256`) and `builder`. Optional for mods. |
| `files` | array | Every file the pack uses, each with `path`, `kind` (§3), `sha256` (lowercase hex of the file bytes), `size` (bytes). Kind-specific fields as in §3. Order is significant inside one pack (§5). |
| `description`, `authors`, `homepage` | optional | Display only; not hashed (§6). |

Unknown top-level fields: rejected (`UnknownField`), so typos fail loudly; future fields come with a new `format`.

## 3. File kinds

| Kind | Pack | Gameplay | Content | Defined by |
|---|---|---|---|---|
| `prg-ranges` + `prg-index` | base | yes | PRG bytes the code reads | this spec, §3.1 |
| `chr` | base | yes¹ | whole CHR ROM | this spec, §3.2 |
| `system-palette` | base, mod | no | display RGB of the 64 NES colours | this spec, §3.3 |
| `dmc-samples` + `dmc-index` | base | no | PRG bytes the APU plays as DMC samples | this spec, §3.9 (E8.e) |
| `patch` | mod | yes | raw bytes over classic ranges | this spec, §3.4 |
| `team` | mod | yes | a new team: behaviour, characters, supers picked, art (JSON) | E7.h, §3.5 |
| `shot` | mod | yes | reserved: composed supers (deferred) | E7.h, §3.6 |
| `graphics` | mod | no² | indexed PNG replacing CHR tiles, palette swaps | E7.f, §3.7 |
| `music` | reserved | no | use the local library | E39.a, §3.8 |
| `sfx` | mod | no | sound effect replacement | E7.e, §3.8 |
| `text` | base, mod | no | player-facing text of one language (JSON) | this spec, §3.10 (E15.a) |
| `font` | base, mod | no | 8 × 8 glyphs of the interface font (JSON) | this spec, §3.11 (E15.b) |
| `sound-image` | base, mod | no³ | sound data of the original's driver at $6000-$BFFF (T358's music) | this spec, §3.12 (E14.h.5) |
| `sprite-image` | base, mod | no | T358's player graphics: records, scripts, colours, CHR | this spec, §3.13 (E16.c) |
| `kits` | base, mod | no | team kit colours of the modern view | this spec, §3.14 (E16.a) |
| `sprite-sheet` | base, mod | no | player art with up to 15 colour indices for CHR tiles | this spec, §3.15 (E16.b) |
| `title-image` | base, mod | no | T358's title screen background as NES colours | this spec, §3.16 (E18.p) |
| `intro-image` | base, mod | no | T358's intro screens (logo, story page) and their colours | this spec, §3.17 (E18.q) |
| `stadium-image` | base, mod | no | T358's stadium tiles and colours (score screens) and its "GOAL!" band tiles | this spec, §3.18 (E22.c) |

¹ CHR holds the compressed screen streams that Core reads (screen loader 07:E8E6), so the CHR bytes are part of the
gameplay hash. ² Graphics mods that touch the CHR banks holding screen streams are rejected (§3.7). ³ The sound driver's state is
RAM ($0700-$07E6): a match playing a tune of the image differs there from one without it; netplay (E7) must give all peers the same
image or leave the driver's RAM out of the compared state.

"Gameplay: yes" means the file changes the simulation and goes into the gameplay hash (§6).

### 3.1 PRG ranges

`rom/prg.index.json`:

```json
{ "ranges": [ { "start": "0x00000", "length": 16, "offset": 0 }, { "start": "0x00386", "length": 1, "offset": 16 } ] }
```

- `start`: PRG offset (iNES file offset − 16), `length` ≥ 1, `offset`: position in `prg.bin`.
- Ranges are sorted by `start`, do not overlap, and lie inside 0..0x1FFFF; `offset`s are consecutive
  (`offset[i+1] = offset[i] + length[i]`) and the last range ends at the size of `prg.bin`.
- The classic pack's ranges are exactly those of `data/rom-ranges.json` (E8.a/E8.b), merged where adjacent.
- The `prg-ranges` file entry names its index with `"index": "<path>"`.
- The loader builds `ClassicPrgRom.FromRanges` from these ranges plus the CHR (§3.2). Any read outside them throws
  `ClassicDataMissingException` at run time (E8.b), which the client reports (E8.d).

### 3.2 CHR

`rom/chr.bin`: exactly 131 072 bytes, the CHR ROM in MMC3 1 KiB bank order. The classic pack ships it whole: the
renderer needs every tile, and Core reads screen streams from it. The loader passes it to `FromRanges` as one CHR
range `0x00000` + 131 072.

### 3.3 System palette

`palette/nes.pal`: 192 bytes, 64 entries × (R, G, B), the colours the client shows for NES colour indices
`$00..$3F` (no emphasis variants in format 1). Display only; a later pack in load order replaces it whole. The
classic value comes from the developer's Mesen palette export (E4.4.e).

### 3.4 Raw patches

A `patch` file is JSON:

```json
{ "patches": [ { "target": "prg", "start": "0x16C77", "bytes": "05 06 09 06", "note": "cursor table, menu 0D" } ] }
```

- `target`: `"prg"` or `"chr"`; `bytes`: space-separated hex pairs, 1..4096 bytes per entry.
- Every patched byte must already exist in the base pack (inside a PRG range or the CHR): a patch never adds new
  readable bytes, so the sparse-ROM guarantees of E8.b still hold. Violation: `PatchOutsideBase`.
- A patch is the low-level escape hatch. Typed files (§3.5–3.6) are preferred because they are validated.

### 3.5 Teams (E7.h)

Design: research/notes/TEAM_DATA.md (E7.c), decisions of 2026-12-10 (docs/DECISIONS.md). A team file **adds** a team to the
registry (§3.19); it never replaces a classic team or another pack's team. Core does not read team data by the original's team id
any more but from a per-side team record built from this file (E7.i), so the number of teams is not limited by the ROM and the
same team may play on both sides.

`teams/<name>.team.json` (kind `team`), one team per file:

```json
{
  "id": "red-wolves",
  "template": "classic/brazil",
  "names": { "ru": "Красные волки", "en": "Red Wolves" },
  "behaviour": { "aiSet": 2, "forceFormation1": false, "scriptPose": true, "kickoffFlag": false, "carrierAi": [ 0, 0 ] },
  "environment": { "stadium": 1, "field": 1, "weather": 5, "music": 3 },
  "series": { "points": 4 },
  "palettes": [ 5, 6 ],
  "characters": [
    { "names": { "ru": "Волк", "en": "Wolf" }, "hp": 48, "speedClass": 1, "contact": 2, "aiClass": 1, "skills": 0,
      "super": { "id": "0x0F", "power": 32 } }
  ],
  "art": { "file": "graphics/red-wolves.art.bin" }
}
```

| Field | Rules |
|---|---|
| `id` | `^[a-z0-9][a-z0-9-]{0,31}$`, unique in its pack. The team's stable id is `<pack id>/<id>` (§3.19). |
| `template` | Optional stable id of a team loaded earlier (a classic team or an earlier pack's). Every field the file leaves out is **copied** from it at load time; afterwards the team has no link to it (its own behaviour, not inherited at run time). Without `template` every field is required. |
| `names` | `ru` and `en`, 1..16 characters each, every character in the loaded font (§3.11); the screens draw them with the font (no name tiles). |
| `behaviour.aiSet` | 0-3: the AI table of the original's group (03:BAA1). |
| `behaviour.forceFormation1` | the AI's formation rule of the original's teams 6, 9, $A, $B, $E. |
| `behaviour.scriptPose` | false = the pose skip of the original's team $F in goal/half-end scripts. |
| `behaviour.kickoffFlag` | bit 6 of the side's team byte at kickoff (00:BEF6). |
| `behaviour.carrierAi` | 2 bytes, the ball carrier's AI row (03:8DF5); copy from a template unless known. |
| `environment` | `stadium` 0-3 (05:BA8E group), `field` 0-3 (field background group of `$05AD`), `weather` 0-15 (05:BA92 row), `music` 0-255 (song id, 05:A6D1 values); default: a classic group's values (via `template`). |
| `series.points` | points for beating the team in the series (05:B46C). |
| `palettes` | 2 bytes: the original view's sprite palette sets of the team (05:BDD6/BDD7 row, `$05AF-$05B1`); copy from a template. The modern view uses kits (§3.14), and a team's kits are given by its stable id. |
| `characters` | exactly 6 (the team's line-up 1-6; Japan 1 and Japan 2 are two classic teams of 6). Each: `names` (as above, 1..8 characters), `hp` 0-255, `speedClass` 0-3, `contact` 0-3 (contact strength 20/15/12/8), `aiClass` 0-3, `skills` 0-255 (byte 3 of the original's record; bits as in T358-LINEUP.md), `extra` optional `[b1, b2]`: the record's other bits (default 0; kept so classic teams round-trip), `super` `{ "id": 0-0x30 (an existing super, §3.6), "power": 0-255 }` or (E27.g) `{ "ref": "<pack>/<super id>", "power": 0-255 }` (a custom super of any loaded mod, §3.6; `UnknownSuper` when it is not loaded). |
| `art` | `file`: the team's graphics, a `team-art` file of the same pack (§3.20, E7.u). A team without `art` takes its template's art. |

Values that the original takes from screen tables by team id (VS figures, goal-screen poses, half-time figures, victory scene,
line-up screen) are the template's, except the heads, character colours and emblem of the team's art (§3.20).

The classic pack has no team files: the loader builds the 14 classic teams (`classic/japan-1` … §3.19) from the ROM rows
(`TeamRecord.FromClassic`, E7.i), so they are byte-equal to the original. Errors: `InvalidValue` (never clamped), `UnknownField`,
`UnknownTeam` (template not loaded earlier), `DuplicateTeam`, `UnknownSuper`. Gameplay data: in the gameplay hash (§6).

### 3.6 Special shots (E7.h)

Design: research/notes/SHOT_DATA.md (E7.d). A super is the original's table data (choice, chain, subtype physics, timer, ball
frames); one handler runs every shot. In format 1 a character **picks** an existing super (`characters[].super.id`, 0-$2B the
original's, $2C/$2E/$2F/$30 T358's) and its power; the game's "Original / Hack" rule (E23) decides the chooser and chains as for the
classic teams. Classic supers are never edited in place.

#### Custom supers (format 2, E27.e/E27.f; developer 2026-12-15: "fully own", phases of parts)

`supers/<id>.super.json` (kind `super`, mods only), stable id `<pack>/<id>`; a character names it with `"super": {"ref": "<pack>/<id>",
"power": n}` (format 1's numeric `id` stays). A super is a list of at most 6 **phases**. A phase is built of the **parts** the original's
10 subtypes are made of (SHOT_DATA.md §1, §2, §7), so any path from the kick to the goal is a sequence of straight legs, stops and hops:

```json
{ "format": 2, "id": "comet", "name": { "ru": "Комета", "en": "Comet" }, "startSound": 0,
  "art": { "file": "graphics/comet.super.png", "cellWidth": 27, "cellHeight": 27, "anchorX": 16, "anchorY": 17, "looks": 3 },
  "phases": [
    { "speed": 8, "lift": 2, "aim": { "x": 0, "y": -128 }, "duration": 20, "strength": 2, "speedLimit": true, "next": 1,
      "frames": [ { "ticks": 4, "look": 0 }, { "ticks": 4, "look": 1, "sound": 62 } ], "after": "loop" },
    { "speed": 0, "lift": 0, "duration": 24, "next": 2, "sound": 41, "frames": [ { "ticks": 2, "look": 2 } ], "after": "hold" },
    { "speed": 16, "lift": 4, "gravity": 96, "duration": "landing", "speedLimit": false, "next": "end",
      "frames": [ { "ticks": 2, "look": 0 } ] } ] }
```

| Part | Values | Original |
|---|---|---|
| `speed` | 0-32: planar speed toward the aim point (0 = the ball stands; 4 half, 8 the shot's speed, 16 double) | 06:9867 factor 04:BD4A |
| `lift` | -32..32: vertical speed, whole units a frame. **While the phase's duration runs the ball keeps it** (straight line: 0 flat, >0 climbs, <0 dives); gravity acts only in a `"landing"` phase and after the duration | `$042E` 04:BD4B; the shot timer `$04C9` is the ball's gravity hold (`$04BD`+12) |
| `gravity` | 0-255, default 128: fall per frame in 1/256 (a lighter hop lasts longer) | `$043C` (128 for every subtype) |
| `aim` | `x`, `y` -512..512 (default 0): the phase aims at the goal plus this offset (x toward the goal, mirrored for a left shot; y down the field). Every phase re-aims from where the ball is: zigzags and bends | 04:BB1E + 07:F691 |
| `duration` | 1-127 frames, `"distance"` (until a fixed X before the goal line, 04:BC7F) or `"landing"` (until the ball touches the ground) | timer 04:BD5E; subtype 9 |
| `waitTouchdown` | after the duration the next phase waits for the ground (default false) | bit 7 of the next link |
| `strength` | 1 or 2 (default 2): a defender's duel class against the ball | subtype 1-3 / 4+ |
| `speedLimit` | default true: the ball's speed is clamped; false lets `speed` above 8 really fly faster | subtype 3 skips 06:A187 |
| `next` | a phase index (loops allowed) or `"end"` (default): the ordinary flight goes on | 04:BD68 |
| `sound` | 0 or an existing sound effect id, requested when the phase starts | script `$F1` |
| `frames` | 1+ steps `{ticks 1-239, look 0-255, sound}`: the ball's look for `ticks` frames; with `art` a cell of the art, without it the original ball frame (`$80` byte, bit 7 = not mirrored) | script 04:BE08 |
| `after` | `"loop"` (default), `"hold"` the last look, `"next"`: the phase ends with its frames (many original scripts do) | `$FE`/`$FC`, 0, `$FF` |
| `loopFrom` | the step a loop starts again from (default 0) | `$FC` target |

`startSound`: 0 = the original's start sound of ids from 4 (04:BC5F), else a sound id. Core writes the original's subtype for the strength
and clamp (2 → 4; 1 → 1; 1 without the clamp → 3; strength 2 without the clamp is subtype 4 plus the custom row's clamp flag), so every
rule tied to subtypes keeps working (SHOT_DATA.md §2). The phases of Brazil's $1D written as parts run frame for frame as the original
(`CustomSuperTests.PhasesOfPartsRetraceBrazilsSuper`). Match scripts (`$F2`: keeper knocked down) are not offered.

- `art`: an indexed PNG laid out as the editor exports it (§3.6 "Export of a super": `min(8, looks)` columns of cells with a grid line,
  the ball's point at `anchorX/anchorY` of a cell); index 0 transparent, **1-252 colours** (own RGB from PLTE, no NES palette limit),
  253/254/255 ignored (labels, grid); presentation hash. Without `art` the looks are the original ball frames.
- Per match, the custom supers of both teams get ids from **$31** up (one id per phase; side 0's roster rows, then side 1's; a super
  used twice gets its ids once; at most 78 ids); `$7F` stays the original's sentinel. Core reads a custom id's subtype, physics, timer,
  aim offset, next link and script from the match's `SuperTable` (`src/Game.Core/Shots/CustomSuper.cs`), built from the team records;
  classic ids read the ROM (and T358's links under the Hack rule), so the classic game is byte-equal.
- Errors: `InvalidValue` (ranges, more than 6 phases, `next` out of range, a look past the art, an art PNG of another size or not
  indexed), `UnknownField`, `UnknownSuper` (a ref not loaded), `FileMissing` (the art is not a `super-art` file of the pack). Super files
  are gameplay data (gameplay hash); the art (kind `super-art`, `graphics/<id>.super.png` as the editor writes it) is presentation.
- Comments (E27.p): super files may hold `//` and `/* */` comments and trailing commas (read with `JsonNotes.ReadOptions`). The editor
  writes its exports and the mod's saved file with comments in its language (data/text `superjson.*`): a header (how to make a new
  super, where the ball's look comes from), a note before every block and field, the phase fields' reference before `phases`. The
  gameplay hash is of the parsed super, so comments never change it. Plain JSON tools that refuse comments need them stripped.
- Names: `name.ru`, `name.en` 1-40 characters. Editor (E27.h): "+ Новый" on the supers tab writes the selected classic super as
  phases (`ShotPreview.FromClassic`: every classic super of both rules converts exactly, `ClassicAsCustomTests`); the export of a
  custom super is a format 2 file with its art (own, or the original frames drawn into a sheet) that "Импорт…" reads back; a classic
  export's JSON (format 1, `sheet` + `looks`) maps the original frames to the sheet's cells.
- Loader (E27.g): `SuperFile` (`src/Game.Content/Teams/SuperFile.cs`), `TeamRegistry.Supers`/`FindSuper`, `ModWriter.SaveSuper` /
  `DeleteSuper` (refused while a team file of the mod names the super).

#### Export of a super (E27.d)

The team editor's supers tab writes a super as two files (not pack content, a starting point for modders and for custom supers, E27.e):
- `<name>.png`: indexed PNG of the ball's looks in order of first use, cells of one size with a grid line left and on top; index 0
  background, **4 × row + colour** (1-3, 5-7, 9-11, 13-15) the ball's sprite palette as the match builds it (07:D0D5, dry ball), 253 labels
  (frame id and CHR bank), 254 grid. The ball's point is at `anchorX`, `anchorY` of a cell.
- `<name>.json`: `format` 1, `super` ("$1D"), `name` {ru, en}, `rule` (original / hack), `power` (the kicker's, when the kicker owns the
  super), `kicker`, `end`, `kick` {x, y, z}, `sheet` {file, cellWidth, cellHeight, anchorX, anchorY, columns}, `looks` [{frame, mirrored,
  spriteSet, bank}], `phases` [{link, subtype, speedScale, verticalSpeed, timer (frames or "distance"), next, waitTouchdown, from, to,
  looks}] (runs of frames with the same link and subtype; physics by the subtype the frames ran with; link `$00` = the ordinary flight
  after the chain), `path` [[x, y, z, phase, look] per frame].
  With comments (E27.p, the editor's language): what the import reads (`super`, `rule`, `sheet`, `looks`), what `frame`/`mirrored`/
  `spriteSet`/`bank` are (pointers into the game's graphics, read, never written; the match chooses set and bank), and per cell its
  look number in an own super: the cell with art, the frame byte (frame + 128 when not mirrored) without.

### 3.7 Graphics — **pending E7.f**

`graphics/<name>.png` (kind `graphics`) with fields `"chrBank": <first 1 KiB bank>` and `"banks": <count>`: an
indexed PNG (≤ 4 colours per 8×8 tile, 128 px wide, 64 rows per 1 KiB bank) converted to CHR tiles and replacing
those banks. Rules fixed now:
- the result stays in CHR layout (the renderer is unchanged);
- a graphics file must not change CHR bytes that Core reads (the screen-stream ranges listed as `chr` in
  `data/rom-ranges.json`): `GraphicsTouchesGameplayChr`. Replacing whole screens is a `patch`/`chr` gameplay
  change, not a graphics change;
- palette swaps (team colours) are typed data of §3.5, because the palettes live in PRG tables;
- **field graphics** (grass, lines, goals, crowd tiles) are graphics files; the **field layout** (the terrain and
  collision maps `ClassicTerrain` and the movement code read from PRG) is gameplay data and changes only through
  a typed kind defined later (E7.f leaves a `field` survey) or a `patch`.

### 3.8 Local music (E39.a)

Open KunioEditor.exe for Home or KunioTeamEditor.exe to go straight to Teams. With Godot use
--content-editor after the argument separator. The Home page previews the pitch and stands of a saved
design. Choose the human and CPU teams, a stadium and optionally a track. Test in game starts a separate
local Kunio.exe using the same pack and mods. The two halves last 60 seconds each, without overtime,
penalties or referee reports. F10 on the pitch closes the test. Save and test in Stadiums saves first
and starts the test with the selected teams. The normal client and editor share local preferences.

The Music tab imports trusted NSF v1 files up to 1 MiB. NSF folder includes subfolders and keeps existing
track edits. It reads one-based NSF entries from adjacent same-basename M3U playlists, including escaped
commas in titles and optional durations. Other paths in playlists are ignored. Bulk import enables
playlist entries in the locker room and random selection. Unlisted subsongs, including possible sound
effects, remain available in the editor. Search by title, album or author. For a single file use Add NSF.
Check one or more tracks, adjust title, album, author, level, looping, non-looping duration,
locker-room visibility and random eligibility, then save. Restart the client to pick up changes.
In the locker room use Left/Right for groups, Up/Down to preview, Select to toggle a favorite,
A/Start to accept, B to cancel. Random draws from eligible tracks in this group.

The editor writes mods/MyMusic/music/tracks.json and one HASH.nsf per source (full uppercase SHA-256).
The index is a JSON array of MusicTrack records with one-based Number. Removing a row retains the file.
To install another local collection copy its music directory under mods/<collection>/ without a manifest.
MyMusic takes precedence, then the first folder by ordinal name. Other collections are read-only.
The client verifies the source digest, ignores unavailable songs and uses the original driver as fallback.
Music is outside both pack hashes and automatic mod transfer. Manifest kinds music and sfx remain reserved.

Favorites, last selection, mix levels and local cue assignments live in user://music.json. A manual choice
wins over the home team's local NSF setting, then the stadium track and finally the local match default.
In netplay the captains decide.
Win and loss cues refer to the home team. A looping NSF follows its own program and restarts on decoder end.
A non-looping track fades after the specified duration. The editor reads title and author as Latin-1.
On Windows x64 run scripts/Build-Gme.ps1 once with MSVC C++ x64 installed before development playback.
Export-Client builds the cached decoder when missing and includes its source, build script and license.
The optional KUNIO_TEST_NSF path enables the client smoke with a trusted two-track audible test file.

### 3.8.1 Local stadiums (E40.a)

Open KunioEditor.exe and select Stadiums. Use New or Duplicate, name the design and choose
Pitch or Stands. Select Paint or a colour role above the NES swatches. Original restores a role.
Left-drag to draw, right-click to sample, scroll to zoom, middle-drag to pan. Undo and redo retain
16 artwork changes. PNG export contains just the user's paint with transparency. Import replaces the
current paint layer, snaps RGB to the closest system colour and treats alpha below 128 as transparent.
Use a 1024 × 368 pitch or 512 × 240 stands PNG up to 4 MiB. The scoreboard is protected.

#### Stadium gallery (E41.h)

Use Stadium gallery on Home or Gallery in Stadiums. Search matches any part of the name, author
or description, ignoring case. A draft replaces its own saved card while it is being edited.
Selecting a card only changes the preview. Open in editor or double-click to switch stadiums.
The editor asks before discarding a dirty draft.

The preview uses the same pitch, stands, animations and match events as the layer editor.
Pause stops motion independently of the music. Listen plays the selected NSF on request.
Changing stadiums or closing the gallery stops playback. A stadium using Game default has
no dedicated track to audition.

Author and description in Stadiums edits optional Author (one line, 64 UTF-16 code units)
and Description (500 UTF-16 code units including line feeds). Apply updates the draft with undo.
Save writes the stadium. Version 1 designs without either field open with empty strings.
Export ZIP includes both fields. Import ZIP opens a preview of the archive first. It reads
the bundled music and artwork without installing anything until the user confirms.

#### Sharing a stadium (E41.g)

In Stadiums choose Export ZIP to capture the current draft. The archive includes both maps, tiles,
objects, layer groups, animations, ambience and weather. Custom emblems and flag badges travel as
indexed snapshots. Pick a team again to replace its snapshot with a live link. Classic team badges
and the base artwork still come from the recipient's classic pack. A missing custom emblem or track
blocks export until the reference is fixed or cleared.

Import ZIP checks the package before confirmation and adds an editable copy with a fresh ID.
Name collisions receive a numeric suffix. Existing home-team assignments stay local.
The editor tests the NSF decoder before installation. Only the selected song is registered.
Matching songs keep local settings. The NSF itself contains all songs from that source.
Only share content you have permission to distribute and only import files you trust.

Version 1 uses a ZIP up to 36 MiB containing exactly these root members:

- manifest.json (64 KiB maximum) contains Version, StadiumSha256 and a nullable MusicTrack named Track.
- stadium.json (34 MiB maximum) uses the local StadiumFile schema. An optional Badge holds the custom
  team's 56 × 56 indexed emblem on Flag or Emblem objects.
- stadium.nsf (up to 1 MiB) is required exactly when Track is present. The NSF hash, song number and
  stadium music ID must agree. Game default needs no music member.

Archives are local files. They contain no team assignments, other music library rows, global preferences
or ROM. The hashes check integrity and do not authenticate the author.

#### Stand tiles and templates (E41.a)

Choose Tiles, then click a tile in the stand preview or select its number and palette P1–P4.
Pick a colour and paint on the 8 × 8 grid with the left button. The right button restores individual
pixels. Restore clears all overrides on this tile and palette. Changes affect every occurrence of the
same combination. Paint and objects cover edited tiles. The scoreboard keeps its live contents.

Template PNG saves either the original 512 × 240 stand background or a 512 × 128 sheet. The sheet
has four 128 × 128 pages from left to right, each with a 16 × 16 grid of tiles in row-major order.
My tiles exports the sheet including overrides. Import on either row replaces the corresponding
paint or tile layer with differences from the original template. Fully transparent pixels restore
the base layer. For a transparent paint-only PNG use Paint instead. Keep ROM-derived exports local.

#### Stadium objects

In Objects, add a team emblem, advertising banner, flag or fan section to either background.
Drag the rectangle to move it or the blue lower-right corner to resize it. X and Y are the upper-left
corner in pixels. Width and height can also be edited numerically. Use the list for overlapping
objects. The arrows change their stacking order within this background. Copy and Remove operate
on the selected object. Undo and redo cover paint and objects together. A drag counts as one change.
The two colours use the same swatches as the brush. Banners accept up to 32 characters of game-font
text. Flags may include an emblem. Resizing a fan section repeats the crowd at its original scale.

**Animated fan sections (E41.b)**

Choose Pitch or Stands, then **+ Fans** to create a section and play its idle loop. To animate an
existing section, select it in Objects and check Animate fans. Unchecking the box keeps the clips.
Choose Home fans or Away fans, switch Wave on for a staggered crowd, and select a reaction.
Preview plays both sides. Stop to inspect a pose. Duplicate, remove or move frames with +, −, ← and →.
Each frame holds a pose and a duration between 2 and 60 display ticks (60 ticks per second).
Paint frame opens a 12 × 14 grid below the palette. Left paints a fixed NES colour, right restores the
pose pixel. Clear removes the current frame's paint. With painting off, the palette edits the section colours.

Place sections along the pitch edge for in-play reactions. A miss does not cut to the stands.
The goal, half-time and result scenes use the separate Stands layer. Sectors behind a flag stay behind
it throughout the loop. The live scoreboard remains protected. Graphics and timing are local to the client.

The optional Crowd field on a Fans object stores Enabled, Side (0 home, 1 away), Wave and Reactions.
The five sequences in order are idle, goal, miss, victory and loss. Each holds 1–12 frames with Pose
(0–7 in the order standing, clap, cheer, jump, scarf, lean left, lean right, dismay), Ticks and
optional Paint in StadiumPicture format. Old fan objects without Crowd retain their static appearance.
A goal triggers the scoring section's goal clip and the opposing loss clip. A missed shot triggers
the shooting section's miss clip and the opposite goal clip. At full time the winner celebrates and
the loser plays the loss clip. A draw and the interval use idle.

**Fan PNG sheets (E41.c)**

In Objects select an animated fan section and a reaction. Export PNG saves a single horizontal row
of 12 × 14 frames. Import PNG accepts a tightly packed row or grid of 1–12 cells with no gutters.
Cells read from left to right, then top to bottom. Maximum file size is 4 MiB. A partial cell or
an entirely transparent frame rejects the sheet. Undo restores the previous reaction in one step.

Import keeps the existing duration at each position. Extra frames start at eight display ticks.
The optional Source on a FanFrame embeds one 12 × 14 StadiumPicture. The sheet supplies fixed NES
colours for both shirt variants. Alpha below 128 reveals the dark supporter background. Paint sits
above the imported source. Right-clicking a painted cell restores the imported pixel. Switching the
pose replaces the source with a built-in pose. PNG contains the rendered artwork only. Keep the
stadium JSON to retain timing, base images, colour roles, motion settings and separate brush edits.

**Flags and fabric banners (E41.c)**

Choose Flag or Fabric banner in Objects, then Add. New flags wave by default. Wave flag enables motion
on a legacy flag. Fabric banner turns an existing advertising board into a hanging banner. The mast
and attached edge remain fixed on flags. Banners are pinned at both ends. Artwork and captions move
with the fabric and any timed slides keep rotating. Preview shows motion together with the crowd.

The optional Cloth field on Flag and Banner objects stores Amplitude (1–12 pixels, limited by height)
and Ticks (1–12 display ticks per phase). The speed control sets Ticks to 13 minus the displayed speed.
A wave lasts 16 phases. The client composites moving fabric in object order on top of any exposed
lower layers. Areas covered by later objects and the live scoreboard remain protected. Objects with
no Cloth use their original static shape.

**Object library and supporter effects (E41.d, E41.k)**

Choose Pitch or Stands, then Objects → Object library. Browse the 17 built-in templates and your
saved items. Search by template name, layer name, banner text or slide caption. Choose a category
or turn on Mine to show personal entries. A group appears in Groups and in the categories of its
members. The six thumbnails on the current page and the larger preview play together. Use Pause
to inspect a frame or choose a match event to check reactions.

1. Select one or more layers and press Save as… to keep an independent template. Selecting any
   member includes its whole group. The template retains draw order, relative positions, indexed
   images, slides, frame durations, playback modes and event triggers.
2. Open another design and double-click the template or press Place. Multiple layers form one new
   group. Undo removes the entire placement. If the stadium lacks free layers, placement is disabled.
   On the original map the saved positions are retained. Across maps, the editor positions the copy
   near the sideline or in the stands and scales oversized groups together to fit.
3. Choose Export… to share a single `.object.json` file outside the local library. Custom badge pixels
   travel with the template. Classic badges use the installed pack. The file contains no music or
   team pack. Use Import… to add a new independent copy. Name collisions receive a numeric suffix.
   Rename or delete personal entries without affecting placed objects.

The editor stores templates in `mods/Stadiums/Objects/<id>.object.json`. Existing single-object
files still load. The first object stays in `Item` and any remaining layers follow in `Extra`.
The reader accepts up to 64 objects on one map and limits a template to 34 MiB.

Drums alternate two mallets and double their tempo after a matching goal. They are visual only.
Smoke runs continuously unless Only after a goal is checked. Confetti launches from both bottom
corners after a goal. Choose any goal, home or away. Use the colour controls, size, speed, density
and layer order to shape the effect. Preview repeats the goal and a short idle period. Choose the
Goal reaction on a fan section to preview that side's effects together. Goal effects also start on
entry to the stadium goal scene so the burst is visible after the field celebration.

Drum, Smoke and Confetti require an Effect object. Side is -1 for either team, 0 for home and 1
for away. Speed and Density range from 1 to 10. Drums ignore Density. Only Smoke accepts
GoalOnly set to true. A celebration lasts up to 120 display ticks with a shorter flight for fast
confetti. The original scoreboard mask and layer order apply. Older clients skip stadiums with
unknown object kinds.

**Stadium sound (E41.e)**

Open Stadiums → Stadium sound to reach the sound controls below the stadium music selector.
Listen previews the crowd with live levels. Include stadium music plays the selected local NSF
alongside it. Choose Shot, Save, Post, Home goal or Away goal and press Test to try a reaction.
The preview follows the current layer. On Stands the goal also animates the supporting sections.
Stop or switch tabs to end playback. Use Save to keep the stadium's mix.

The optional Ambience object has Enabled, Crowd, Chant and Drum. The levels are integer percentages
from 0 to 100 and default to 60, 45 and 55. Crowd controls background noise and match reactions.
Chant controls the wordless chorus. Each placed drum supplies percussion at its mallet contacts,
including the faster rhythm after a matching goal. Without a drum object the percussion stays silent.
When Ambience is absent, a drum or an enabled animated fan section turns on the default levels.
A stadium without either stays quiet until explicitly enabled. Setting Enabled to false keeps the
levels for later and overrides automatic activation. The built-in stadium has no additional sound.

Music → Stands sets the listener's overall gain (0–100, default 65), saved as Stands in user://music.json.
The local mix uses the game master volume and remains independent of the music and effects controls.
The synthesizer generates voices and percussion on the client. No extra sample files, server changes
or shared audio settings are required. The preview and match use the same generator.

**Layers and groups (E41.f)**

Open Stadiums → Objects on either Pitch or Stands. The list shows the frontmost object first.
Names, visibility and locks are stored with each stadium object. Click an entry to select an
overlapped object. Hide removes its pixels from both previews and matches. Lock protects its
properties and lets mouse clicks through. Locked layers can still be hidden and unlocked.
The scoreboard stays protected. Paint and tile overrides remain separate backgrounds.

Ctrl or Shift selects multiple ungrouped layers. Group places them together at the frontmost
selected position in their original order. A locked layer cannot be crossed. If at least one
selected layer is visible, the group starts visible. Group names are unique within each map.
Select any member to name the group, drag it, set coordinates, change visibility, lock, reorder,
copy, remove or ungroup. Movement stops at the first map edge. Size, artwork and animation edits
apply to the selected member. Duplicate makes an independent group. Save as… stores the selection
as a reusable template. Copies start visible and unlocked, with a fresh group for multiple layers.
Undo and redo operate on an entire group action. Use Play layers to see all visible items together
during play, a home or away goal, a miss or victory.

**Animation editor (E41.f)**

Open + Animation for a blank 32 × 32 canvas. Animate PNG converts the selected picture on Apply,
fitting its source to the frame limits and keeping its stadium bounds. Select an animation and use
Edit frames… to revise it. Four editable examples in Object library include a photographer, camera
operator, mascot and animated advertising board.

- Sequence… replaces the timeline with equally sized PNGs, ordered by file name with numeric runs
  sorted numerically. + PNG… appends frames. Replace frame keeps the selected duration. A failed
  batch leaves the timeline unchanged.
- For a sheet, enter columns and rows, then Sheet… to import a complete grid in row order. No gaps
  or borders. Source PNGs allow up to 4096 × 4096 and 4 MiB each. Import maps opaque colours to the
  NES palette. Alpha below 128 is transparent. Blank frames are valid. Apply requires visible ink
  in at least one frame. Export PNG uses the specified grid when it fits, otherwise a row or column.
  PNG stores artwork only. Keep the stadium JSON or a template to preserve timing and triggers.
- Left paints, right erases and Ctrl+left picks a colour. Fill, onion skin, grid and zoom help with
  frame edits. Arrows shift the drawing by one pixel and crop at the edges. Resize centres all frames
  and crops overflow. Use the timeline to select, copy, add, reorder and remove frames. Set duration
  on the current frame or apply it to all. Ctrl+Z and Ctrl+Y navigate the separate animation history.
  Apply adds a single undoable change to the stadium. Cancel discards the draft. Save the stadium
  to write it to disk.
- Each clip holds 1–32 frames of 1–256 by 1–192 pixels and at most 376832 indexed pixels total.
  Durations are 1–600 ticks at 60 ticks per second. Loop repeats. Ping-pong reverses without
  doubling the endpoints. Once holds the final frame. Event clips are visible only during their
  reaction. Goal clips restart on the goal cutaway. Frame selection uses the same timing function
  in the editor and client. Transparent pixels reveal the current lower layers.

In JSON the optional object fields Name and Group accept 1–40 trimmed characters without control
characters. Hidden and Locked default to false. Group members must form a continuous block on their
map and share both flags. Kind 8 requires Animation with Width, Height and Frames. Each frame has
Ticks and base64 Pixels (row-major, zero transparent, 1–64 palette ink). Mode 0–2 selects Loop,
PingPong or Once. Trigger 0–5 selects Always, Goal, HomeGoal, AwayGoal, Miss or Victory. Older
clients cannot load kind 8. Use the current editor to preserve layer metadata.

#### Pixel editor (E41.n)

Open Edit frames… on an animation or Pixel editor… on a crowd reaction or a stand tile.
Drag with Select (M) to mark a rectangle. Ctrl+A selects the canvas. Ctrl+D removes the
selection. Brush (B), eraser (E), four-connected fill (G), clear, shifts and mirrors operate
inside the rectangle or on the whole canvas when no rectangle is selected. Arrows crop at the
region edges. Rotation replaces the source rectangle and writes the rotated pixels starting
at its upper left, shifting inward if necessary. A whole animation can swap its dimensions
when all frames are selected. Oversized rotations are rejected.

Ctrl+click toggles frames and Shift+click selects a range. Each brush stroke or operation is
one undo step across all targets. Fill follows each frame's own boundaries. Ctrl+C and Ctrl+X
copy or cut to a local clipboard that survives closing the dialog. Ctrl+V previews the result.
Left-click places it, right-click or Esc cancels placement. Skip clear preserves destination
pixels under transparent source pixels. One copied frame can be stamped onto many frames.
For multiple copied frames, select the same number of targets. Pairing follows timeline order.

Crowd and tile canvases keep their size (12 × 14 and 8 × 8). Edits affect only changed
overrides. Erasing restores the underlying pose or tile when applied. Frame durations, source
poses and unedited palette defaults remain intact. Apply and save as for animations.

#### Layer timeline (E41.m)

In Stadiums → Objects → Timeline, each row represents a layer on the current map. Scrub or
step the common playhead, pick a trigger and add a segment. Drag the selected layer in the
preview to set a position key, or enter pixel offsets and set the key explicitly. Sync checked
layers copies the selected segment's timing to the corresponding segment by order within the
trigger, keeping destination keys. Missing segments are added. Locked layers are skipped.
Overlaps and keys outside a shortened segment reject the entire edit. Set cycle aligns periods
across the current map. Apply makes a single undoable change. Save the stadium to persist it.

The optional object property Timeline contains Period (1–3600 ticks at 60 Hz) and 1–32 Segments.
Each segment has a ClipTrigger value in Trigger, a zero-based Start, positive Length and a Keys
array of up to 32 entries. Segments for one trigger cannot overlap. The end tick is exclusive.
Keys contain strictly increasing segment-local Tick values and integer X and Y offsets from
the layer anchor. Motion interpolates linearly in whole pixels, starting at zero offset unless
a tick-zero key overrides it. The final position holds. Moving between map scales also scales
offsets. Stadium archives and object templates preserve timelines. Older editors can drop them.

Always segments repeat with Period. A matching goal, miss or victory track replaces the loop
for 120 ticks from the event, including gaps. A side-specific goal takes precedence over a
generic goal. Without a matching event track the normal loop continues. Timed layers disappear
in gaps. Removing the last segment restores the original behavior of an untimed layer.

**PNG objects**

Use **Objects → + PNG** to place a separate picture on either background. Pick a PNG up to 4 MiB
and 4096 × 4096. Import converts to NES colours with the same transparency threshold as paint.
Oversized images are scaled to fit the map. The initial placement can be smaller to leave space to drag.
Drag the blue corner to scale proportionally, uncheck Keep ratio for free stretching, or enter exact
dimensions. The 1:1 button restores the imported pixel dimensions. Replace changes only the selected
picture, preserving its position, size and stacking order. The Paint tab still imports and exports only
the full paint layer. Share the stadium JSON to keep editable objects. The source PNG is not required.

**Objects → PNG library** opens the shared local gallery. Add several PNGs at once, search by name,
double-click to place a copy, or replace the selected PNG while keeping its bounds. Imports through
+ PNG and Replace also enter the library immediately, even before saving the stadium. To collect an
image embedded in an older design, select its object and use Add to library. Library operations are
independent of stadium undo. Renaming or deleting an entry leaves every placed copy intact.

Each entry in mods/Stadiums/Pictures/<id>.picture.json has a GUID, display name and indexed Picture.
Entries use the same dimensions and pixel encoding as stadium pictures. The gallery keeps up to
1024 × 368 pixels per image. Copies placed on stands are fitted to 512 × 240 if needed, leaving
the library source intact. Import reuses entries with identical dimensions and converted pixels.
Different pictures with the same name get a numeric suffix. To move the gallery to a new installation,
copy the Pictures directory. Sharing individual stadiums requires only the stadium file.

**Animated boards (E40.e).** On Pitch or Stands, add or select a Banner in Objects. Its current
caption is the first slide. Under Banner slides, use + Text or + PNG (opens the picture library).
Choose a slide to edit its caption and duration (1–60 seconds). The arrows move it earlier or later.
Remove slide keeps at least one. Preview plays all boards together and Stop returns to the selected
slide. Each board loops independently. A board on the pitch is visible when in camera range. The
stands appear during goals, breaks and results. The reserved scoreboard stays clear.

A banner may have an optional Slides array of 1–12 entries. Each has Text and Seconds. An image slide
has empty Text and an embedded Picture fitted to at most 256 × 96. Its aspect ratio is preserved.
Transparent pixels show the board background. Slides share the object's position, dimensions, border
and colours. A banner without Slides uses its original Text. Old editors can discard slide data.
Each second corresponds to 60 rendered console frames. Quiet replays skip the animation clock.
No board timing or artwork is sent to other players.

Save adds a choice to mini-battle match settings. Assign sets the default for all teams or an override
for one home team. Reset removes that assignment. The surface picker previews a dry field. Enable the
conditions checkbox to suggest that surface and the four weather levels on the next weather screen.
Players can override them before kickoff. The original career is unchanged. Network clients use local
artwork for the host team. No weather or music preferences are applied to the room by this file.

Each mods/Stadiums/<id>.stadium.json stores one version 1 design. The filename uses the 32 hex
digits of the Id GUID. Name has 1–40 characters. Music is an optional local track ID (empty by default).
Weather is optional. Pattern 0–3 selects original, stripes, checks or diagonal. Colours holds six bytes
for turf, shade, markings, goal outline, crowd and boards. Field and Stands are row-major byte arrays.
The optional Tiles array uses the 512 × 128 sheet layout. Older designs default to zero tile overrides.
All arrays use base64 and store zero for unchanged or NES index plus one. Only the user's changes are
stored. The directory needs no manifest and is outside pack hashes and automatic mod transfer.
E40.b adds an optional Objects array to version 1. Its absence means no objects. It contains at most
64 entries in back-to-front order. Kind is Emblem (0), Banner (1), Flag (2), Fans (3), Picture (4),
Drum (5), Smoke (6), Confetti (7) or Animation (8).
Stands selects the background. X, Y, Width and Height are integers and the entire object fits the map.
The minimum is 8 × 8 for all kinds except pictures and animations, which allow 1 × 1. E40.c embeds a Picture with Width,
Height and base64 Pixels in the same row-major encoding as paint. There is no filesystem path. Only
the converted pixels are stored. The reader accepts designs up to 34 MiB to accommodate all 64
full-size pictures. Earlier editors cannot open designs containing pictures.
Primary and Secondary are 1-based NES colours. Text is the caption. Team is the stable ID resolved
from installed content at preview or match load. Missing teams leave the badge transparent.
The game composites objects over a copy of the user's paint before applying the live stadium skin.
Earlier editors do not preserve Objects when saving.

selection.json maps stable team IDs to GUIDs with the empty key as fallback. To share a design, keep
its filename and copy the design file alone. Install any referenced music separately.

### 3.8.2 Local commentator (E41.o)

KunioEditor → Commentator saves one local `mods/commentator.json` shared by both UI languages.
It loads when a HUD is built. No manifest, network transfer or gameplay hash change. An invalid
file leaves the HUD on built-in reactions and the editor refuses to overwrite it. Save replaces
the whole validated file atomically. Keep private pack-derived portraits out of Git.

```json
{
  "Version": 1,
  "Reactions": {
    "hud.goal": [
      { "First": "GOAL!", "Second": "", "Ticks": 20 },
      { "First": "WHAT", "Second": "A SHOT!", "Ticks": 30 }
    ]
  }
}
```

- Keys come from `CommentaryEvents.All` in ClientText. A key identifies the situation before
  caption alternatives rotate. The optional `own_goal`, `pass_shot`, `late_super`, `keeper_ball`
  and `shootout_kick` bindings take precedence over the corresponding normal or late call.
  Close finishes use the existing last 30 seconds with a goal difference of at most one.
- Each sequence has 1–12 cues. Each cue has 1–600 visible match steps and two explicit rows
  of up to eight game font characters each, including spaces, for all screen formats. Start
  on the first row. Empty pairs retain the game's localized caption and variants.
- A cue can have a `Portrait` in StadiumAnimation format, fixed 20 × 22, Always trigger,
  1–32 cels of 1–600 steps each. Palette values 1–64 select system colours 0–63.
  Zero shows the studio background. Loop, ping-pong and once restart at each cue.
  Omitting the portrait retains expressions and studio scenes. The file limit is 12 MiB.
- The game plays the sequence once. A higher-priority call, restart, whistle or half change
  can interrupt it. Possession calls end on turnover. Restarts and post-whistle scenes can
  hold the final cue. The idle binding (`hud.live`) repeats until another event.
  The editor loops the selected sequence or all variants at 20, 30 or 60 steps per second.

**Variant order (E41.p).** The first sequence stays in `Reactions`. Version 2 adds an optional
`Alternatives` object keyed by the same situations. Each entry holds one to seven additional
sequences. The file size limit applies across all variants. Saving only single sequences writes
version 1 again. A version 2 profile needs a client with E41.p.

```json
{
  "Version": 2,
  "Reactions": { "hud.goal": [{ "First": "GOAL!", "Second": "", "Ticks": 30 }] },
  "Alternatives": { "hud.goal": [
    [{ "First": "IN THE", "Second": "NET!", "Ticks": 24 }],
    [{ "First": "YES!", "Second": "", "Ticks": 12 }, { "First": "GOAL!", "Second": "", "Ticks": 20 }]
  ] }
}
```

Each HUD starts at variant one and cycles independently per binding. Only the winning call on
a visible step advances the cursor. A later interruption leaves that variant consumed. For idle
commentary, a new sequence begins at the end of the last one or when returning to idle.
Copy and paste work on a single variant. Restoring a situation removes its entire rotation.

### 3.9 DMC samples (E8.e)

`audio/dmc.bin` + `audio/dmc.index.json`: the PRG bytes the APU's DMC channel fetches, in the format of §3.1 (index
`{"ranges":[{"start","length","offset"}]}`, PRG offsets). Core never reads them (the APU does), so the read inventory
of §3.1 does not contain them. The classic pack builder finds them by running the ported sound driver over every
sound id ($01..$50 of the pointer table 00:89FD) and collecting the `$4012/$4013` pairs written: the classic pack holds
two samples, `$FE40` (129 bytes) and `$FEC0` (257 bytes), i.e. PRG `0x1FE40` + 385. The bytes stay outside the
sparse ROM Core reads (they are not gameplay data and not in the gameplay hash); the client reads a DMC fetch from
them first and from the PRG ranges otherwise. Base packs only; at most one file.

### 3.10 Text (E15.a)

`text/<lang>.json` (kind `text`): one language's player-facing strings.

```json
{ "language": "ru", "name": "Русский", "strings": { "options.title": "Настройки", "options.controls.pad": "Пульт {0}" } }
```

- `language`: lowercase code `^[a-z]{2,3}(-[a-z0-9]{2,8})?$` (`en`, `ru`, `pt-br`); the path must be `text/<language>.json`; one file per
  language in a pack. `name`: the language's own name, 1..40 characters, shown in the Language setting.
- `strings`: id → text. Ids are lowercase words joined by `.`, `_` or `-` (at most 64 characters); a text has at most 1000 characters
  and no control characters but `
`; `{0}`, `{1}`... are filled by the screen. At most 4096 ids. Errors: `InvalidValue`,
  `UnknownField`, `ManifestInvalid`, `LimitExceeded`.
- The game's own English and Russian text is built into the client (`data/text/*.json` in the repository: our own translations,
  not ROM data). Pack tables apply over it in load order, per id: a mod may change some ids or add a language. A missing id falls back
  to English, then to the id itself.
- E14.h.3: built with `--t358 <rom>`, the classic pack has `text/ru.json` and `text/en.json` with only the players' names of the T358
  hack, `player.<T358 team id>.<card 0-5>`, read from the developer's own T358 ROM (`T358Names`; English transliterated). Without
  `--t358` it has no text file.
- Display only (not in the gameplay hash). `Kunio.PackBuilder --check <pack>` validates a pack, text included.

### 3.11 Font (E15.b)

`font/<name>.json` (kind `font`): 1-bit 8 × 8 glyphs of the new interface (HUD, E14 screens).

```json
{ "width": 8, "height": 8, "note": "optional", "glyphs": { "Q": "3c4242424a443a00" } }
```

- `width` and `height` must be 8. A glyph key is one character; its value is 16 hex digits, the 8 rows top to bottom, bit 7 = left.
  At most 4096 glyphs. Errors: `InvalidValue`, `UnknownField`, `ManifestInvalid`, `LimitExceeded`.
- The classic pack's `font/font.json` is the T358 hack's font, extracted by `Kunio.PackBuilder ... --t358 <T358 ROM>` from the
  developer's own T358 ROM (SHA-256 checked; offsets in `T358Font`, research/notes/T358-FONT.md). It is ROM-derived: never committed.
- Built in: the glyphs T358 lacks, drawn for this project (`data/font/extra.json`: Q V Y Z Ё Ъ / · ; = and space). Pack fonts apply
  over them glyph by glyph in load order. A Latin small letter without a glyph is drawn with its capital; any other missing
  character as a box.
- Display only (not in the gameplay hash); in the presentation hash after the text files (`font 0 <length>`).

### 3.12 Sound image (E14.h.5)

`audio/<name>.bin` (kind `sound-image`): the sound data the original's bank-00 driver reads, for a build of it with more tunes.
- Bytes 0-1: the address of the sound table (little endian, $6000-$BF00; the original's is 00:89FD); then 24 576 bytes, what the CPU
  sees at $6000-$BFFF. The driver reads its data there from the image and $C000-$FFFF from the ROM.
- The classic pack's `audio/t358-music.bin` is the T358 hack's (table $BDAF; $6000-$7FFF its PRG bank $3D, $8000-$BFFF banks $10/$11),
  extracted by `Kunio.PackBuilder ... --t358` from the developer's own T358 ROM (SHA-256 checked, `T358Music`). ROM-derived: never
  committed. It adds tunes $51-$56 for the locker room's music list; the original's sounds keep their data.
- A later pack's image replaces an earlier one's. One per pack. Errors: `InvalidValue`, `ManifestInvalid`.
- In the presentation hash after the fonts (`sound-image 0 <length>`).

### 3.13 Sprite image (E16.c)

`graphics/<name>.bin` (kind `sprite-image`): the player graphics of the T358 hack, drawn by the modern view instead of the original's
player sprites in the new modes (`T358SpriteImage`, research/notes/T358-SPRITES.md).
- "KT358SP1"; PRG bank count (1 byte), per bank its number and 8 192 bytes (colours $1A/$1B, scripts $1C/$1D, tables $20, records
  $21-$24; since E14.q also $28, the type-6 records: emblems, flags, VS logo, vehicles); CHR unit count (2 bytes, little endian), per
  unit its number (2 bytes: CHR offset / 2 048) and 2 048 bytes, every unit a player of any team can use and (E14.q) the emblems'.
- E42.aa adds optional bank $1F for shot scripts, $26/$27 for ball records beyond the menu range, $30-$33 for
  effect colours and the referenced ball CHR units from mapper groups 1 and 8. Hack matches use these for
  built-in shots. Older images keep the previous ball rendering. These additions affect the presentation hash only.
- E14.q: the versus screen draws each team's T358 emblem from it (`T358SpriteImage.Emblem`); an image without bank $28 (built before
  E14.q) still loads and the screen keeps the original's emblems.
- The classic pack's `graphics/t358-sprites.bin` is extracted by `Kunio.PackBuilder ... --t358` from the developer's own T358 ROM
  (SHA-256 checked, `T358Sprites`). ROM-derived: never committed.
- A later pack's image replaces an earlier one's. One per pack. Errors: `InvalidValue`, `ManifestInvalid`.
- In the presentation hash after the sound image (`sprite-image 0 <length>`).

### 3.14 Kits (E16.a)

`kits/<name>.json` (kind `kits`): the colours of the teams' players in the modern view (16:9 and 4:3 of the new modes). The classic
game keeps the original's colours.

```json
{ "kits": [ { "team": 2, "keeper": false, "colours": { "shirt": "#E02020", "shirtShade": "#901010", "shorts": "nes:30" } },
            { "team": 2, "name": "away", "colours": { "shirt": "#F0F0F0", "shorts": "nes:0F" } } ] }
```

- `team`: the team in the numbering of the new modes, 0-13 (`Kunio.Game.Core.Flow.Teams`: T358's order; 0 Japan 1, 1 Japan 2).
  `keeper` (optional, default `false`): the kit of the keeper (objects 10 and 11) instead of the field players'.
- `name` (optional, E20.b): a kit variant of the team, 1-16 characters `a-z`, `0-9`, `-`; without it the entry is the team's
  default kit. Each (team, keeper, name) at most once per file; at most 8 kits per team and keeper flag and 224 entries per file.
  A team offers its default kit and the names of its field-player entries (in order of first appearance in load order); a name
  without a keeper entry uses the default keeper kit. Which kit a match uses is the match's choice (E20); without a choice, the
  default.
- `colours`: role → colour. Roles: `outline`, `skin`, `hair`, `shirt`, `shirtShade`, `shorts`, `shortsShade`, `socks`. A colour is
  `"#rrggbb"` or `"nes:XX"` (an NES colour $00-$3F, hex, shown through the system palette). A role left out keeps the original's
  colour, which follows the live sprite palette (fades included).
- Which roles a renderer uses (E16.a):
  - The original's 2-bit player sprites: pixel value 1 → `outline`, 2 → `shirt` (the original draws shirt and shorts in one
    colour), 3 → `skin`. The original's colours: the side's sprite palette (04:83BC: 1 for even objects, 2 for odd; keepers alike).
  - T358's players (§3.13): slots 3/4 → `shirt`/`shirtShade`, 5/6 → `shorts`/`shortsShade` (research/notes/T358-SPRITES.md). Default
    light colour: colour 2 of the side's sprite palette; default shade: that NES colour a row darker, or 5/8 of an RGB light colour.
    Skin and hair stay the character's own colours (slots 7-11).
  - `hair` and `socks` are for art with more colours (E16.b); no current renderer uses them.
- Entries of all packs apply in load order, role by role: a later entry's colour replaces an earlier one's for the same team,
  keeper flag and name. Errors: `InvalidValue`, `UnknownField`, `ManifestInvalid`, `LimitExceeded`.
- The classic pack has no kit file. Display only (not in the gameplay hash); in the presentation hash after the sprite image, in load
  order (`kits 0 <length>`).

### 3.15 Sprite sheets (E16.b)

`graphics/<name>.png` (kind `sprite-sheet`) with the manifest field `"chrTile": <n>`: an indexed PNG (colour type 3, bit depth 1, 2,
4 or 8, not interlaced, at most 2048 px a side) whose 8 × 8 cells replace CHR ROM tiles n, n + 1, … (CHR offset / 16; cells left to
right, then top to bottom; all inside the 8 192 tiles) in the players of the modern view.

- Pixel index 0: transparent. 1-8: the kit roles (§3.14) in order: 1 `outline`, 2 `skin`, 3 `hair`, 4 `shirt`, 5 `shirtShade`,
  6 `shorts`, 7 `shortsShade`, 8 `socks`. 9-15: the sheet's own colours, PLTE entries 9-15 (missing entries are black; with several
  sheets the last one's). PLTE entries 0-8 are only the artist's preview. An index above 15 is an error.
- Used for players (objects 0-11) only, for parts in their side's sprite palette, and only while the T358 players (§3.13) are not
  drawn (developer, 2026-12-03: T358 wins). A tile without art keeps the CHR and the kit (§3.14). Ball, shadows and the rest stay CHR.
- Default role colours (a role the kit leaves out): `outline` and `hair` colour 1 of the side's sprite palette, `skin` colour 3,
  `shirt` and `shorts` colour 2, their shades a row darker, `socks` the shirt's colour. Resolved with the frame's palette.
- A later sheet's tile replaces an earlier one's. Errors: `InvalidValue` (image, cells, indices, range), `ManifestInvalid` (no
  `chrTile`). Display only; in the presentation hash after the kit files (`sprite-sheet <chrTile> <length>`).

### 3.16 Title image (E18.p)

`graphics/<name>.bin` (kind `title-image`): the background of the T358 hack's title screen 01/0A (logo, credits, "Нажмите Старт!",
© 1993 TECHNOS JAPAN CORP.), shown by the client's title screen.
- "KT358TI1", then 256 × 240 bytes, one NES colour index ($00-$3F) per pixel, rows top to bottom (the NES frame; the client shows
  lines 8-231).
- The classic pack's `graphics/t358-title.bin` is built by `Kunio.PackBuilder ... --t358` from the developer's own T358 ROM (SHA-256
  checked, `T358Title`): its 256 background tiles placed by the hack's name table and attributes, the hack's four colours as NES
  $12, $30, $15, $0F. ROM-derived: never committed.
- A later pack's image replaces an earlier one's. One per pack. Errors: `InvalidValue`, `ManifestInvalid`.
- In the presentation hash after the sprite sheets (`title-image 0 <length>`).

### 3.17 Intro image (E18.q)

`graphics/<name>.bin` (kind `intro-image`): the backgrounds of the T358 hack's intro screens before the title, the logo 01/01 and the
story page 01/03, shown by the client's intro screen.
- "KT358IN1"; the logo, then the story: 256 × 240 bytes, one colour index (0-15, a tile's 4-plane pixel) per pixel, rows top to bottom,
  then the screen's 64 attribute bytes (palette row of each 16 × 16 area, as the NES); then 7 colour sets of 64 × RGB, the colour of
  palette entry row × 16 + index (index 0: entry 0): the logo's flash steps 0-4, the logo on white, the story page.
- The classic pack's `graphics/t358-intro.bin` is built by `Kunio.PackBuilder ... --t358` from the developer's own T358 ROM (SHA-256
  checked, `T358Intro`): name tables, attributes, tiles and colour tables at fixed offsets. ROM-derived: never committed. The timeline
  (fades, the shine, the boy's and the monk's frames) is the client's code (`T358Intro`).
- A later pack's image replaces an earlier one's. One per pack. Errors: `InvalidValue`, `ManifestInvalid`.
- In the presentation hash after the title image (`intro-image 0 <length>`).

### 3.18 Stadium image (E22.c)

`graphics/<name>.bin` (kind `stadium-image`): how the T358 hack draws the stadium screens (00/05 after a goal, 00/08 half time,
00/0A victory, 00/0C tie) and the "GOAL!" band under the field after a goal. The client keeps the original's name tables and draws
their tiles with these.
- "KT358ST1"; 4 palette rows × 16 NES colours (row 0 the band, 1 the ground, 2 the scoreboard, 3 the crowd; index = a tile pixel's
  colour number); 256 stadium tiles × 64 colour numbers (0-15, rows top to bottom); 256 HUD tiles × 64 colour numbers (the band).
- The classic pack's `graphics/t358-stadium.bin` is built by `Kunio.PackBuilder ... --t358` from the developer's own T358 ROM (SHA-256
  checked, `T358Stadium`): the background tables at CHR $A000 and $0000. ROM-derived: never committed. The ground rows' tiles, the
  band's layout, colours and shine are the client's code (`StadiumArt`).
- A later pack's image replaces an earlier one's. One per pack. Errors: `InvalidValue`, `ManifestInvalid`.
- In the presentation hash after the intro image (`stadium-image 0 <length>`).

### 3.19 Team registry and hidden teams (E7.h)

- **Registry**: the list of playable teams = the classic pack's 14 teams in T358's order (stable ids `classic/japan-1`,
  `classic/japan-2`, then the others by their English names in lower case with `-`, fixed by E7.j), then every mod's teams in load
  order and, inside a pack, manifest order. A team is addressed by its stable id everywhere outside Core (settings, kit choices,
  series progress, replays, netplay messages); the numbering 0-13 of `Teams` and §3.14 stays as the classic teams' index.
- **Every new mode** (developer, 2026-12-10): free modes, the series and netplay list the registry; the classic 4:3 game
  offers only the classic teams (it stays the original). The series takes Japan and the
  opponents of the registry (more than 12); its progress is kept by stable id in the client's save, not in the original's
  per-opponent bytes.
- **Hidden teams**: a client setting `hiddenTeams` (stable ids); hidden teams are not offered on team select and in the series,
  but still load (a replay or a peer may use them). Classic teams can only be hidden; a mod's team is **deleted** by removing it
  from its pack (the editor rewrites the mod) or the whole mod.
- **Team editor** (E7.l): a classic team is read-only (hide it, or make a new team from it); a new team is saved into the mod
  `my-teams` of the mods folder (created with `requires` the base pack's major version); a mod team is saved back into its own mod.
  The editor writes the team file with every field and `template` = the classic team whose art it shows, updates the file's
  `sha256`/`size` in the manifest and raises the patch version; deleting a team removes its file and entry, and a mod left without
  files is removed. Arguments: `--pack <folder>`, `--mods <folder>`, `--team <stable id>`.
- **Netplay**: the room offers the host's registry; a team is playable only when every peer has its pack with the same gameplay
  hash; the server holds the packs it was given and may send a missing mod pack to a client (E7.m). Both team records of a match
  are part of the match start and of the compared state.

### 3.20 Team art (E7.u)

`graphics/<id>.art.bin` (kind `team-art`, mods only), named by a team file's `art.file`: the team's own graphics in the T358 tile
system (research/notes/SPRITE_TEMPLATE.md, `TeamArt`). "KTEAMAR1"; per character 0-5: 8 192 bytes of heads (256 tiles of 32 bytes,
planar, the layout of the image's head banks) and 15 bytes (five RGB, palette slots 7-11); the emblem's 56 × 56 colour slots (0-15,
one byte each); its 39 colour bytes (RGB of slots 3-15). Size 52 425 bytes.
- The new modes draw the team's players with these heads and colours and show its emblem on the versus screen.
  The template supplies bodies by default, flags and the vehicle. The classic game is unchanged.
- E27.t writes `KTEAMAR2` when body overrides or paint layers are present. After the same fixed payload comes a little-endian
  16-bit record count and that many records. Each starts with a strictly increasing little-endian 16-bit key
  `character * 512 + (keeper ? 256 : 0) + pose` for poses 0–255. Key 3072 denotes the emblem. Each key is followed by a layer stack.
  Removing all additions restores the original file format.
- A stack starts with one byte. Its low seven bits give the number of layers (0–8) and bit 7 indicates a replacement base
  immediately following the byte. A player base represents the unmirrored body without the head. An emblem keeps its original
  base in the fixed payload. Layers follow from bottom to top. Each has a byte with visibility in bit 7 and UTF-8 name length
  in bits 0–6 (up to 96 bytes), then the name bytes and the layer pixels. Pixel grids are 72×64 for poses or 56×56 for the emblem,
  row major, two 4-bit colour slots per byte, low nibble first. Slot 0 is transparent.
- A skill phase with editable layers also carries a base64 `layers` field with a 72×64 stack including its base.
  The loader checks that visible layers over the base reproduce the phase's `pixels` exactly. The game uses those pixels.
  The existing 4 MiB limit on team JSON still applies.
- The editor writes it (template PNG export/import, E7.v); the loader never reads the PNG. The editor exports the compact template v2
  (E27.b: a shared block once, per character only its 26 distinct heads, 936 x 384 with T358's image) and imports v2 and the old v1
  (864 x 4672), research/notes/SPRITE_TEMPLATE.md.
- Errors: `InvalidValue` (size, magic, a slot above 15), `FileMissing` (a team names a file the pack does not list as `team-art`),
  `ManifestInvalid` (in a base pack). Display only: in the presentation hash after the stadium image, in load order
  (`team-art 0 <length>`).

## 4. Loading

1. Read every pack's `manifest.json`; validate fields (§2) and paths (§1).
2. Choose packs: exactly one `base` (default `classic`), then the mods in the order of the player's settings list
   (top first). Every mod's `requires` must be satisfied by a pack earlier in the order; otherwise `MissingRequirement`.
3. For each pack in order, check each listed file: present, `size` and `sha256` equal (`FileMissing`, `HashMismatch`).
4. Build the base state: PRG ranges + CHR + system palette (+ classic music, if present).
5. Apply each mod's files in manifest order: typed data and patches write bytes (§3.4–3.6); graphics replace CHR banks
   in the presentation copy; palette and music replace display/audio assets.
6. Build `ClassicPrgRom.FromRanges` from the final PRG bytes and CHR; give presentation its CHR copy, palette, music.
7. Compute the pack hashes (§6).

## 5. Override rules

- Later wins. A byte written by several mods takes the value of the last one in load order; inside one pack the
  manifest's `files` order decides. Patches are byte writes and follow this rule. Team files do not write bytes and never
  override: each adds a team (§3.19).
- The loader reports every byte written by more than one pack as a warning (`OverrideConflict`, with the pack
  ids and the range); it is not an error, because deliberate layering is allowed.
- Whole-file kinds (`system-palette`, a `music` song id, a `graphics` bank) are replaced whole by the last pack.
- Mods cannot remove base data.

## 6. Hashes

Two SHA-256 hashes describe the loaded set. Both are computed over the **resolved content** (after §5), so the
folder and zip forms, file names and manifest wording do not matter.

**Gameplay hash** (lobby check, netplay, replays): SHA-256 of

```
"KNPK-GAMEPLAY-1\n"
for each maximal run of present PRG bytes, ascending:  "prg " + start (5 hex digits, uppercase) + " " + length (decimal) + "\n" + bytes
"chr 131072\n" + the 131 072 final CHR bytes (gameplay CHR: base + patches, without graphics replacements)
for each mod team in registry order (§3.19): "team " + stable id + " " + length + "\n" + its canonical record bytes (E7.j; with the
    custom supers its characters use, E27.f)
for each custom super in load and manifest order (E27.g): "team super " + stable id + " " + length + "\n" + its canonical bytes
```

Maximal runs (not the index entries) make the hash independent of how a pack splits its ranges. Every peer must
present the same gameplay hash; the server refuses a client whose hash differs
(E5 protocol). Replays store it next to the ROM SHA-256 (`ClassicReplay` will gain the field when packs are
used).

**Presentation hash** (display only): SHA-256 of `"KNPK-PRESENT-1\n"`, then for every presentation asset in a
fixed order (system palette; final presentation CHR; DMC sample ranges ascending, `dmc-samples <start, 5 hex digits> <length>`; music by song id ascending; sfx by id ascending; text files in load order, `text <language> <length>`; font files in load order, `font 0 <length>`; the sound image, `sound-image 0 <length>`; the sprite image, `sprite-image 0 <length>`; kit files in load order, `kits 0 <length>`; sprite sheets in load order, `sprite-sheet <chrTile> <length>`; the title image, `title-image 0 <length>`; the intro image, `intro-image 0 <length>`; the stadium image; team art files in load order, `team-art 0 <length>`, then super art files in load order, E27.g) a line
`<kind> <id> <length>\n` followed by its bytes. Peers may differ; the lobby shows a notice, not an error.

**Pack list** (display, diagnostics): `id@version` of every loaded pack in load order, e.g.
`classic@1.0.0, my-team-mod@0.3.1`.

## 7. Validation and limits

- Manifest ≤ 1 MiB; file count ≤ 4096; total pack size ≤ 64 MiB; one JSON data file ≤ 4 MiB.
- PRG ranges inside 0..0x1FFFF; `chr.bin` exactly 131 072 bytes; `nes.pal` exactly 192 bytes.
- JSON depth ≤ 64; numbers in typed files are integers unless the schema says otherwise.
- All checks run before anything is applied; a failed pack leaves no partial state.

## 8. Errors

The loader stops at the first error of a pack and reports `code`, pack id, file path and detail (JSON pointer or
offset). Codes:

| Code | When |
|---|---|
| `ManifestMissing`, `ManifestInvalid` | no `manifest.json`, or it is not valid JSON / misses a required field |
| `UnsupportedFormat` | `format` ≠ 1 |
| `UnknownField` | a field not defined by this format |
| `InvalidPath` | a path breaks §1 rules (also zip entries) |
| `DuplicateId` | two loaded packs share an `id` |
| `BaseMissing`, `SeveralBases` | no base pack, or more than one |
| `MissingRequirement` | a mod's `requires` is not met by an earlier pack |
| `FileMissing`, `SizeMismatch`, `HashMismatch` | a listed file is absent or differs from its entry |
| `RangeInvalid` | PRG index unsorted, overlapping, out of range, or inconsistent with `prg.bin` |
| `RomMismatch` | a base pack's `source.romSha256` is not the supported ROM |
| `PatchOutsideBase` | a patch or typed file writes a byte the base does not hold |
| `InvalidValue` | a typed field outside its domain (E7.c/E7.d) |
| `GraphicsTouchesGameplayChr` | a graphics file changes CHR bytes Core reads |
| `LimitExceeded` | a size or count limit of §7 |
| `KindNotSupported` | a reserved file kind (`team` until E7.j, `shot`, `graphics`, `music`, `sfx`) that this loader cannot apply yet |
| `UnknownTeam`, `DuplicateTeam` | a team's `template` is not loaded earlier; two teams with one stable id |
| `UnknownSuper` | a character's super id is not an existing super (§3.6) |
| `OverrideConflict` (warning) | bytes written by more than one pack |

At run time (not load time) a read outside the loaded ranges throws `ClassicDataMissingException` (E8.b).

## 9. Distribution

The classic pack is built locally from a verified ROM (E8.c) and distributed separately from the repository,
non-commercially, among fans (developer's decision, 2026-11-19). It must never be committed to git. Mods should
contain only their own work; a `patch` that copies large parts of the ROM is discouraged.

## 10. Open questions

E7.c/E7.d: answered by §3.5, §3.6 and §3.19 (2026-12-10). Open for E7.g: the team sheet layout (`art`); for later: composed
supers (kind `shot`).

E39.a implements local NSF playback. The sfx format is still open.

For E7.f (graphics): sheet layout (one PNG per bank or per sheet), how palettes for the PNG preview are chosen,
whether sprite and background banks have separate kinds.

Decided (developer, 2026-11-19): **gameplay mods are allowed in netplay.** A lobby admits a peer only if its
gameplay hash equals the host's; presentation differences are allowed. Still open for the developer: the default
mod order UI. For E5: where the gameplay hash goes in the handshake.
