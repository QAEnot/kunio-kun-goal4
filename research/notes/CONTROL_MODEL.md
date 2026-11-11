# Classic control fields: evidence and extension boundaries

Reviewed 2026-11-11 against the private annotated listing and local ROM.
Notation: `source bank:CPU` uses 16 KiB source banks; file offsets include
the 16-byte header. Physical MMC3 bank = `(file_offset - 0x10) // 0x2000`.
All operations below are confirmed statically unless a runtime test is stated.
Gameplay names inferred from those operations remain provisional.

## Corrections to the earlier plan

`$0650..$065B` is a packed per-object field, **not a standalone human flag**.
The earlier assertion “bit 7 set means human” was incorrect. In the direct
pad-input gate `04:B4C9..B4DE`, a negative assignment skips input; otherwise
its object index selects `$0650+object`, and **bit 7 set skips pad input**.
With bit 7 clear, an additional action-state sign gate must permit it before
the pad's hold/press bytes are read at `04:B4E3..B4EC`.

`ControlRoutingTests.PositionControlSignBitBlocksDirectPadInputGate` executes
that original gate for 4 pads × 4 representative field/keeper indices ×
256 flag bytes = 4,096 cases. All match the rule above, with no unknown reads.
It stops before the next cross-bank helper. This establishes the gate's
polarity, not unrestricted human control in every state/mode.

At `05:BC3C/BC41`, a mode-derived `$00` or `$80` is ORed into all 12 objects.
Then `05:BC62/BC67` clears bit 7 on indices selected by a mode table, using
the configured player count. The table at file `0x017D16` selects field/keeper
slots 0/0A; the other at `0x017D18` selects 0/1/0A/0B. This independently
supports the clear-bit direct-control interpretation for this setup path.
Elsewhere `00:BC75/BC7C` copies bit 7 from `$052C+(object & 1)`; that is a
team-derived initialization operation, not proof that the flag is exclusively
team-wide for the whole match. Later keeper overrides and per-index setup exist.

Also unproven: ordinary automatic switching of the controlled field player
when possession changes. `03:9CE1..9F31` contains team orders/selection and
packed-field updates, but its direct `$0568` references are reads. The
previous plan overstated that region as a confirmed switching implementation.
`07:CC29` is in an animation/marker-position path, not an assignment write.
`02:BA95..BA9F` initializes one assignment to 0 and the others to $FF; it does
not by itself establish a possession-triggered transfer.

## Field layout and meaning limits

| RAM | Confirmed operation | Meaning boundary |
| --- | --- | --- |
| $0568..$056B | Four pad-indexed object selectors; initial fill $FF, then table writes | Pad → object; sign is checked for absence on several paths. Do not assume every negative byte is a valid player ID |
| $0650..$065B bit 7 | Direct-input blocker, automation/selection gates, mode/team setup and keeper overrides | Automatic-control-related flag; exact behavior is state-dependent |
| $0650..$065B low nibble | Mask $0F; arithmetic/clamping to 0..15; used in decisions and table selection | Behavioral parameter; not established as the DF/MF/FW selector |
| $0650..$065B bits 4–5 | Mask $30; installed by team-strided loops and used for table dispatch | Formation/role-related selector is a hypothesis pending table-domain review |
| $0650..$065B bit 6 | Mask $40, set/cleared independently | Separate decision flag; full semantic name remains unknown |
| $068C..$068D | Saved bit 7 of keepers, later ORed back into $065A/$065B | Keeper control flag backup/restore on observed static paths |
| $052C..$052D | Team records; bit 7 copied into per-object flag by parity | Team-derived mode/control state; no universal human polarity assumed here |
| $0674..$0675, $0678..$0679 | Team-indexed nearby-object / bot-order fields | Keep separate from four pad assignments and per-object flags |

## Reproducible direct-access inventory

```powershell
python -m research.tools.control_audit Kunio-kun_source "research/roms/Kunio-kun no Nekketsu Soccer League (Japan).nes" --output research/traces/control-audit.json
```

