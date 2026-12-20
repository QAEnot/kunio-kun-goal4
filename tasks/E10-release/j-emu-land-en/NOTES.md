# E10.j English Emu-Land edition

## Changes
- Added English BBCode for the post and four-part guide plus posting instructions under docs/emu-land/en/. Created and claimed this new leaf directly in a separate worktree for the developer's request.
- Local preview, downloadable originals, combined BBCode and ZIP are in artifacts/emu-land-052-en/ and artifacts/emu-land-052-en.zip. No screenshots or release data in Git. The Russian edition is unchanged.
- The joke references the real Japan vs Italy 0-8 result from E10.i and the first English run (0-5). A second English game ended 0-8 and provided action shots. The scores imply no gameplay change from localization.

## Verification
- Launched v0.5.2 with its classic pack and separate English profiles. Both --smoke-flow runs reached Results. Options, editor and archive smoke passed. Local --smoke-netplay passed with 76 matching state hashes including draft, spectators, mods and half time. The headless sandbox reported a certificate store warning on startup. No WAN test.
- Captured TeamEditor.tscn using Godot 4.7.2 .NET, the same pack and English settings. The editor intentionally displays both RU and EN names. Release .ru.md references identify Russian guides. Checked English strings against data/text/en.json and inspected all ten selected PNGs.
- Checked all 16 ZIP entries, image bytes, BBCode and spoiler counts, and standalone HTML in Edge at 1152 and 390 CSS pixels. Verified all three copy payloads with a mock clipboard, opened all images at both sizes and verified all ten PNG downloads. No live forum preview or post.

## Follow-up
No gameplay hypotheses. Check permissions for the full release link and preview the attached thumbnails in the forum composer before posting.
