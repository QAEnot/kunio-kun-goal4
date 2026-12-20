# E10.i Emu-Land materials

## Changes
- Added a Russian invitation, setup guide with four BBCode spoilers and author instructions in docs/emu-land/. The request arrived directly with no existing card. Created and claimed this leaf in a dedicated task worktree.
- Prepared artifacts/emu-land-052.zip and artifacts/emu-land-052/index.html locally. The HTML embeds ten original captures, supports copying the title or either post length, and downloads PNGs. No images, ROM data or binaries are tracked. Nothing was posted.
- In the game development section, recent PC remakes use [PC] in the title. Forum rule 2.13 limits inline IMG to 700 px per side and 150 KB. Use attachment thumbnails for editor frames. The author should check distribution permissions for the linked classic pack against rule 2.7 before posting.

## Verification
- GitHub latest release API returned v0.5.2, kunio-20261220-f0fb5a8.zip. SHA-256 matched the local ZIP. Checked executable, pack and help paths. Cross-checked input bindings, menu labels, draft, room fields and editor steps in the tagged tree.
- Ran the release client headless with its classic pack, an isolated profile, --smoke-flow --smoke-shots and --smoke-netplay. Full game reached Results (Japan 1 vs Italy 0-8). Options, team editor and match archive passed. Local netplay passed 88 state hash comparisons, draft, spectator and break checks. The sandbox logged a certificate store warning at startup. No external server or WAN tests.
- Game frames came from those runs. Captured the editor's TeamEditor.tscn at the same revision using local Godot 4.7.2 .NET and the release pack after the exported editor did not capture via --script. Kept raw PNGs and verified the packaged bytes. No user mods were edited.
- Checked all 16 ZIP entries, balanced tags, four spoilers, screenshot sizes and local HTML in headless Edge at 1152 and 390 CSS pixels. Verified copy payloads with a mock clipboard and all ten enlarged images. No preview in the actual forum composer.

## Follow-up
No gameplay hypotheses. Confirm posting permissions and use the forum preview before inviting players. The Friday time is an illustrative reply only.