The tool first checks listing bytes against the ROM. It then decodes instruction
operands, excluding data rows, without depending on Cyrillic symbol spelling.
Output contains location/access metadata and local syntactic hints, not source
text or ROM bytes. Results: **61 direct position/control sites** (47 reads,
14 writes); **28 direct assignment sites** (14 reads, 11 writes, 3 RMW).
Thus the old “about 25 reads” estimate was incomplete and confused different
uses of a packed field. The sign-branch hint occurs at 12 position/control
reads; one is AND-combination of two records, not a per-object ownership test.

Completeness is restricted to decoded direct operand bases within the two
ranges. Indexed accesses from other bases, pointer construction, indirect
accesses, RAM code and alternate aliases require separate analysis. The tool
counts 336 indirect instruction sites across the printed listing; that number
does not mean 336 control accesses. Printed instruction sites are not execution
counts and do not prove every branch is used at runtime.

## Position/control sites: all 61 direct references

Grouped rows enumerate reads (R) and writes (W). Offsets are for the first
site in each group; exact per-site offsets and source lines are in the JSON.
The operations, rather than inferred gameplay roles, define these groups.

| Source CPU site(s) | First file offset | Access and confirmed use |
| --- | --- | --- |
| 00:BC75 / BC7C | 0x003C85 | R/W preserve low 7 bits, copy team-derived sign bit |
| 01:BC54 / BC5E / BC65 | 0x007C64 | R/R/W preserve high nibble, install a new low nibble |
| 01:BCA6 / BCAD | 0x007CB6 | R/W clear bits $30, OR table-selected value, advance object index by 2 |
| 01:BE88 / BE8D / BE90 / BE95 | 0x007E98 | R/W/R/W force bit $80 for keepers 0A/0B |
| 03:826B | 0x00C27B | R dispatch using bits $30 |
| 03:833E | 0x00C34E | R sign gate before local action processing |
| 03:8578 | 0x00C588 | R low-nibble threshold $0C |
| 03:861D | 0x00C62D | R low-nibble threshold $0E |
| 03:8B0E | 0x00CB1E | R low nibble enters decision arithmetic |
| 03:8BA2 | 0x00CBB2 | R test bit $40 |
| 03:8F8F | 0x00CF9F | R low nibble, zero/nonzero branch |
| 03:928F | 0x00D29F | R low-nibble threshold $0E |
| 03:971A | 0x00D72A | R low-nibble threshold $0E |
| 03:9827 | 0x00D837 | R add scratch value, then mask low nibble and shift |
| 03:9C24 | 0x00DC34 | R sign gate in team target/order selection; index Y comes from scratch $2C |
| 03:9E67 | 0x00DE77 | R low nibble enters decision/table-index calculation |
| 03:9F31 / 9F48 / 9F4F | 0x00DF41 | R/R/W adjust low nibble, clamp 0..15, preserve high nibble |
| 03:A430 | 0x00E440 | R test bits $30 before writing another per-object field |
| 03:A8AF | 0x00E8BF | R bits $30 shifted into index |
| 03:AA9B / AAA1 | 0x00EAAB | R/R alternative object reads feeding shared mask $30 |
| 03:B149 / B150 | 0x00F159 | R/W replace bits $30 in team-strided loop |
| 03:B1DA / B1E2 / B1E7 | 0x00F1EA | R/R/W clear or set bit $40 |
| 04:B4D1 | 0x0134E1 | R assigned object's bit $80 blocks direct pad input |
| 04:B850 / B853 | 0x013860 | R/R combine records 0 and 1 with AND; if both sign bits are set, skip pad search for ball owner |
| 04:B8B1 | 0x0138C1 | R assigned object's sign gate in another input path |
| 04:BDC3 | 0x013DD3 | R ball-owner-indexed sign gate before difficulty-derived arithmetic |
| 05:86E5 | 0x0146F5 | W initialization loop over 12 object records |
| 05:BC3C / BC41 | 0x017C4C | R/W OR mode-derived mask into all 12 records |
| 05:BC62 / BC67 | 0x017C72 | R/W clear bit $80 on table-selected object indices |
| 05:BC6F / BC77 | 0x017C7F | R/R save keeper sign bits in $068C/$068D |
| 06:8C47 | 0x018C57 | R sign gate, then parity selects team command/target $067E |
| 06:96E2 | 0x0196F2 | R ball-owner sign gate before angle-related processing |
| 06:9EC7 | 0x019ED7 | R field-player sign gate before vertical/landing-related checks |
| 06:9EF5 | 0x019F05 | R sign gate followed by object-state checks |
| 06:A2D9 / A2EF / A2F6 | 0x01A2E9 | R/R/W adjust/clamp low nibble, preserve high nibble |
| 06:A2FD | 0x01A30D | R ball-owner sign gate before angle/action processing |
| 07:CA03 | 0x01CA13 | R copy low nibble to player-number-indexed storage |
| 07:CC31 | 0x01CC41 | R sign gate affects a marker's animation/position source |
| 07:CF74 / CF7C / CF7F / CF87 | 0x01CF84 | R/W/R/W restore keeper sign bits from $068C/$068D |

