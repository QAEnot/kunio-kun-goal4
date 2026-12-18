# Character skills: registry (original and T358, 2026-12-18, static reading; machine probe E32.b)

Skills are the bits of roster byte 3 (`$04F1+X`, loaded by far $1F: original 01:BC12, T358 bank $16 `$9500` via far
call $38, pointers big-endian at $16:`$95C0`). **T358's 84 roster records equal the original's byte for byte**, skills
included (script: roster table $16:`$95C0` against 01:BD18 through the id map of T358-LINEUP.md).

A skill is a substitution: when the player starts base movement B, 06:A03F tests bit Y of `$04F1+X` (Y = 0 is mask
$80) and replaces B with the skill movement S (`ClassicAirMovement.Skill`). So a skill has no button of its own: it is
the base move done by a player who has the bit. The AI reads some bits to choose actions (03:8529, 03:8DAC).

## Buttons of the base moves (pad router 04:B4C9, rule tables 04:B737; confirmed by the tables)
`$0570` edges: $80 = A+B (jump), $40 = A, $20 = B; `$057C` = double tap of a direction. Contexts: 0 loose ball,
1 the other team has it, 2 own team has it and the player holds it, 5 keeper. Class 0 ground, 1 air.
- $30: A+B on the ground (any field context); keeper's A+B is $52.
- $19: B while the movement is $02 (**the landing crouch after a jump**, machine E32.b), other team has the ball. $22: B otherwise (same context); $23: A.
- $3B / $42: B / A in the air, other team has the ball.
- $31: B with a direction on a loose ball (and B while running there). $32 / $33 / $34: B in the air on a loose ball
  (towards the facing / no direction / up-down).
- $24: double tap up or down while running (fixed action B6BC, state $08 with $50).
- $41: keeper's B (context 5).

## Registry

| Mask | Y | Base -> skill | Extra condition (original) | Gameplay (status) | T358 changes |
|---|---|---|---|---|---|
| $80 | 0 | $24 -> $2F (06:85DE) | none | dodge on a double tap while running: profile 3, Y speed halved; AI uses it as "Dodge" (03:8EDF) next to a tackler (developer: **confirmed**, Germany and England dodge differently) | none |
| $40 | 1 | $19 -> $58 (06:8A58) | none | **jumping knee** at the ball carrier (B in the landing crouch $02 after a jump; B while running gives $22: machine E32.b): sound $38, launch 9; AI: tackle order with the bit and the carrier close -> $19 (confirmed by the developer: Kunio, Horibata) | none |
| $20 | 2 | $32 -> $4C, $33/$34 -> $48 (06:8943, launch 3) | running jump (state $08); **also every player in wind** (`$05FC` >= 2, or 1 while running) | special volley in the air on a loose ball; working name **"Jump volley" (Удар в прыжке)**, chosen by Claude at the developer's request (Sadzhi has it and no knee: developer); machine: B + the direction **towards the own goal** in the air ($48 -> $49 -> $45) | **all players**, by `$0740` (T1) |
| $10 | 3 | $41 -> $5C (06:8ADF) | keeper only ($41 is a keeper action) | **"Spinner" (Вертушка)**: keeper, a direction held + B, jumps forward and up spinning (developer) | contact window and hitbox (T3) |
| $08 | 4 | $31/$22 -> $4A, $23 -> $51 (06:8930); $3B -> $50, $42 -> $4E (06:8959) | running (state $08) | **"Drill" (Сверло)**: B while running with a direction at the ball carrier, the player spins towards him (developer: Mexico); T358 machine: $31 -> $4A on a loose ball only (a human carrier gives $22, no drill); also slide $23 -> $51 and air attacks $3B -> $50, $42 -> $4E (variants **hypothesis**); AI without the bit uses $22 | only $31 -> $4A, $42 -> $4E; Drill route T2 |
| $04 | 5 | $30 -> $57 (06:87DF) | holding the ball (state $40) | **jump with the ball** (launch $0A, sound $2B, angle = facing &#124; $40); **high jump** (developer: **confirmed**, Eritsune and whole teams; Germany and England have neither high jump nor knee); machine: height 39 against 18, keeps the ball | none |
| $02 | 6 | $30/$52 -> $5B (06:8A40) | the ball is the other team's; `$5C` bit 6 clear; owner a field player or a keeper with `$0690` bit 7 | **"Krutyshka" (Крутышка)** (developer's name): jump at the carrier facing the attack (launch 4, sound $38), then the one-touch shot (ball movement 5); AI: tackle order with the bit and the carrier close -> $30 | conditions and handler (T4) |
| $01 | - | (not A03F) | set at half time by condition bit $40 (01:BCBA) | **lightning protection**: `$0466` & $7F = 1 is lightning (ClassicMatchClock: lightning start = $81), not rain; ApplyPending (06:AA25) gives action 6 (struck) to a grounded player without $01 when `$0130+X` is 1..2 | never set (T5): anyone can be struck |

