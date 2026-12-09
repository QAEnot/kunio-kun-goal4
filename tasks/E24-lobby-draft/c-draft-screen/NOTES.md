# E24.c notes

## Files
- `godot/Scripts/Ui/Screens/DraftScreen.cs` (new): the draft in the UI kit: "⚽ Драфт", columns Ком. 1 / Игроки / Ком. 2 (positions
  1-5 and ВР, empty = dotted line), the turn marker ▶ before the picking team's title, owed picks "+n" after it, ready marks,
  items Готово (Не готов) / Сброс, a status line (whose turn, questions, waiting) and a hint line. Colours: selected (by either
  captain) red, captains yellow, others white, other game data dim. Pad 0 steers while this player is a captain.
  Input: A in the list selects (again: clears) or, with an own player selected, returns it; A on an own position places the
  selection (swap inside the team) or selects the player there; Start on a name of the list or the own team opens
  "Сделать капитаном X?" Да / Нет; Готово toggles ready; Сброс asks; the other captain answers Да / Нет; B clears / closes.
- `godot/Scripts/Net/NetDraftView.cs` (new): the screen over the lobby in the Room phase; draft, own id, names and "same data"
  from LobbyState / Players each frame; requests go out at once (LobbyRequest, no revision).
- `godot/Scripts/Net/LobbyScreen.cs`: Overlay.Draft in the Room; screenshot `e24c-net-draft.png`.
- `godot/Scripts/Net/NetSmoke.cs`: "two" joins once "one" is side 0's captain, "three" once "two" captains side 1 (the captains
  are the first two to join; joining all at once made the order a race); the own client drafts "three" with the pad
  (`DraftPress`); the own pilot readies only when three players are placed and the list is empty.
- `src/Game.Net/Lobby/Lobby.cs`: `Draft()` clears selections of a player who became a captain (E24.b gap), test
  `ASelectedPlayerWhoBecomesTheOtherCaptainIsNoLongerSelected`.
- `data/text/ru.json`, `en.json`: `draft.*` (17 keys); unused `net.take`, `net.leave_slot` removed.

## Choices to confirm with the developer
- The captaincy offer is **Start** on a name (A is taken by select/place). The hint line says so.
- Returning a player: select it in the own team, then A anywhere in the list column.
- The host's settings: the Room never had a settings item in the lobby (the host's settings are taken when the room is
  created); nothing to keep here.

## Tests
- Game.Net.Tests Lobby: 24 passed.
- Client build 0 errors 0 warnings.
- Netplay smoke: 3 players; log `draft: Select 3`, `draft: Place 0 1`; three plays as human 3; hashes-equal, kits=picks
  0100/0011 clash-held/refused/changed True; screenshot `e24c-net-draft.png` (THREE red in the list, ONE/TWO captains, TWO ready).
- No Game.Presentation test: the screen lives in the client (UiScreen is Godot-side), checked by the smoke.

## Handoff
- E24.d: smoke through handover, a swap, a return (owed pick), reset by both, ready.
