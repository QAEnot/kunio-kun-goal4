# E25.x notes

## Cause
The developer's `settings.cfg` binds `pad0.start="Space"`, `pad0.a="K"`. E25.b read a menu key only if no pad bound it, so in menus
Space gave Start; Enter (unbound) gave Start too. `UiScreen.Press` activates a row only on A, and Start raises `Started`, which only
the main menu, match settings and weather screens listen to: in the settings menu and other lists both keys did nothing.

## Files
- `godot/Scripts/Input/PadReader.cs`: with `MenuKeys`, pad 0's own bindings of menu keys are skipped and the menu bit is used
  (Space = A, Enter = Start, Backspace = B, arrows); a menu key bound on pads 1-3 stays with that pad (`BoundElsewhere`).
- `godot/Scripts/Ui/UiScreen.cs`: Start acts as A when the screen has no `Started` listener.

## Hypotheses
- In the main menu Enter still means Start (straight to the team select), A/Space steps through the rows, as decided in E25.b.

## Done when
- [x] Both steps in, client builds, smoke passes; committed with `E25.x: …`.

## Tests
- Client build ok; client smoke by `task.py finish` (physical keys are not driven by the smoke).
