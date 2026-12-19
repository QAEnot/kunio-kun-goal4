# E35.b Jump phases and aerial skills

## Implementation

- `SkillPhase.Jump` (0 none, 1 normal, 2 high) and `CustomSkill.InAir` are optional in team JSON. Absent values keep ground moves and their canonical bytes. The trigger key includes possession and whether the player is airborne. A midair skill cannot request a launch.
- In `CustomSkillState`, a takeoff fires only on the entry step of a phase on the ground. A new button press during an authored jump may start an aerial move or hand control to the regular airborne input rules. Only jump actions $30, $52 and $57 are eligible. An airborne move ends at touchdown. If it finishes earlier, native flight continues with the remaining velocity.
- `ClassicMatchStep` keeps the standard action and dispatches the 06:8750 flight routine for a controlled airborne step. Native motion owns bounds, terrain, teammate landing and animation. The pose override and PNG stay in Presentation.
- `SkillsView` offers templates for a running jump and a midair turn. The preview uses the same launch profiles, planar velocity clamp and motion integrator, with a height readout and ground shadow. Midair previews start a step into a normal jump on flat ground. Match height and timing depend on the actual jump.
- `SimulationVersion` is now 5. A hit from a later object clears the previous ground move before this step's snapshot, so even existing modded teams can produce a different hash. No additional snapshot bytes or protocol changes. The unmodded reference hash is unchanged.

## Confirmed behaviour

- Ordinary jump 06:8721 uses vertical profile 0 and high jump 06:87DF uses profile 10 (06:9B60, table 06:9B7B). The first step reaches 4 and 6 pixels respectively. The takeoff sound and landing use the existing game routines. The running jump template and button choices are editable examples.
- Player contact is attacker-driven at 06:9D65 via B151 and B3A0. Existing checks use eligibility, visibility, movement, animation frame and XYZ overlap. A grounded opponent cannot hit a player in the air with a ground tackle. The high jump's secondary hitbox entry $4E resolves through the B549 table to 06:B6B6. Frames 0–6 have no box and frame 7 has one. Verified early miss and late hit in the match. The custom art does not change hit detection.
- The active skill is checked after pending actions and again after all players and ball contacts, before rendering and snapshots. Earlier and later attackers both interrupt a victim in the same step. A winning $22/$3B attack in the fixtures costs the victim two HP once and produces the normal knockdown. No additional pass through the hit or foul logic.

## Verification

- Core 45 passed including ROM contact comparisons, both player orders, native and custom jumps, with and without possession, both skill rules, rollback, ball stand input and the versioned golden match.
- Content 33 passed including round trips, validation and separate motion and graphics hashes. Presentation 2 passed. Net 72 passed including reconnect during takeoff and an air move.
- Headless Godot and exported Windows client smoke passed. Create and assign all three presets, duplicate a takeoff, preview, save, reload, run up, jump, redirect in flight, release to free flight. The original dash with imported PNG still plays. The editor executable also opened headlessly on the skills tab.
- Local preview in `artifacts/E35.b/kunio-skills`. Both dedicated server targets built in `artifacts/E35.b/server` without deployment. A live match across physical machines and manual visual checks on a controller remain unverified.

## Follow-up

Check the default combinations on a controller and adjust template timing from play feedback. See [the editor guide](../../../docs/CUSTOM_SKILLS.ru.md).
