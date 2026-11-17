# Match configuration map — 2026-11-17

Scope: E3.1.b, the configuration inputs needed by E2 mode captures. Evidence is
the unmodified Japanese ROM, SHA-256
`39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
Addresses use source banks (00–06 at $8000, fixed 07 at $C000).
The private annotated listings were absent during this survey; instruction
boundaries below were checked by ROM disassembly and the existing literal Core
ports. No ROM bytes or assets are included here.

**Confirmed** means an instruction/table operation, not a translated Japanese
menu label or proof that every bit combination is a menu-reachable game mode.
This is an inventory of the candidate configuration fields and related inputs;
it is not a claim that every RAM byte affecting a match has been classified.

## Mode, teams and players

| RAM | Confirmed encoding / constraints | Menu or initialization writer | Match reader / effect |
| --- | --- | --- | --- |
| $0057 | Packed mode and difficulty. Top-nibble menu families: $80, $40, $20, $10. Difficulty setter replaces bits 0–2; several consumers use only bits 0–1. | 05:8673..8686 selects the top family using pairs at 05:8687; 05:86A0..86A9 replaces low 3 bits. | 05:BC1D..BC6D chooses human slots; 00:BB13 chooses pad mapping; 07:CA14 adds bit 5 at the tied-match series transition. |
| $005D | Human pad count, not number of players on the pitch. Menu count table at 05:8698 yields 1–4 depending on selection. Must be at least 1 for the initialization loops. | 05:8640 supplies default 1; 05:8684 writes family default; 05:8695 writes selected count. | 00:BB34..BB3C fills $0568..$056B; 05:BC5D..BC6D clears CPU flags on the selected human slots. Do not use 12 here. |
| $052C/$052D | Team ID in low nibble (16 roster pointers at 01:BD18). Bit 7 is copied to per-object control in the bit-5 path; its meaning must be read with the mode. Other top bits are also present: kickoff ORs a team-specific bit-6 flag into $052D. | 05:8854..8859 selects CPU opponent (OR $80). 05:8CC6..8CED maps two team cursors; its first six choices map to IDs 0, 11, 9, 14, 13, 7. 05:B59D/B5A2 assigns tournament teams. | 01:BC1F indexes roster by low nibble; 05:BC81 uses bit 7 for CPU formation/tactics defaults; 00:BB56 and 00:BC68..BC80 update derived flags. |
| $0530/$0531 | Formation low 2 bits, four role-table pointers at 01:BD00. Preserve higher bits: AI uses this packed field too. | 05:9D39..9D42 writes menu choice for team $05CC; 05:9858..9860 masks to low 2 bits on menu entry; 05:BC93 replaces CPU formations from 05:BD18. | 01:BC86..BCB9 derives role bits $30 of $0650..$065B; AI consumers in bank 03 also read the formation. |
| $0532..$053D | Twelve roster numbers, interleaved by team parity. Initialization assigns both teams numbers 0–5; bit-7 family changes the order of two team-0 numbers. A number is a roster-table index, not an object index. | 05:86B3..86D6 initializes; 05:9D43..9D58 maps selection through 05:9F2E and writes the selected slot. | 01:BC2A..BC83 loads HP, speed, defence and skill; 05:BD38 assigns faces. Arbitrary values can read beyond a roster record. |
| $05D3/$05D4 | Packed per-team tactics. Initialized to $55; not the player-count byte. | 05:86ED..86F2 defaults; 05:BC8A..BC8D loads CPU-team defaults from 05:BD18. | Bank-03 AI orders test pairs of bits, e.g. `ClassicAiOrders.Carrier` and `ClassicAiTeam`. Full menu translation is unresolved. |
| $05D5..$05E0 | Twelve persistent condition bytes. Initial value 8; low nibble is condition, high bits modify speed/skill/HP. | 05:86DE..86EB initializes; condition menu writes include 05:AF89 and 05:B06F; 07:CA00..CA0F stores team-0 runtime low nibbles on half-time return. | 01:BC2E..BC49 uses conditions only for team 0, team ID 0, mode bit 7. High bit sets speed flag, bit 6 sets skill flag, bits $30 select HP adjustment (01:BCBA..BCFB). |
| $0650..$065B | Derived per-object packed control: bit 7 blocks direct pad processing; bits $30 are formation role; low nibble is condition. This is not an independent menu option. | 05:86E5 initializes; 05:BC3C..BC67 establishes CPU/human flags; 01:BC65/BCAD sets conditions/roles; 00:BC7C overwrites bit 7 in the bit-5 series. | Pad router and AI read different bits; see [CONTROL_MODEL.md](CONTROL_MODEL.md). Do not infer universal ownership solely from the team byte. |
| $0568..$056B | Derived four-pad object mapping; $FF means unused. Family bit 7 starts with objects 0 and 10; the other family rows use 0, 1, 10, 11. Only $5D entries are active. | 00:BB13..BB3C, table 00:BDB9; series also rewrites entries at 00:BC2C..BC66. | `ClassicPadRouter`, kickoff input and marker code. |
| $058B | Demo/presentation flags, not difficulty: negative selects demo processing; bit 6 also gates sound. | 02:AC11..AC16 sets $80 for attract gameplay; 02:AC53..AC5D chooses $40/$80 on another presentation path. | 07:C4DB demo branch; 07:C2E4 sound gate. Keep 0 for a normal match capture; see E2.2 survey for lifecycle. |

High-mode semantics confirmed by behavior: bit 5 runs the separate alternating
shot series (00:BBE7..BCA7); bit 6 changes menu/half-time paths (05:97E5 and
`ClassicHalfTimeMenu`); bit 7 changes team-0 condition handling and pad layout.
Names such as “PK”, “mini battle”, “campaign” remain working labels pending menu
recordings. A high-nibble-zero CPU/demo-like configuration is also consumed by
the ROM; it is not equivalent to the normal menu $80 family with one human.

## Weather, ground and field

| RAM | Confirmed encoding / constraints | Menu or initialization writer | Match reader / effect |
| --- | --- | --- | --- |
| $0494 | Rain in low nibble, wind option in high nibble. Rain bit 2 selects an alternate random rain path; low bits control ordinary rain timing. Wind $00 disables ordinary wind, $10/$20/$30 select strength ranges, values >= $40 use the intermittent path. | 05:9632..9645 replaces rain; 05:9648..965F replaces wind. 05:B9FE/BA12/BA3A randomize or normalize it at match setup. | 03:BB0C..BC3D (`ClassicMatchClock.ChooseWeather`); 05:BB95..BBB8 grows wetness between halves; 05:BB66..BB79 initializes $0603 rain timing. |
| $0495 | Three two-bit options in bits $03, $0C, $30. Low pair affects wind direction; bits $30 gate a separate weather effect. | Setters 05:9662..9675, 05:9678..968D, 05:9690..96A7; random setup 05:BA01/BA26. | 03:BBB2..BBE9 consumes low pair; 03:BC4F onward consumes $30. Names of the middle pair and all menu labels need verification. |
| $05FB | Ground in low 2 bits. Menu wetness choices map to $00/$10/$40/$50 in high nibble. Ground 2 forcibly resets the entire byte to 2. Intermediate wetness levels can result from play/half transitions. | 05:960C..9617 replaces ground using menu cursor; 05:961A..962B maps wetness via 05:962E; 05:B9F9/BA59 randomizes; 05:BBB8/BBC9 normalizes. | 05:BB84 derives field records; `ClassicTerrain.UpdateSurface`, crowd/field rendering and ball/player physics consume derived surface state. Ground names remain untranslated. |
| $05F1 | Derived random puddle-pattern selector. Zero for wetness 0/$50 or ground 2; otherwise gets RNG byte. | 05:BBBB..BBDA. | Puddle/field data selection. Do not treat it as a user option or copy from an unrelated state. |
| $05F2/$05F3/$05F4/$05E5 | Derived four-byte field record: background bank, field-data bank, surface/colour selector, puddle-map selector (functional names from ports, not validated menu text). | 05:BBE4..BC0A loads the pointer at 05:BCC8 indexed by ground, then record offset wetness/4. | 07:C59A setup, `ClassicTerrain`, `ClassicCrowdSetup`. Must be regenerated from $05FB rather than poked independently. |
| $0529 | Field/background choice: low 2 bits of menu choice. | 05:9601..9609; random setup 05:B9CC..B9CF. | 05:97DA..97E0 maps it to $055A via 05:A6D1. |
| $0603 | Derived rain activation parameter. Selected at setup from 05:BB7A using twice the rain low nibble plus one random sign bit. | 05:BB66..BB79. | 03:BB2C..BB3D. Changing only $0494 after setup leaves a stale rain parameter. |

`$0559` is the half counter and `$05BE..$05C1` the runtime clock, not independent
weather options: initial setup zeroes the half counter and establishes a 2:00
clock. `$055B` selects kickoff positioning through 00:BDE8; its full menu
lifecycle has not been recovered in this survey. Match configuration APIs must
not expose unexplained scratch or presentation bytes as verified options.

## Safe capture initialization

One confirmed configuration-exit chain (bank 05; **not a universal startup
entry point**):

1. `97C3` finishes menu setup and calls `BB47` at `97D1`.
2. `BB47` clears scores, half counter and kickoff flags. `BB5B..BB65` calls
   `B9C4` for high-mode zero or bit-7 families, overwriting weather and ground.
3. **`BB66` is a weather capture poke point**, after random option generation
   and before rain timing is initialized. A recorder must check that source
   bank 05 is mapped and distinguish startup from later invocations.
4. Returning to `97D4`, `BB84` derives field/puddle/control state. `97D7` calls
   `800F` → far $1F → `01:BC12` to rebuild both teams' player stats and roles.
5. `97E5..97F1` selects the next screen; kickoff subsequently rebuilds object
   mapping, palette, faces, positions and camera.

Another startup route calls `BB47` at **05:B3D8**, before team selection, and
later calls `BB84` at **05:92A7**, then far $1F at `92AA`. The coordinator's
headless menu experiment reached these routines without reaching 97C3 in its
2500-frame window. Therefore a recorder waiting exclusively for 97C3 is not
sufficient. On this route, early team pokes at BB66 can be overwritten by the
subsequent team menu. Apply mode/count before the first BB47, weather at BB66,
and reapply team/roster/formation inputs before the pre-game BB84, while keeping
the normal setup calls. BB84 also runs after half-time: gate interventions to
the startup phase and log each actual intervention.

A controlled experimental configuration may replace the input fields, but
only after checking this ordering. Record all changes and distinguish
**RAM-configured experiments** from menu-reachable recordings. Keep a baseline
produced by the menus. Initial roster 0–5 is a safe known menu default; do not
invent roster numbers. Preserve the actual menu mode if the aim is to validate
the menu-selected configuration.

The later hook `97D4` is sufficient for teams/ground/control but **not** by
itself for weather because $0603 has already been derived. A loaded A5 match
state is too late to change only a team ID: stats, roles, graphics and kickoff
state would describe the old team. This survey confirms the instruction
ordering; headless Mesen captures must establish that each chosen mode actually
reaches and plays its intended path.

## Reproduction and limits

Run `python tasks/E3-match-start/E3.1-survey/b-options-map/verify_options.py`.
It validates the private ROM hash, documented instruction boundaries, the
initialization call chain and semantic table constraints without exporting ROM
data. The existing ROM differential tests for `ClassicHalfTimeTests` cover
field/control/team setup independently of this static survey.

Unresolved: complete Japanese menu labels, every packed tactics/weather bit,
every mode/difficulty combination, full initial menu navigation, and whether
all 16 roster families are selectable in each mode. None is assumed by E2
capture generation. The annotated source being absent prevents a literal
label-based grep; this map uses direct ROM evidence instead.