## Pad assignment sites: all 28 direct references

| Source CPU site(s) | First file offset | Confirmed use |
| --- | --- | --- |
| 00:BB15 / BB18 / BB1B / BB1E | 0x003B25 | Four writes of $FF |
| 00:BB38 | 0x003B48 | Pad-indexed initialization from tbl_BDB9 |
| 00:BC37 | 0x003C47 | Read assignment 1; sign branch in alternate-mode setup |
| 00:BC49 | 0x003C59 | Write mode/counter-derived field index |
| 00:BC56 | 0x003C66 | Read selected assignment and sign-test it |
| 00:BC65 | 0x003C75 | Write parity-derived keeper index |
| 02:AC87 / AC8A / AC8D | 0x00AC97 | Three DEC operations during screen setup; prior values matter |
| 02:BA95 / BA99 / BA9C / BA9F | 0x00BAA5 | Initialize pad 0 to object 0; other assignments to $FF |
| 03:9D21 | 0x00DD31 | Read selector, OR $10, store team target/order field |
| 03:9DBB | 0x00DDCB | Read selected object for distance calculation to ball |
| 03:9E05 | 0x00DE15 | Read selected object for distance calculation to ball owner |
| 03:9E9F / 9EC2 | 0x00DEAF | Read selected object's behavior for decision-table indexing |
| 03:B9B8 | 0x00F9C8 | Compare current object with selected object for team; alternate branch depends on team record sign |
| 04:B4CB / B501 | 0x0134DB | Validate assignment/sign, then retrieve object after pad-indexed input reads |
| 04:B85A | 0x01386A | Search four assignments for ball owner |
| 04:B8AD / B8E1 | 0x0138BD | Resolve assigned object around a second input-processing path |
| 07:CC29 | 0x01CC39 | Select animation/marker target; negative assignment hides marker |

## Consequences for Extended and remaining questions

- Keep pad/connection ownership separate from packed Classic behavior fields.
  Flipping bit $80 alone cannot implement 12-human input routing.
- Preserve low nibble, bits $30 and bit $40 when adapting automation checks.
  Splitting them into named types requires consumer/table verification first.
- Direct assignment search loops are explicitly four-pad; independent object
  ownership needs new routing and uniqueness rules for Extended.
- `04:B850/B853` combines two object records as a global shortcut. It needs
  separate treatment from per-object input gates.
- Team-command consumers can stay team-indexed even when the input gate is
  per-object. Exact eligibility rules still need tests by state/mode.
- Do not implement captain switching as “original behavior” until its write
  paths are found and demonstrated. It can remain a proposed Extended feature.
- Next: trace indirect writes and mode initialization, then validate a complete
  direct-input/action path for one field player and one keeper. No production
  control model was changed in this research stage.
