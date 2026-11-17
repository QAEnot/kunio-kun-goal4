---
id: E4.6.a
title: Survey the sound driver (bank 00) and plan the APU
status: deferred
estimate: 60m
depends: 
scope: research/notes/SOUND.md; tasks/E4-unity-client/E4.6-audio/a-survey/
owner:
needs: rom
---

# Sound survey

The driver is called from the NMI (bank 00, request path 00:8046 is ported as `ClassicSoundEffects`). Describe its state ($0700..$07FF), the per-frame update, the APU register writes, DPCM use, and plan an engine-independent driver port + APU synthesis.
