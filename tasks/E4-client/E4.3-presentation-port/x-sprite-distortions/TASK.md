---
id: E4.3.x
title: Sprite distortions in the presented match (CHR sprite banks, flicker)
status: todo
estimate: 60m
depends: E4.4.e, E1.9.a
scope: src/Game.Presentation/ClassicPresentation.cs; tests/Game.Presentation.Tests/ClassicPresentationTests.cs; tasks/E4-client/E4.3-presentation-port/x-sprite-distortions/
owner:
assignee: claude
needs: rom, mesen
---

# E4.3.x Sprite distortions in the presented match

Before you start: read `tasks/README.md` ("Working on a task", "Universal rules"), `AGENTS.md`,
`tasks/E4-client/E4.3-presentation-port/CONTEXT.md` and the NOTES of E4.3.n and E4.4.e.

## Goal
The players, ball and animations in `ClassicPresentation` frames look as in Mesen: the causes of the distortions seen
in the first PPU video (2026-11-19, `artifacts/video/prototype-ppu.avi`) are found, the port bugs fixed, and the
original-hardware effects documented (and kept).

## Context
Reported by the developer from the video: players and animations look distorted. Two kinds of causes:
1. **Port bug (confirmed static, 2026-11-19).** Sprite CHR banks R2..R5 are written only by 07:EE9A
   (`$05B8..$05BB` → `$8000/$8001` with selects 2..5). Its callers: 07:CFB2 (field setup CF93), 07:E924 and E93D
   (inside the screen loader E8E6, already drawn by the E4.3.u port). Core reports CFB2 as `Leaf(0xEE9A)` and only
   sets `$4E`; `ClassicPresentation` ignores that leaf, so R2..R4 keep their initial value and the players are drawn
   from wrong CHR banks. The full NMI rewrites only R5 (`$05BB`, the ball bank of far $16). Likely fix:
   `Leaf(0xEE9A)` → `ClassicBanks.SpriteChr(ram, Bus)`; then check that nothing else maps sprite banks.
2. **Original behaviour (keep).** Sprite flicker (03:BF23 reverses crowded sprite lists on even frames, E4.3.h) and
   the 8-sprites-per-line limit of the PPU make sprites blink or lose parts on the console too.

## Read first
- `python research/tools/asm.py list 07 EE9A --max 30`, `... list 07 CF93 --max 60`
- `src/Game.Presentation/ClassicPresentation.cs` (`Leaf`), `src/Game.Presentation/Port/ClassicBanks.cs`
- `src/Game.Presentation/Ppu/SpriteRenderer.cs` (8-per-line limit)

## Steps
1. Fix cause 1; render frames (seed 12345 from `a5-field-a`, steps 450..2500) and compare by eye with Mesen frames of a
   similar scene.
2. Find any other CHR/mirroring register write the main code makes that Core does not report (grep `STA $8001`,
   `STA $A000` call sites against the leaves Core reports); fix or list them.
3. Ground truth: a Mesen capture that saves RAM and PPU at the same frame (proposed in E4.3.n NOTES) lets a presented
   frame be compared pixel by pixel; do it if it fits, otherwise create the leaf.
4. Document cause 2 with frame examples; an optional "no flicker / no sprite limit" display mode is a separate
   decision (E7.g / developer).

## Do not
- Do not change Core or port files beyond the scope; report under `## Handoff`.
- Do not remove original flicker or the sprite limit in the classic mode.

## Verify
```
export DOTNET_ROOT=$(git worktree list --porcelain | head -1 | cut -d" " -f2)/.tools/dotnet
$DOTNET_ROOT/dotnet.exe test tests/Game.Presentation.Tests -c Release
./scripts/Test-GodotClient.ps1 -Capture research/traces/a5-field-a-232e7de4.csv.start.txt
```

## Done when
- [ ] Cause 1 fixed and shown on rendered frames (before/after); the test asserts sprite bank writes after a kickoff.
- [ ] Remaining differences are explained (original behaviour) or have follow-up leaves.
- [ ] `NOTES.md` written (files, confirmed findings, hypotheses, tests with numbers, handoff).
- [ ] `status: done`, owner cleared, committed with `E4.3.x: …`.
