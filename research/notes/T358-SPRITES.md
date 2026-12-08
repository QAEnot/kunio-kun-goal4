# T358 sprites: players, ball, super shots, colours (E12.f, 2026-12-02)

Asked by the developer: the hack's graphics as PNG, one file per team with every state of its players, one file per super
shot. Found by reading the hack's code with `research/tools/t358_dis.py` (extended 6502) and runs of `T358Machine`;
the static model is `tests/Nes.Oracle/T358/T358SpriteData.cs`, the sheets come from `research/T358Sprites` (`extract`).
Addresses are CPU addresses with the 8 KiB PRG bank named first (`20:$9120` = bank $20 at $8000).

## Confirmed

### Hardware of the hack's emulator (T358Machine, `PlanarSprites`, `LatchedOuter`)
- **OAM is planar**: the 1024 bytes DMA'd from `$0800` are Y[256], tile[256], attribute[256], X[256]; 8 x 8 sprites only.
- **Sprite patterns are uploaded each frame** to PPU `$A000-$BFFF` (written through `$2007`): 256 tiles of 32 bytes.
- **Attribute**: bit 6 flip X, bit 7 flip Y, bit 5 behind the background, low nibble = palette row `$40 + n x 16` (16 colours).
- **Colour values**: palette RAM holds 8-bit values; each value's RGB is defined by the game through **`$401B`**: four writes,
  value then R, G, B (18:$804C/$8122, 1A:$8062/$8390). No fixed 64-colour palette is involved for these values.
- **Mapper 12 nibble is latched per CHR bank register** at the `$8001` write (R0/R1 take the low nibble of `$4567`, R2-R5 the
  high one). The player uploader writes `$4567` twice, each just before a bank register (20:$9143, 20:$9172); with a global
  nibble the bodies come out as garbage, with the latch every uploaded tile equals the model below.
- Kickoff screen fades in: colours are final about 300 frames after `$58/$59` = 00/00.

### Objects and records (bank $20)
- Objects 0-12 (0-11 players, object = side + 2 x slot, 12 the ball). Per object: type `$7B50` (copied from `$7A00`), frame
  `$7B60` (copied from `$7A20`, 61:$66A2), on-screen flag `$7A40` (the uploader skips objects with 0, 20:$9048).
- Record pointers by type (20:$800F, tables `$8030/$8040`): players (types 0, 4) bank `$807C[m >> 6]` (21-24), pointer
  `$8500/$8600[m]` (high, low); ball (type 1) bank `$810D[(m >= $55) + (m >= $AA)]` (25-27), pointer `$8700/$8800[m]`.
  Others: type 5 menu (29, `$8930/$8A30`), 6 flags / VS logo / vehicle (28, `$8970`), 7 victory (2A-2D, `$8500`), 8 logo (28,
  `$89B0`), 9 "bald dude" (28, `$89D0`). Each record is preceded by a label ("PLAYER ANIMAT 1 #00", "BALL ANIMATION 1#00").
- **Record**: count n, then four big-endian pointers in the same bank: tiles, attributes, X offsets, Y offsets (signed, from
  the object position). Attribute `$FF` = unused piece. Player frames: 148 of 256 ids hold a record ($00-$6F except gaps,
  $D0-$DB, $E0-$F3, $FC-$FF); ball: 255 ($FF empty).
- **Upload** (20:$9000-$9500): tile list copied to `$0200`; tile k of object Y goes to PPU `($9530[Y] << 8 | $9540[Y]) + 32k`
  (20 tiles per object). Tiles below `$07A6` come from pattern table 0, the rest from table 1 (`$07A6` = $80 for players, 0 for
  the ball).
- **Player tile banks** (20:$912B): body = table 1, `$4567` = high nibble of `$9600[team]` (outfield) or `$9630[team]`
  (goalkeeper, objects 10 and 11), R4 = low nibble x 16 + m / 4 (all teams: `$70`, keepers `$74`: bodies are shared, kits are
  colours). Head = table 0, index = team x 6 + `$0532[object]`, `$4567` = index / 64 + 2, R0 = (index & 63) x 4 + `$9700[m]`.
  So each character has 8 KiB of head graphics at CHR $100000 + index x $2000 (labelled "Япония 1 1 обычн" etc. in the CHR).
- **Ball tile banks** (20:$91A0): table 0, `$4567` = 1, R0 = (m & $F0) / 4, R1 = R0 + 2. Alternate graphics: `$4567` = 8 when
  `$0525` is set and `$0300` is odd (super $1E sets `$0525` = $7F, 08:$BACE).
