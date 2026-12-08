# E18.h Team select as T358 02/85: notes

## Captures
The emulator `T358Machine` draws the team names with wrong tiles. Instead, the developer said (2026-12-08): "сними скриншоты через эмулятор".
- **Tool**: a copy of `D:\NST\Mednafen 0.9.48.C0_doom` in the scratchpad, with `MEDNAFEN_HOME` set to the copy, so the original stays untouched.
- **Input**: keys sent with `SendInput` (scan codes); F9 saves a snapshot.
- **Size**: 256 × 224, the same lines as the client canvas.
- **Files**: kept in `artifacts/t358/dev/0285-*.png` (git-ignored).

| File | State |
|---|---|
| 1-autoban | "Автобан? ▶Нет 01" |
| 2-list-blink-off, 3-list-markers, 3b-list-active | lists active, markers "1"/"2" blinking |
| 12/13/14-list-down1/down2/up | side 0 scrolls; its players change team |
| 4-p1-chosen, 8-p1-a, 9-both-a | after A: ▶ at the pick, the marker by the lower player |
| 6/7-down-kit, 10-right-kit, 11-b-back | after the pick the d-pad changes the kit colours; B takes the pick back |
| 5-statistics | the Статистика tab: Всего Голов, Гостевые Голы, Последний Матч |

## Files
- `godot/Scripts/Ui/Screens/TeamSelectScreen.cs`:
  - header at y 16, "n на n" at y 32 and the score at y 160, each one tile right of the centre (`HackCentre`);
  - autoban: "Автобан?" at x 64, the arrow object (type 5 frame 2) at 136, the value at 144;
  - tabs at x 40 / 144: the ▶ white, labels light blue;
  - lists at x 56 / 160 from y 72: names white, used ones red;
  - marker left of the cursor's name; ▶ there once picked (was ★);
  - `Players`: four players of the shown teams and the ball.
- `godot/Scripts/Ui/UiCanvas.cs`, `UiScreenView.cs`: `UiColors.Tab` (index `$42`, RGB 85, 168, 209), plus `UiObject.Facing`.
- `godot/Scripts/Ui/MenuSprites.cs`: `Facing` objects are not mirrored (pieces at X + dx, attributes as recorded).

## Confirmed
**Emulator probe** (`T358Machine`, 02/85), positions as hack (x, y):

| Object | What | Position |
|---|---|---|
| 0 / 1 | type 0 frame 0, character `$0532[o]` = 0 | (96, 200) / (168, 200) |
| 10 / 11 | type 0 frame `$50`, character `$053C/D` = 5 | (56, 216) / (208, 216) |
| 12 | the ball, type 1 frame 0 | (132, 208) |

- **Arrow**: the autoban arrow is object 2, type 5 frame 2, at (136, 63).
- **List markers**: objects 2 and 3, type 5 frames 0 and 1, at (48, 119) and (152, 119). They are on 2 frames and off 2 frames (blink).
- **Team shown**: `$052C/D` follows the side's cursor (the team under the cursor); `$05CA/CB` are the cursors; the order is the client's `Order`.

**Comparison**: `flow-03-TeamSelect-p1` (Япония 1 / Италия, like the capture) against `0285-3b-list-active`, with the pack's white counted as the hack's.

| Region | Pixels that differ |
|---|---|
| Tabs, lists, markers, all four players, ball | 0 |
| Score | 1 |
| Header | 474: the client smoke runs "Минибаттл", "1 на CPU" |

Autoban row: the only difference is the hack's "01" right of "Нет" (22 pixels).

**Side 1**: the hack shows side 1 facing left. In the client it matched once drawn unmirrored; before that, 997 pixels differed.

## Hypotheses / open
- **Centring rule** (centre tile + 1): only seen for "Минибаттл (+от)(+пк)", "1 на 1" and "00-00". PK modes not captured.
- **Autoban "01"**: the hack shows a two-digit number after "Нет". This is a behaviour question; the client keeps "Нет" / "Да nn".
- **Статистика tab**: the hack shows total goals, away goals and the last match. The client's `Series` keeps none of these, so the client content stays: a follow-up.
- **After the pick**: the hack moves on to choosing kit colours (marker by the lower player, d-pad colours). The client has no kit choice: only the ▶.
- **Marker blink**: the 2-on / 2-off blink is not reproduced; markers stay steady, as on the other screens.
- **Score 1 px**: one pixel differs in the score, probably the dash glyph. Not checked.

## Tests
- `dotnet build godot/Kunio.Client.csproj`: 0 errors, 0 warnings.
- `Test-GodotClient.ps1` with the T358 pack `pack18j`: TEAM SELECT ok, FLOW ok (5 locker rooms), all smokes ok.

## Handoff
Next in E18: i (settings, weather), l (tactics), m (forecast). Follow-ups: statistics content, kit choice (E16), autoban count.
