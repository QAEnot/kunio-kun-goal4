---
id: E1.2.j
title: Movements $0E (837D), $3D (8835), $59 (87FC) on already ported addresses
status: done
estimate: 20m
depends: 
scope: src/Game.Core/ClassicAirMovement.cs; tests/Game.Core.Tests/Movements/Player/Cases837D.cs; tests/Game.Core.Tests/Movements/Player/Cases8835.cs; tests/Game.Core.Tests/Movements/Player/Cases87FC.cs; tasks/E1-core-match/E1.2-player-movements/j-shared-addresses/
owner:
needs: rom
---

# E1.2.j Movement numbers that share a ported handler address

Found by auditing table 06:803F against the registry (the headless run stopped on $3D at 8835).
The air-handler gate listed only the movement numbers seen so far; three more numbers point to
ported addresses. See `NOTES.md`.
