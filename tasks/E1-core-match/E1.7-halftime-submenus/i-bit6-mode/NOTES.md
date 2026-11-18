# E1.7.i notes

Files: `src/Game.Core/ClassicHalfTimeMenu.cs` (`TeamTitle`, bit-6 entry no longer throws, `Handles` accepts
it), `src/Game.Core/AssemblyInfo.cs` (InternalsVisibleTo the Core tests), oracle `SubroutineRunner.StopAt`,
`tests/.../Screens/ClassicHalfTimeMenuBit6Tests.cs`.

Confirmed: 05:8FF9 with $57 bit 6 loads screen $13 (E828), then 05:92CD writes the team name
05:9313[($052C,team & $0F) · 2] as six tile pairs (AD91) for $204B/$206B and waits at 930D until the NMI
has taken the $0693 buffer. 1000 ROM runs stopped at 930D match Core's 80DF + `TeamTitle` (with the far
call still open: $F7 = $80).

Modelled, not verified by the oracle: the wait itself (full NMI) is an immediate EFAD flush — the same
convention as D062 (one fade step per frame) and menu $0D's ACFC.
