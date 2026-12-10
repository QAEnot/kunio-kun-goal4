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

## 4. Trajectory preview for the editor (design; implemented in E7.k)

`ShotPreview.Run(SuperTable, superId, kickX, kickY, facing, frames)`: build a match RAM with the ball held by object 0 at the
kick point, set `$050F` = the super, call `ClassicShot.RunHandler` each frame with the integrator, record ball X/Y/Z, link,
subtype and frame per frame until the shot ends or a frame limit. No separate model: the editor draws what Core does. Collisions
with players are off in the preview (no other objects on the field); the goal line and walls stay.

## Open
- The meaning of scale factor values (06:9867, `FarCallEffects` $25) in screen units: measure with the preview.
- T358's ball frame records (1C:`$8300`) are not decoded; the remake shows the original's script for the T358-only ids.
- Developer's names of the supers (for the editor's list).
