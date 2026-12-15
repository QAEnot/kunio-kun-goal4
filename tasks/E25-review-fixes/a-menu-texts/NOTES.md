# E25.a notes

## Files
- `data/text/ru.json`, `en.json`: "Сложность ботов(?)" / "BOT LEVEL(?)"; "Полоски вратаря" / "KEEPER STRIPES" (keys kept).
- `godot/Scripts/Ui/Screens/JoinMenuScreen.cs`: the room key is drawn as typed (no '*').
- `godot/Scripts/Ui/UiElements.cs`, `UiScreen.cs`, `MatchSettingsScreen.cs`: `UiElement.Pick()`; A on a row marks it as
  picked even when its value was not changed (the default "1" players was never marked).
- `godot/Scripts/Boot/RomPicker.cs`: the main menu smoke checks Team1Row is picked after A on the default.

## Handoff
- Comments in `InformationScreen.cs` / `KitScreen.cs` still quote the old texts (outside the scope; harmless).

## Tests
- Client build ok; client smoke by `task.py finish`.
