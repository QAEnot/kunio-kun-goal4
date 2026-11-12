# Kickoff input routing — 2026-11-12

## Scope

This note preserves the initial B3 input checkpoint. The later implementation
of player actions, animation effects and full `AB0B/AB52` is documented in
[PLAYER_BALL_ACTIONS.md](PLAYER_BALL_ACTIONS.md).

First verified B3 increment: `ClassicKickoffInput.Route` ports the complete
`04:B850..B8A7` routine. `ClassicInputDispatcher.Route` ports its caller
`04:B4B2..B4C8`: `$5C & 1` selects kickoff; otherwise it routes pads 0..3
through the already verified `ClassicPadRouter`. These consume post-sampling
hold/press bytes. They do not execute a pass, shot or whole match step.

`ClassicActionTransition.ApplyBallRequest` additionally ports `06:AB2A..AB51`:
negative `$0485` is untouched; nonnegative requests read their priority nibble
from `AC4D`, compare it with fixed ball state `$0492 & $0F`, optionally assign
the movement byte at `$0459+X`, then clear the request to `$FF` even on rejection.
The weather/surface prefix at `AB0B` and ball handler execution are excluded.

All tables are read through `ClassicPrgRom` from the user's ROM. Source bank
04 maps to physical MMC3 banks 8/9. Mapped PRG offsets of these entries are
`0x134B2` and `0x13850` (file offsets include another 16 header bytes).

## Confirmed behavior

The routine tests the AND of `$0650` and `$0651`. If both have bit 7 set,
it bypasses the pad search. Otherwise it scans all four `$0568+pad` bytes
for equality with owner `$04D6`, taking the first match. With no match it
uses the same fallback as the two-negative-control case.

| Path | RAM changes |
| --- | --- |
| Matching pad, A press | `$0479+pad = $0A` |
| Matching pad, B press without A | `$0479+pad = $09` |
| Matching pad, neither A nor B, P1 Start/Select press | `$0479+pad = $0A` |
| Matching pad, none of those presses | Owner's `$04B0` angle from ROM `B8A8 + ((hold[pad] >> 2) & 3)` |
| Fallback and `$0300 & $1F == 0` | `$067E+owner = owner OR $12`; `$0479+owner = $0A` |
| Fallback on other counter values | No RAM writes |

Three asymmetries are confirmed by execution, not corrected as presumed bugs:

- Human A/B and P1 Start/Select write **by pad index**, whereas direction and
  the fallback use the owner index. Common P1/object-0 gameplay hides this.
- Start/Select come from P1 even when another pad owns the ball. A wins over
  B; B wins over this P1 check.
- The direction selector has four possible values but only three declared
  table bytes. Simultaneous Up/Down reads the adjacent opcode at `B8AB`.
  Core reads that original byte dynamically; no inferred fourth value is used.

The `$0300 & $1F` condition is a counter gate. It does not establish a
wall-clock duration or simulation rate. No CPU-register/flag parity is claimed;
the contract is RAM, including scratch and surface data outside stack writes.

## Generated verification

`ClassicKickoffInputTests` compares the full original routine with Core on
**100,000** seeded cases: human/AI gates, all press/hold byte values, pad
assignments, duplicate/no assignments, counter boundaries and owner bytes
outside the normal player domain. Standalone ROM execution has no unknown
reads. Two further **12,000-case** tests compare the full dispatcher in its
normal and kickoff branches (valid player assignments or inactive pads).

Two tests without the private ROM preserve the pad/owner discrepancy, A/B
priority, adjacent-byte lookup, P1 Start/Select behavior and fallback cadence.
Synthetic PRG fixtures contain invented values, not extracted table data.

The ball-request helper is separately compared with original `AB2A` for all
**65,536** pairs of request/state bytes, with seeded surrounding RAM and object
indices 0..12. It retains the original fixed ball-state read even for X other
than the usual ball object 12.

## Real Mesen recordings

The opt-in preparation mode `waitForKickoff=true` stops at mapped `B850`,
screen 0, `$5C` bit 0 set, P1/object 0 owning the ball, P2/keeper 10 and two
human players. The common state is frame **3400**. The supplied private FM2
is used only to navigate menus; ROM/RAM are not patched.
Savestate SHA-256:
`3dc1d7e6d64de9162c56993726ab618c8a1cc1584e9f9984cf8b4e750473cf3c`.

