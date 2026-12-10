# E7.d notes

## Result
`research/notes/SHOT_DATA.md`: every shot runs one handler; a super is table data only: choice (zone/height, team's or
character's super), chain (next id, subtype, wait), physics per subtype (scale, vertical speed), timer (fixed or distance),
ball-frame script. Behaviour tied to values (subtype 3 no clamp, subtype classes in duels, super 3 → $10 after a bounce).
Proposal: pick existing supers (safe) and compose new supers as phases in a per-match super table numbered after $30;
classic rows are never edited in place. Preview design: run `ClassicShot.RunHandler` on a scratch match.

## Verification
All super-id reads of Core (`$050F`, `$0510`, `$04C9` outside ClassicShot.cs) checked: only §2's cases. Ids: original 0-$2B
(chain table length), T358 $2C, $2E, $2F, $30 (T358-SUPERS.md). A per-id listing of chain values is ROM data: the editor
shows it from the pack at run time instead of the note.

## Questions to the developer
1. New supers composed of phases (own speeds, heights, durations, ball frames) — wanted in the first version, or only picking
   existing supers first?
2. Names of the supers (for the editor's list), if you have them.

## Handoff
E7.h (format) can now be written in full: team record fields (TEAM_DATA.md §3) + super fields (SHOT_DATA.md §3).