- **Palette of a piece** (08:$6BC5): the record attribute when its low nibble is not 0, else the object's `$24` = `$83C0[object]`
  (players 0-11 = own row, ball = 0). Ball frames use only slots 1, 2, 12-15 (checked over all 255 records).

### Colours (bank $1A/$1B, loader 1A:$8000 for 16 colour slots)
| Palette slot | Values | Source |
|---|---|---|
| 1, 2 | `$31`, `$32` | stage colours 1A:$8130: values `$81A0[i]`, RGB at `$81C0 + 3i` (black, white) |
| 3, 4 (shirt) | side 0 `$33 $34`, side 1 `$37 $38`, keepers `$3B $3C` / `$40 $41` | `$8BF0/$8CF0[kit & $0F]` |
| 5, 6 (shorts) | `$35 $36` / `$39 $3A` / `$3D $3E` / `$42 $43` | `$8C60/$8D60[kit >> 4]` (1A:$9E2F) |
| 7-11 | `$44 + 5 x object` ... | character: `$8400/$8500[team x 6 + character]`, five RGB |
| 12-15 | `$1F-$22`, `$23-$26`, `$27-$2A`, `$2B $2C $2E $2F` by object & 3 | `$1F-$22` follow the ball frame, the others stage colours |

- **Kit byte** `$07AC/$07AD` (side), `$07AE/$07AF` (keepers): low nibble shirt, high nibble shorts; set at boot to `$00` (side 0)
  and `$3A` (side 1), not by the team. 16 shirts, 16 shorts.
- **Ball effect colours** `$1F-$22` per ball frame m (1A:$9F00): y = (m >= $10) + (m >= $60) + (m >= $B0); bank `$9FE0[y]` (30-33),
  x = m - `$9FE4[y]`; pointer (`$9FF0[x & 7]` + (x / 8) x 3, `$9FF8[x & 7]`); 96 bytes per frame, the first 12 = four RGB.
  +$10 / +$20 when `$050D` >= $40 / $80 (not traced: weather or light), +$30 for the alternate ball.

### Super shots
- **Chooser** (08/09 $BA40-$BAD3, T358's version of the original 04:BA1B): zone and height as in the original (`$BB16`: values 01,
  02 for everyone); otherwise **per character**: Y = `$052C[side]` x 6 + `$0532[owner]`, power `$BE20,Y`, super `$BEF0,Y`.
  Japan 1 players: $04-$09, Japan 2: $0A-$0F; one super per other team: Italy $20, Germany $21, Argentina $1C, Brazil $1D,
  Cameroon $19, Mexico $1E, Mongolia $18, Thailand $17, England $1F, Guinea $1A, Senegal $1B, Korea $16.
- **Chain and subtype**: 08:$8400 + 2s (next, subtype; read at 08:$BCE8 and $BBF1). Bit 7 of next = after the flight timer, as in
  the original. Differs from the original's 04:BD68 at entries $08, $11, $12, $23 and from $2C on.
- **Animation**: T358's own script interpreter 1C:$8000 (same commands as the original 07:CEBD: frame pairs, FF end, FE loop,
  FC goto, F0-F2), frame to `$7A20,X`. Shot scripts: table 1C:$8300 (big-endian pointers), index = `$50F` & $7F; $00-$32 used.

## Verification
- `T358SpriteTests.StaticFramesAndColoursMatchTheMachine` (2 cases: default teams; Mexico against Japan 2): every tile uploaded
  for the on-screen objects equals the model, the 9 kit and character colours of all 12 player rows, the ball's effect colours and the
  stage colours equal the machine's `$401B` colours.
- `T358Sprites verify` (random play, 8000 frames, every 25th compared, frame number taken at upload time): 1676 + 1419 + 1662
  objects equal, 0 differ (teams default, Brazil/Mexico, Senegal/Thailand), goalkeepers and ball frames during supers included.
- The planar OAM and the `$401B` colours give pictures like the developer's emulator (snapshots of a copy of it, demo mode).

## Hypotheses / open
- Plane order of a 32-byte tile (+0, +8, +16, +24): pictures are right; not checked against the emulator's code.
- Meaning of player frame ids (run, kick, header...): not named; the sheets show them by id. Which ids keepers use: seen $50-$53,
  $00, $09, $12, $14, $2C, $2F, $3C, $44 in runs.
- Types 5-9 (menu, flags, VS logo, vehicle, victory, logo, "bald dude") and their uploaders (20:$9260-$93C0): not extracted.
- `$050D` colour variants, the `$05AE`/`$05A2` overrides of 1A:$8030/$80A0 and the `$07AE` keeper kit menu: not traced.

## Procedure (how this was found; repeat it for another build of the hack)
Kept for the planned task "replace the port's graphics with the extracted ones" (developer, 2026-12-02).

