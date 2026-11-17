---
id: E4.4.b
title: Frame loop: NMI per frame, logic step every $05E6 frames
status: todo
estimate: 60m
depends: E4.4.a, E4.2.a
scope: unity/Assets/Scripts/Loop/; tasks/E4-unity-client/E4.4-unity/b-loop/
owner:
needs: unity
---

# E4.4.b Loop

A fixed 60 Hz frame clock (NTSC 60.0988 Hz) independent of the display rate: every frame runs the
presentation (E4.3) and renders; the Core step runs when the frame counter reaches `$05E6`
(the original main loop waits for `$51` to reach it, 07:C478). Display the PPU frame as a
point-filtered texture with the 8:7 pixel aspect option.
