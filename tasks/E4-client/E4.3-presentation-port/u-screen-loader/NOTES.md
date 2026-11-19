# E4.3.u ? screen loader

## Files
- Added `ClassicScreenLoaderPpu.cs`: E828 driver, E8BA PRG path, wait-NMI/register effects, rendering gates and mirroring.
- Added `ScreenLoaderPpuTests.cs`: every-screen differential, synthetic PRG differential and unsupported-input checks.
- Updated this task card.

## Confirmed findings
- EA18 points to EA1A; EA1A..EB41 holds 37 eight-byte records. All select E8E6 (CHR).
- E898..E89C writes mirroring only when record byte 7 is nonnegative; E941 first writes vertical mirroring regardless.
- ECA9 enables NMI; FBCB disables it, resets the PPU latch and restores $4F; E885 disables it a second time. ECC1/ECCB clear/set $4D bits 3/4.
- C2E4 accepts sound zero only when $058B bits 6/7 are clear. Accepted requests switch source PRG to 00 and back to 06; these mapper writes are required even though Core models only RAM.
- E8BA switches to the record bank, reads its $800F pointer table, decodes through E941, and restores caller bank 06.

## Verification
- 740 complete E828 ROM calls: all 37 screens times 20 unconstrained random RAM images; no unknown reads, exact ordered PPU/MMC3 writes and RAM equality using PortTestKit (CPU stack excluded by the shared contract). Each also matches ClassicScreenLoad.Load RAM.
- 20 additional synthetic PRG cases: an in-memory PRG copy changes one record and supplies a minimal terminated stream. Fixed-bank executable code and original ROM file are unchanged. These match oracle writes/RAM and Core RAM too.
- Explicit loader path set: CHR, mirroring write, mirroring skip. Instruction tracing asserts both E89A outcomes and E88D true; synthetic PRG tracing asserts E88D false. Decoder command branches are covered by the dependency E4.3.l tests.
- Unsupported screen indices 37/255 and invalid PRG bank 7 throw NotSupportedException. Unterminated streams inherit the verified E941 guard.
- Full Game.Presentation.Tests Release: 100 passed, 0 failed, 0 skipped.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- Initial restore failed with NU1900 because nuget.org was unreachable. Restored with `-p:NuGetAudit=false`; subsequent tests used `--no-restore`. No repository configuration changed.

## Hypotheses
None introduced. The Run API assumes caller source bank 06, matching the task/oracle contract and Core loader.

## Handoff
No shared helper changes required. Integrator may fold the confirmed findings above into RESEARCH_LOG.md. Next integration task: E4.3.n, once its other dependencies are ready.

## Done when
- [x] ROM tests ran and printed call counts.
- [x] Both loader branches and both mirroring outcomes asserted.
- [x] Unsupported inputs tested; decoder hang guard reused.
- [x] Whole presentation project passes; task checker has no new warnings.
- [x] Files, findings, hypotheses, verification and handoff documented.
- [x] Task done, owner cleared; commit subject uses E4.3.u.