1. **Raw CHR**: cut the data after the 2 MiB PRG into 32-byte tiles (4 bits per pixel, planes at +0/+8/+16/+24), grey sheets of
   64 KiB. Labelled 8 KiB blocks per character from CHR $100000 ("Япония 1 1 обычн"), bodies and effects elsewhere.
2. **Run into a match**: `T358Menus.ToMatch` (Start, A through the menus, Start of both on 02/84). Players invisible: the
   machine's sprite model is wrong.
3. **Find the sprite path**: log `$2007` targets and `$4018+` writes for one frame (a temporary log in `T358Machine`). About 3600
   bytes per frame go to PPU $A000-$BFFF; the writer (20:$9450/$94C0) copies CHR tiles there: sprite tile buffer. OAM (DMA from
   `$0800`) is planar. Render with both: players appear, colours wrong.
4. **Colours**: palette values go up to $7F, so RGB comes from elsewhere. Writes to `$401B` come in groups of four (value, R, G, B).
   Model them: colours right. (A scratchpad copy of the developer's Mednafen gave reference snapshots; run it with `MEDNAFEN_HOME`
   set to the copy, or it writes `%USERPROFILE%\.mednafen`.)
5. **Bodies wrong, heads right**: the uploader writes `$4567` twice, each before a bank register; latch the nibble per register.
6. **Records and banks**: trace the uploader from 20:$9000 (object loop, `$7B50` type, `$7B60` frame, `$7A40` on screen), the
   pointer routines (20:$800F by type), the bank setup (20:$912B players, $91A0 ball).
7. **Colour tables**: break on `$401B` writes and group the written values by PC: 18:$804F (stage), 1A:$8065 (players, kits),
   1A:$8160 (stage group), 1A:$9F79 (ball effect). Read each loader.
8. **Supers**: watch writes to `$050F` -> chooser 08:$BAC7 (table `$BEF0`), chain reader 08:$BCE8; break on the script
   interpreter 1C:$8006 with X = ball -> table 1C:$8300.
9. **Verify** every claim against the machine: `T358SpriteTests` and `T358Sprites verify` (frame number taken at upload time,
   20:$904E; `$7B60` may change later in the same frame).

Tools: `research/tools/t358_dis.py <rom> <banks 8000,A000,C000,E000> <start> [n]` (extended 6502); `T358Machine.OnStep`
(breakpoints), `WatchAddress` / `WatchFrom..WatchTo` (RAM writes), `ExtraPpu`, `Colours`, `FrameRaw`.

## Extraction algorithm (`research/T358Sprites extract`)
1. Player frames = ids 0-255 with a record (148). One cell size from the union of all piece rectangles; anchor = object position.
2. Per team (14) seven blocks: characters 0-5 with outfield bodies, character 5 with keeper bodies. Per frame and piece: CHR offset
   (head bank of the character below tile $80, body bank from $80); palette row = the object's own row (object = 2 x character, keeper
   10) unless the piece's attribute names a row; slots: 0 transparent, 1-2 stage, 3-4 shirt, 5-6 shorts, 7-11 character, 12-15 group;
   draw with flips, later pieces on top. Write PNG, `.slots.png` (slot x 16, +8 fixed row), JSON (cells, anchors, palette, super).
3. Kits: 16 shirts, 16 shorts (PNG + JSON).
4. Supers: owners from `$BEF0` plus the common $01/$02; follow the chain (next & $7F until 0, $7F or a repeat); collect script frames
   in order of first use; draw ball frames with their own effect colours (super $1E: a second row of alternate frames). PNG + JSON
   (phases, steps with durations, owners).

## Notes for replacing the port's graphics
- **Frame ids are T358's own**, set by its interpreter 1C:$8000 into `$7A20` (copied to `$7B60`); the original's `$74+x` stays 0 in
  T358. Core/Presentation follow the original's frame numbers, so the replacement needs a map original frame (or movement state) ->
  T358 player frame id. Build it from runs: record (`$0459+x` movement, `$74+x` in the original) against `$7B60+x` in T358 for the
  same situations, or from T358's animation script tables (not located yet for players). Done in E16.c: see "Frame choice of the
  players" below (the scripts are 1C:$8200 by `$0459,X`).
- Sheets show the records as stored (facing right); the game mirrors whole objects by `$7B70` (direction): mirror in the client.
- Kits are colours, not graphics: recolour slots 3-6 from `kits.json` (the slot map gives the slot of every pixel). Default kits:
  side 0 `$00`, side 1 `$3A`.
