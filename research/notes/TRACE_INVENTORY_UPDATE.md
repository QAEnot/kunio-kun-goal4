# Additional local trace review — 2026-11-11

This is the pre-A5 inventory. Controlled sessions with initial RAM/PRG and
known input are documented in [A5_CONTROLLED_CAPTURES.md](A5_CONTROLLED_CAPTURES.md).
The counts below remain scoped to these historical captures.

This extends TRACE_QUALITY.md's earlier three-input inventory. Original files
were read only. Python `read_trace` accepts all current non-synthetic CSVs.
One is header-only; `not_move.csv` duplicates the preserved warm reset.
Names and sidecar timestamps do not establish scene, input or session identity.

## Additional unique nonempty CSVs

| File | SHA-256 | Exec rows | First–last sampled frame | IRQ vector entries |
| --- | --- | ---: | --- | ---: |
| capture-20261107-211915-1.csv | `0c67ffe000c5b3054e20aa121c7e4bbf5257e9b8fceb38afd7dc0e7c94579936` | 26937 | 12–15 | 0 |
| capture-20261107-212729.csv | `cee7824f0e0e59c4899eccfcd2bf12e440f88b000b61423979189d55ea009b51` | 100000 | 1539–1549 | 10 |
| capture-20261107-212837.csv | `dbbcf75caa1fa741f4e9b72cee9df34626f931fd3c380f0a336d79386b1b387e` | 26388 | 1628–1630 | 3 |
| capture-20261107-212844.csv | `ec4000c80b885f775c905a42d65380ada16c07b8010b969d8a2c8432d4113afe` | 11660 | 1630–1632 | 1 |
| capture-20261107-212848.csv | `55e9a2857d571ceba851d2af61822ff709c42790821df95699613568323d91f3` | 10135 | 1632–1633 | 1 |
| capture-20261107-213033.csv | `e98eb6a4e33cc89669bed73932abbd739dbc72f503d5483f17dd2e5fc2dccf0a` | 100000 | 4479–4489 | 11 |
| not_move (2).csv | `358efe47f13af22d03f0c0be22a7610b0ae8b9dbbae68d82a0879962992f279b` | 100000 | 2650–2660 | 10 |

Example confirmed IRQ route: capture-20261107-212729.csv lines 8154–8155,
frame 1539, CPU $FFF7 → $FCD9, PRG-relative offsets 0x1FFF7 → 0x1FCD9,
whole-file offsets 0x20007 → 0x1FCE9, physical bank 15.
Other first routes: 212837 lines 9136–9137; 212844 lines 11015–11016;
212848 lines 6485–6486; 213033 lines 9477–9478;
not_move (2) lines 8037–8038. Lines include the header.
These establish observed vector routing; IRQ source/cycle timing and scene
are not established by the entry counts.

## Partial oracle replay

Mapped integrator entry `06:9B95` is also present in these additional inputs:

| Input | Entry count | Observed object indices | First entry CSV line / frame |
| --- | ---: | --- | --- |
| capture-20261107-212729.csv | 9 | 0, 11, 12 | 25312 / 1541 |
| capture-20261107-212837.csv | 3 | 0, 11, 12 | 2412 / 1628 |
| capture-20261107-212844.csv | 3 | 0, 11, 12 | 3679 / 1631 |
| capture-20261107-213033.csv | 11 | 4, 11, 12 | 17257 / 4480 |
| not_move (2).csv | 9 | 2, 11, 12 | 25425 / 2652 |

These exec entries have observed PRG-relative offset 0x19B95 (physical bank
12, whole-file offset 0x19BA5). Thus runtime entry evidence exists for player
and ball indices. Inputs, scene and complete pre-call RAM snapshots remain
unknown; counts alone do not establish per-step cadence or human ownership.
Follow-up extraction is complete: all 35 entries became strict call references;
see [MOTION_REFERENCES.md](MOTION_REFERENCES.md) for method, counts and limits.

All 11 nonempty physical CSV files passed the current replay with zero
mismatches, including one duplicated warm-reset recording. There are ten
unique nonempty inputs. Empty capture-20261107-211915.csv was skipped.
Replay resets CPU registers from each exec row, learns unknown PRG windows
and adopts unmodelled results. It is not an autonomous replay of a match.

Examples (counts exclude the final exec row, which lacks a successor):

| Input | Verified | Unknown but matched | Adopted | Learned windows |
| --- | ---: | ---: | ---: | ---: |
| reset-473b203e4480.csv | 61820 | 21514 | 16665 | 0 |
| boot.csv | 99506 | 283 | 210 | 1 |
| capture-20261107-212729.csv | 97409 | 973 | 1617 | 1 |
| capture-20261107-213033.csv | 96823 | 989 | 2187 | 1 |

For complete per-file counts run the detailed test command in
`docs/DEVELOPMENT.md`. The old absence-of-IRQ conclusion remains valid only
within TRACE_QUALITY.md's original input set. Sidecars still report session
ROM identity as UNKNOWN; no new matched input experiment is claimed.
