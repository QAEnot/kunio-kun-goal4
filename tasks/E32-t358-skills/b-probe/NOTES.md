# E32.b notes (2026-12-18)

Files: `tests/Nes.Oracle.Tests/T358SkillProbe.cs` (skipped unless `KUNIO_T358_SKILL_PROBE=<out dir>`; regex filter
`KUNIO_T358_SKILL_PROBE_ONLY`; one `skill-<name>.txt` per scenario, ~15 s each); `research/notes/T358-SKILLS.md`
(section "Machine probe", registry cells, T5 renamed to lightning protection, weather/hardcode paragraph from the main
session, Open).

Confirmed on T358Machine (chains `$0459`, rule/fixed actions by PC hooks, A03F Y):
- Dodge $80: double tap up (all directions released between taps) while running **with the ball** (state $48) -> fixed
  $24 -> $2F ~59 frames, ball kept. Double tap lives at `$7850+pad`. A runner without the ball (state $08) never gets $24.
- Knee $40: rule $19 only for B in the landing crouch $02 after a jump (context 1) -> $58. Running/walking/standing B at the
  carrier = $22 (no skill). **Differs from the registry wording "B while running".**
- Jump volley (T1): no roster bit; air B + the direction towards the own goal (Left for object 0): `$6710` bit 0 clear,
  `$0740` = 1, $32 -> $48 -> $49 -> $45. Wind 0: Sadzhi only (`$052C` = 0, `$0532` = 2); wind 1: running jump only; wind 2:
  standing too. B + Right -> $34, flag 0, no skill.
- Spinner $10: keeper right + B: $41 -> $5C, `$0785` = 1 for 4 frames; $5C -> $54 -> $52 -> $02.
- Drill $08: loose ball, running, B + up -> rule $31 -> $4A -> $4B -> $45 (base: $31 -> $03). Human carrier (any gait)
  keeps `$052B` bit 7 -> B = $22 -> no drill in T358.
- High jump $04: $30 with state $40 -> $57 (height 39 vs 18, keeps the ball) - only reached with `$052A` cleared by the
  probe; a human holder gets $0E (standing A+B, ball straight up) or $10 (running A+B, lob).
- Krutyshka $02: A+B running at the carrier -> $5B ~83 frames, takes the ball and shoots (ball movement $05).
- Shot from the ball: holder A+B = $0E lift, then B/A = $07/$0D; airborne pickup of a loose ball (state $C0): B = $37
  (ball $14), A = $39 (ball $04); A+B nothing.
- Press latency: B or A reaches the router 4-6 frames after the press.

Hypotheses / open: which mechanic is "stand on the ball" (ask the developer); AI dribbler's ball as context 0 (drill vs AI
carriers); `$73F8` hitbox; `$57` bit 5 flip; human route to $57; lightning $01 not run.

Handoff E32.c/d (port and test exactly):
1. Dodge: $24 needs state $08 and ($50 != 0) + double tap of up/down with a full release; $24 -> $2F by bit $80.
2. Knee: $19 only from movement $02 (landing) + B in context 1; $19 -> $58 by bit $40. No knee from running.
3. Jump volley: T358 mode ignores bit $20; `$BD45` gate (actions $32-$35/$42/$3B; wind 0 Sadzhi / 1 running / 2 any;
   pad left/right alone; `(obj ^ pad) & 1 == 0` with `$57` bit 5 flip; airborne) -> $32/$34 + `$0740`; A09B: $32 -> $48,
   $34 -> $4C, clears the flag. Bots never.
4. Spinner: $41 -> $5C sets `$0785` = 1, cleared after 4 frames; contact skip while set.
5. Drill: T358 keeps only $31 -> $4A and $42 -> $4E (state $08); $31 from loose-ball B + up/down when `$7A40` on screen.
6. High jump: $30 + state $40 -> $57 (unchanged); Krutyshka: T4 conditions, $5B, one-touch shot.
Tests to add: per skill, a scripted Core scenario reproducing the chains above (movement numbers and durations: $2F ~59,
$58, $48->$49->$45, `$0785` 4 frames, $4A->$4B->$45, $57 height 39, $5B ~83).

Tests: probe runs (env set) 44 scenarios over 5 batches, all passed; default run skipped.
