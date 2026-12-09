# E20.f Netplay kits in the client and the hosts — notes

## Files
- `godot/Scripts/Boot/MatchKitChoice.cs`: `TeamKits` (the guest list, now also used by `Build`), `NetRule` (the lobby's clash rule
  from the loaded data), `EditPayload` (MenuEdit 3), `AllOriginal`.
- `godot/Scripts/Net/NetSession.cs`: the in-client host sets `ServerOptions.KitRule = MatchKitChoice.NetRule(...)`.
- `godot/Scripts/Net/LobbyScreen.cs`: in Tactics and Match a line "Kits: left …, right …" (the server's result); in Tactics the own
  side's captain gets a kit list of their team (names from the packs, "default" first) that sends MenuEdit 3 with the colours.
- `godot/Scripts/Net/NetMatchRunner.cs`: draws `Start.Kits` (`SetMatchKits` when not all original, as the offline match E20.d) and logs
  them (`NetMatch kits: …`).
- `godot/Scripts/Net/NetSmoke.cs`: the side-0 captain sends a kit whose shirt is the guest team's own shirt; the smoke fails unless
  Start carries the captain's kit and the guest side changed.
- `src/Game.Server/ServerKits.cs` (new), `HostCommand.cs`: the dedicated server's clash rule from its packs; logged at start.
- `data/text/en.json`, `ru.json`: `net.kit`, `net.kits`, `net.kit_default`.

## Decisions
- **The dedicated server repeats the client's kit-list code** (`ServerKits.TeamKits`, 20 lines): the client's `MatchKitChoice` lives in
  the Godot project, which Game.Server cannot reference, and Game.Content does not reference Presentation. Both read the same
  `ResolvedContent.KitNames`/`KitOf`, default first.
- **No palette, no rule:** a pack set without a system palette sends the captains' kits unchanged (the rule compares RGB); logged.
- **Screen side vs config team:** the picker sends the config team (`SideOf(own)`); the line shows screen sides (left = `HostTeam`).

## Verification
- `--smoke-netplay --smoke-seconds 12`: `hashes-equal checked=9 … kits=clash-resolved side0='smoke' side1='' guest-changed=True`;
  `NetMatch kits: side 0 team 3 'smoke' shirt #FFFEFF, side 1 team 5 'default' shirt #9F9E9F` (team 5's own white given to side 0,
  the guest darkened to 5/8). Screenshot (local, not committed): white home shirts, grey guest shirts.
- Dedicated server started on the classic pack: `kits: clash rule on (the guest side changes)`.
- Tests: Game.Net.Tests `Lobby|Message` 62/62; Game.Content.Tests `Text` 9/9 (RU/EN keys). Client and Game.Server build.

- Fix after the merge: the first run on main failed (`kits=WRONG side0=''`): the smoke sent the kit once, the edit carried a
  revision the server had already moved past (the other client's Ready) and was refused as stale, and the host's pilot started the
  match. The smoke now resends on every state until the lobby shows the kit, and holds the own (host) pilot meanwhile
  (`NetSmoke.HoldsOwnPilot`). After the fix: 4 runs of 4 `hashes-equal … kits=clash-resolved`. A person in the lobby sees the same
  thing as a refused edit: the picker shows the server's kit again and they choose once more.

## Open questions
- The lobby picker is a plain Godot list (like the rest of the E5.m lobby): no shirt/shorts swatch as in the offline KitView.
- The classic pack offers only the default kit per team, so in practice the picker has one row until a mod adds kits.

## Handoff
Done. Kits now travel end to end in netplay.
