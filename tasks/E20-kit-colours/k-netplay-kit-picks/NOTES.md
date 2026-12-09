# E20.k notes

## Files
- `src/Game.Net/Lobby/KitTable.cs` (was KitRules.cs): the lobby's kit rules (clash test, random non-clashing pick, match kits
  from picks); `KitTable.From(T358SpriteImage)`; tests inject their own.
- `src/Game.Net/Lobby/Lobby.cs`: picks by config team (`Pick(team)`), `KitClash`, `KitTable`. MenuEdit 3 = team, field, keeper
  (Team select after the side's pick, Tactics; captain only), then `UpdateKits` and `Advance`. Picks reset to `KitPick.Default`
  on entering Team select (from the Room or "next game") and in the Room; kept into Tactics and the match. A side without humans
  draws `RandomAgainst` once its team is picked and again when a captain's pick comes to clash. Two humans' clash: Team select
  does not advance, `CanStart` = "kits clash". `Kits` = table's `ToMatchKits` (else Original). The E20.e clash rule is gone.
- `src/Game.Net/Messages/LobbyMessages.cs`: LobbyState + 4 bytes of picks + B kit flags (bit 0 clash); Start + 4 bytes of picks.
  `HandshakeMessages.CurrentProtocol` = 2.
- `src/Game.Net/Server/ServerOptions.cs`, `ServerCore.cs`: `KitTable` option; Start carries the picks.
- `src/Game.Server/ServerKits.cs`, `HostCommand.cs`: the table from the packs' sprite image (`content.SpriteImage`), logged
  ("kits: T358 kit table on" / "no T358 sprite image").
- `godot/Scripts/Net/NetSession.cs`: the in-client host's table from `KunioSession.SpriteImage`; the own captain sends the team's
  saved kit (`MatchKitChoice.Saved`, else the side's default) once its team is picked (`SavedKits`, off in the smoke).
- `godot/Scripts/Net/LobbyScreen.cs`: the picks of both sides and the red clash line in Team select / Tactics / Match; a captain's
  temporary ◀▶ buttons for shirt and shorts (saved per team) until E20.l/E20.m bring the game's screens. Named-kit list gone.
- `godot/Scripts/Net/NetMatchRunner.cs`, `MatchKitChoice.cs`: `NetKits` (picks with T358's image, else Start.Kits),
  `NetPayload`; `NetRule`/`EditPayload` removed.
- `godot/Scripts/Net/NetSmoke.cs`: the side-0 captain first wears side 1's shirt (the lobby must hold), then 5B11; the host's pilot
  waits in Tactics until then.
- `data/text/*.json`: `net.kits` shows the picks; `net.kit_default` dropped. `docs/NETPLAY.md` §3/§5 updated (protocol 2).

## Confirmed
- Net smoke (twice): `KUNIO SMOKE NETPLAY hashes-equal … kits=picks 5B11/3A3A clash-held=True`; `NetMatch kits: 5B11 / 3A3A`.
- Sizes: Start 215-247 bytes, LobbyState ≤ 327.

## Hypotheses / open
- A side without humans in Team select keeps the side's default until its team is picked (the menus show the team under the
  cursor's kit offline; E20.l decides what the net screen shows).
- The first net smoke attempt seemed to hang under a PowerShell `$out = & godot` capture; with output to a file it ran in
  ~20 s twice. Not a code issue as far as seen.

## Tests
- `python scripts/task.py test Game.Net.Tests "Lobby|MessageCodec|ServerCore"`: 78 of 78 passed (new: CaptainsSendKitPicksInTeamSelectAndTactics,
  AComputerSideTakesAKitThatDoesNotClash, WithoutAKitTablePicksGoOutAsChosen; codec picks and flags).
- `./scripts/Test-GodotClient.ps1`: SMOKE OK. Net smoke: `godot --headless --path godot -- --smoke-pack artifacts/packs/classic --smoke-netplay`: ok.

## Handoff
- E20.l: the net team select on `TeamSelectScreen`: MenuEdit 2/3 from the screen, LobbyState's picks and `KitClash` into it.