- Ball effect colours (slots 12-15) change with the ball frame; ordinary ball frames 0-7 roll ($9642: 4 frames by speed).
- The sheets are ROM-derived: they belong to the locally built content pack (E8 rule), never to the repository.

## Frame choice of the players (E16.c, 2026-12-02)

### Confirmed
- **Only the animation interpreter writes the player frame**: watch of `$7A20-$7A2B` over 600 match frames: 1C:$807E (2203
  writes), 1C:$809B (3). The interpreter is the original's 07:CEBD (same commands FF FE FC F0 F1 F2, same RAM: step `$94,X`, timer
  `$87,X`, direction variants FD by `$046C,X`), writing `$7A20,X` instead of `$74,X`; pointers are big-endian. Two new commands
  `FA`, `FB` appear in some scripts (not traced).
- **Player scripts: table 1C:$8200, index `$0459,X`** (6925 entries of 6998 in the run had `$079E` = `$0459,X` and `$30/$31` =
  $8200; the other 73 were object 12 with table $8300, the super scripts). The original's players use the table at 06:A5C2 with
  the same index.
- **Most scripts keep the original's shape**: 100 of the original's scripts (direction variants counted) have the same commands
  and durations in T358, only the frame ids differ (e.g. 07/0 `03 0D` -> `10 17`, 1B `1E 00 1F 00` -> `02 00 03 00`). Changed:
  00, 01/0-3, 06, 08/1, 0A/1, 0B, 13, 14, 17, 18, 1E, 1F, 21, 23, 2C, 30, 39, 3C, 3D, 40, 42, 45, 46, 47, 58 and from $48 on
  (T358's table has fewer entries; the comparison reads 8 direction variants blindly, so some listed ones may be past the end).
- **`$61`/`$74` are not used** by the hack in a match (always 0); the hack's frame ids are its own (148 records) and do not
  match the original's animation ids by shape.
- **Facing**: `$7B70,X` (bit 7 = not mirrored, read by the OAM builder 08:$809A via 61:$6BAC for objects 0-12) is written only
  by 0C:$9D5E: `$04A3,X & $80` (the original's facing byte), except when `$0486,X` bit 6 is set, (bit 7 set or bit 3 clear) and
  `$0465 & $7F` = 9: then $80 if the ball X (`$78AC/$78CC`) is left of the player (`$78A0,X/$78C0,X`), else 0.
- The OAM builder 08:$8031 is the original's 04:8031 with the frame from `$7B60`/`$7A20` and the 8 x 8 planar pieces.

- **Script banks** (FE:$0EC2, the bank chooser before the interpreter): $A000 maps bank $1D for indices with `$079E & $7F` below $46,
  **$1E from $46** (the same table entry serves both), $1F for object 12 (the ball's super scripts). Machine runs: 0 of 19 069
  frames differ from the model (`T358SpriteImageTests`, Korea/Senegal and Japan 1/2, 3000 random frames each).
- After a goal (`$58/$59` = 00/05) the hack animates the players with the table $9200 (written at 04:$B358); the modern view does
  not draw the field there.
- **Facing at write time** (0C:$9D5E): equal for every write outside the ball case; facing the ball, 4 of 9845 and 10 of 9262
  writes differ (the hack compares its own X copies `$78A0/$78C0`, `$78AC/$78CC`; hypothesis: they lag the original's X).

### Consequence for the remake
The hack's frame of a player follows from the original's state: run T358's script `$0459,X` (direction `$046C,X`) in step with
the original's interpreter (same step and timer where the shape is equal), mirror by `$04A3,X`.

## Presentation screen 02/83: emblems and flags (E14.q, 2026-12-03)
Found with `research/T358Sprites versus <team0> <team1> <frames> <every>` (PNG frames of 02/83 with the planar sprites, objects and
palette rows) and `research/tools/t358_dis.py`.

### Confirmed
- The screen draws with type-6 objects (20:$8210: record pointer 20:$8970 high / 20:$8A70 low by frame & $7F, record in bank $28 at
  `$A000`): objects 0/1 the flags (frames 0-7, 4 × 4 pieces), 2/5 the emblems (frames 8-B, 7 × 7 pieces, 56 × 56), 8 the vehicle
  (frames from $0C).
- Tiles (20:$92A0, mapper nibble $11): flags frame (team & 3) + 4 × side, R4 = $70 + team / 4; emblems frame 8 + (team & 1) + 2 × side,
  R0 = $7C + (team & $FE) (tiles $40-$7F from the next bank); frames from $0C, R0 = $44 + 2 × frame. The copier 20:$9400 puts tile t at
  PPU t × 32.
- The emblem records' X offsets count leftwards: drawn at x = -X - 8 (tiles not flipped). Every emblem pixel is opaque (its white box
  included).
- Colours: the emblems and the flags use sprite palette rows 4/5 (left/right team; the capture TXT's `pal 08/09`, which count the four
  background rows first; E18.e corrected this line): slot 1 the stage colour $31 (black), slot 2 $32
  (white), slots 3-15 the team's colours at 1A:$8930 + team × $30 (3 bytes each).
- The left box is at x 32 in the hack (the original's at 40), the right at 160, both at y 48.
- All 14 emblems from the ROM alone equal the hack's frame pixel for pixel (`T358SpriteImageTests.EmblemsMatchThePresentationScreen`).

### Open
- The flags of the hack were not compared with the original's (the developer found them right) and are not drawn.
- The header ("ПЛЫВЕМ В АЗИЮ" with the ship) and the VS logo of the hack are not taken. (E18.e: the vehicles and the VS logo are in the
  image now; the header's text is background.)

## Menu objects: types 5 and 7 (E18.d, 2026-12-07)

Found with `research/tools/t358_dis.py` (bank 20) and checked by `T358SpriteImageTests.MenuObjectsMatchTheUploader`. That test drives the menus to the music screen and compares every tile the hack uploads at 20:$9408, plus the OAM placement every 30 frames.

### Confirmed
- **Record pointers (20:$800F)** by type, from the tables $8030 (high) and $8040 (low):

  | Type | Routine |
  |---|---|
  | 0, 4 | $8050 |
  | 1 | $8090 |
  | 5 | $81D0 |
  | 6 | $8210 |
  | 7 | $8240 |
  | 8 | $82A0 |
  | 9 | $82D0 |

- **Type 5**:
  - From frame $10 it jumps to the players' $8050: the record comes from the player tables.
  - Below $10 the record is in bank $29, pointer 20:$8930 (high) / $8A30 (low) [frame].
- **Type 7**:
  - The frame is capped at $0C, and the hack writes $0C back.
  - Bank 20:$828C[frame / 64] = $2A.
  - Pointer 20:$8500/$8600[frame & $7F]: the players' table, read into bank $2A.
- **Tile uploaders (20:$9040)**: dispatch through $90B0 (high) / $90C0 (low) by type.

  | Type | Uploader |
  |---|---|
  | 0, 4 | $9120 |
  | 1 | $91A0 |
  | 5 | $9260 |
  | 6 | $92A0 |
  | 7 | $9310 |
  | 8 | $9380 |
  | 9 | $93C0 |

- **The copier 20:$9450** reads tile t at PPU t × 32. It reads from the second table (high byte | $80) when $07A6 is not 0 and t ≥ $07A6, or when $07A6 = $FF.
  - In the first table, R0 maps tiles $00-$7F and R1 maps $80-$FF.
  - Each register value names a 2 KiB bank of 64 tiles; the register's 128 tiles are (value & $FE) | (t >> 6 & 1).
- **Type 5 below $10** (20:$9260): $07A6 = 0.
  - R0 is the character's head, as for a player (20:$915F, $9700[frame]).
  - R1 = $58, mapper nibble 1.
  - So tiles $80+ come from CHR $1_58/$1_59.
- **Type 5 from $10** (20:$9120): exactly a player.
  - Team $052C[object & 1], character $0532[object], keeper body for objects 10 and 11.
- **Type 7** (20:$9310): $07A6 = 0, nibble 1, R0 = $54, R1 = $56.
- **Frames seen on the menus**:
  - Type 5 frame 0: the marker "1". Frame 1: the marker "2". Frame 2: the arrow ▶. Frame 3: "GK". Frames 4-7: the other tactics labels.
  - Type 5 frames D0-D3: the locker room coach and captain (player frames).
  - Type 7 frame 2: the cheerleader on 02/8B.
- **Placement**:
  - Every menu object has facing $7B70 = 0 (mirrored). Its pieces go to x = -dx - 8 with attribute bit 6 toggled, the rule `T358Players.Emit` uses.
  - 30 objects were placed exactly as the OAM shows. 3 more were ambiguous because other sprites share their tile numbers.
- **Colours**:
  - Sprite row r is palette $40 + 16r, the same on every menu screen.
  - Slots 1-2: stage colours $31/$32 (black, white). The markers use only these.
  - Slots 3-6: the side's kit ($33-$36 for even rows, $37-$3A for odd rows).
  - Slots 7-11: the colours of the object's character (`CharacterColours(team $052C[o & 1], character $0532[o])`, values $44 + 5o).
  - Slots 12-15: values $1F-$2F, which vary from screen to screen.
  - On 02/8B row 4 (the cheerleader) holds the block at 1A:$92FC: slots 7-11 FFCA96 FCB482 DD9665 353433 4D4D4B, and slots 12-15 at 1A:$930B (A3FFFF FFFF00 FFAC00 000000).
  - ~~The 48-byte blocks at 1A:$9287, $92B7 and $92E7 look like 16-slot rows with FF = keep~~: wrong, see E18.e (colour blocks).

### Open (answered by E18.e)
- ~~Who loads the 1A:$92xx colour blocks~~: the palette loader, from `$05AE`, see E18.e.
- ~~The kit colours of side 1 on the menus are not stored as-is~~: they are; the search looked for 12 bytes in a row, but the shirt and
  the shorts are separate 6-byte blocks (E18.e).

## Presentation objects, colour blocks and kits (E18.e, 2026-12-07)

Found with `research/tools/t358_dis.py` (banks 1A, 16, 08, 20) and emulator probes (writes to `$401B`, OAM, palette rows). Checked by
`T358SpriteImageTests.MenuObjectsMatchTheUploader` (tiles and placing of types 6 and 9 too) and
`T358SpriteImageTests.PresentationAndMenuColoursMatchTheHack`.

### Confirmed
- **Type 6** (20:$8210): records in bank `$28`, pointers 20:`$8970`/`$8A70`[frame & $7F].
  - Frames 0-7: flags, 4 × 4 pieces, attribute `$54` (left) / `$55` (right). Frames 8-B: emblems (E14.q).
  - Frames `$0C`-`$0E`: ship; `$0F`-`$11`: jeep; `$12`-`$14`: a second ship. Attribute `$5A` (row A). Frame `$15` and later: no record.
- **Type 6 tiles** (20:$92A0): `$07A6` = `$80` (tiles from `$80` from the second table), `$4567` = `$11`.
  - Flags: R4 = `$70` + team / 4 (team `$052C[object & 1]`), tiles `$80`-`$BF`.
  - Emblems: R0 = `$7C` + (team & `$FE`), the team `$052C` for object 2, else `$052D` (20:$92ED).
  - Vehicles: R0 = `$44` + 2 × frame.
- **Second table** (the copier's PPU `$8000`, `T358Machine.ChrOffset`): tiles `$00`-`$3F` R2, `$40`-`$7F` R3, `$80`-`$BF` R4,
  `$C0`-`$FF` R5, each a plain 2 KiB bank, the outer nibble from `$4567`'s high nibble.
- **Type 9** (20:$82D0): the intro's monk, frames 0-3, bank `$28`, pointers 20:`$89D0`/`$8AD0`; attribute `$14` (row 4). Tiles
  (20:$93C0): `$07A6` = `$FF` (all from the second table), `$4567` = `$10`, R2 = `$50` + (frame & `$7C`) / 4.
- **Placing**: types 6 and 9 follow the menu rule (mirrored, x = −dx − 8, attribute ^ `$40`): every object on 01/03 and 02/83 placed
  as the OAM shows. The OAM builder (08:$8138) writes attribute = record ^ `$21`, or'd with `$24` when its low nibble is 0
  (08:$6BC5); `$21` = (facing bit 7 ^ `$80`) >> 1 | `$25`.
- **Vehicle** (16:$9365, run on 02/83): by the left team `$052C`, `$0461` = 16:`$93E0`[team] (4, 3 or 2) and `$05B0` = 16:`$9410`[team]
  (`$32`, `$33`, `$34`); `$7B3B` = 7. First frame `$0C` + 3 × (4 − `$0461`), checked for teams 0, 6 and 2.
- **Palette loader** (1A:$8000) for the rows 0-15 (`$7B37`), values from 1A:`$8800`[row × 16 + i] until `$FF`, three RGB bytes each
  from the pointer `$30`/`$31` (1A:$8390, faded by 1A:$8200):
  - Rows 0-11: the character's colours (1A:$8090: `$052C[row & 1]` × 6 + `$0532[row]`, pointer 1A:`$8400`/`$8500`).
  - Rows 4, 5, A, B (1A:`$8080` → side index 0-3): when `$05AE`[index] ≠ 0, a **colour block** instead (1A:$810D): the values from
    slot 7 on (row 4: `$58`-`$5C` then `$1F`-`$22`), RGB from pointer 1A:`$8600`/`$8640`[block].
  - Rows C-F (the kit values `$33`-`$43`): the kit (1A:$80BC: `$07AC/$07AD`, keepers `$07AE/$07AF`); when `$7B3B` & 1A:`$80D4`[row]
    and `$05A2`[row] ≠ 0 (that is `$05AE`-`$05B1` again), the 12 bytes before that block's pointer (1A:$811F).
  - Block b's pointer is 1A:`$893C` + `$30` × (b − 1): block team + 1 is the team's colours, slots 3-15 at 1A:`$8930` + `$30` × team
    (the emblems' and flags').
- **Blocks per screen** (code writing `$05AE`): 02/83 left team + 1, right team + 1, the vehicle's block, `$7B3B` = 7; 01/03 the monk
  `$31` (05:$8BA0); 02/8B the cheerleader `$35` (0B:$85AA, `$7B3B` = 0, so the kit slots stay the menu kit).
- **Kits** (1A:$80BC, $9E2F): shirt k: pointer 1A:`$8BF0`/`$8CF0`[k] → 6 bytes (light, dark), shorts k: 1A:`$8C60`/`$8D60`[k] → 6
  bytes, in bank `$1B` (`$AA10` + 16k, `$AA16` + 16k). The menus' kit bytes are `$00` and `$3A` (boot): side 1 = shirt A + shorts 3 =
  34C0DD 14A0BD / 004040 003030.
- **VS logo** (02/83): background, cells 13-18 of rows 9-11, 32-byte tiles from CHR offset cell × 16, cells `$1C14` + 2 × column +
  `$20` × row (CHR unit `$38`). Slot 0 black, 1 white, 2 the menu background: equal to the hack's frame.

### Open
- Type 9's registers after R2 (tiles `$40`+): not set by the hack; the image assumes R3 = R2 + 1.

## Main menu objects and the ball (E18.g, 2026-12-08)

Found with an emulator probe on 02/81 (frame 600) and checked by `T358SpriteImageTests.MenuObjectsMatchTheUploader` (kind "ball", "placed 1").

### Confirmed
- **Object positions**: X `$78A0 + object`, Y `$7900 + object` (WRAM). On 02/81:

  | Object | Type / frame | Position | What |
  |---|---|---|---|
  | 0 | 0 / 0 | (128, 172) | The boy: team `$052C` = 0, character `$0532` = 0, kit `$07AC` = `$00`, facing `$7B70` = 0 (mirrored) |
  | 2 | 5 / 0 | (96, 39) | The marker of the row with the focus |
  | 12 | 1 / 0 | (140, 173) | The ball, facing 0 (mirrored), on top of the boy (lower OAM) |

- The marker's OAM is at Y + dy = 31 and shows at line 32 (the NES draws a sprite one line below its OAM y). So the client's object y is the hack's y − 7, because the client's lines are the hack's lines − 8.
- **Ball records**: bank 20:`$810D`[(m ≥ `$55`) + (m ≥ `$AA`)] = `$25`/`$26`/`$27`, pointer 20:`$8700`/`$8800`[m]. The image holds bank `$25`, so frames below `$55`.
- **Ball tiles** (20:`$91A0`): `$07A6` = 0, every tile from the first table, nibble 1. Tiles below `$80` come from R0 = (m & `$F0`) / 4, the rest from R1 = R0 + 2.
- **Ball colours**:
  - Frame 0's four pieces have attribute `$10`, so palette row 0. Their pixels use slots 12-15, which are `$1F`-`$22`.
  - Its other pieces (attribute `$13`) are empty in frame 0.
  - `$1F`-`$22` follow the ball frame (1A:`$9F00`). For frame 0 that is bank `$30` `$B810`: y = 0, x = (0 − `$C0`) & `$FF` = `$40`, pointer (`$A0` + 8 × 3, `$10`).
  - These 12 bytes (FEC4A7 FA856B FCFCFC 000000) equal the stage table's first four colours (1A:`$81A0` = `$1F`-`$22`, RGB at `$81C0`).
- **Slots 12-15 by palette row**: rows 0-11 take the stage values by row & 3: `$1F`-`$22`, `$23`-`$26`, `$27`-`$2A`, `$2B $2C $2E $2F`. The palette dump of 02/81 shows this; `MenuSprites` now follows it.

### Open
- Ball frames from `$10` have other `$1F`-`$22` colours (banks `$30`-`$33`, not in the image). The menus only use frame 0.

## Presentation screen 02/83: layout and motion (E18.o, 2026-12-08)

Found with an emulator probe of every frame of 02/83 for the pairs (0, 2), (2, 6), (6, 4), (4, 13), (13, 0), plus the header cells for 16 pairs. t counts from the first frame with `$58/$59` = 02/83. The screen lasts 858 frames, then 02/04.

### Confirmed
- **Header** (bg rows 2-3, font tiles): chosen by the **left** team `$052C` only. The right team does not change it. The four headers:

  | Left teams | Header | Columns (⚽, line 1, line 2) |
  |---|---|---|
  | 0, 1, 8, 9, 13 (Asia) | ПЛЫВЁМ / В АЗИЮ | 10, 13, 13 |
  | 2, 3, 10 (Europe) | ЛЕТИМ / В ЕВРОПУ | 9, 13, 12 |
  | 4, 5, 7 (America) | ПЛЫВЁМ / В АМЕРИКУ | 9, 12, 11 |
  | 6, 11, 12 (Africa) | ЕДЕМ / В АФРИКУ | 9, 14, 12 |

  - The dots of Ё sit in row 1.
  - The texts are not stored as plain codes (searched by code differences, strides 1-4, CP1251/KOI8/CP866: no hit). The client keeps them in `Strings` (`versus.<continent>.1/2`).
- **Objects** (X `$78A0`, Y `$7900`, facing 0 = mirrored):
  - flags at (64, 151) and (192, 151), type 6, frame (team & 3) + 4 × side;
  - emblems at (60, 95) and (188, 95), frame 8 + (team & 1) + 2 × side;
  - the vehicle, object 8, at y 200.
- **Vehicle motion**: chosen by the left team (`Vehicle`). x is a byte that starts at 254 at t = 1 and wraps past 0. Each record frame lasts 8 frames: base + ((t − 1) / 8) mod 3. Speeds:

  | Vehicle | First frame | x |
  |---|---|---|
  | Ship | `$0C` | 254 − t / 4 |
  | Jeep | `$0F` | 254 − 3 (t + 1) / 8 |
  | Plane | `$12` | 254 − t / 2 |

  So the vehicle written "second ship" in E18.e is a plane ("ЛЕТИМ").
- The flag shadows are part of the flag records (no bg tiles under the flags). The emblem shadows are bg tiles: black cells 8 px right and down of each emblem.
- The labels of the E18.a captures (`t030` ...) are 42 frames behind the probe's t (the ship's x in the captures).

## Locker room figures 02/84 (E18.j, 2026-12-08)

Found with an emulator probe on 02/84, both sides, 450 frames each.

### Confirmed
- The coach is object 0 (side 0) or 1 (side 1): type 5, frames D0/D1, at (100, 114), character `$0532[object]`.
- The captain is object 10 or 11: type 5, frames D2/D3, at (60, 116), character `$0532[object]` with the goalkeeper body.
- Both objects take team `$052C[object & 1]`, the menus' kit `$07AC/$07AD` (`$00` / `$3A`) and facing 0.
- Animation from the side's first frame t = 1:
  - coach: D0 for 9 frames, then D1 for 9;
  - captain: D3 for 6 frames from t 33, 45 and 57 of each 62-frame round, D2 otherwise.
  - Frame D0 points; frame D1 shouts with lines.
- The marker (object 4, type 5, frame by side) sits at (40, 199) on В игру. `$05CA` = 2 when each side's menu opens.
- The board's green is RGB (76, 220, 72): background row 1, slot 2, an extended colour.
- The ♪ glyph is cell `$440`, page `$4000` tile 32.

### Open
- With a changed line-up, are `$0532` + 0 and + 10 still positions 0 and 5? Not probed.


## Intro logo boy: type 8 (E18.q, 2026-12-08)

Found with `research/tools/t358_dis.py` (bank 20) and emulator probes on 01/01. Checked by `T358IntroTests.TheBoyAndTheMonkAreTheHacks`
(every uploaded tile, the OAM placement every 4 frames, the colours of row 4).

### Confirmed
- **Records** (20:$82A0): bank `$28`, pointers 20:`$89B0`/`$8AB0`[frame & $7F]; frames 0-7 (the punch).
- **Tiles** (20:$9380): `$07A6` = 0 (first table), `$4567` = `$01`, R0 = `$40` + (frame & `$7E`); R1 is not set (the boy's tiles are all
  below `$80`).
- **Placing**: the menu rule (mirrored, x = −dx − 8, attribute ^ `$40`); attribute `$54`, row 4.
- **On 01/01**: object 0 at (144, 86), frames 0-7 from 01/01's frames 1, 13, 19, 25, 31, 37, 43, 47 (then 7). Colour block `$30`
  (`$05AE`), `$7B3B` = 1: slots 3-15 of row 4 are the block's.
- **Monk on 01/03** (type 9, object 1 at (192, 203)): frame 0 for 48, 3 for 24, 0 for 48, then series of blinks (1 for 6, 0 for 6)
  of 2, 8, 16, 16, 16, 2, 4 blinks with pauses 48, 54, 54, 54, 70, 54, 86, then frame 2 until the screen ends (run from power-on, no
  input).

### Open
- What chooses the monk's series lengths (they look random; not traced).
