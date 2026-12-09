# E20.e Netplay kits — notes

## Files
- `src/Game.Net/Game.Net.csproj`: references Game.Presentation (`MatchKits`, `Kit`, `KitClash`; engine-independent, no float).
- `src/Game.Net/Messages/LobbyMessages.cs`: `LobbyState.Kits` and `Start.Kits` after Ser (optional constructor argument, default
  `MatchKits.Original`); reading uses `MatchKits.Read`, so anything `Write` cannot produce is a malformed message.
- `src/Game.Net/Messages/Wire.cs`: `SpanReader.Rest`.
- `src/Game.Net/Messages/MessageType.cs`: MenuEdit kind 3 renamed `Colours` → `Kit` (same value).
- `src/Game.Net/Lobby/Lobby.cs`: MenuEdit 3, `Kits`, `KitRule`, reset of the kits.
- `src/Game.Net/Lobby/KitRules.cs` (new): `KitRules.Classic(rom, systemPalette, teamKits)` → the clash rule delegate.
- `src/Game.Net/Server/ServerOptions.cs` (`KitRule`), `ServerCore.cs` (passes it to the lobby; Start carries `Lobby.Kits`).
- Tests: `MessageCodecTests` (random kits in the round trip generator, sizes, malformed kits), `LobbyTests` (2 new),
  `ServerCoreTests` (Start carries the lobby's kits). `docs/NETPLAY.md` §3 (sizes, Kits form) and §5 (MenuEdit 3).

## Decisions
- **Payload of MenuEdit 3:** B config team, B name length, name, 64 bytes (field kit, keeper kit). The lobby builds a full
  `MatchKits` wire form with only that side filled and reads it with `MatchKits.Read`: one validator for both paths.
- **Side numbering:** the payload names the config team (like Team pick and Line-up); `MatchKits` sides are screen sides, side 0 =
  config team `HostTeam` (as the offline `MatchKitChoice.Build`).
- **When:** Tactics only (teams known, before the match: developer 2026-12-08 "before the match only"). Kits reset to the defaults
  on entering Tactics, at Next game, on Abandon and when the lobby falls back to the Room; they stay for the match and its result.
- **Who:** that side's captain only. A side without humans keeps its default kit (developer: AI sides wear the default); the host
  does not choose for it (unlike Line-up).
- **Clash rule:** applied by the server to the captains' choices on every kit edit and reset (so a later edit of side 0 can undo an
  earlier darkening of side 1). It needs the ROM, the system palette and the server's kit lists, which Game.Net does not own: a
  delegate in `ServerOptions.KitRule`; `KitRules.Classic` builds it from `KitClash.Resolve`. Null: the choice goes out unchanged.

## Verification
- `python scripts/task.py test Game.Net.Tests "Lobby|Message|StartIsSent"`: 63/63 passed.
- Sizes: Start 81 → 211 bytes (default kits; 243 with two 16-character names), LobbyState ≤ 160 → ≤ 322.
- Client (`godot/Kunio.Client.csproj`) and `src/Game.Server` build.

## Not done (outside scope)
- Nobody sets `ServerOptions.KitRule` yet: the dedicated server (`src/Game.Server`, pack → ROM image, palette, kit lists) and the
  in-client host (`godot/Scripts/Net/NetSession.cs`, from `KunioSession`) each need one line with `KitRules.Classic`.
- The client does not send MenuEdit 3 (no kit choice in the E5.m lobby) and the network match does not draw `Start.Kits` yet
  (`PpuFrameSource` needs the side kits as in E20.d).

## Handoff
A follow-up leaf (≈ 45 min): set `KitRule` in both hosts, a kit picker for captains in the lobby's Tactics, apply `Start.Kits` in
`NetMatchRunner`.
