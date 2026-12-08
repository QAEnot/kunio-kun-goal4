# E20.d notes: kit choice in the locker room; the match draws the match kits

## What was done
- **Locker room item "Форма" / "KIT"** (`LockerRoomScreen.Item.Kit` = 7):
  - It sits in the left column's free row 22, between Игроки and В игру. That cell is empty in the original's 05:90EE table.
  - It is shown and enabled only before the first half (`LockerRoomView.Half == 1`). One kit for the whole match (developer, E20.a).
  - Cursor moves (`LockerRoomScreen.Next`): the original's 05:90D2 table. With Форма enabled, Игроки↓, В игру↑ and
    Характ—ки←/→ go to Форма. From Форма, ↑ goes to Игроки, ↓ to В игру and ←/→ to Характ—ки. Without Форма the
    table is unchanged (smoke checks В игру↑ → Игроки).
- **Kit screen** (`KitScreen`, `KitView`, `Scenes/Ui/Kit.tscn`):
  - Title "⚽ Форма команды" / "TEAM KIT".
  - Lists the team's kits (E20.b `KitNames`, the default first, at most 8). The default kit is shown as
    "Основная"/"HOME"; named kits by their name in capitals.
  - Each kit has a shirt and a shorts swatch (canvas indices 0x50+, RGB through `UiScreenView.Recolour`).
  - ↑/↓ move with a wrap, A or Start chooses, B goes back without a change.
- **Choice and match kits** (`Boot/MatchKitChoice.cs`):
  - `Names[configTeam]` holds the choice. `MatchRunner.EndVersus` resets it at a new match (with Music and tactics).
  - `Build(config, content, rom, palette)`:
    - side 0 is the left side (`HostTeam`);
    - a side with humans gets its captain's choice, a computer side the default;
    - a name the pack set does not offer falls back to the default;
    - then `KitClash.Resolve` runs over the guest's kits.
  - `Rgb` resolves a default role to the team's original sprite colour 2 (05:BDD6, 07:D1B7) for swatches and logs.
- **Match:**
  - `MatchRunner.OpenMatch` builds the kits for every new-menu match and prints `Match kits: …`.
  - It calls `PpuFrameSource.SetMatchKits` when any of the 4 kits is not all-original; otherwise the per-team kits
    stay, as before.
  - This happens before `UseT358Players`, so T358 players share the same table, which carries the side kits.
- **Smoke:**
  - `KitSmoke` (RomPicker) covers the locker room moves with and without Форма, the kit screen (wrap, choice),
    `e20d-kit.png`, the same-team `Build` and a different-teams `Build`.
  - `--smoke-same-team` / `Test-GodotClient.ps1 -Play -SameTeam`: a new-menu match, team 0 against itself, both sides
    the computer's.
  - FlowPilot's locker tour opens Форма first.
- **Texts (RU/EN):** `locker.kit`, `kit.title`, `kit.default`.

## Confirmed
- **Same team (classic pack, team 0 vs team 0):** side 0 shirt `#FFFEFF` (original), side 1 shirt `#9F9E9F`. The pack
  has no second kit, so side 1 gets its kit darkened to 5/8 by the clash rule.
  - Screenshot: home white, guests grey, outlines and skin the same.
  - `scratchpad/e20d/e16c-match-1700.png` (not committed; regenerate with `KUNIO_SCREENSHOTS`,
    `KUNIO_MATCH_SHOTS=1700`, `-Play -SameTeam -Skip 1500`).
- **Different teams in default kits (flow, team 0 vs 2):** both shirts are original. No clash, nothing applied, the
  same picture as before.
- **The pack's sparse PRG** has the bytes `KitClash` reads (05:BDD6, 07:D1B7 and the colour tables): no failure from
  the classic pack.

## Hypotheses / open
- **The clash colours are a project choice** (threshold 48, 5/8 darkening), waiting for the developer's look at the
  screenshots.
- **The classic pack has one kit per team,** so the list shows one row. A list with named kits was not seen in a
  picture; that needs a mod pack with `"name"` entries.
- **Shorts swatch of a default kit:** white, the team's colour 2 (E16.a: the original draws shirt and shorts in it).
- **Headless new-menu matches run at about 20 steps/s against 30** for the power-on path. That is the same with
  kits switched off (checked with a temporary switch, removed), so it is not caused by E20.d.

## Tests
- `Test-GodotClient.ps1 -Play -SameTeam -Skip 1 -Autoplay`: `KUNIO SMOKE OK`, `KUNIO SMOKE KIT ok`.
- `Test-GodotClient.ps1 -Shots …` (flow): `KUNIO SMOKE FLOW ok: 0-8, winner 2, locker rooms 7`.
  - Screens: … LockerRoom > Kit > LockerRoom > Tactics > … > Results.
  - Форма is shown before half 1 and absent before half 2.
- `finish`: the standard smoke.

## Handoff
- E20.e (netplay) waits for E5.c/E5.e.
  - A captain's choice will travel as a MenuEdit "kit" with the colours (`MatchKits` side bytes).
  - `MatchKitChoice.Build` is the offline counterpart of the server's step.
