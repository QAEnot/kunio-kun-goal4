---
id: E1.9
title: NMI weather routines are simulation state
depends:
---

# E1.9 NMI weather in Core

The full NMI (07:FC3D) runs the weather routines D993, D891, DB78, DA81, DCB1. They are RAM-only, and the
simulation reads what they write: on initialisation they clear bit 7 of the weather selector `$0466`, which the
ball collision (06:B2C4) and the tornado pull (06:B396, `$0466` = 3) read. Core runs only the sound driver of the
NMI, so a headless match keeps `$0466` = `$8x` where the console has `$0x` (found by E4.3.n,
`ClassicPresentationTests`).
