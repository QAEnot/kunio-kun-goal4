# Match startup survey вЂ” 2026-11-18 (E3.1.a)

Evidence: the user's unmodified Japanese ROM, SHA-256
`39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`,
direct disassembly, existing literal Core ports, and three independent cold-boot
probes in Mesen 2.1.1 / `137ae7ce3bf3f539d007e2c4ef3cb3b6c97672a1`.
Annotated third-party listings were absent. Source banks 00вЂ“06 are 16 KiB
windows at $8000; 07 is fixed at $C000. No ROM, RAM snapshot or asset is included.

## Target boundary

The target is **entry to 07:C478 with $58=0, $59=0, $058B nonnegative**,
before its first instruction. It is not entry to active play ($59=2), nor the
end of kickoff initialization. On this entry, formation positions and pad-slot
mapping have not yet been rebuilt by the first match step. That step dispatches
07:C539, then field setup 07:CF93 and 07:C326 в†’ 00:BB13 among its leaves.
`ClassicKickoffSetup` must not be run prematurely when comparing this boundary.

## Confirmed menu-only route

The probe holds P1 A+Start for the first eight of every 120 NES frames and
releases otherwise; P2 is neutral. It uses power-on, no savestate, no RAM or
ROM interventions. This is one menu-reachable reference, not a translation of
all modes. Three complete runs (`default-d`, `default-e`, `default-f`) independently gave:

| Frame | Caller / routine | Confirmed action |
| --- | --- | --- |
| 490 | 05:86B3 | Menu roster/condition/tactics defaults |
| 491 | 05:B3D8 в†’ BB47 в†’ B9C4 в†’ BB66 | Initial score/half/environment setup |
| 610 | 05:BB47 в†’ B9C4 в†’ BB66 again | Opponent selection causes another setup; calling reset once at an arbitrary earlier point is insufficient |
| 731/735 | screen 2, sub-screen 4/$84 в†’ 05:8FF9 | Final composition/confirmation menu |
| 840 | 05:906E в†’ 9090 в†’ 924D | Accepted confirmation: $05D1 from roster, selection index $44; sound $33 |
| 840вЂ“850 | 05:9277 в†’ C044 в†’ 07:D047; 927A в†’ C04A в†’ 07:D062 | Fade out; NMI/sound continue while the CPU waits |
| 850 | 05:927D..9298 в†’ 929B | Selection table 05:92BF gives zero: return to match |
| 850 | 05:929B в†’ C07D в†’ 07:C335 в†’ 00:AE83 в†’ BF06 | Update all twelve persistent conditions, including RNG calls |
| 850 | 05:929E..92A5 | $05CC, $58, $59 become zero |
| 850 | 05:92A7 в†’ BB84 | Derive field, clock, control flags, CPU formations/tactics and AI orders |
| 850 | 05:92AA в†’ 800F в†’ C050 в†’ 07:C344, far $1F в†’ 01:BC12 | Derive both teams' stats and roles |
| 850 | 05:92AD в†’ 92BE в†’ 9093 в†’ 90A9 | **The old menu still draws once after changing the screen bytes** |
| 850 | 05:90A9..90C6 | Cursor 822A/828D; sprite order C065в†’EB8C; figures 9194; 8014в†’far $14 visibility |
| 850 | 05:807A в†’ far-call return в†’ 07:C4BA | Return from menu dispatch |
| 850вЂ“851 | 07:C4C3..C4D8 | Wait for NMI progress; update maximum timing byte $52 if appropriate |
| 851 | 07:C478, screen 0/sub 0 | First kickoff-step entry; probe stops before execution |

The normal main-loop prefix (C478..C4A0) already ran for the last **menu**
step: it polled pads, incremented $0300, advanced RNG and set $5A. Returning to
screen zero does not rerun this prefix until the next step. Preserve this
distinction in both the factory contract and E3.4 captures.

Observed reference inputs at the target: mode $81, one human, teams $00/$C1,
rain/wind $0494=$11, packed weather $0495=$04, ground $05FB=$01 and half $0559=0.
These are observations of this menu path, not new production defaults.

## Other confirmed static routes

05:97C3 is an **options-menu exit**, not the universal match-start entry:
fade D047/D062; mask $05F2 to its low nibble; BB47; BB84; far $1F; music
$055A from 05:A6D1[$0529]; then bit 6 of $57 chooses $59=3 (keeping $58) or
$58=0/$59=0. It skips the normal 929B condition call. The bit-6 branch may
return to another menu, so a factory must not claim it is already at kickoff.

05:924D also supports a negative selection-table entry which passes the menu
to team 1 once ($05CC=1 and $59 bit 7 cleared); that team's later confirmation
can take 929B. Disabled entries return after a sound. Positive entries open
other submenus. These branches are statically identified; the three cold-boot
probes dynamically establish only the zero-entry route above. E3.4 must expand
coverage to other teams, weather and two humans through actual menu inputs.
The B6 RAM-intervention recordings are useful experiments but are not substitutes
for those E3.4 menu-only references.

