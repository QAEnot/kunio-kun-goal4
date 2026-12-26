# Lobby invitations

## Sharing a room

Open **Invite to lobby** or press F6 during the draft. For a listen server, check the address reachable from the guest's network. A local host connection uses loopback internally. The host can supply a LAN address or a reachable public hostname for sharing. Invitations do not configure NAT, port forwarding or server allowlists.

Choose a file in Downloads, clipboard text or a `kunio://join/…` link. Some messengers treat custom links as plain text. Paste that text with Ctrl+V on the network screen. Keep every form private. Files contain data and never require a shell or script. The link can appear in the Windows process command line.

Direct hosts and clients authenticated with the normal room key can issue temporary passes. The default is one entry within one hour. Select 15 minutes, one hour or 24 hours and one, twelve or unlimited entries. A spectator pass cannot switch to the draft. **Revoke** invalidates all passes issued by the current connection for future entries. A guest who entered with a pass can forward its remaining uses. A spent pass cannot reconnect, grant more uses or survive a restart of the server. Request a fresh invitation if necessary. A successful authentication consumes one entry, including when a version mismatch leads to the update or spectator screen.

The permanent-key option and Mednafen use the original private invitation. Everyone holding one can recover and reuse its key. A relay password stays local. Opening a relay invite only joins an existing room. Network-menu Copy still uses the original format.

## Receiving an invitation

In an exported Windows client, accept the registration offer on the first normal visit to Network or use F6 there. Registration writes the file and URI handlers under the current user's Software\Classes. Register again after moving the game. Windows may ask which app to use. Without registration, drop the .kunio file on the game executable or into the running game. Command-line launch also accepts `-- --invite "<absolute path to file.kunio>"`.

Opening an invitation skips the intro when the pack loads. Another launch forwards validated data to the first listening client of the same Windows account. The same direct endpoint or matching relay room brings the window forward. Changing rooms needs confirmation. Inspect the destination, edit the suggested name or select Watch, then join. The local name limit is 32 UTF-8 bytes. The game identifies players by ID and permits duplicate display names. An empty profile gets an editable Player_#### suggestion.

The network screen's F6 menu stores an optional default name and automatic entry setting in user://invitations.cfg. Automatic entry is off by default. It requires the exact direct address, port and permanent key in the selected saved profile and a valid name on the network screen. Temporary invitations, relay connections, pastes and room switches require confirmation. Invitations never overwrite network profiles or carry a reconnect token.

## Short codes

The optional directory is a separate .NET 8 web service. For local testing run

```powershell
dotnet run --project src/Kunio.Invites -- --urls http://127.0.0.1:51879
```

Set the same trusted HTTPS origin in both clients' Network → F6 settings, save and reopen the menu. The fallback is KUNIO_INVITES_URL. Plain HTTP is accepted only on loopback. For public access expose the service through HTTPS with request limits. Keep request and response bodies out of logs. This repository provides no public directory.

The sender chooses Short code in the lobby. The guest pastes the code or types it in Network → F6. Codes have ten random characters with a dash in the middle. They resolve for up to ten minutes, independently of the pass lifetime. Resolving a code does not consume an entry. The directory sees the destination and the entire temporary credential. Use only a trusted operator.

POST /v1/publish accepts a canonical v2 invitation as text. POST /v1/resolve takes a code and returns that text. Both require Content-Length up to 512 bytes. The service keeps up to 2048 entries in memory, rejects expired entries and prunes them on publication. There is a global 120 requests/minute limit. Restarting clears the directory. Games continue without it.

## Network extension

The optional reliable message 0x43 carries Issue (minutes U16, uses U8 with zero unlimited, watch-only U8), RevokeMine, Granted (32 ASCII bytes), Revoked or Denied. Ordinary connections keep their existing protocol and DTLS identity. Older servers cannot issue tickets. Update both ends for temporary invitations.

A direct server creates 24 random bytes per pass. The first eight Base64URL characters identify a pass in the KN2 DTLS identity. The complete credential is used with the existing RoomKey implementation for both DTLS and the application handshake. The server checks proof, role capacity, expiry and remaining entries before Welcome. The server keeps up to 16 live passes per issuing connection and 256 per room. Rotating the room key invalidates outstanding passes. Only existing authenticated users with the room key may issue new passes.
