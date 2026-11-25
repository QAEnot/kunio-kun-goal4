-- E3.4: scripted menu routes from power-on to the first match step (07:C478 with $58 = 0, $59 = 0).
-- Our own input data (no ROM data). Read by start_capture.lua and by tests/Game.Core.Tests/Start/StartRoutes.cs.
-- Driver (identical in both): at every 07:C478 (main-loop step) read RAM; if the previous step pressed something,
-- press nothing (release, so the next press is a new edge). Otherwise look at the first remaining action: with
-- `till`/`value`, drop it once RAM[till] == value and look at the next one (same step); then, if its screen ($58),
-- sub (($59) & $7F, -1 = any) and state ($05C9, -1 = any) match, press p1/p2 (and drop it when it has no `till`);
-- if they do not match, press nothing.
-- Buttons: a, b, select, start, up, down, left, right (comma separated).
-- Menu 1 entries as the screen shows them (rendered, tests/Game.Presentation.Tests/StartScreenshots.cs): 0 league
-- (ねっけつ りーぐ, $57 bit 7), 1 versus (たいせん ぷれい 2P-4P, bit 6), 2 PK shoot-out (PKせん ぷれい, bit 5); "rain" is a
-- PK-mode route whose options menu sets $0494 = 2.
START_SCENARIOS = {
  ["default"] = {
    {screen=1, sub=-1, state=-1, p1="start", till=0x58, value=2},
    {screen=2, sub=1, state=1, p1="a"},
    {screen=2, sub=1, state=2, p1="a"},
    {screen=2, sub=1, state=4, p1="start"},
    {screen=2, sub=2, state=1, p1="a"},
    {screen=2, sub=3, state=1, p1="start"},
    {screen=2, sub=4, state=1, p1="a", till=0x58, value=0},
  },
  ["other-teams"] = {
    {screen=1, sub=-1, state=-1, p1="start", till=0x58, value=2},
    {screen=2, sub=1, state=1, p1="a"},
    {screen=2, sub=1, state=2, p1="a"},
    {screen=2, sub=1, state=4, p1="start"},
    {screen=2, sub=2, state=1, p1="right", till=0x5CA, value=4},
    {screen=2, sub=2, state=1, p1="a"},
    {screen=2, sub=3, state=1, p1="start"},
    {screen=2, sub=4, state=1, p1="a", till=0x58, value=0},
  },
  -- Menu 1 entry 2 ($57 bit 5), team select (menu 5), options (menu 6): rain row (state 5) to 2, Start: the match.
  -- (Entry 3 of menu 1 is not reachable with the pad: 05:85AA moves the cursor between 0, 1 and 2 only.)
  ["rain"] = {
    {screen=1, sub=-1, state=-1, p1="start", till=0x58, value=2},
    {screen=2, sub=1, state=1, p1="down", till=0x5CA, value=2},
    {screen=2, sub=1, state=1, p1="a"},
    {screen=2, sub=1, state=2, p1="a"},
    {screen=2, sub=1, state=3, p1="a"},
    -- one player ($5D = 1) with $57 bit 5: pad 1 drives the second cursor once the first is confirmed (05:8B80)
    {screen=2, sub=5, state=1, p1="a"},
    {screen=2, sub=5, state=1, p1="right"},
    {screen=2, sub=5, state=1, p1="a"},
    {screen=2, sub=6, state=2, p1="down"},
    {screen=2, sub=6, state=3, p1="down"},
    {screen=2, sub=6, state=4, p1="down"},
    {screen=2, sub=6, state=5, p1="right", till=0x5CA, value=2},
    {screen=2, sub=6, state=5, p1="start"},
  },
  -- Menu 1 entry 1 ($57 bit 6) with two players ($5D = 2), team select, options, Start: menu 3, menu 4, the match.
  ["two-humans"] = {
    {screen=1, sub=-1, state=-1, p1="start", till=0x58, value=2},
    {screen=2, sub=1, state=1, p1="down", till=0x5CA, value=1},
    {screen=2, sub=1, state=1, p1="a"},
    {screen=2, sub=1, state=2, p1="right", till=0x5D, value=2},
    {screen=2, sub=1, state=2, p1="a"},
    {screen=2, sub=1, state=3, p1="a"},
    {screen=2, sub=5, state=1, p2="right"},
    {screen=2, sub=5, state=1, p1="a", p2="a"},
    {screen=2, sub=6, state=2, p1="start"},
    {screen=2, sub=3, state=1, p1="start"},
    {screen=2, sub=4, state=1, p1="a", p2="a", till=0x58, value=0},   -- each team confirms (05:924D passes the menu once)
  },
}
