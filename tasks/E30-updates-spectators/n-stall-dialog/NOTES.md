# E30.n notes

## Files
- `godot/Scripts/Net/LobbyScreen.cs`: the update dialog's failed line is `u.FailureText(text)` (a stall shows
  `net.update.stalled`, other failures `net.update.failed` with the error); the get action is `u.GetLabel(text)`
  («Продолжить загрузку» after a stall, else «Скачать выбранное»).
- `docs/UPDATES.md` §4: the timeout rule (re-send when a later request was answered, a probe every 5 s while silent, 30 s stall,
  parts kept, duplicates ignored) and the background finish (worker chain, Tick applies, Dispose, inline default).

## Confirmed
- Client build 0 errors; finish smoke (see the merge).

## Not verified
- The stalled dialog was not seen in a running client (needs a server that stops answering mid-download).

## Tests
- No unit tests touched; client build + `task.py finish` smoke.
