# Security scope and evidence

Baseline from the local review on 2026-12-20. Recheck the relevant paths before changing behaviour.
The previous 177 passing tests covered selected cases. They provide no assurance about deployed servers or
capacity under load. No disclosure of a peer address through the nickname was demonstrated.

| Boundary | Observed behaviour | Follow-up |
| --- | --- | --- |
| Lobby | `src/Game.Net/Messages/Wire.cs` limits strings to 32 UTF-8 bytes. `Players` in `LobbyMessages.cs` carries IDs, flags and names. | E37.b keeps addresses out of player and spectator messages. |
| Direct play | The UDP endpoint sees remote addresses. A player hosting directly is that endpoint. The dedicated admin view includes addresses. | E37.2 covers protection in transit. E37.b documents visibility. |
| Relay | [Mednafen](../../docs/MEDNAFEN.ru.md) sees connections. Game code gets relay IDs. Session and broadcast protection are separate from direct UDP. | Preserve relay behaviour and its restrictions on downloads. |
| Game authority | `ServerCore` grants lobby host by configured name. The separate admin HTTP API uses a bearer token. | E37.c keeps these capabilities distinct. |
| Client profile | `NetConfigs.ToSections` includes the room key when saving a profile. | E37.d covers storage, migration and forgetting secrets. |
| Updates | [UPDATES §8](../../docs/UPDATES.md#8-deferred-trust-model) defers signing. The server supplies both the package and its expected hashes. | E37.1 covers publisher trust and consent. |

Use synthetic local fixtures and disposable secrets. Keep real addresses, tokens, private keys, traces and
packages out of git. Record actual test coverage separately from untested assumptions.
For a decision that changes existing developer policy, document the choices and mark the dependent decision
card `needs: user`. Keep independent work available. Use the template for new leaves and check scopes against
other open work. Keep gameplay, offline play and the engine-independent libraries intact.
