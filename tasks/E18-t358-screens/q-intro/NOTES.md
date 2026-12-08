# E18.q notes: intro screens 01/01 and 01/03

## Files
- `src/Game.Content/Packs/T358Intro.cs` (new):
  - The pack file `graphics/t358-intro.bin`, built from the T358 ROM at fixed offsets: the logo and the story page as colour indices
    with their attributes, and 7 colour sets.
  - The timeline as pure functions: `Colours(t)`, `Attributes` (the shine), `BoyFrame`, `MonkFrame`, `OutLevel`, `TitleDim`/`TitleStep`.
- `src/Game.Core/Sprites/T358SpriteImage.cs`: type 8 (`LogoType`, the logo boy):
  - records and tiles;
  - `HasLogo`, `LogoFrames`;
  - `Build` adds its CHR units.
- Pack kind `intro-image`:
  - `PackManifest`;
  - `ContentPack`: `IntroImageFile`, `ResolvedContent.IntroImage`, a presentation hash overload with the intro last;
  - `ClassicPackBuilder` writes the file with `--t358`;
  - `docs/CONTENT_PACKS.md` §3.17.
- `godot/Scripts/Ui/UiScreenView.cs`: hooks `Recolour(extra)` (per-frame colours of indices 64-255) and `Finish(rgb)` (fades).
- `godot/Scripts/Ui/Screens/IntroScreen.cs`, `IntroView.cs`, `godot/Scenes/Ui/Intro.tscn` (new).
- `godot/Scripts/Ui/Screens/TitleView.cs`: `FadeIn`, the title's 01/09 fade-in after the intro (buttons ignored during it).
- `godot/Scripts/Boot/RomPicker.cs`: Play, the player build's auto-start and the smoke flow open the intro.
- `godot/Scripts/Debug/FlowPilot.cs`: a shot of the logo (`flow-NN-IntroLogo.png`) and of the story page from frame 400, then Start.
- `research/notes/T358-SPRITES.md`: section "Intro logo boy: type 8".
- Tests: `tests/Nes.Oracle.Tests/T358IntroTests.cs`, `tests/Game.Content.Tests/T358IntroFileTests.cs`.

## Confirmed
T358Machine from power-on, without input unless said; `t` = frames since 01/01 opened (frame 31).
- **Data in the ROM** (file offsets):
  - Each screen is a 32-byte header, then a name table and attributes.
    - Story: header "  HELLO MISAKO  " at `$27F010`, names `$27F020`, attributes `$27F3E0`.
    - Logo: header "  TITLE SCREEN  " at `$27F810`, names `$27F820`, attributes `$27FBE0`.
    - Both equal the hack's VRAM.
  - Tiles: 32-byte tiles from CHR `$8000` (logo) and `$4000` (story).
  - Colour c of attribute row r is palette entry r × 16 + c (c = 0: entry 0).
  - Colours are RGB tables by palette entry:
    - the logo's rows 0-1 in 5 flash steps at `$306D0` + `$60` × i;
    - the logo on white at `$308B0`;
    - the shine rows 2-3 at `$30670`;
    - the story's row 2 at `$30910`.
    - FF FF FF means "keep".
- **The story text is fixed.** It is the only such page in the ROM, and 01/03 loads it with a constant (05:$8B7E `LDA #$01; JSR $C068`).
  The card's question to the developer is answered by the ROM.
- **Timeline** (all in `T358Intro`):
  - Fades scale every colour, sprites included: (c >> 4) × level.
  - Logo:
    - black t 0-4;
    - level 1-13 at t 5-17;
    - a flash through steps 1-4 and back at t 18-24 (t 18 at level 15);
    - normal t 25-42;
    - on white from t 43;
    - fade out (16 down to 1) at t 142-157, then black.
  - Shine on "NEKKETSU": attribute bytes 27-30 take 06, 0B, 0E, 09 in turn, one step every 2 frames from t 19 (rows 2 and 3).
  - The boy: type 8 at (144, 86), colour block `$30` with the kit slots. His frames 0-7 change at t 1, 13, 19, 25, 31, 37, 43 and 47.
  - Story:
    - 01/0B opens at t 180, fades in at t 185-199, and 01/03 is up at t 200;
    - the monk (type 9 at (192, 203), block `$31`) runs his sequence from t 181 (T358-SPRITES.md);
    - without input the page fades out from t 1624 (levels 8 down to 1), and the hack starts its demo at t 1644.
  - Start on 01/03:
    - levels 16 down to 1 over the 16 frames after the press, then black;
    - 01/09 opens 39 frames after the press: black for 9 frames, then the title in 7 steps (c >> 3) × n at frames 9, 13, 16, 20, 24, 28, 32;
    - 01/0A opens 36 frames after 01/09, 75 frames after the press.
  - «Нажмите Старт!» is hidden during 01/09. The title's ball is already on during 01/09.
  - Buttons:
    - the logo ignores Start (pressed at frame 100);
    - the story page ignores A;
    - only Start goes on.

## Client
- Boot: Intro → Title (fading in) → Main menu. If the pack has no intro image, the intro opens the title at once.
- **One difference from the hack, deliberate:** Start on the logo jumps to the story page (the card asks that a button skips; the hack
  ignores it). After the timeout the client goes to the title; the hack goes to its demo.
- The client's shots against the hack's frames (lines 8-231):
  - logo at t ≈ 119: 0 pixels differ (boy included);
  - story page: 2 pixels differ, the monk's eyes (the two shots are from different blink frames).

## Hypotheses
- The monk's blink series look random. The client replays the hack's run from power-on; with other timing the hack may blink differently.
- The intro is silent: the client plays no tune there (`Tune` 0). The hack's APU was not checked on these screens.

## Tests
| Test | Result |
|---|---|
| `Nes.Oracle.Tests ~T358IntroTests` | 3 of 3 (53 s) |
| `Game.Content.Tests ~T358` | 35 of 35 |
| Client build | 0 errors, 0 warnings |
| `Test-GodotClient.ps1 -Pack <test pack> -Shots …` | flow ok: Intro > Title > MainMenu > … > Results |

The three oracle tests:
- `EveryFrameOfTheBackgroundIsTheHacks`: every pixel of every frame t 0-1643 (without sprites) equals the model; at t 1644 the hack has
  left 01/03.
- `TheBoyAndTheMonkAreTheHacks`: covers
  - the boy's and the monk's frames and places every frame;
  - every uploaded type-8 tile against the image;
  - the boy's OAM pieces every 4 frames;
  - row 4's colours against block `$30`.
- `StartFadesTheStoryOutAndTheTitleIn`: every pixel of the 75 frames after Start (fade out, black, 01/09 fade-in).

## Handoff
- The developer's pack `artifacts/packs/classic` must be rebuilt for the intro (and for type 8 in the sprite image).
- E18 is done with this leaf; open follow-ups stay in the earlier notes (font, team select statistics, 00/0C names).
