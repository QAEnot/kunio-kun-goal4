# E27.l Notes

## Change
- `data/text/ru.json`, `en.json`: 44 new tooltip strings (`<key>.tip`) and 16 rewritten super phase tips, each with what the value
  does in a match and an example; the same keys in both languages.
- `TeamEditorView`: every field (label with `MouseFilter.Stop`, the value and its parts, a SpinBox's line edit), every column title
  and every cell of the players table, the Save/Hide/Show/Delete buttons. The skills cell shows its bits ("Сейчас: 00000100 ($04)")
  above the list of bits. `Wrap` breaks tooltips at about 72 characters (Godot does not wrap them).
- `SupersView`: every tool button (`Tool` takes `<key>.tip`), the T358 rule check box, the kicker, the custom super's id and names,
  every phase column title and every phase cell (classic and custom).

## Sources of the texts (confirmed in Core / notes)
- HP, contact 20/15/12/8, speed class rows of 06:99BC, AI class: research/notes/T358-LINEUP.md; AI class in `ClassicAiOrders`
  (shot `>= 2` strong, tackle class 3 strong).
- Skills bits: `ClassicAirMovement.Skill` (bit index → byte bit 7-index: $80 $24→$2F, $40 $19→$58, $20 $32/$33/$34, $10 $41→$5C,
  $08 $22/$23/$31/$3B/$42 in the air, $04 —, $02 $30/$52→$5B), AI uses in `ClassicAiOrders` ($40 tackle $19, $02 jump $30, $04 jump
  over / strong shot, $80 dodge, $08); $01 set by the condition (`ClassicTeamStats.Modify`).
- Team behaviour/environment: docs/CONTENT_PACKS.md §3.5, `ClassicAi.Cue` (AI set), `ClassicAiTeam.ForcesFormation1`,
  `ClassicPlayerAnimation` (script pose), `ClassicAiOrders.Carrier.Blocked` (carrier AI). Super parts: §3.6.

## Hypotheses / not researched (said so in the tooltips)
- Names of the special moves behind the skill bits (movements $2F $58 $4C $48 $5C $4A $50 $4E $51 $57 $5B): only the movement ids
  are known; the developer may name them. Kickoff flag, carrier AI bytes, extra bits, skill bit $01: effect not traced.
- Which surface each speed row belongs to: not traced.

## Tests
- Client build clean; window captures (mouse hover): the AI set label and field, the skills cell (bits + list) show wrapped tooltips.
- `Game.Content.Tests` "Text".