## Not a skill: the shot from the ball (developer, 2026-12-18)
Every character can do it: stand on the ball, jump (A+B), then at once B (kick) or A (pass / pass-shot). It is a
general mechanic, not a bit of `$04F1`; the editor needs no flag for it.

## Who has what (T358 ids; roster values)

| Team (id) | Skills |
|---|---|
| Japan 1 (0) | Kunio $40, Eritsune $04, Sadzhi $20, Khoribata $40, Ivakabe $08, Geney (GK) $80+$10 |
| Japan 2 (1) | Ugadzhin $02, Onitake $80, Kumon $40, Kaydzuki $40, Tsuneo $80, Karlos (GK) $10+$02 |
| Italy (2) | all $10+$04 |
| Germany (3), England (10) | all $80 |
| Argentina (4) | all $80+$10 |
| Brazil (5), Cameroon (6) | all $04 |
| Mexico (7) | all $08 |
| Thailand (9) | all $40 |
| Guinea (11) | all $02 |
| Mongolia (8), Senegal (12), Korea (13) | none |

$10 works only for the keeper (slot 5): Geney, Karlos, Dzhovanni (Italy), Igita (Argentina).

## T358 patches (E32.a, 2026-12-18, static; addresses: 8 KiB bank:CPU address, 3D = RAM code at $6000)

**T1. Jump volley ($20) = flag `$0740+X`.** A03F with Y = 2 falls through the NOPs at 0D:`$A056` into the dispatch, so the
roster bit $20 is **not needed**; handler 0D:`$A09B` requires `$0740+X` != 0, clears it (`$A0E5`), then $32 -> $48,
$34 -> $4C (others: no skill). No state check there.
- The flag is set only on the human pad path: T358 replaced the router's store of a rule action (04:B721 STA `$0479,X`) by
  `JMP $BD25` (09): `$BD2B` (the $31 hook, below), STA `$0479,X`, `$BD45`, then the angle store B712 (so a rule action also
  sets `$04B0` from the pad, unlike the original). AI actions never pass here: **bots never get the jump volley** (static).
- `$BD45`: only for actions $32-$35, $42, $3B (else `$0740` untouched). Wind `$05FC` = 0: only T358 team id 0 roster 2
  (Sadzhi, **hard-coded**, `$BDA5`); wind 1: needs state $08 (running); wind >= 2: anyone. Then all of: pad `$1D & $0F` is
  1 or 2 (left or right alone), `$6710` bit 0 = 0 (the direction test of pad rule 9: object parity EOR pad, flipped for odd
  objects when `$57` bit 5), state bit 7 (in the air). Pass: action $42/$35 -> $34, $32/$33/$34/$3B -> $32, `$0740` = 1;
  fail: `$0740` = 0.
- 3D:`$6EE0..$6F0D` is an older copy (STA `$0740` not indexed); nothing jumps to `$6EE0`: dead code.

