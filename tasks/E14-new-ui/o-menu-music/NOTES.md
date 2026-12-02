# E14.o notes

## The original's tunes (confirmed: Core ports of the screens)
Title $01 (05:ABB2), menu 1 (main menu) $02 (83BA), menu 5 (team pick) $02, menu 6 (option rows) $02, half-time menus $02,
versus $08 (Core runs it), the match's tune `$055A` at the kickoff, results $0B. Menu 2 and $0E request $0A.

## Implementation
`MenuMusic`: one player on the tree root (the original's driver on its own RAM, with T358's sound image), alive across the menu
scenes; a screen asks for its tune (`UiScreenView.Tune`) and only a different tune starts, so music goes on between screens.
Main menu $01 (the start of the game), the other menus $02, results $0B, the locker room the chosen tune (E14.h.5) or $02; the tactics,
weather and music screens keep the locker room's. The match scene stops the player; its kickoff requests `$055A` from the start.

## Found and fixed
`MatchRunner` could begin one more step of the versus state after the screen ended (several console frames a Godot frame): that
step runs the original's 02/04 menu, whose data the pack does not hold (`ClassicDataMissingException` at 05:8DBB in a `-Flow` run). It
now ends the versus screen before beginning another step.

## Tests
Smoke (music ok), `-Flow` ok (2-0, 104 s).