## RAM initialization and inherited state

The following lists direct simulation writes plus the scratch they require;
stack/interrupt/presentation effects are separately accounted for below.

| Routine | Initialized or modified RAM / constraints |
| --- | --- |
| 05:86B3..86F4 | $052A/B=0; interleaved roster $0532..053D gets 0..5 per team; bit-7 mode swaps team-0 slots $0538/$053A to 4/3; $054A=$FF; $05D5..05E0 and $0650..065B=8; tactics $05D3/4=$55. 86F5..8711 then sets menu $58/$59 by family. |
| 05:BB47..BB79 | $05F1, $052E/F, $0559, $052A/B=0. Calls B9C4 for high mode zero or bit 7. $0603 is table-selected from rain low nibble and the sign of a fresh RNG result. Writes RNG $45/$46 and scratch $0C. |
| 05:B9C4..BA8D | Field/background $0529; environment $0494/$0495/$05FB; scratch $1C/$1D/$2C/$2D; RNG $0C/$45/$46 at actual JSR C005 sites. Ground 2 clears rain low nibble; other grounds derive wetness through tables. **BA60 is LDA $C005, not JSR $C005**: it reads the fixed-ROM byte at the jump stub. Preserve that instruction literally instead of adding an invented random draw. |
| 05:924D..9277 | $05D1, $44; sound-request state, bank/far-call scratch; fade $05B2..05B6 and sound/NMI state while waiting. |
| 00:BF06 via 07:C335 | $05D5..05E0 low nibble updated by per-player rules, not reset to 8; scratch $0C/$0D/$1C/$1D; RNG $45/$46; wrapper bank shadow $4E. Observed $4E=6 on return matches the existing Core port. |
| 05:929E..92A5 | $05CC=$58=$59=0. |
| 05:BB84..BCC7 | $05F1 puddle selector; conditional wetness/ground normalization $05FB; $05F2..05F4/$05E5 field record; clock $05BE..05C0=0/$05C1=2; $0650..065B control bit 7; $06FC; keeper flags $068C/D; CPU team formations $0530/31 and tactics $05D3/4; $0668..0673 AI orders; scratch $1C/$2C/$2D and conditional RNG effects. Initial half=0 does not grow wetness. |
| 01:BC12..BCFB, far $1F | $04D7..04E2 speed, $04E4..04EF HP, $04F1..04FC skill, $04FD..0508 defence, $0650..065B condition and role bits; scratch $1C/$1D/$2C/$2D/$43 plus wrapper $4E/$F6/$F7. Roster/formation/conditions are inputs; do not substitute arbitrary constants. |
| 05:90A9 display tail | Cursor object 0, figures 1/3, visibility/order and animation scratch. Full observed write-address set is listed below, not classified wholesale as interrupt-only. |
| 07:C4C3..C4D8 | Timing $52 can change; NMI changes $51 and other interrupt state while waiting. |

Existing Core routines cover condition update, field/control setup, stats,
kickoff setup and most terminal menu rendering. The missing initial reset and
environment/defaults orchestration should call or compose these verified ports.

### Complete observed write-address inventory

From acceptance at 05:924D (frame 840) up to the target (851), each run logged
3,802 RAM bus writes to **337 distinct bytes**. The checker reconstructs all
2 KiB at **17 boundaries**, including bytes written with their existing value.
The exact union below includes main-thread, nested sound and NMI writes; it is
not a set of newly initialized simulation defaults:

```text
$0000-$0003 $000C-$000D $001B-$001D $001F $002B-$0033 $0043-$0046
$004C $004E $0051 $0058-$0059 $0074-$0075 $0077 $0088 $008A $0097
$00A1-$00A3 $00C1-$00C3 $00D9-$00EB $00F4-$00F7 $01DB-$01FF
$0314 $0327 $034D $0360 $0386 $0399 $03AF-$03B0 $03B2
$03C2-$03C3 $03C5 $03D5-$03D6 $03D8 $04D7-$04E2 $04E4-$04EF
$04F1-$0508 $0531 $05B2-$05B6 $05BE-$05C1 $05CC $05D1
$05D4-$05E0 $05E5 $05F1-$05F4 $0650-$065B $0668-$0673 $068C-$068D
$0690 $0692 $06D9-$06FC $0704 $0706 $0708 $070A $070C-$070E
$0711 $0713 $0715-$0717 $071A $071C $071E-$0721 $0723 $0725
$0727-$072A $072C $072E $0730-$0733 $0735 $0737 $0739-$073B
$073E $0747 $0750 $0755 $0759 $0762 $0786 $078B $078D
$0793 $0795-$0798 $07A6-$07A7 $07AC-$07B2 $07B9-$07BB $07C1
$07C3-$07C9 $07CB-$07CC $07D5-$07D8 $07DD $07E2 $07E5-$07E6 $07FF
```

The private JSON report gives the exact set for each boundary interval. After
stats return, the display interval specifically writes:

