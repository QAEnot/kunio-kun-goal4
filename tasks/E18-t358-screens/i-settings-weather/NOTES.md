# E18.i Match settings and weather as T358 02/86 — notes

## Files
- `godot/Scripts/Ui/Screens/MatchSettingsScreen.cs`:
  - `TileCentre`: the hack's centring on 02/86, the tile column left of the exact centre;
  - headings at x 72 / 56 / 56;
  - minutes two tiles apart (`MinutesGap` 16), from x 24;
  - the bots row centred on tiles;
  - the humidity row at x 40: the hack's row starts with a space;
  - the own value's digits are always underlined with white dots 11 lines down, not only while being edited.
- `godot/Scripts/Ui/Screens/WeatherScreen.cs`:
  - title at y 16;
  - block k at y 48 + 32k, values 16 lower;
  - headings centred on tiles; values the same, from x 16 at least;
  - `Heading`: the stepped dotted rules, 3 lines below the top on odd pixels, from x 1 + 8k to 8 left of the text and from 8 right of it to x 255 − 8k.

## Confirmed
Comparison with the T358Machine captures `menus-21` (page 1) and `menus-28` (page 2). The client y is the NES y − 8.

Counted as equal:
- the pack's white (255,254,255) and the hack's (252,252,252);
- the client's teal `$1C` (0,124,141) and the hack's (0,128,136). These are E18.e's "same in practice" colours.

| Page | Pixels differing in shape | Explained by |
|---|---|---|
| Settings | 14 per heading; 18 in the minutes row | the ⚽ black pixels (E18.g); "5" in place of the hack's "1" (developer: 2/3/4/5 мин) |
| Weather | 29 in the Дождь values row, 29 in the Смерч values row | the marker sits on another row in the capture (cursor state) |

Every row's position, the rules' stepped ends and the value spacing match.

Remaining colour-only differences are state: the hack's capture has Трава chosen, the client defaults to Земля. The ♥ is 4 pixels off, a one-colour glyph.

## Hypotheses / open
- **Value-row rule**: "values from x 16 at least" is drawn from the hack's rain row, which sits at 16 where tile centring gives 8. The hack's own rule is unknown. EN strings are not checked against the hack.
- **Custom value while editing**: in the hack its digits are always underlined, so editing now shows no extra mark in the client (the marker stays). The hack's editing look was not captured.
- **Teal**: the hack's teal (0,128,136) still differs from `$1C` by a few RGB steps (E18.e kept `$1C`).

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors, 0 warnings.
- `Test-GodotClient.ps1` with the T358 pack `pack18j`:
  - MATCH SETTINGS ok;
  - WEATHER ok;
  - FLOW ok (5 locker rooms);
  - all smokes ok.

## Handoff
Next in E18: l (tactics), m (forecast); then k, p, q, r.