**T2. Drill ($08) route.** A03F Y = 4 keeps only $31 -> $4A and $42 -> $4E (state $08 still required). B at the carrier
gives $31 through the loose-ball rules (context 0): T358 hook 08:`$8820` (replaces the B+up/down branch at 04:B673): when
rule 8 is $07 and a direction is held, action = $31 if the object is on screen (`$7A40+X`, the sprite on-screen flag,
T358-SPRITES.md), else $11; the same test at 09:`$BD2B` for every $31. Context 0 = neither side has `$052A/B` bit 7, i.e.
a dribbled ball counts as loose (**hypothesis**, E32.b). Rule [$0B] (movement $02) is $07 instead of $31.
Context selection also changed (04:B529 -> 08:`$8870`: the team's active object `$7800[$7BDA[side] & $0F]`), not skill-specific.

**T3. Spinner ($10).** 0D:`$A0B6`: $41 -> $5C and `$0785` = 1. 12:`$89A0` (in the list 12:`$8040`) decrements it to 0.
Ball contact 06:B3A0 (`ClassicBallCollision`, X = ball, Y = candidate) calls 3D:`$7390`: when the candidate is a keeper
($0A/$0B) in $5C: `$0785` != 0 -> the contact is skipped (PLA x4, CLC); else, if the keeper's facing `$04A3` equals
`$73F4[side]` ($80 side 0, $00 side 1; side 1 for both when `$57` bit 5), the hitbox pointer $AB in `$2E/$30/$32` becomes
3D:`$73F8` (bytes 0C 0C 0A 20 00).

**T4. Krutyshka ($02).** 0D:`$A109`: base $30/$52, opposite side owns the ball, `$5C` bit 6 clear; the original's
"owner is a field player or a keeper with `$0690` bit 7" is gone; `JSR $9B60` with A = 1 (vertical launch, profile 1)
before movement $5B. Handler 06:8A40: `JSR $9EBF` (LandOnTeammate, T358 version, branches for both sides) every frame
before the fresh check; no A00C (team facing); launch 4 on the first frame as before (it overwrites the launch 1, so
launch 1 lasts at most one frame). The shot direction comes from `$0776` (T358-SUPERS.md).

**T5. Lightning protection ($01).** T358's loader $16:`$9500` sets the condition to 8 and never touches bit $01; the only other store to
`$04F1` is the pause code (FE:`$CBB2`, all $FF). So in T358 every player can be struck (action 6) by lightning (`$0466` & $7F = 1).

**Weather and hard-coded characters (static, main session, 2026-12-18).** Weather readers in both ROMs (`$05FC`, `$0466`,
`$0494`, `$0495`): the only weather-dependent skill is the Jump volley ($20, wind). The rest are effects on everybody: wind
on the ball (06:9C76), lightning/tornado on objects (T358 RAM code `$64ED`, `$75FB` with `$7A40`, bank 18/1A `$8330`), rain on
`$050D` (T358 12:`$987E`); none reads `$04F1`. Readers of `$052C`/`$0532` in T358 gameplay code: only Sadzhi (09:`$BDA5`,
team 0 roster 2, T1); the others are graphics and menus.

## Machine probe (E32.b, 2026-12-18, `tests/Nes.Oracle.Tests/T358SkillProbe.cs`)
Human pad 0, object 0 (side 0, attacks right, `$57` = $42); the roster byte `$04F1+X` poked every frame; positions set by
writing `$78A0/$78C0`, `$7900/$7920` where a scenario needs it (the carrier is object 1 on the idle pad 1, given the ball by
placing it on the loose ball). PC hooks: 09:`$BD45` (rule action), `$BD7A` ($6710), `$BDA1` (`$0740` store), `$B6BC`/`$B70F`
(fixed actions), 0D:`$A03F` (skill index Y). A B or A press reaches the router 4-6 frames later (A+B pairing window).

| Skill | Input that worked | Chain on the machine (movement `$0459`, state `$0486`) | Against the model |
|---|---|---|---|
| Dodge $80 | running with the ball (state $48), double tap up: taps 3 frames, every direction released between them (gaps 3-10 frames) | fixed $24 -> A03F Y=0 -> **$2F** for ~59 frames, ball kept; without the bit $24 | confirmed. Double tap at `$7850+pad` (the original's `$057C`); a runner without the ball has state $08 only, so no $24 (B6C3 needs $50) |
| Knee $40 | jump next to the carrier, **B during the landing $02** (context 1) | rule $19 -> A03F Y=1 -> **$58** (state $80), the carrier loses the ball; without the bit $19 | condition differs from the table: running, walking or standing B at the carrier gives rule **$22** (no skill) |
| Jump volley (T1) | jump on a loose ball, then B + **left** (object 0) | rule $32, `$6710` -> $42 (bit 0 clear), `$0740` := 1 -> A03F Y=2 -> **$48 -> $49 -> $45**, landing $02. B + right gives rule $34, `$6710` bit 0 = 1, `$0740` := 0, plain $34 | confirmed without the roster bit: wind 0 only Sadzhi (`$052C` = 0, `$0532` = 2); wind 1 running jump only (a standing jump fails); wind 2 standing too. The direction is the one **towards the own goal** for object 0 (an overhead kick); the side flip by `$57` bit 5 not probed |
| Spinner $10 | keeper (control `$7800` = $0A), right + B | rule $41 -> A03F Y=3 -> **$5C**, `$0785` = 1 for 4 frames then 0; $5C -> $54 -> $52 -> $02 | confirmed; the hitbox `$73F8` and the skipped contact not probed |
| Drill $08 | running on a loose ball (context 0, on screen), B + up | rule $31 -> A03F Y=4 -> **$4A -> $4B -> $45** (airborne, state $88); without the bit $31 -> $03 | confirmed for a loose ball. At a human carrier (standing, walking or running; `$052B` bit 7 stays set) B gives $22 and A03F leaves it (no drill) |
| High jump $04 | $30 with state $40 | A03F Y=5 -> **$57** (state $C0, keeps the ball, height 39); without the bit $30 drops the ball (height 18) | substitution confirmed only with `$052A` cleared (context 0) by the probe: a human holder never gets $30 (standing A+B = **$0E**, running A+B = **$10**, context 2). AI carriers order $30 (03:Carrier) |
| Krutyshka $02 | running at the carrier, A+B at dx < $28 | rule $30 -> **$5B** (state $88) ~83 frames, takes the ball and shoots (ball movement $05); without the bit $30 | confirmed (one carrier on the ground; 9EBF did nothing visible) |
| Lightning $01 | - | not probed (optional) | - |

**The shot from the ball.** A holder standing: A+B = rule $0E (the ball goes straight up, ball movement $0A, the player
stays on the ground ~16 frames); B or A afterwards = $07 / $0D, the ball already above. A jump onto the loose ball (airborne
pickup, state $C0 in movement $30): B = **$37** (ball movement $14), A = **$39** (ball $04), then $45; A+B there does
nothing. Both are the developer's "shot from the ball" chains (E32.h check below); controls: docs/SKILLS.ru.md.

**Step-for-step check against the T358 machine (E32.h, 2026-12-18; probe scenarios `step-*` in T358SkillProbe, Core
BallShotFromTheBallTests).** The machine runs one field step every 4 frames (router entry 09:B4C9 counted: 12 calls a step; the
coarse CPU timing, not the hack's speed), so the pads were held per step and compared with Core steps. Same actions in Core (both
skill modes) and T358 for: holder standing A+B = $0E, ball $0A to height 68, team flag cleared, player on the ground; then B in reach
(step 26) = $07 and the shot (ball 5); A at 28 = $0D (juggle; with a direction a pass); B with forward held = walk $20 first, then
$07. Holder A+B + up (or up-right) = $30 with the ball (state $C0), B = **$37** (ball $14), B + forward = **$38**, A = **$39** (ball 4),
A held with a direction = the held-pass shot (ball $85). A+B + forward = the lob $10. Loose ball at the feet: A+B = $30 with the
airborne pickup (state $C0, `$052A` = $80 at the next step), then the same $37 / $38 / $39 / $85. Walking with the ball, then A+B:
the same rules (lob / lift / jump). No Core difference was found; the developer's "the ball does not rise" fits the lift (the ball
rises alone, an immediate B or A kicks the air in T358 and the original, and E32.g's 8-frame buffer dropped it in Hack). E32.h: the
Hack buffer now waits for the whole lift, so "A+B, then at once B" kicks the falling ball (step 30, shot at 32).

**E32.j (Hack only, supersedes E32.i).** Core distinguishes an airborne pickup on ascent (ball at feet after
landing, state $40) from landing on a rolling ball on descent. ClassicBallContact.FieldPlayer sets movement $02
and ball $12 on descent. Ball8E21 changes $12 to $11 after landing. UpdateBallState adds $10 to the owner, and
ClassicFieldMotion.AttachHeight puts the player above the ball. State $50 is the stand or walk, $58 the run.
See BallShotStandingTests for a pad-only setup from kickoff. E32.i exercised only $40 and misidentified it.
In Hack the stand now routes directly to $37 (neutral B), $38 (aimed B) or $39 (A), all with their own hop.
At pass launch A still down selects $85, using the ordinary presets and the facing direction by default.
These are developer-requested controls. No T358 comparison is implied for them.

**Frame windows (E32.g, Core with the ROM, object 0 holding the ball standing; tasks/E32-t358-skills/g-ball-shot-window/NOTES.md).**
Lift ($0E, A+B alone): the player is in $0E for steps 0-3, the ball peaks at height $44 (step 16) and lands at step 34. The kick
$07 meets the ball only when it starts at steps 27-34 (falling, height $28..$00): with the 2-frame A/B window a B tap has to come at
steps 25-32 (8 frames); earlier B kicks the air ($07 for 8 steps). The pass $0D meets it from step 29 (and a juggle at 25-26).
Jump with the ball ($30, A+B with up/down): in the air B/A are raw presses (04:B5CF), so any new press at steps 1-15 gives
$37/$39 at once; B still held from the A+B never gives an edge (nothing happens). Both buttons must be within 2 frames
(07:FBA9) or the lone one fires first: A 3 frames before B = the pass $0A at step 2.

## Open
- T1: the flip by `$57` bit 5 (second half?) for odd objects. T2: an AI dribbler's ball between touches (flags clear,
  `own` kept) should give context 0 and the drill; not probed. T3: the `$73F8` hitbox effect. T4: 9EBF for a $5B jumper.
- High jump: the human route to $30 with the ball (context 0/1 with state $40), if any. Lightning ($01) not run on the machine.

## Developer answers after the probe (2026-12-18)
- Knee $40: done as the probe found (B at landing after a jump near the carrier) — confirmed.
- High jump $04: A+B **with a diagonal** while holding the ball. Fits the pad rules: in context 2 the A+B rule with
  up/down held (rule 1, checked before left/right) is $30 -> skill $57; A+B with only left/right is $10 (lob), alone $0E.
- Drill $08: done in several ways, not only on a loose ball, for every owner of the bit. Fits T358's reduced table:
  $31 -> $4A (B with a direction, running, loose-ball rules) and $42 -> $4E (A in the air when the other team has the ball).
