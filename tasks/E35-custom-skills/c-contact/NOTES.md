# E35.c Contact phases for authored skills

## Done when
- [x] Attacks, protection, bots and effects work from the editor, checks pass and behaviour is documented.

## Implementation and evidence
- Core/Flow/CustomSkill and CustomSkillState, ClassicMatchStep, ClassicPlayerContact, ClassicBallCollision and ClassicBallContact handle player contact and ball challenges. Strike, power and slide use the archived $22, $19 and $23 movement profiles for contact only. The underlying movement still controls flight, vulnerability and recovery. The profiles are editor choices.
- The 06:B151 search still uses the normal opponent, visibility, height and facing tests. Reach and half-width override the attacking box's offsets 1 and 2 at B3A0. A zero dimension keeps the ROM value. The editor reads the same B54B and B545 definitions. Slides on the ground use $23 for ball lookup, B508 strength and AD41. Their player contact follows 9DE2 and requires a running target. 06:9D65 resolves HP, knockdown, keeper defence, sounds and fouls.
- One resolved player hit per phase is an authoring rule. The 48-byte skill state uses bit 6 of the roster/facing byte for that hit. SimulationVersion is 6. The no-mod 6000-step match still produces 0xA5F09BEA7FFD1D24. Guard is derived before the player loop to cover earlier and later opponents on the same step. It filters incoming player hits, leaving ball, weather and the cost of a failed attack intact.
- CPU decisions remain those of the native orders. AllowBots opts a character into the first matching substitution on a challenge, sprint start, jump or takeoff. Repeated AI movement orders cannot cancel the windup. This priority rule is specific to mods.
- Content/Teams/SkillDraft keeps new fields optional. The gameplay hash includes sound requests because they change driver RAM. SkillEffects, T358Players and SpriteLayer draw animated overlays from the restored phase cursor. The presentation hash includes artwork and effects. Earlier skill definitions retain their canonical bytes.
- Godot SkillsView, SkillsView.Preview, RomPicker smoke, RU/EN strings, docs/CUSTOM_SKILLS.ru.md, docs/SKILLS.ru.md and docs/UPDATES.md cover creation, saving, preview and launch.

## Verification
- Game.Core.Tests — CustomSkill, ClassicPlayerContact, ClassicBallContact, ClassicActionMotionTests, T358SkillsTests, BallShotStandingTests and SimulationVersionTests. Includes hit limits across restore, mirrored bounds, altitude, ground and aerial attacks, guard in both object orders, a slide taking the ball, loss of a challenge, phase sound timing and repeated CPU orders.
- Game.Content.Tests — CustomSkill, TextTests, TeamRegistryTests and SuperFileTests. File round trip, validation and separate hashes.
- Game.Presentation.Tests — T358PlayersTests and CustomSkill. Mirroring and overlay pixels with a PNG pose.
- Game.Net.Tests — CustomSkill, ClassicNetMatchTests and MessageCodecTests. Reconnect after a resolved hit and compare the next 30 state hashes.
- Godot smoke and exported Windows client smoke passed. Create and assign all six presets, duplicate phases, import PNG, save, reopen and activate skills in a match. The exported team editor also started headlessly on the skills tab.
- Windows preview in artifacts/E35.c/kunio-skills and local win-x64 and linux-x64 servers in artifacts/E35.c/server. No deployment.

## Open checks
- Review animation, timing and bot choices in a controller match, including a live session on separate machines. The scoped checks do not cover the seven unrelated baseline failures tracked by E33.b.
