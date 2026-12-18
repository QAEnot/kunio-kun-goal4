# E32.a notes (2026-12-18)

Files: `research/notes/T358-SKILLS.md` (section "T358 patches" T1-T5, registry column, Open).

Confirmed (static, disassembly with `research/tools/t358_dis.py`, byte searches of the 2 MiB PRG):
- T1 Jump volley: bit $20 no longer needed (A03F falls through for Y = 2); flag `$0740+X` set only by the human pad path
  (09:`$BD25` hook of the router store 04:B721 -> `$BD45`); without wind only Sadzhi (T358 id 0, roster 2, hard-coded);
  bots never. 3D:`$6EE0` copy is dead code.
- T2 Drill: $31 from the loose-ball B rules (08:`$8820`, on-screen flag `$7A40`), then A03F Y = 4 -> $4A with state $08.
- T3 Spinner: `$0785` = 1 skips the keeper's ball contact for its frame, then a custom hitbox 3D:`$73F8` when facing `$73F4[side]`.
- T4 Krutyshka: owner check removed, launch 1 then 4, LandOnTeammate (9EBF) every frame, no team facing.
- T5 No slip ($01): never set in T358.
- Side finding: T358 rule actions also store the angle from the pad (B712), unlike the original.

Hypotheses: a dribbled ball counts as loose (context 0); meaning of the `$6710` direction per side/half; effect of `$73F8`;
9EBF for a $5B jumper.

Handoff to E32.b (one probe scenario each): T1 human air B/A with left/right toward and away, wind 0/1/2, Sadzhi and another
player, a bot; T2 Mexico player running B with a direction at a dribbler and at a holder, on and off screen; T3 keeper Spinner
contact frame and hitbox; T4 Ugadzhin jump at a carrier and at a keeper with the ball; T5 weather `$0466` = 1 slip for a
player with the condition high; plus the shot from the ball (stand on it, A+B, B / A).

Tests: none (documentation only).
