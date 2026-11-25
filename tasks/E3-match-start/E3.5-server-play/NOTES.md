# E3.5 notes

## Files
- `src/Game.Server/ServerPlay.cs` (new): `Execute(args, out, err)` (argument parsing, exit codes 0/1/2) and `Run(...)`.
- `src/Game.Server/Program.cs`: the `play` command.
- `tests/Game.Core.Tests/Start/ServerPlayTests.cs` (new); `tests/Game.Core.Tests/Game.Core.Tests.csproj` references
  Game.Server.

## Behaviour
- `play <rom.nes> --team0 N --team1 N --mode M --humans H --seed S [--steps N] --out match.knrp` (numbers decimal or
  0x/$ hex). `NewMatch` (E3.3.f) from the options; `--humans 0` = zero pads (the options then say one player, the
  minimum of `ClassicMatchOptions`), otherwise pads 1..H from the LCG of `HeadlessMatchRunTests.SeededPads`
  (seed·1103515245 + 12345, a new choice per port every sixth step) seeded with `--seed`.
- End: the card's `$58 = 3, $59 = $0A` (results screen) or — what single matches do — leaving the match screen to
  the menus after the final score screen (match sub-screen $0A after $09; the half-time menu 02/04 after 00/07..08
  returns to the match). Prints `score a-b` (BCD $052E/$052F), steps, final hash, the screen sequence.
- Invalid arguments → exit 2; unsupported options or an unported path → exit 1 with the message.

## Tests
- `PlayRecordsAVerifiableReplay`: ($81, teams 0/1, 1 player, $2525) 2419 steps; ($41, 0/11, 2 players, $6D25)
  7229 steps, 0-3; ($21, 0/7, pads idle, $2527) 7451 steps, 3-1 — every match finished, the replay verifies (−1)
  and its hash equals the printed one.
- `InvalidArgumentsAndUnsupportedOptions`: missing/invalid arguments (2), unreachable seed (1).
- CLI: `play … --team1 3 --mode 0x81 --humans 1 --seed 0x2525` → score 4-0, 6749 steps, hash D866B357458A2E12;
  `replay` of that file: 338 checkpoints, all match.
- Full solution: Core 494 passed / 5 skipped, Presentation 110/1, Oracle 82/1, Content 39, Audio 44.
