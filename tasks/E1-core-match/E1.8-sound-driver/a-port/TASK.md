---
id: E1.8.a
title: Port 00:8006 (requests) and 00:8183 (frame update) with APU output
status: done
estimate: 60m
depends:
scope: src/Game.Core/Sound/; src/Game.Core/ClassicSoundEffects.cs; tests/Game.Core.Tests/Sound/; tasks/E1-core-match/E1.8-sound-driver/a-port/
owner:
needs: rom
---

# E1.8.a Sound driver port

Literal port of the request entry 8006 (commands $00, $01..$7F, $FB..$FF, silence) and the frame update
8183 (9 channels, stream commands 00:836E/838E, envelopes 86A3, vibrato 88D9, pitch 8832, the RAM
trampoline $07E1 `STA $40xx / RTS`). ROM differential: oracle call of 8183/8006 on random driver states,
RAM and the APU write sequence compared.
