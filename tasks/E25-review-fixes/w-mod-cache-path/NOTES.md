# E25.w notes

## Files
- `src/Game.Net/Messages/ModMessages.cs`: `ModOffer.ValidVersion` (one plain ASCII segment, 1-32 chars, not `.`/`..`); the
  constructor refuses other versions, so a bad ModList fails decoding (the codec turns the ArgumentException into a FormatException).
- `src/Game.Net/Mods/ModTransfer.cs`: `ModDownload.Start` resolves every file path with `Path.GetFullPath` and fails the download if
  one is outside the cache folder (defence in depth; unreachable with the message rules).
- `tests/Game.Net.Tests/Mods/ModTransferTests.cs`: `AServersModVersionCannotLeadOutOfTheCache` (bad and good versions, a tampered
  wire, folders inside the cache). `tests/Game.Net.Tests/Messages/MessageCodecTests.cs`: the random ModList uses valid versions.
- `docs/NETPLAY.md` §5 Mods: the naming rules.

## Finding (confirmed)
Before the fix a version such as `x/../../../Desktop/a` (≤ 32 UTF-8 bytes) put a mod's folder `<…>/Desktop/a-<12 hex>` outside
`net-mods/`; file names were already restricted. Pack manifests use semver, which the new rule accepts, so real mods are unaffected.

## Tests
`python scripts/task.py test Game.Net.Tests "ModTransfer|MessageCodec|Mods"`: 54 passed.