```text
$000C-$000D $001C-$001D $001F $002B-$0033 $004E $0074-$0075 $0077
$0088 $008A $0097 $00A1-$00A3 $00C1-$00C3 $00D9-$00EB $00F4-$00F7
$01ED-$01F6 $0314 $0327 $034D $0360 $0386 $0399
$03AF-$03B0 $03B2 $03C2-$03C3 $03C5 $03D5-$03D6 $03D8
```

Everything outside the 337-byte union is **inherited**, rather than initialized
by this transition. Important nonzero examples include pad state $04/$08,
logic counter $0300, menu animation/movement bytes, $5A, weather $0494/95,
roster, team IDs, $054A, music $055A and rain parameter $0603. Their origins
precede the last confirmation. Even the complete matching of three zero-power-RAM
Mesen boots does not justify a production RAM literal or arbitrary zero fill.

RESET 07:FDED..FE0B selects initial $45/$46 using old RAM and OR $25, then
C3D4 sets up the runtime: EF0A clears zero page $57..$F8, ED39 clears pages
$02..$07 and $0100..$017F (with $0588 preserved by the caller). RNG is then
advanced during menus and condition setup. A deterministic factory needs an
explicit seed/initialization profile and a documented relation to the reference
menu path; teams/weather alone do not determine all 2 KiB.

## Porting decomposition and integration contract

E3.3.a defaults, .b table-driven environment, .c reset/rain, .d final gameplay
transition, .g terminal menu tail, .e inherited-state/seed profile survey,
and .f state builder are separate cards with disjoint implementation/test files.
The blocked E3.3.0 placeholder is removed. Each card is at most 60 minutes;
split any newly discovered larger work rather than invent initial values.

E3.2 owns options validation and the `ClassicMatch.NewMatch` entry point. Until
the builder/profile is verified, that method may explicitly reject unsupported
initialization. E3.4 must test this exact pre-step boundary, include meaningful
scratch/inherited bytes, and justify any interrupt-domain mask. Excluding the
display tail's writes just because they came from a renderer would hide real
differences. Full-match completion still belongs to E1/E3.5, not this survey.

## Reproduction, validation and limits

From the repository root, run the task's `Invoke-StartProbe.ps1 -Mesen <pinned-exe>
-Stem <fresh-name>` twice, then `verify_start.py --probes <name1> <name2>
--report research/traces/start-survey/report.json`. Private results stay ignored.
The runner checks exact emulator version and ROM hash and prevents overwriting
existing evidence. `verify_start.py` also checks 36 startup instruction anchors.
The write callback's PC is the emulator's PC **at the write callback**, which can
already point after the store; use the anchors/disassembly for instruction sites.

Confirmed dynamically: only the specified normal zero-selection route and its
complete write inventory. Static branch analysis covers alternate menu exits;
it does not prove every option combination or all 16 team families reachable.
Unresolved: exact canonical inherited-state profile for a ROM-independent menu
skip, seed correspondence across different menu paths, and additional mode-specific
startup branches. These are explicit follow-ups, not assumed gameplay formulas.


## Implementation checkpoint - E3.3.b/c (2026-11-18)

`ClassicStartEnvironment.Initialize` ports 05:B9C4..BA8D, including the
literal fixed-ROM read at BA60 and the ground-2 rain/wetness branch.
`ClassicStartReset.Initialize` ports 05:BB47..BB79 and composes environment
selection only on the original mode branch. It always derives $0603 from
the runtime BB7A table with a fresh RNG sign. Neither routine defines the
number or timing of menu calls.

New ROM differential acceptance: 24,000 environment calls and 25,856 reset
calls, including 1,280 repeated resets; no rejected cases or RAM mismatches.
All non-stack RAM and scratch are compared. Reset input coverage includes
all mode bytes, rain 0..4 and seeded randomized RAM/registers. Full startup
still requires E3.3.d/e/g, E3.2 and the E3.3.f builder, then E3.4 acceptance.
See task NOTES for exact scope and validation.


## Implementation checkpoint - E3.2 / E3.3.d/e/g (2026-11-19)

The normal 929B transition and 90A9 terminal display now have separate Core
entry points and full-call differential tests (12,000 each, no rejects).
ClassicMatchOptions validates menu-domain inputs; NewMatch remains explicitly
guarded until the inherited profile and builder are verified.

New read-only pinned power-on probes validate 2,048 last-write origins and
reconstruct RNG from reset seed with 616 calls. They observe 607 menu steps.
The $0300 counter additionally receives clears from 02:AE49 and 02:AC4B;
its value cannot be inferred from step count alone. Native title and initial
menus remain missing, so these observations are not a complete production
initialization profile or justification for copying a private RAM endpoint.
E3.3.e is split into native-path inventory and profile acceptance; E3.3.f
now explicitly waits for both. E3.4 multi-option factory acceptance and E3.5
server play remain open. See the task NOTES for exact private evidence.
