# E22.w Title screen

## Result

- [x] BootMenuScreen and RomPicker now show Игра / Настройки / Выход (Game / Settings / Exit). Game holds the previous play, career, network and statistics actions, plus developer tools in debug builds. This grouping and immediate application exit were implementation choices. B/Esc or Back returns to the title. Both lists accept mouse and pad input.
- [x] The Game page retains pack status. A failed load or skipped mods also signal on the title. BootFont supplies original 5×7 capitals when packs have not supplied the menu font. No changes to the game simulation, other screens, ROMs or classic packs.
- [x] BootView loads godot/Art/title.png as a Godot Image, so the software canvas and headless captures use the same picture. Native 256×128 RGB8 prepared with Godot's Lanczos resize from the built-in image_gen output. The original source is local to the generator. No extracted art was used. RU/EN strings and docs/DECISIONS.md updated.

## Checks

- [x] Game.Content.Tests TextTests and FontTests passed 14/14. Godot client compiled cleanly and headless smoke passed, including menu input, missing data, release/developer actions, relabelling and career/statistics.
- [x] Reviewed RU and EN screenshots under artifacts/E22w. A separate headless Boot.tscn run with actual keyboard events opened Game (Enter), returned (Esc), wrapped to Exit (Up) and quit (Enter, exit 0), with and without a pack. The sandbox printed a Windows root certificate store warning on those local runs. They used no networking.
- [x] Claimed the new task directly in its worktree and ran scripts/link_private.py because task.py start expects an existing card on main.
- No gameplay hypotheses. Check the artwork at the preferred window size during the next visual review.

## Built-in image_gen prompt

```text
Use case: stylized-concept
Asset type: finished graphic banner for a retro arcade football title menu. Wide 2:1 horizontal image, full bleed, designed to read at only 240 x 120 game pixels.
Create an original Japanese 8-bit console sports game title illustration in crisp chunky hand-placed square pixel art. Left 58% of composition is a great big custom stacked, forward-slanted, ultra-bold, dimensional arcade sports lettering logo. Text verbatim, exactly four lines: "KUNIO-KUN NO" (smaller white pixel letters), "NEKKETSU" (gold), "SOCCER" (large white with sky blue shading), "LEAGUE" (gold). Precise spelling. Deep ink navy extruded shadows, red-orange bevel accents and speed stripes behind type. Give all text a safe margin inside the edges. Right 42% shows an ORIGINAL, never-before-seen spirited super-deformed soccer striker with short windswept copper-orange hair, teal headband with trailing ends, thick eyebrows, determined grin, blue and white football kit, flying through the air kicking a single bold black-and-white pentagon soccer ball toward camera in dramatic foreshortening. Kinetic diagonal speed streaks. No existing characters, no emblems. Behind both is a deep indigo dusk stadium with bright floodlights on the far right, tangerine clouds along low horizon and a narrow strip of green pitch along bottom. Very graphic clean silhouette, expressive eyes, bold dark outlines. Authentic low-res pixel clusters, hard edges, limited saturated palette, no blur, no smooth gradients, no fine detail, no modern vector art, no extra words, no menus or buttons, no framing borders, no mockup.
```
