# Super shots as data (E7.d, 2026-12-10)

Sources: `src/Game.Core/ClassicShot.cs` (literal port of ball movement 05 and bank 04 routines, tested against the ROM),
`ClassicAnimationScript.cs` (07:CEBD), `Flow/T358Supers.cs`, T358-SUPERS.md (E23.a, 189/189 chooser calls on the machine),
BALL_CONTACT_AND_SHOT.md. No ROM bytes here.

## 1. A super is data, not code (confirmed)

Every shot, ordinary or special, runs the same handler (ball movement 05, 06:8EE9). Nothing in Core branches on a super id
except the tables below and two small cases (§2). So a super is fully described by table rows:

| Part | Table (original; T358) | Row | Content |
|---|---|---|---|
| **Choice** | 04:BB16 by zone and height (+ thresholds BDD7/BDDD, zones BB0E; T358 changes in T358Supers) | 8 entries | a fixed super id, or $FF = **the team's / character's super** |
| **Team's super** | 04:BD12/BD13 (T358 `$BE20/$BEF0`, same values) | per team, Japan per character (TEAM_DATA.md §2) | super id + power added |
| **Generic power** | 04:BD0F | ids 0-2 | power added for the 3 generic supers |
| **Chain** | 04:BD68/BD69 (T358 08:`$8400`) | per super id, 2 bytes | next super id (0 = end, bit 7 = wait for the ball to touch down / timer), **subtype** |
| **Physics** | 04:BD4A/BD4B | per subtype (rows 00-09), 2 bytes | planar speed scale factor (0 = keep), vertical speed `$042E` |
| **Timer** | 04:BD5E | per subtype | frames until the next link (`$04C9`); >= $80 = from the distance to the goal line (04:BC7F) |
| **Ball frames** | script table at 04:BE08 → per super id (T358: own records 1C:`$8300`, Presentation) | script | (duration, ball frame) pairs, `$F1` sound, `$F0` flag, `$F2` sets `$5C` (match script), `$FC/$FE` loop, `$FF` = end → next link |
| **Sound at start** | 04:BC5F | 3 classes | id 0 / 1-3 / 4+ |

The ball's path is therefore: aim at the goal (04:BB1E, same for all), scale the planar speed and set the vertical speed of the
link's subtype, integrate with the common gravity and integrator, and after the link's timer (or touch-down) go to the next
link, which may change subtype (new speed/height) and frames. That is the "trajectory" of the editor: **a list of phases**.

The original has super ids 0-$2B (chain table up to 04:BDC0), the hack adds $2C, $2E, $2F, $30 (T358-SUPERS.md "Chains").

## 2. Behaviour tied to values (not to a super id)

- Subtype 3: the speed clamp (06:A187) is skipped (`ClassicShot.RunHandler`).
- Subtype != 0: a defender's duel with the ball uses strength class 1, subtype >= 4 class 2 (`ClassicBallContact.Duel`); timer or
  power != 0 changes contact outcomes (`ClassicBallContact` 57, 179, 184; `ClassicPlayerHandlers` 139).
- Super 3 after a bounce off the wall (`$0130` >= 2) becomes super $10 with subtype 4 (`RunHandler` end) — the only id test.
- Ids 0-2 take power from 04:BD0F; script `$F2` lines can start a match script (goal keeper knocked down etc.).
- Hack rules (T358Supers): aerial catch window, forced facing, chain changes; they are rules of the mode, not of a team.
- Human steering (06:96DA) works only while no super runs.

These stay as Core rules; a custom super inherits them through the values it picks (subtype class), which the editor shows.

## 3. What a team / mod may set (proposal for E7.h)

1. **Pick** (no new data): a character's super = any existing id 3..$30 and its power (the TeamRecord's per-character fields,
   TEAM_DATA.md §3). Always safe; the Original/Hack rule still decides the chooser.
