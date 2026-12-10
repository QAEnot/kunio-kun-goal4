# E7.h notes

## Result
docs/CONTENT_PACKS.md: §3.5 team file (stable id, optional `template` copied at load time, names RU/EN in the font, behaviour
fields that replace the id tests, environment fields with a classic group as default, series points, palette sets, exactly 6
characters with the 4-byte record as named fields + `extra` bits for lossless round-trip, picked super id/power, art), §3.6
(supers are picked; kind `shot` reserved for composed supers), new §3.19 registry / hidden teams / every mode / netplay,
§3 table, §5 (teams never override), §6 (mod teams in the gameplay hash), §8 errors, §10 answered.

## Decisions (with reasons)
- `template` is a load-time copy, not a run-time base: the developer wants own behaviour; the copy keeps files small and is how
  the editor makes a new team.
- 6 characters per team: T358's teams are 6 (Japan 1/2 are two teams), the Core lines up 6 objects per side.
- Names are text in the font, not tiles: the original's name tile tables (05:BEDA, BFA2, 9313, 07:C000) have no room for new teams.
- Screen tables (VS figures, poses, victory scene, line-up screen) come with the art (E7.g), from the template until then.
- Series progress by stable id in the client save (the original's `$053E` bits hold 12 opponents).

## Verification
`python scripts/tasks.py --check`: no new warning. Every TEAM_DATA.md §3 field has a §3.5 field or is screen art (E7.g).

## Handoff
E7.i (Core TeamRecord) next; E7.j (loader, registry, client lists) card written.
