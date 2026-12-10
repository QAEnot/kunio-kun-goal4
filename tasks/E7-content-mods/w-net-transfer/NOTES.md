# E7.w notes

## Files
- `src/Game.Net/Messages/ModMessages.cs` (new): ModFile, ModOffer, ModList 0x16, ModRequest 0x17, ModChunk 0x18; `MessageType`,
  `MessageCodec`; protocol 5.
- `src/Game.Net/Mods/ModTransfer.cs` (new): `ModOfferSet` (server: files in memory, one chunk per request), `ModDownload` (client:
  cache folder per mod version, SHA-256 checks, cached files kept, 64 MiB limit).
- `src/Game.Net/Server/ServerOptions.cs`, `ServerCore.cs`: `Mods`; ModList after Welcome; ModRequest answered.
- `src/Game.Net/Client/NetClient.cs`: `UpdateGameplay(hash, packList)` (new PeerInfo).
- `src/Game.Content/Packs/ModShare.cs` (new): a mod folder's files by its manifest; the content's mods in load order.
- `src/Game.Server/HostCommand.cs`: offers the `--mods`; `godot/Scripts/Net/NetSession.cs`: the listen server offers the mods
  folder's loaded mods; the client downloads, loads base pack + the room's mods, sends its hash; Leave restores its own content.
- `docs/NETPLAY.md` §3 (messages), §5 "Mods".

## Tests
- `ModTransferTests` (4): codec round trip and bad paths, download into the cache and reuse (6 requests, then 0, then 1 for a changed
  file), a bad chunk stops the download, ServerCore sends ModList after Welcome and serves a whole download (11 400 bytes).
- `MessageCodecTests` with generators for the three messages.

## Decisions
- Files are offered whole per mod folder (manifest.json first), so the client loads exactly the server's mods; the client's own mods
  are not mixed in (a different set would give another hash).
- The download is driven by the client, one request per chunk (no flooding the reliable channel).

## Open
- The UI shows the download only in the log line (E7.x).
