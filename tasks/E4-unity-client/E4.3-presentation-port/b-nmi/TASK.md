---
id: E4.3.b
title: NMI frame (07:FBBB/FBDF/FC3D) and the HUD split IRQ (07:FCD9)
status: todo
estimate: 60m
depends: E4.3.a
scope: src/Game.Presentation/Port/ClassicNmiFrame.cs; src/Game.Presentation/Port/ClassicHudSplit.cs; tests/Game.Presentation.Tests/Port/NmiFrameTests.cs; tasks/E4-unity-client/E4.3-presentation-port/b-nmi/
owner:
needs: rom
---

# E4.3.b NMI frame (07:FBBB/FBDF/FC3D) and the HUD split IRQ (07:FCD9)

Literal port of the NMI paths except the leaves owned by other tasks (EFAD → E4.3.c/d, weather →
E4.3.e, sound → Core `ClassicSoundDriver.Update`): `$4F` dispatch, OAM DMA, CHR R0/R1/R5 from
`$05BC/$05BD/$05BB`, scroll and PPUCTRL from `$EC/$EE/$ED/$EF/$4C`, IRQ arming (`$55`, latch `$B8`),
`$51++`. The IRQ handler as a raster event at the split scanline (constant from E4.2.d; until then a
named hypothesis). Verify the PPU writes against the oracle (`SubroutineRunner` with `MiniPpu`
extended as needed, or a write log) for random RAM states.

Read first: research/notes/PRESENTATION.md (E4.1), the listing of the routine, and how Core ports
look (`src/Game.Core/`, e.g. `ClassicVramFlush`, `ClassicSoundDriver`). New code in
`src/Game.Presentation/Port/`, integer-only, no Unity.
