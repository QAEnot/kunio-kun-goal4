# E4.3.h вЂ” Sprite flicker, background bank and HUD buffer

## Files changed

- `src/Game.Presentation/Port/ClassicSpriteFlicker.cs`: 03:BF23 native port.
- `src/Game.Presentation/Port/ClassicBackgroundBank.cs`: 07:DE0B native port through shared ClassicBanks.BackgroundChr.
- `src/Game.Presentation/Port/ClassicHudBuffer.cs`: 07:F3A5 native port.
- `tests/Game.Presentation.Tests/Port/SpriteMiscTests.cs`: three differential tests, unsupported-buffer and argument tests.
- This folder's `TASK.md` and `NOTES.md`.

## Confirmed findings

### Sprite list (03:BF23-BFDB)

- Odd $0300 returns without writes. Even frames count list entries below 12 using $F4 and zero-page-indexed $A1+X (BF2A-BF37).
- At least eight plain-player entries reverse the entire list through scratch $1C+Y (BF3D-BF58); scratch copies are observable RAM effects.
- Otherwise BF59-BF68 computes the ball ground Y ($0359:$036C minus $0392:$03A5), storing low/high at $1F/$20 with SBC borrow.
- BF6A-BF95 scans objects 12 down to 0. A candidate must have visibility bit 0 at $D9+id and its 16-bit Y minus ground Y must be on page zero with low byte <24. Candidate IDs go to $2C..$31. Scanning stops at six candidates or after object zero. Fewer than four candidates returns.
- BF99-BFC3 finds exact, unflagged list matches to that group, storing IDs at $32+index and list positions at $38+index. It also updates $1C/$1D/$44. BFC5-BFDB reverses the matched IDs within their original positions. Zero matches still execute the final do-loop once after X underflows, so the port preserves the resulting scratch-dependent write instead of adding an early return.
- Addressing modes matter: BF2F/BF42/BF52 and BFD1 wrap at the zero-page boundary; BFA5/BFBC/BFD3 are absolute indexed. $F4=0 also executes the original do-loops at least once after index underflow; differential cases include it.

### Background CHR (07:DE0B-DE46)

- Always copies field bank $05F2 to $05BC. The second bank is field bank +4 when camera X high $ED<2, otherwise +2, with byte wrap.
- If the computed second bank equals $05BD, returns without mapper writes (even though $05BC was copied). Otherwise writes $05BD and calls EE7D, recording both MMC3 CHR bank updates and final $4E=1 through ClassicBanks.BackgroundChr.

### HUD queue (07:F3A5-F3F6)

- Negative $05FA returns unchanged. Values other than 7 queue tiles $AA/$FF at $06B9/$06BA, length 2, target $2B:(stage+$F0), increment mode zero, then increment $05FA.
- Stage 7 increments $05F7 only on even $0300. If the resulting timer equals $FF, it becomes $FE and stage becomes zero; otherwise it returns. Byte $FF on an even frame wraps to zero and therefore does not restart. The check at F3EF cannot take its non-equal branch: only stage 7 enters F3D4 and nothing before F3EF modifies stage.
- These ports read no ROM tables. ROM parameters are dropped as permitted by the card. Only ClassicBackgroundBank takes a PpuBus.

## Supported / unsupported states

- Differential sprite cases use list sizes 0..32 (list $A1..$C0 before sort keys $C1 in ClassicSpriteVisibility), unique object tokens 0..18 with optional $20/$40/$80 flags, unrestricted scratch RAM, and both random and deliberately crowded geometry. Exact match counts 0..6 are asserted.
- More than six exact matches (possible with duplicate/corrupt list tokens) overrun the temporary ID buffer into the position buffer at BFB1/BFB5. This unverified case throws `NotSupportedException` before the seventh store; its dedicated test builds seven repeated ID-zero entries below the eight-player reversal threshold. The port does not invent semantics for buffer overlap. Larger/noncanonical list arrangements are not established by this task's differential evidence.
- Background and HUD inputs cover their full controlling byte domains; no hanging state is present in these two bounded routines.

## Verification

- Filtered `SpriteMiscTests` Release: **5 passed, 0 failed, 0 skipped**.
- BF23: **4,000 ROM calls**, all non-stack RAM and no PPU/mapper writes; 13 asserted path categories and all match counts 0..6.
- DE0B: **3,000 ROM calls**, all non-stack RAM and ordered MMC3 writes; four asserted camera-side/change categories.
- F3A5: **3,000 ROM calls**, all non-stack RAM and no PPU/mapper writes; six reachable path categories asserted. The impossible F3EF branch is explained above.
- Every ROM call asserts UnknownRead=false.
- Whole `Game.Presentation.Tests` Release: **48 passed, 0 failed, 0 skipped**. An initial whole-suite invocation was aborted by a test-host process crash without an assertion failure; a diagnostic repeat completed all 48 tests successfully. No other test or shared infrastructure was changed.
- `python scripts/tasks.py --check`: exit 0, no warnings.
- `git diff --check`: exit 0.

## Hypotheses / Handoff

The purpose of the list permutations as a flicker/fairness mechanism is inferred; the state transformations above are ROM-confirmed. Noncanonical lists exceeding the temporary-buffer capacity need separate evidence if they become a supported use case. Integration must apply the far-call wrapper's effects separately when invoking ClassicSpriteFlicker, as with the existing Core far-call ports. No shared helper changes are needed.

The coordinator may fold these findings into PRESENTATION.md / RESEARCH_LOG.md. Suggested next Codex leaf: E4.3.g (objects to OAM).

## Done when

- [x] ROM tests ran; per-entry counts printed and recorded.
- [x] Reachable branch categories asserted, unreachable branch documented.
- [x] Unsupported temporary-buffer overlap throws and has a test.
- [x] Whole test project passes; task validation is clean.
- [x] Files, evidence, limitations, tests and handoff recorded; private assets uncommitted.
- [x] Task done and owner cleared.
