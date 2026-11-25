# E3.3.e.1.h notes

## Files
- `src/Game.Core/Start/ClassicMenu2Helpers.cs` (new): `Setup` (05:8731), `Tables` (05:87DC = 8205 over 05:87DF).
- `src/Game.Core/Screens/HalfTime/ClassicMenuScreen9.cs` (outside scope, two changes): `Draw` (8953) is now
  `internal` so 8731 reuses it; its inlined 8A79 replaced by `ClassicMenuScreen1.PasswordText`, which fixes the
  scratch $1C (the ROM leaves $0A; the copy left the B8A5 value). Menu 9's own ROM test still passes (2820 calls).
- `tests/Game.Core.Tests/Start/Menu2HelpersTests.cs` (new, 2 tests).

## Confirmed (ROM)
- 871A: fresh ($59 bit 7 clear) 80DF + 8731; every call 87DC, then EC8F over 05:872D by $05C9 (875D, 876B: two
  states, leaf i).
- 87DC is `JSR 8205` followed by its table 05:87DF (17 88 E7 87, the same row for both states).
- 8731: $05CA := $FF, $61 := 5, $052C := 0, $05AE/$05AF := 1, $05B8/$05B9 := $26/$27, EE9A ($4E := 5), 8953 (the
  screen with rendering off: marks from $053E.., numbers $0558/$0557/$0555, password from B8A5 into $046E.. and
  the buffer, EFAD), sound $0A.
- 8953 is the routine menu 9 (05:8893) already uses for its fresh entry.

## Tests (ROM, banks 10/11)
- 87DC (entry 8724, stop 8727): 2000, states 0 and 1.
- 8731: 2000 with the PPU model and the ECBF NMI, paths no marks / some marks / all marks.
  Constraints: $58 = 2, $59 = $82 (80DF ran; EFAD depends on the sub-screen), sound driver idle, queues flushed;
  $053E.. in the game's form (count | 05:B989) in about half the cases.
- Full Core: 439 passed / 5 skipped (Presentation 110/1, Oracle 82/1, Content 39, Audio 44 unchanged).

## Hypotheses
- Screen 2 shows the result of the password (the per-player marks and the three numbers) and re-encodes it as a new
  password; the gameplay meaning of $053E.. / $0555 / $0557 / $0558 is not confirmed.

## Handoff
- Leaf i (871A states 875D/876B) uses `Setup`, `Tables`, and `ClassicMenuScreen1.PasswordText` (8AA8/8AB7 are
  inside it).
