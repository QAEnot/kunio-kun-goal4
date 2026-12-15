# E27.e notes

## Files
- `docs/CONTENT_PACKS.md` §3.6: "Custom supers (format 2)" replaces the deferral note.
- `research/notes/SHOT_DATA.md` §6: every Core read of the super tables, and how a custom id is served.
- Cards E27.f-i refined (goal, context, steps, verify).

## Survey (confirmed in code)
- All super table reads are in `ClassicShot` (`ChooseSuper`, `SuperPhysics`, `NextSuper`, `Animate`) plus `TeamRecord`'s per-character
  super; literal id tests: 3 (rebound → $10), $1E (`$0525`), `< 3` (generic power), `& $7F != 0` (`Aim`).
- `$050F` is a 7-bit id with bit 7 = started: custom ids $31-$7E (78 a match; 12 supers × 6 phases = 72 at most).
- Physics and timer are read by the current subtype (`$0510`), not by id; the start sound by id class (0 / 1-3 / 4+).
- The ball script runs through `ClassicAnimationScript.Run` from a ROM pointer (commands: frame, `$FE` loop, `$FC` jump, `$FF` end,
  `$F0` ball request, `$F1` sound, `$F2` match script): a custom script needs a non-ROM source (E27.f).

## My decisions (to report; the developer may change them)
1. A phase's `class` (0-9) is the subtype Core writes to `$0510`, so the original's behaviour tied to subtypes stays (duel classes,
   speed clamp); speed scale, vertical speed and timer are the phase's own bytes.
2. Format 2 scripts have frame steps and a loop only: no sounds (`$F1`) and no match scripts (`$F2`, e.g. a keeper knocked down); the
   start sound is that of ids from 4.
3. Own ball art: an indexed PNG in the exported sheet's layout, own RGB colours (up to 15), read by the loader directly (presentation
   hash). The classic 4:3 game never shows custom teams, so the NES palette limit does not apply.
4. At most 6 phases per super; ids are allocated per match.

## Open for the developer
- Should custom supers be able to knock the keeper down or play sounds (the `$F1/$F2` commands)? Not in format 2 unless asked.
