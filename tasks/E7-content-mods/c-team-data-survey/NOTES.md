# E7.c notes

## Result
`research/notes/TEAM_DATA.md`: the id's derived values (Japan `id & 3 == 0`, group `id >> 2`, opponent number `id - id/4`,
formation-forcing set {6,9,A,B,E}, `$F`), 25 team-indexed tables with row size and meaning, the 61 code reads accounted for
(24 more matches are comments), per-side `TeamRecord` design (mirror matches work), 12 screens with team art.

## Verification
Every `0x52C/0x52D` code line of `src/Game.Core` (61) is in §2/§1 or in the "not team data" list. No code changed.

## Questions to the developer
1. Series/story mode counts opponents by number 1-12 (order list, beaten-team bits, points). Do custom teams join the series
   (more opponents than 12, needs a longer progress record) or only the free modes and netplay first?
2. Group (`id >> 2`) chooses stadium/weather set, music, field background and an AI table. For a custom team: separate editable
   fields (stadium, weather odds, music, AI set), each defaulting to a classic group? (proposed)
3. Opponents in the original share one super, face set and poses per team; Japan has them per character. The record makes all
   of them per character for every team (classic teams repeat their row). Agreed?

## Handoff
E7.d next (super fields), then E7.h (format) and E7.i (Core record), cards written.
