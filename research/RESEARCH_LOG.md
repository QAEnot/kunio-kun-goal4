# Research log

## 2026-11-07 — Initial ROM inspection

- Initial workspace contained only root AGENTS.md and the private ROM.
  There was no Git repository (`git status` reported this); Git was not initialized.
- Added read-only header/layout/hash tooling and a standard MMC3 physical-bank
  viewer with explicit register-state address translation.
- Confirmed NES 2.0, mapper 4/submapper 0, 128 KiB PRG + 128 KiB CHR,
  exact file length, and fixed-bank vector entries. See ROM_ANALYSIS.md for
  identity, offsets, derivations and reproduction commands.
- Manually inspected the three absolute JMP entry stubs in the local viewer.
- Automated validation: `python -m unittest discover -s research/tests -v`.
  Result: all 8 tests passed on Python 3.14.2, including local ROM SHA-256,
  vectors and JMP targets. Fixtures are synthetic; the private ROM identity
  test skips when absent. CLI mapping smoke check: mode 1, R6=3, R7=5 maps
  CPU $C123 to file 0x6133. Final ROM hash matched the initial hash.
- Unresolved: actual mapper register initialization, board revision, handler
  behavior, RAM layout and game algorithms. Header metadata alone cannot
  establish these. No gameplay hypotheses were introduced.
- Recommended next experiment: capture RESET and initial mapper writes in
  Mesen, then NMI/IRQ traces under documented execution conditions.
