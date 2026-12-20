# E37.1.a

The developer authorised Codex to complete E37 on 2026-12-20. E37.1.b?d cover publishing, enforcement and local integration. No single vendor key. An operator can distribute the same signed manifest from any mirror. Each install trusts independent PEM public keys outside downloaded version directories. Compared to a quorum this allows one community publisher per build and straightforward fork support. Quorum support remains future policy.

| Case | Expected action |
| --- | --- |
| First use or fork | Obtain a public key independently and compare its fingerprint before adding it locally. A server offer cannot add trust. |
| Local trusted root | Keep manual offline launch working, including unsigned archives. |
| Signed offer, older version or cached binary | Require an allowed signer and matching file digests, including updater and editor components. Maintain explicit consent and side-by-side installation. |
| Unknown, changed, unsigned or revoked | Decline network installation and automatic launch. Preserve spectator and cancel paths. |
| Rotate | Add the new verified public key, then remove the retired key. Check again at installation and launch. |
| Server package | The client checks the same signatures. Operators still start servers manually. |

The network offer provides manifest hashes, UpdateFlow selects packages, PackageDownloader plans reuse and download, UpdateInstaller moves staged files and VersionStart finds installed clients. The trust list is managed locally by the player. No embedded production credentials. Test baseline 48/48 Game.Update.Tests. Board check clean.
