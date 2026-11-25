# E3.3.e.2 notes

## Files
- `tests/Game.Core.Tests/Start/StartProfileTests.cs` (new, 3 theories × 4 routes).

## The profile (first match step, 07:C478 with $58 = $59 = 0)
Inputs: the power-on RAM, the menu route (pads per main-loop step, research/mesen/start_scenarios.lua), nothing else.
Classification of every non-stack byte outside the NMI domain of the Mesen step tests (that domain: NMI/IRQ-written
bytes — $00..$03, $0C/$0D, $F6, $4C, $4E, $51, $52, $55, $0466, $05AB, $05E4, $05E8..$05EB, $05F0, $05F5,
$05F7..$05FA, OAM page $02xx, queues $0690..$06DF, sound $07xx — written by 07:FBCB/FBDF/FC3D and their callees):
- **Power-on RAM (explicit input):** 35 zero-page bytes no code writes before the match (07:EF0A clears only part of
  the zero page): $0F..$1A, $23, $37..$39, $3C..$42, $49..$4B, $50, $54, $F9..$FF. They keep their power-on values;
  300 match steps from boundaries that differ only there agree on every other classified byte. Mesen's power-on RAM
  (all four captures) is all zeros.
- **RNG (explicit input):** the power-on RAM also seeds $45/$46 (07:FDEB..FE0B: stack-page bytes | $25). With the
  RNG state after power-on as the input, the bytes that follow it: default/other-teams 21 ($45, $46, password
  $046E..$0477 (B8A5 random), $05D6, $05DB, $05E5, $05F1..$05F4, $05FB, $0603, $0652), rain 3 ($45, $46, $0603),
  two-humans 5 ($45, $46, $05D6, $05DB, $0603).
- **Presentation (excluded, justified):** 11–13 bytes written only by the presentation leaves that the headless host
  skips (far $01 sprite order: scratch $1E..$25, $34..$36, $3A, $3B, $44, sprite count $05E3); 300 match steps
  from the headless and the ROM-presentation boundary agree on every other classified byte.
- **ROM-derived:** every other byte (constant for a route and RNG state).
- The Mesen captures equal Core with ROM-run presentation on all classified bytes (E3.4).

## Tests
- `PowerOnRamReachesOnlyUntouchedZeroPage`: 4 routes × 6 random power-on images, RNG fixed after power-on.
- `RngDependentBytes`: 4 routes × 12 RNG states, power-on fixed.
- `PresentationBytesDoNotReachTheMatch`: 4 routes, 300 match steps each.
- Core 484 passed / 9 skipped.

## Supported / unsupported
- Supported: the four routes (menu families $80, $20, $40; one/two players; teams; options-menu rain).
- Not covered by a capture: the password entry with a valid password, menu 1 difficulty bits beyond the defaults,
  the tournament path after a match (sub E tally) — the ports themselves are ROM-tested.

## Handoff
- E3.3.f: `NewMatch(options)` = Core power-on from an explicit power-on RAM (default: zeros, Mesen's) with the RNG
  state after power-on taken from the options, then a route generated from the options, to the first match step,
  with the headless host; equality with the captures except the presentation bytes above.
