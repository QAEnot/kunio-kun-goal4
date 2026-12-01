# E13.g notes

Files: `src/Game.Core/Flow/Teams.cs` (T358 id -> original roster, first character, shirt number), `MatchStarter` (teams, any formation and
character order), `MatchConfig` (`TeamLineup.Goalkeeper`, default human order), tests in `tests/Game.Core.Tests/Flow`.

Confirmed:
- all 196 pairs of teams (same team included): HP, speed, defence, skill of the twelve objects equal the ROM records 01:BD18 of their own team;
- Japan 1 against Japan 2, both host sides: 3000 steps, twelve different faces, different kits (rendered: the second team has the original's
  away colours; looked at);
- formations 0-2 give the roles of E12.e; permuted characters land in `$0532`;
- menu equality (E13.b test) repeated with the six menu teams including engine id 14.

T358's teams were compared through the values it shows (E12.e: 84 of 84 players), not by a trace of a match: its Japan 2 uses a separate team
id with numbers 0-5, ours the original roster with 6-11. Same records.

Decisions: a second human of a team is the goalkeeper by default (the original's pads); the order of humans 3-6 (positions 1-4) is ours.
Rejected: a formation for a computer team (the ROM loads its own), humans elsewhere than the four pads (E6).

Open: the mark over a player shows the pad (1-4), so with the second team as host human 2 is marked "1": the mark must use
`MatchStart.PadHumans` (E6/E14). `TeamLineup.Captain` is data only.
