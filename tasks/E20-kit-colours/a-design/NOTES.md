# E20.a notes: a match's kits, shared with every client

## What exists (E16.a)
- **Kit model.** A kit has 8 roles: outline, skin, hair, shirt, shirtShade, shorts, shortsShade, socks. Each role is
  one of:
  - default: the original's colour from the live PPU palette, fades included;
  - an NES colour;
  - an RGB colour.
- **Kit files.** `kits/*.json` hold one entry per team (0-13) and keeper flag. Entries of all packs merge role by
  role in load order. There is no way to keep several kits per team.
- **Kits are keyed by team, not by side.** `SpritePalettes.KitOf(TeamOf(ram, o), keeper)`. So when one team plays
  itself (`MatchConfig.AllowSameTeam`), both sides always get the same colours.
- **Client.** `MatchRunner` applies the whole pack set's kits (`KunioSession.Content.Kits`) through
  `PpuFrameSource.UseKits`.
- **Netplay.** Only E5.a and E5.o (spec) are done; the lobby and messages (E5.c, E5.e) are deferred.
  `docs/NETPLAY.md`: LobbyState (0x10) and Start (0x14) carry `Cfg` and `Ser`. Packs may differ in presentation
  between peers.

## Developer's answers (2026-12-08)
1. **The captain chooses** the kit of their own team. A side without a human captain gets the default kit.
2. **Before the match only:** one kit for the whole match. It is not changed at half time.
3. **Similar colours: the guest side changes automatically.** The guest side (side 1, team 2) gets its second kit; if
   it has none, a darkened variant of its kit.
4. **Variants are named in the kit file:** an optional `"name"` on an entry, several kits per team. An entry without
   a name is the default kit.

## Design

### 1. Kit variants in kit files (Content)
- **Entry field `name`** (optional): 1-16 characters of `a-z 0-9 -`.
  - No name means the default kit, the name `""`.
  - The key of an entry becomes (team, keeper, name). Each key at most once per file.
  - At most 28 entries per file today; the new limit is 14 × 2 × 8 = 224 (8 names per team and keeper flag).
- **Merging across packs and mods,** in load order, role by role, per key: a mod can add an `away` kit or recolour
  one role of the default kit.
- **The kits a team offers:** the distinct names of its field-player entries, default first, then the others in order
  of first appearance in load order.
  - A name's keeper kit is the keeper entry with the same name.
  - If there is none, the default keeper kit is used.

### 2. The match's kits (`MatchKits`, Presentation)
- **Kits are given per side, not per team.** Side 0 and side 1, field players and keeper: 4 kits. This fixes the
  same-team match.
- `SpritePalettes` takes the side kits when they are set. Without them it keeps today's per-team behaviour (classic
  menus, tests).
- **Wire form, canonical: 128 bytes of colours + names.**
  - One role is 4 bytes: kind (0 default, 1 NES, 2 RGB) followed by 3 value bytes.
    - NES: index $00-$3F then 0, 0.
    - RGB: r, g, b.
    - Default: 0, 0, 0.
  - One kit = 8 roles × 4 = 32 bytes, in the order outline, skin, hair, shirt, shirtShade, shorts, shortsShade, socks.
  - Kits in order: side 0 field, side 0 keeper, side 1 field, side 1 keeper → 128 bytes.
  - Then per side: B name length (0-16) + ASCII name, for display only. That is at most 128 + 2 × 17 = 162 bytes.
  - `Read` rejects anything `Write` cannot produce: kind above 2, an NES index above $3F, non-zero padding, a bad
    name.
- **Colours travel, not names.** Every client draws the received colours, even if it lacks the kit file. The name only
  labels the choice in the UI.

  So peers with different packs still see the same colours. The exception is NES colours: each client shows them
  through its own system palette, which is the same as today for everything else.
- **Kits are not in the gameplay hash and not in `MatchConfig`** (`Cfg` is Core and gameplay). The match settings
  carry `MatchKits` beside `Cfg`.

### 3. Clash rule (similar colours)
- **Compared:** the shirt colours of the two sides' field kits, as RGB.
  - A default shirt is the team's own sprite colour 2, which the original loads at 05:BDB0 from the team table
    (05:BDD6, as E16.a found), through the system palette.
  - E20.c checks that table and its indexing against the ROM before using it.
- **Clash:** every channel differs by less than 48 (|Δr|, |Δg|, |Δb| < 48). This is a project choice, open to tuning;
  the same kit on both sides always clashes.
- **On a clash, the guest side (side 1)** gets:
  - its first named kit that does not clash, else
  - its current kit darkened: shirt, shirtShade, shorts and shortsShade at 5/8 brightness (the rule E16.c uses for
    shades), turned into RGB.
- **It is applied once,** when the match settings are final (offline: at match start; netplay: by the server before
  Start).
  - The captain's screen shows the result.
  - The rule is deterministic, so every peer computes the same result. The server's result is the one sent.

### 4. Who chooses, and when
- **Offline:**
  - a "Kit" item in the locker room before the first half (E14.h1, `LockerRoomView.Half == 1`), for each human
    captain;
  - a list of the team's kits by name, with a swatch of shirt and shorts;
  - AI sides get their default kit.
- **Netplay (after E5.c/E5.e):**
  - a MenuEdit action "kit" from a captain for their own side: name plus the 64 bytes of the side's two kits;
  - the server checks the format and the sender's role, applies the clash rule and broadcasts LobbyState with
    `MatchKits`;
  - Start carries `MatchKits` too.
  - The captain sends colours, not just a name, because the server's pack set may not have the captain's mod kit
    file.

### Numbers
| item | value |
|---|---|
| roles per kit | 8 |
| bytes per role / kit / match | 4 / 32 / 128 (+ names ≤ 34) |
| names | 1-16 chars `a-z0-9-`, ≤ 8 per team and keeper flag |
| entries per kit file | ≤ 224 |
| clash threshold | every RGB channel differs by < 48 |
| darkened kit | 5/8 brightness of shirt, shorts and their shades |

## Hypotheses / open
- The default shirt colour per team via 05:BDD6 is from E16.a's notes, not re-checked here. E20.c confirms it.
- The 48 threshold and the 5/8 darkening are this project's choices. Screenshots of a clash case go to the developer in
  E20.d.
- Who picks for a side with two or more humans but no captain yet: the captain role exists in E14.n / E5. Offline, the
  locker room's captains are `LockerRoomView.Captains(config)`.

## Leaves (`assignee: claude`, ≤ 60 min each)
| Leaf | Depends | What |
|---|---|---|
| E20.b | a | Content: `name` in kit entries, variants per team, merge by (team, keeper, name), list of a team's kits; CONTENT_PACKS §3.14 |
| E20.c | a | Presentation: `MatchKits` (per side, 128 B + names, canonical), `SpritePalettes` side kits, clash rule; tests incl. same-team match |
| E20.d | b, c | Client offline: locker-room "Kit" choice for human captains, match applies `MatchKits`, clash at start; RU/EN texts; screenshots |
| E20.e | c, E5.c, E5.e | Netplay: `MatchKits` in LobbyState and Start, MenuEdit "kit"; docs/NETPLAY.md |

E20.e stays blocked until the lobby (E5.e) exists.