2. **Compose a new super** (new data): a list of phases `{ physicsRow or (scale, vz), timer or "distance", wait for touch-down,
   ball frames script }`. Core then reads the chain/physics/timer/script of a super id from a **per-match super table** (the
   classic rows + the mods' supers, numbered after $30) instead of the ROM tables — the same move as the TeamRecord. Values are
   bytes in the ROM's ranges, so the integer arithmetic stays the original's. The super's graphics (ball frames, effects) are
   pack art.
3. **Editing a classic super's rows** in place would change every team using it: proposed **not** allowed; copy it as a new super.

## 4. Trajectory preview for the editor (implemented in E7.q: `src/Game.Core/Shots/ShotPreview.cs`)

`ShotPreview.Run(SuperTable, superId, kickX, kickY, facing, frames)`: build a match RAM with the ball held by object 0 at the
kick point, set `$050F` = the super, call `ClassicShot.RunHandler` each frame with the integrator, record ball X/Y/Z, link,
subtype and frame per frame until the shot ends or a frame limit. No separate model: the editor draws what Core does. Collisions
with players are off in the preview (no other objects on the field); the goal line and walls stay.

**As built (E7.q):** blank match RAM, object 2 owns the ball at X $200, Y $B0, Z $10 facing right; the chooser is skipped
(`$050F` given, `$0525` = $7F for $1E as the chooser does); each frame `ClassicShot.RunHandler` and `ClassicBallBounds.Run`. Ends:
Goal (`$052A/B` set; no keeper), Landed (movement 06), Missed (landed behind a goal line: over the bar), Limit. The other objects
stand at ($10, $10). Measured: every team super reaches the goal from mid-field in 45-110 frames; the ordinary shot drops at X ~$280.

Subtypes as seen in the preview (scale, vz, timer from 04:BD4A/BD5E): 0 ordinary; 1 dives to the ground (vz $F8); 2 slow rising
arc, timer by distance; 3 double speed, climbs (over the bar from mid-field); 4 flat and straight; 5 holds the ball in place 32
frames; 6 holds and rises; 7 flat, timer by distance; 8 half speed; 9 half-speed hop, the next link waits for the touch-down.

## 5. Descriptive names (E7.q, developer: "назови сам")

Text keys `editor.super.<id, lowercase hex>` in `data/text/{en,ru}.json`, named by the path's shape and the team that uses the
super (04:BD12 rows; Japan per character, Japan 1 #1-#6 = $04-$09, Japan 2 #1-#6 = $0A-$0F). Chain links (never a team's super)
are named "Link of $xx". The supers whose path is only subtype 4 (Korea, Argentina, Mexico, England, Italy, Germany, Japan $04,
$06, $0B, $0C) fly the same; they differ in the ball frames (script 04:BE08), which the preview does not show.

| Id | Name (EN) | Id | Name (EN) |
|---|---|---|---|
| 00 | Ordinary shot | 01 | Dip and rocket (generic) |
| 02 | Arc and rocket (generic) | 03 | Rising rocket (generic) |
| 05 | Stepped rocket (Japan 1, #2) | 07 | Ground skimmer (Japan 1, #4) |
| 08 | Delayed shot (Japan 1, #5) | 09 | Floating rocket (Japan 1, #6) |
| 0A | Slow shot (Japan 2, #1) | 0D | Hopping with pauses (Japan 2, #4) |
| 0E | Stop-and-go (Japan 2, #5) | 0F | Arc, dip and rocket (Japan 2, #6) |
| 17 | Hop and skimmer (Thailand) | 18 | Hop and skimmer (Mongolia) |
| 19 | Flat and straight (Cameroon) | 1A | Ground skimmer (Guinea) |
| 1B | Floating and dip (Senegal) | 1D | Bouncing (Brazil) |

The rest: "Straight (<team>)", "Link of $xx: <shape>", T358's $2C/$2E/$2F/$30 "T358: ...". Full list in the text files.

## 6. Custom supers: Core reads (E27.e survey, 2026-12-15)

Every read of the super tables is in `ClassicShot` (plus the TeamRecord's per-character super):
| Read | Where | Indexed by | Custom ids |
|---|---|---|---|
| Character's super + power | `ChooseSuper` (04:BA1B): `TeamRecord.SuperId/SuperPower`, fallback 04:BD12/BD13 | team, character | the record holds the match id |
| Generic power | `ChooseSuper`: 04:BD0F | id < 3 | not reached |
| Subtype | `SuperPhysics` (04:BBEC): 04:BD69 / `T358Supers.Link` | id | the phase's `class` |
| Scale, vertical speed | `SuperPhysics`: 04:BD4A/BD4B | subtype (`$0510`) | the phase's own bytes |
| Timer | `SuperPhysics`: 04:BD5E (>= $80 → `DistanceTimer`) | subtype | the phase's own byte |
| Start sound | `SuperPhysics`: 04:BC5F | id class 0 / 1-3 / 4+ | class 2 |
| Next link | `NextSuper` (04:BCE3): 04:BD68 / `T358Supers.Link` | id | the phase's next (mapped id) |
| Ball script | `Animate` (04:BDE3): table 04:BE08 → `ClassicAnimationScript.Run` reads the ROM by pointer | id (`T358Supers.Script` maps) | a script built from `frames` (needs a non-ROM source) |
| Id tests | `RunHandler` (`$050F` = 3 rebound → $10), `ChooseSuper` (`$1E` → `$0525`), `Aim` (`& $7F != 0`) | literal ids | never custom |

`$050F` is a 7-bit id (bit 7 = started), so custom ids fit $31-$7E. Presentation reads `$80` (ball frame) and `$05BB` (far $16): for a
custom id the match renderer draws the super's own art by the look number the script wrote.

## 7. Subtypes as parts (E27.f, 2026-12-15)

Every read of `$0510` outside the physics rows (grep of Core): `!= 0` (duel class, steering off, `$0386` floor, end test), `== 3` (no
speed clamp, 06:A187), `>= 4` (duel class 2). So a subtype is: a physics row (speed factor, vertical speed, timer) + strength 1/2 + clamp
on/off. The timer `$04C9` is the ball's gravity hold (`$04BD` + 12, 06:9B95 decrements it instead of applying gravity): during a timed link
the ball keeps its vertical speed (a straight line), gravity (`$043C` = $80 written by 04:BBEC) acts after it, or at once with timer 0
(subtype 9's hop, which waits for the touch-down through bit 7 of the next link). Every link re-aims at the goal from the ball's position
(04:BB1E runs again when `$050F` loses bit 7). The 2 integrations of the kick (04:BBEC with `$0512` < $80) take 2 frames of the first
link's timer. Custom supers (CONTENT_PACKS.md §3.6) expose these parts per phase, plus an aim offset and the gravity value.

## Open
- The meaning of scale factor values (06:9867, `FarCallEffects` $25) in screen units: measure with the preview.
- T358's ball frame records (1C:`$8300`) are not decoded; the remake shows the original's script for the T358-only ids.
- The ball frames of each super (script 04:BE08) in the preview: they tell the "straight" supers apart.
