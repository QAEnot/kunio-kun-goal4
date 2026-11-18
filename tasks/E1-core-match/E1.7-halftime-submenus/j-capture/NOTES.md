# E1.7.j notes

Files: `research/mesen/b5_capture.lua` (optional `menuTarget`: real pad presses — right switches column,
down cycles rows of the 2 × 3 half-time menu 05:90D2 — then A once; RAM read only),
`scripts/Invoke-B5EventCapture.ps1 -MenuTarget n`. Captures (private, research/traces/events):
`b5-halfmenu-c0/c1/c3/c4/c5/c6-*` from scout 17323, frames 17915..18025, Mesen 2.1.1+137ae7ce, headless.

| cursor | sub-screen | replay |
| --- | --- | --- |
| 0 | 7 | 83/83 |
| 1 | $0D | 80/80 |
| 3 | 8 (and back to 4) | 74/74 |
| 4 | $0F ($054A bit 7 clear replaces 9) | 68/68 |
| 5 | $0A | 87/87 |
| 6 | $0B | 75/75 |

All event windows: 742/742 steps match. Note: recording all writes runs at ~10 frames/minute; keep
windows ≤ 110 frames so Mesen's 1200 s test-runner timeout is not hit.
