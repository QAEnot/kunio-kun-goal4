# E6.d notes

## Files
- `src/Game.Core/Flow/HumanSetup.cs` (new): `Apply` — `$0650` bit 7 per object from `HumanControl`, `$068C/$068D` from
  `$065A/$065B`, `$0568..$056B` = the window's residents' objects; `AfterSetup` hook (humans set, not in a shootout).
- `src/Game.Core/ClassicKickoffSetup.cs`, `ClassicSecondHalfSetup.cs`: the hook at the end of 00:BB13 / 05:BB84.
- `src/Game.Core/Flow/MatchStarter.cs`: the four-pad line-up keeps today's path; any other valid line-up builds `HumanControl`
  (object = engine side + 2·position, captains per side), `$5D` = 4, `HumanSetup.Apply` at the end. `MatchStart.Extended`,
  `MatchStart.Humans()` (a new copy), `MatchStart.Match(rom, rules)`. The "need E6" rejections are gone (bot speed and the CPU
  team's formation stay).
- Outside scope (needed):
  - `src/Game.Core/Flow/HumanControl.cs`: captains per side (`Captain`, `SetCaptain`, +2 bytes: `Size` 134); the parity rule
    "odd human = team 0 = even objects" removed: with `HostTeam` = 1 config team 1 plays engine side 0, and human numbers do not
    depend on the host side (NETPLAY.md). A human's side is its object's.
  - `src/Game.Core/Flow/HumanWindow.cs`: the captain comes from `HumanControl.Captain` (fallback: the side's lowest-numbered human),
    sides by object parity.
  - `godot/Scripts/Ui/Screens/WeatherView.cs`: an extended start is refused with a message until E6.h (the client steps 4 pads).
  - Tests: `MatchStarterTests.UnsupportedConfigsAreRejectedAndOthersExtended` (the former E6 rejections now start extended),
    `HumanControlTests` (size, captains, no parity rule), `HumanWindowTests` (diff lists every byte).

## Confirmed
- `$5D` must stay ≤ 4: 00:BB13 writes `$0568+x` from 00:BDB9 for x < `$5D`, sets the movements of objects $0E + 0..`$5D`
  (markers), and 05:BB84 reads `$5D` entries of 05:BD02's list. Extended matches use 4 (a classic value) and `HumanSetup` rewrites
  what they set.
- Slots 2/3 hold the second humans' objects (not $FF, as the card said): with the classic line-up as humans the window then stays
  byte-exact (`HumanWindowTests`: 6000/6000 steps after the hooks), and the markers (07:CBE8, `$0568+slot`) follow two more humans.
- 6 v 6, 3 v 1 (host team 1: sides swapped) and 0 v 2 (humans on positions 2 and 4): `$0650` bits, `$068C/$068D` and the four
  slots are right after the start and after every kickoff setup: 2, 6 and 3 kickoffs, each case including the second half's
  (after 05:BB84); 3v1 and 0v2 include kickoffs after goals.
- Without E6.e the 6 v 6 run stalls at the first set piece (`$59` = 6, `$5C` = $44, human taker object 7), as the E6.a probe
  found; the test hands the taker to the AI while `$59` = 6.

## Hypotheses / open
- The CPU team byte `$052C` bit 7 stays "no humans in the team"; a team with humans only off position 0 is not a CPU team.
- A captain without an object (moved to the AI by E6.g) falls back to the side's lowest-numbered human.

## Tests
- `HumanSetupTests|MatchStarterTests|HumanControlTests|HumanWindowTests|T358PassesTests|PauseFlowTests|HeldBreakTests|
  PenaltiesTests|ClassicKickoffSetup|SecondHalf`: 51 passed, 0 failed. Client build: 0 errors.

## Handoff
- E6.e: the set-piece taker to the AI (remove the test's workaround in `HumanSetupTests`).
- E6.f: penalties (`HumanSetup.AfterSetup` skips `$57` bit 5).
- E6.h: drop the `WeatherView` refusal; build the match with `MatchStart.Match` and step 12 bytes.
