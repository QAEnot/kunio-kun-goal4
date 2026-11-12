# Player ball-action handlers and animation effects — 2026-11-12

## Scope

Second B3 increment: complete player handlers `06:8296` (movement `$09`)
and `06:82B0` (`$0A`) now run in `ClassicPlayerBallAction`. They use the
original call order, RAM arithmetic and ROM tables. These are player handlers,
not ball movement handlers or proof of an entire ordinary shot.

`ClassicPlayerAnimation.AdvanceBallAction` supports the normal subtype 0..2
streams of these movements, including their `$F0/$F1` commands. The existing
idle/move entry retains its `$01/$20` contract. No extracted tables, animation
assets, floating point or Unity dependencies were added.

## Confirmed handler order

On uninitialized movement, both handlers call `9927`, subtype selector
`A1F7` variant 2 with Y=0, then `9B34` to stop Y/Z velocity and gravity.
`$09` uses `A00C` for facing from team parity/mode. `$0A` uses `8C47`:
only a negative control byte and team-command bit `$10` permit facing the
target in the command's low nibble. Values 12..15 are used literally.

The shared tail calls friction `9A7A` with profile 3, surface `A021`, height
preparation `CDCB`, integration `9B95`, height attachment `9F9B`, landing
`CD2F`, boundaries `B7BA/B8AC`, animation `A5A7`, then flip `9D29`.
Original initialization, timer and fractional-coordinate behavior is retained.

## Animation and sound boundary

`$F0` writes its argument to ball request `$0485` only when player state
bit `$40` is set. It advances animation frame index without resetting the
frame timer. `$F1` invokes sound initialization and then advances the index.
Both continue within the same call until a displayed frame or finish command.

Sound initialization is observable RAM behavior, not a no-op presentation
event. `ClassicSoundEffects.Request` ports the RAM effects of `07:C2E4`
and bank-00 `8006/80B0` for IDs **$20..$22**, including demo suppression,
track priority rejection, sound/channel initialization, zero-page scratch
and mapper shadow `$4E`. Tables remain in the user's ROM. Unsupported IDs
throw unless the original demo gate suppresses the call first.

This does **not** render APU audio or port the periodic sound driver, music,
stop/resume commands, or all animation scripts. APU writes are outside the
RAM comparison contract. Other animation commands, including `$F2`, remain
outside these supported streams. The synthetic tests use invented PRG bytes.

## Ball request and possession-flag reconstruction

`ClassicActionTransition.ApplyBallRequestWithWeather` ports full
`06:AB0B..AB51`, including the `9856` power/super reset and the surface-dependent
electric timer prefix, then the previously ported `AB2A` priority consumer.
The prefix runs even if there is no nonnegative request to accept.

`UpdateBallState` ports `06:AB52..ABB2`. It clears both team possession bit-7
flags, derives ball state from `AC4D` and height sign, propagates `$40/$10`
to the recorded owner, merges the owner's bit 7 into ball state, and sets
the owning team's bit 7 when required. It **does not select a new owner**;
`$04D6` is still external context here. Player-state reconstruction through
`AAC8` alone is insufficient: the later ball-state pass restores possession
bits needed by the next player's animation call.

## Verification

Generated differential tests compare all non-stack RAM plus surface bytes
`$0130..$013C` against complete original-ROM calls:

| Entries | Cases |
| --- | --- |
| `A00C`, `8C47`, `C2E4`, `AB0B`, `AB52` | 12,000 each (60,000) |
| `8296`, `82B0`, and `A5A7` for each of `$09/$0A` | 12,000 each (48,000) |

The complete-handler cases use valid initial animation frames/subtypes,
bounded match coordinates, synthetic dry/wet terrain and no wind. Sound
verification covers IDs $20..$22 with random surrounding RAM and demo flags.
The helper cases bias weather/surface branches explicitly. Two tests without
ROM verify gated request generation, command advancement, timer preservation,
strict duration comparison and finish behavior with invented script data.

Recorded checks reuse the accepted A5/B2/B3 captures; no new private recording
was needed. `MesenActionMotionReferenceTests` now also compares `$09/$0A`
handler returns, their animation streams, facing, sound and ball-state helpers
against both actual Mesen returns and standalone ROM calls. Interrupt overlap
is excluded and counted explicitly.

Current recorded comparison: **49,700 matched calls**, 740 interrupt-overlapped
calls excluded, none truncated. This includes 8 complete `$09` handlers,
115 `$0A` handlers, 280 `AB52`, 285 `AB0B` and two sound calls. These are
isolated-return counts across all accepted A5/B2/B3 captures; the persistent
checks below are a separate, narrower evidence set.

`MesenPlayerBallActionTests` retains P1 position/velocity, movement/action/state,
animation, surface, gesture state and `$0485` across input dispatch, action
transition, handler execution, `AAC8`, `AB52` and full `AB0B`. Owned bytes are
never adopted from the recording; unexplained writes fail. Other objects,
ball state/physics, sound-driver RAM and scheduling remain recorded context.

| Recording | Persistent calls | Action-handler calls | Result |
| --- | --- | --- | --- |
| B3 A | 35 | 5 | `$0A` produces `$04`, consumed at frame 3420 |
| B3 B | 47 | 7 | `$09` produces `$05`, consumed at frame 3426 |

The test also checks the selected ball movement equals the Core-produced
request. It stops immediately after that consumption, **before ball handler
execution**, and does not claim persistent ball coordinates or an owner change.

```powershell
. ./scripts/Use-LocalDotnet.ps1
$env:KUNIO_ACTION_REPORT = "$PWD/research/traces/b3-player-action-references.json"
$env:KUNIO_PLAYER_ACTION_REPORT = "$PWD/research/traces/b3-persistent-player"
dotnet test tests/Game.Core.Tests -c Release --filter 'FullyQualifiedName~ClassicBallActionTests|FullyQualifiedName~MesenPlayerBallActionTests|FullyQualifiedName~MesenActionMotionReferenceTests' --logger 'console;verbosity=detailed'
```

Private reports stay ignored; source and tests include no extracted assets.
Current solution results are maintained in [EXECUTION_PLAN.md](../../docs/EXECUTION_PLAN.md).

Validation: Release build zero warnings/errors; Core **87 passed**, Content
**23 passed**, oracle **82 passed / 1 skipped**, Python **49 passed**.
Core without ROM: **33 passed / 54 skipped**. Original ROM hash is unchanged.

## Remaining B3 work

The subsequent increment ports dispatcher pointer selection `06:8C9D`, full
ball handler `$04`, targeting and launch math. The A retained-state check now
continues through one complete launch; see [BALL_PASS.md](BALL_PASS.md).
The counts and end boundary above preserve the earlier player checkpoint.

Next: rolling `$07` and its friction/collision dependencies, ball handler
`$05`, continuing trajectories and actual owner acquisition/transfer.
General animation commands and other sound IDs remain unsupported.
All-object scheduling, screen logic and NMI/RNG timing remain B4.
