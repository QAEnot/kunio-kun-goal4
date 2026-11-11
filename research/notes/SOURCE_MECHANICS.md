# Supplied disassembly: evidence and module extraction

Reviewed 2026-11-08. Input: private `Kunio-kun_source/`. This is annotated
6502 disassembly prepared for ca65, not original high-level development source.
Author provenance and permission to redistribute it have not been established.
Keep supplied code, CHR, DPCM, movies, executables and archives private.
No supplied executable was run, no assembly performed and no ROM changed.

## Reproducible identity check

```powershell
python -m research.tools.source_audit Kunio-kun_source "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes"
```

ROM SHA-256: `39dac1bf5c234c052f044cad5f6de8e0bb5d66c8e0ff27045c37aeee34275661`.
All 88,079 annotated rows in eight bank files match their printed file offsets:
128,909 distinct PRG bytes checked; 2,163 PRG bytes not covered by this check.
This validates printed bytes only. It does not prove comments, symbolic operands,
conditional assembly or a rebuilt binary. The shell build depends on missing
`../_scripts/` helpers; source includes generated `copy_bank_*.inc` files.

`ld65.cfg` groups PRG into eight **16 KiB source banks**. Existing research uses
sixteen **8 KiB physical MMC3 banks**. Source bank 06 corresponds to physical
banks 12/13; FF corresponds to 14/15. For a printed file offset `f`, use
`(f - 0x10) // 0x2000` for the physical bank. CPU labels alone do not identify
switchable code. For example source `06:9B95`, file `0x19BA5`, is physical
bank 12, offset `0x1B95`; require this mapping when setting a breakpoint.

## Object fields

Names come from `bank_ram.inc`; arithmetic access is independently visible in
`bank_06.asm`, `sub_9B95` (file `0x19BA5` through `0x19CD8`). Addresses are
array bases indexed by CPU X, not interleaved per-object records.

| Field | Fraction / low / high bases | Ball aliases (index 12) |
| --- | --- | --- |
| X coordinate | `$0301 / $0314 / $0327` | `$030D / $0320 / $0333` |
| Y coordinate | `$033A / $034D / $0360` | `$0346 / $0359 / $036C` |
| Z coordinate | `$0373 / $0386 / $0399` | `$037F / $0392 / $03A5` |
| X velocity | `$03E8 / $03F6` (low / high) | `$03F4 / $0402` |
| Y velocity | `$0404 / $0412` (low / high) | `$0410 / $041E` |
| Z velocity | `$0420 / $042E` (low / high) | `$042C / $043A` |
| Gravity | `$043C / $044A` (low / high) | `$0448 / $0456` |

Source names identify player slots 0..11, ball 12 and weather 13. The
integrator explicitly distinguishes X=12 and skips vertical integration for
X>=13. Actual slot ownership and team ordering still need match traces.
Position arrays have base spacing `$13`, velocity arrays `$0E`; neither is
a per-object stride. Do not assume every array has the same capacity.

## Recovered integration semantics (static ROM evidence)

`sub_9B95` first copies integer X/Y into `$0513..$0516`, then:

1. Adds low velocity to the coordinate fraction with carry cleared, then
   high velocity to coordinate low with carry propagation. Negative velocity
   high decrements coordinate high before adding the final carry. Equivalent
   isolated arithmetic: `p24 = (p24 + sign_extend_16(v16)) & 0xFFFFFF`.
   This supports 16 integer bits plus 8 fractional bits for position and
   signed 8.8 velocity. World units and update frequency remain unverified.
2. Integrates Y only when screen byte `$58` is neither 1 nor 3. X integration
   precedes this gate. For X>=13, returns after horizontal integration.
3. Integrates Z using the old Z velocity. X=12 additionally decrements `$0524`
   only when its unsigned value is at least one.
4. If action timer `$04BD+X` is zero, subtracts 16-bit gravity from Z velocity
   modulo 65536. Otherwise decrements the timer with saturation at zero and
   skips gravity. The decrement is normally one; for X=12 it is two when
   `$050D` has bit 7 set and `$0510` is zero. These conditions are confirmed
   operations; descriptive names for wet-ball/special-shot flags remain
   source annotations pending behavioral tests.
5. Subsequent code `$9C72..$9CC8` applies gated wind effects. Screen `$58`,
   `$05FC`, object index and other conditions matter; do not replace this
   procedure with unconditional gravity/wind or a Unity Rigidbody.

`sub_9B60` (file `0x19B70`) initializes vertical velocity from a word table
and gravity from a separate word at `0x19BA3`. `sub_9B34` clears gravity,
vertical velocity and Y velocity, but **does not clear X velocity**. These
are useful future isolated modules; their callers and selection domains must
be understood before treating them as universal jump/stop rules.

## Proposed Game.Core boundaries

These are extraction targets, not implemented production behavior.

| Module | Recovered input / evidence | Required next verification |
| --- | --- | --- |
| FixedPointMath | 24-bit position plus signed 16-bit delta; `$9BAD..$9BCD` | Carry, negative delta and wraparound reference cases |
| MotionIntegrator | X/Y/Z ordering and screen/index gates; `$9B95..$9C24` | Calls per simulation step; player and ball traces |
| VerticalDynamics | Gravity/timer branch; `$9C36..$9C6F` | Active/expired timer, ball-specific decrement and landing callers |
| WeatherForces | Wind fields `$05FF..$0602`, `$9C72..$9CC8` | Full eligibility branches and force application order |
| ActionStateMachine | Many integrator call sites in bank 06, including `$8118`, `$8D33`, `$9031` | Caller dispatch, transitions, collisions and special shots |
| ContentDefinitions | Initialization tables selected by `$9B60` | Table index domains, team/player/stat and shot table consumers |

Start with FixedPointMath and MotionIntegrator, independent of Unity. Keep
immutable content definitions separate from mutable match state. Do not yet
export all tables as mod data: a table can contain pointers, animation data
or state-specific constants rather than independent gameplay parameters.

## Targeted Mesen validation

Retain matched idle/direction experiments in RAM_MAP.md, now target the fields
above. Set a mapped execution breakpoint at source `06:9B95` (physical bank
12 / file `0x19BA5`) and record X, `$58`, position fractions/low/high, velocities,
gravity and timer before and after the call. Include one player and ball
X=12. Record caller and bank mapping; CPU `$9B95` in another bank is unrelated.
Use a separate short step-through to verify carry and timer branches. Preserve
the normal instruction trace and sidecars; the current recorder is not a
complete RAM snapshot. Obtain RAM snapshots separately as already documented.
No new emulator captures were executed during this review.