Four 32-frame scenarios run from that state: `field-idle`, `field-a`,
`field-b`, `field-up`, with the inherited buttons first released by the same
scenario runner as A5. Save under prefix `b3`, with explicit `-AllowKickoff`.
See [MESEN_SETUP_WINDOWS.md](MESEN_SETUP_WINDOWS.md) for reproduction.

`MesenKickoffReferenceTests` reconstructs RAM from each initial snapshot and
ordered writes, compares complete mapped `B850`, `B4B2` and `AB2A` returns against
both Core and standalone original-ROM calls, and excludes/counts interruptions
or truncation. This is an isolated-call match, not persistent ball simulation.

| Entry | Complete recorded calls |
| --- | --- |
| `04:B4B2` | 38 |
| `04:B850` | 34 |
| `06:AB2A` | 39 |

All **111** match Core and standalone ROM; four interrupt-overlapped calls
are excluded and none are truncated. Full instruction replay of the four
captures checks **1,162,026 instructions**, with zero mismatches and no
RAM/PRG/controller adoption; only PPU reads require adoption.

Observed mapped chain, not yet fully ported: A requests player action `$0A`
at frame 3406, animation `07:CF4C` requests ball action `$04` at frame 3419,
and the request is consumed at frame 3420. B requests player action `$09`
at frame 3406, ball action `$05` at 3425, consumed at 3426. Screen logic
`07:C5CD` clears `$5C` at frames 3421 and 3427 respectively. Idle and Up do
not produce these requests in this window. Bank mapping matters: apparent
owner writes at CPU `A5F6/A610` are in source bank **03**, where the original
temporarily replaces and restores `$04D6`; they do not alone prove possession
transfer. Trace evidence must distinguish these from actual ball ownership.

Validation at the input checkpoint: Release build zero warnings/errors; Core **74 passed**, Content
**23 passed**, oracle **82 passed / 1 skipped** (existing empty capture),
Python **49 passed**. Core without ROM: **31 passed / 43 skipped**.

```powershell
. ./scripts/Use-LocalDotnet.ps1
$env:KUNIO_KICKOFF_REPORT = "$PWD/research/traces/b3-kickoff-references.json"
dotnet test tests/Game.Core.Tests -c Release --filter 'FullyQualifiedName~ClassicKickoffInputTests|FullyQualifiedName~MesenKickoffReferenceTests' --logger 'console;verbosity=detailed'
```

## B3 chain after the input checkpoint

The subsequent increment ports the player handlers and animation `$F0/$F1`
below, sound initialization IDs $20..$22, full `AB0B` and possession-flag
reconstruction `AB52`. Persistent P1 state now produces and consumes the ball
request in the A/B recordings; see [PLAYER_BALL_ACTIONS.md](PLAYER_BALL_ACTIONS.md).
The counts above describe the earlier input checkpoint.

`$09` and `$0A` select player handlers `06:8296` and `06:82B0` via the B1
dispatcher. Both initialize through `9927`, select animation subtype through
`A1F7` variant 2, stop vertical/Y motion through `9B34`, and use the shared
friction/physics/animation tail. `$09` additionally calls `A00C` for team/mode
facing; `$0A` calls `8C47` for command-target facing when its control gate allows.

These handlers depend on animation effects outside B2's idle/move
subset. In fixed-bank `CEBD`, command `$F0` can set ball action `$0485`
when player state bit `$40` allows; `$F1` calls sound logic; `$F2` changes
`$5C` and restores keeper control bits from `$068C/$068D`. Ball movement has
a separate dispatcher `06:8C9D`, distinct from player dispatch `802D`.
Ball handler execution and actual owner acquisition/transfer remain open.

The static chain explains why input `$0A` alone is not proof that a complete
pass/shot is reproduced. The ordinary shot and possession mechanics remain
open; no gameplay name is assigned solely from these action numbers.

Next: ball handlers `$04/$05` and their dependencies, then ownership, ball
velocity and coordinates across a controlled pass/ordinary-shot recording.
Full scheduling and NMI/RNG timing remain B4.
