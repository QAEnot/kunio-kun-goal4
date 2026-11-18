---
id: E1.7.i
title: Half-time menu in the $57 bit-6 mode (screen $13, 05:92CD)
status: done
estimate: 60m
depends: E1.7.b
scope: src/Game.Core/ClassicHalfTimeMenu.cs; src/Game.Core/AssemblyInfo.cs; tests/Nes.Oracle/SubroutineRunner.cs; tests/Game.Core.Tests/Screens/ClassicHalfTimeMenuBit6Tests.cs; tasks/E1-core-match/E1.7-halftime-submenus/i-bit6-mode/
owner:
needs: rom
---

# E1.7.i Half-time menu in the $57 bit-6 mode (screen $13, 05:92CD)

`ClassicHalfTimeMenu.Step` throws for $57 bit 6 on entry. Port 05:92CD (waits for the NMI to take the attribute buffer — model like ECA9 or document).
